using Markdig.Syntax;

namespace PixUI.Markdown;

/// <summary>
/// 编辑录制器：编辑前捕获结构、runs 与光标快照，编辑成功完成后与编辑后状态做差异，
/// 生成 MarkdownEditOperation 压入撤销栈；无内容变化时不记录
/// </summary>
internal sealed class MarkdownEditRecorder
{
    private readonly MarkdownEditor _editor;
    private readonly List<Block> _topLevelBefore;
    private readonly Dictionary<ContainerBlock, List<Block>> _containersBefore;
    private readonly Dictionary<Block, List<MarkdownParagraphElement.TextRun>> _runsBefore;
    private readonly Dictionary<Block, bool?> _tasksBefore;
    private readonly MarkdownCaretSnapshot? _caretBefore;

    private MarkdownEditRecorder(
        MarkdownEditor editor,
        List<Block> topLevelBefore,
        Dictionary<ContainerBlock, List<Block>> containersBefore,
        Dictionary<Block, List<MarkdownParagraphElement.TextRun>> runsBefore,
        Dictionary<Block, bool?> tasksBefore,
        MarkdownCaretSnapshot? caretBefore)
    {
        _editor = editor;
        _topLevelBefore = topLevelBefore;
        _containersBefore = containersBefore;
        _runsBefore = runsBefore;
        _tasksBefore = tasksBefore;
        _caretBefore = caretBefore;
    }

    internal static MarkdownEditRecorder Capture(MarkdownEditor editor)
    {
        var topLevel = CaptureTopLevel(editor);
        var containers = new Dictionary<ContainerBlock, List<Block>>();
        CaptureContainers(editor, containers);
        var runs = new Dictionary<Block, List<MarkdownParagraphElement.TextRun>>();
        var tasks = new Dictionary<Block, bool?>();
        CaptureParagraphs(editor, runs, tasks);
        return new MarkdownEditRecorder(editor, topLevel, containers, runs, tasks, editor.CaptureCaretSnapshot());
    }

    internal void Commit()
    {
        var topLevelAfter = CaptureTopLevel(_editor);
        var containersAfter = new Dictionary<ContainerBlock, List<Block>>();
        CaptureContainers(_editor, containersAfter);
        var runsAfter = new Dictionary<Block, List<MarkdownParagraphElement.TextRun>>();
        var tasksAfter = new Dictionary<Block, bool?>();
        CaptureParagraphs(_editor, runsAfter, tasksAfter);
        var caretAfter = _editor.CaptureCaretSnapshot();

        var topLevelChanged = !SameBlocks(_topLevelBefore, topLevelAfter);
        var containerChanges = DiffContainers(_containersBefore, containersAfter);
        var runsChanges = DiffRuns(_runsBefore, runsAfter);
        var taskChanges = DiffTasks(_tasksBefore, tasksAfter);
        if (!topLevelChanged && containerChanges.Count == 0 && runsChanges.Count == 0 && taskChanges.Count == 0)
            return;

        _editor.UndoStack.Push(new MarkdownEditOperation(
            _editor,
            topLevelChanged ? _topLevelBefore : null,
            topLevelChanged ? topLevelAfter : null,
            containerChanges,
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

    private static void CaptureContainers(MarkdownEditor editor, Dictionary<ContainerBlock, List<Block>> result)
    {
        var queue = new Queue<Block>(editor.Blocks.Count);
        foreach (var block in editor.Blocks)
            queue.Enqueue(block.Block);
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

    private static void CaptureParagraphs(
        MarkdownEditor editor,
        Dictionary<Block, List<MarkdownParagraphElement.TextRun>> runs,
        Dictionary<Block, bool?> tasks)
    {
        foreach (var paragraph in editor.GetAllEditableParagraphs())
        {
            runs[paragraph.Block] = paragraph.CaptureRuns();
            tasks[paragraph.Block] = paragraph.CaptureTaskChecked();
        }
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
