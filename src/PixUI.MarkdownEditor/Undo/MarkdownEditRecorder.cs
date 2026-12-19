using Markdig.Extensions.Tables;
using Markdig.Syntax;

namespace PixUI.Markdown;

/// <summary>
/// 编辑录制器：编辑前捕获顶层块引用全列表，并按编辑作用域（涉及的顶层块）快照其容器子块、段落 runs
/// 与任务勾选，编辑完成后与编辑后状态做差异，生成 MarkdownEditOperation 压入撤销栈；无内容变化时不记录。
/// 快照仅覆盖作用域内的块树，避免大文档下每次击键全量捕获
/// </summary>
internal sealed class MarkdownEditRecorder
{
    private readonly MarkdownEditor _editor;
    private readonly List<Block> _scopeBlocks;
    private readonly List<Block> _topLevelBefore;
    private readonly Dictionary<ContainerBlock, List<Block>> _containersBefore;
    private readonly Dictionary<Table, List<TableColumnDefinition>> _columnsBefore;
    private readonly Dictionary<Block, List<MarkdownParagraphElement.TextRun>> _runsBefore;
    private readonly Dictionary<Block, bool?> _tasksBefore;
    private readonly MarkdownCaretSnapshot? _caretBefore;

    private MarkdownEditRecorder(
        MarkdownEditor editor,
        List<Block> scopeBlocks,
        List<Block> topLevelBefore,
        Dictionary<ContainerBlock, List<Block>> containersBefore,
        Dictionary<Table, List<TableColumnDefinition>> columnsBefore,
        Dictionary<Block, List<MarkdownParagraphElement.TextRun>> runsBefore,
        Dictionary<Block, bool?> tasksBefore,
        MarkdownCaretSnapshot? caretBefore)
    {
        _editor = editor;
        _scopeBlocks = scopeBlocks;
        _topLevelBefore = topLevelBefore;
        _containersBefore = containersBefore;
        _columnsBefore = columnsBefore;
        _runsBefore = runsBefore;
        _tasksBefore = tasksBefore;
        _caretBefore = caretBefore;
    }

    internal static MarkdownEditRecorder Capture(MarkdownEditor editor, IReadOnlyList<Block> scopeTopLevelBlocks)
    {
        var scope = new List<Block>(scopeTopLevelBlocks);
        var topLevel = CaptureTopLevel(editor);
        var containers = new Dictionary<ContainerBlock, List<Block>>();
        CaptureContainers(scope, containers);
        var columns = new Dictionary<Table, List<TableColumnDefinition>>();
        CaptureTableColumns(scope, columns);
        var runs = new Dictionary<Block, List<MarkdownParagraphElement.TextRun>>();
        var tasks = new Dictionary<Block, bool?>();
        CaptureParagraphs(editor, scope, runs, tasks);
        return new MarkdownEditRecorder(
            editor, scope, topLevel, containers, columns, runs, tasks, editor.CaptureCaretSnapshot());
    }

    internal void Commit()
    {
        // 编辑后作用域 = 编辑前作用域 ∪ 当前活动段落所在顶层块（拆分/插入会产生新顶层块）
        var afterScope = new List<Block>(_scopeBlocks);
        var activeTopLevel = _editor.ActiveTopLevelBlock;
        if (activeTopLevel != null && !ContainsReference(afterScope, activeTopLevel))
            afterScope.Add(activeTopLevel);

        var topLevelAfter = CaptureTopLevel(_editor);
        var containersAfter = new Dictionary<ContainerBlock, List<Block>>();
        CaptureContainers(afterScope, containersAfter);
        var columnsAfter = new Dictionary<Table, List<TableColumnDefinition>>();
        CaptureTableColumns(afterScope, columnsAfter);
        var runsAfter = new Dictionary<Block, List<MarkdownParagraphElement.TextRun>>();
        var tasksAfter = new Dictionary<Block, bool?>();
        CaptureParagraphs(_editor, afterScope, runsAfter, tasksAfter);
        var caretAfter = _editor.CaptureCaretSnapshot();

        var topLevelChanged = !SameBlocks(_topLevelBefore, topLevelAfter);
        var containerChanges = DiffContainers(_containersBefore, containersAfter);
        var tableColumnChanges = DiffTableColumns(_columnsBefore, columnsAfter);
        var runsChanges = DiffRuns(_runsBefore, runsAfter);
        var taskChanges = DiffTasks(_tasksBefore, tasksAfter);
        if (!topLevelChanged && containerChanges.Count == 0 && tableColumnChanges.Count == 0 &&
            runsChanges.Count == 0 && taskChanges.Count == 0)
            return;

        _editor.UndoStack.Push(new MarkdownEditOperation(
            topLevelChanged ? _topLevelBefore : null,
            topLevelChanged ? topLevelAfter : null,
            containerChanges,
            tableColumnChanges,
            runsChanges,
            taskChanges,
            _caretBefore,
            caretAfter));
    }

    private static List<Block> CaptureTopLevel(MarkdownEditor editor)
    {
        var blocks = new List<Block>(editor.Blocks.Count);
        foreach (var block in editor.Blocks)
            blocks.Add(block.Block);
        return blocks;
    }

    private static void CaptureContainers(
        List<Block> scopeTopLevelBlocks,
        Dictionary<ContainerBlock, List<Block>> result)
    {
        var queue = new Queue<Block>(scopeTopLevelBlocks);
        while (queue.Count > 0)
        {
            var block = queue.Dequeue();
            if (block is not ContainerBlock container) continue;
            result[container] = new List<Block>(container);
            foreach (var child in container)
            {
                if (child is ContainerBlock)
                    queue.Enqueue(child);
            }
        }
    }

    private static void CaptureTableColumns(
        List<Block> scopeTopLevelBlocks,
        Dictionary<Table, List<TableColumnDefinition>> result)
    {
        var queue = new Queue<Block>(scopeTopLevelBlocks);
        while (queue.Count > 0)
        {
            var block = queue.Dequeue();
            if (block is Table table)
                result[table] = new List<TableColumnDefinition>(table.ColumnDefinitions);
            if (block is not ContainerBlock container) continue;
            foreach (var child in container)
            {
                if (child is ContainerBlock)
                    queue.Enqueue(child);
            }
        }
    }

    private static void CaptureParagraphs(
        MarkdownEditor editor,
        List<Block> scopeTopLevelBlocks,
        Dictionary<Block, List<MarkdownParagraphElement.TextRun>> runs,
        Dictionary<Block, bool?> tasks)
    {
        foreach (var paragraph in editor.GetParagraphsInScope(scopeTopLevelBlocks))
        {
            runs[paragraph.Block] = paragraph.CaptureRuns();
            tasks[paragraph.Block] = paragraph.CaptureTaskChecked();
        }
    }

    private static bool ContainsReference(List<Block> blocks, Block target)
    {
        for (var i = 0; i < blocks.Count; i++)
        {
            if (ReferenceEquals(blocks[i], target)) return true;
        }

        return false;
    }

    private static bool SameBlocks(List<Block> left, List<Block> right)
    {
        if (left.Count != right.Count) return false;
        for (var i = 0; i < left.Count; i++)
        {
            if (!ReferenceEquals(left[i], right[i])) return false;
        }

        return true;
    }

    private static List<MarkdownContainerChange> DiffContainers(
        Dictionary<ContainerBlock, List<Block>> before,
        Dictionary<ContainerBlock, List<Block>> after)
    {
        var changes = new List<MarkdownContainerChange>();
        foreach (var (container, beforeChildren) in before)
        {
            if (after.TryGetValue(container, out var afterChildren))
            {
                if (!SameBlocks(beforeChildren, afterChildren))
                    changes.Add(new MarkdownContainerChange(container, beforeChildren, afterChildren));
            }
            else
            {
                changes.Add(new MarkdownContainerChange(container, beforeChildren, null));
            }
        }

        foreach (var (container, afterChildren) in after)
        {
            if (!before.ContainsKey(container))
                changes.Add(new MarkdownContainerChange(container, null, afterChildren));
        }

        return changes;
    }

    private static bool SameColumns(
        List<TableColumnDefinition> left, List<TableColumnDefinition> right)
    {
        if (left.Count != right.Count) return false;
        for (var i = 0; i < left.Count; i++)
        {
            if (!ReferenceEquals(left[i], right[i])) return false;
        }

        return true;
    }

    private static List<MarkdownTableColumnsChange> DiffTableColumns(
        Dictionary<Table, List<TableColumnDefinition>> before,
        Dictionary<Table, List<TableColumnDefinition>> after)
    {
        var changes = new List<MarkdownTableColumnsChange>();
        foreach (var (table, beforeColumns) in before)
        {
            if (after.TryGetValue(table, out var afterColumns))
            {
                if (!SameColumns(beforeColumns, afterColumns))
                    changes.Add(new MarkdownTableColumnsChange(table, beforeColumns, afterColumns));
            }
            else
            {
                changes.Add(new MarkdownTableColumnsChange(table, beforeColumns, null));
            }
        }

        foreach (var (table, afterColumns) in after)
        {
            if (!before.ContainsKey(table))
                changes.Add(new MarkdownTableColumnsChange(table, null, afterColumns));
        }

        return changes;
    }

    private static List<MarkdownRunsChange> DiffRuns(
        Dictionary<Block, List<MarkdownParagraphElement.TextRun>> before,
        Dictionary<Block, List<MarkdownParagraphElement.TextRun>> after)
    {
        var changes = new List<MarkdownRunsChange>();
        foreach (var (block, oldRuns) in before)
        {
            if (!after.TryGetValue(block, out var newRuns)) continue;
            if (SameRuns(oldRuns, newRuns)) continue;
            changes.Add(new MarkdownRunsChange(block, oldRuns, newRuns));
        }

        return changes;
    }

    private static bool SameRuns(
        List<MarkdownParagraphElement.TextRun> left,
        List<MarkdownParagraphElement.TextRun> right)
    {
        if (left.Count != right.Count) return false;
        for (var i = 0; i < left.Count; i++)
        {
            var a = left[i];
            var b = right[i];
            if (a.Text != b.Text || a.Format != b.Format || a.LinkUrl != b.LinkUrl || a.LinkTitle != b.LinkTitle)
                return false;
        }

        return true;
    }

    private static List<MarkdownTaskChange> DiffTasks(Dictionary<Block, bool?> before, Dictionary<Block, bool?> after)
    {
        var changes = new List<MarkdownTaskChange>();
        foreach (var (block, oldChecked) in before)
        {
            if (!after.TryGetValue(block, out var newChecked)) continue;
            if (oldChecked == null || newChecked == null) continue;
            if (oldChecked == newChecked) continue;
            changes.Add(new MarkdownTaskChange(block, oldChecked.Value, newChecked.Value));
        }

        return changes;
    }
}