using Markdig.Syntax;

namespace PixUI.Markdown;

/// <summary>
/// 撤销/重做：编辑事务作用域推导、RunTrackedEdit、撤销操作应用（ApplyMarkdownEdit）与光标快照捕获/还原
/// </summary>
public sealed partial class MarkdownEditor
{
    internal bool RunTrackedEdit(Func<bool> edit)
    {
        return RunTrackedEdit(edit, null);
    }

    /// <summary>
    /// 编辑事务。撤销快照的 runs/容器捕获仅限 scopeTopLevelBlocks 指定的顶层块子树（null 时按
    /// 跨块选区范围或活动段落顶层块±1 邻块推导）；会修改多个/非相邻顶层块的入口必须显式传作用域；
    /// 只读模式（Readonly）下一律空操作并返回 false
    /// </summary>
    internal bool RunTrackedEdit(Func<bool> edit, IReadOnlyList<Block>? scopeTopLevelBlocks)
    {
        if (Readonly) return false;

        var recorder = MarkdownEditRecorder.Capture(this, scopeTopLevelBlocks ?? ComputeDefaultEditScope());
        var result = edit();
        if (result)
            recorder.Commit();
        return result;
    }

    private IReadOnlyList<Block> ComputeDefaultEditScope()
    {
        if (SelectionManager.HasCrossBlockSelection)
        {
            SelectionManager.GetCrossBlockTopLevelRange(out var start, out var end);
            return CollectTopLevelBlocks(start, end);
        }

        var paragraph = SelectionManager.ActiveParagraph;
        if (paragraph == null)
            return [];

        var index = FindTopLevelBlock(paragraph) is { } owner ? IndexOfBlock(owner) : -1;
        if (index < 0)
            return [];

        // 含相邻顶层块：覆盖段首退格与前一块合并（会修改前一块 runs）的场景
        return CollectTopLevelBlocks(Math.Max(0, index - 1), Math.Min(_blocks.Count - 1, index + 1));
    }

    private IReadOnlyList<Block> CollectTopLevelBlocks(int startIndex, int endIndex)
    {
        if (endIndex < startIndex)
            return [];

        var blocks = new List<Block>(endIndex - startIndex + 1);
        for (var i = startIndex; i <= endIndex; i++)
            blocks.Add(_blocks[i].Block);
        return blocks;
    }

    internal void ApplyMarkdownEdit(MarkdownEditOperation operation, bool toBefore)
    {
        _undoStack.AcceptChanges = false;
        try
        {
            var reconciledChanges = new List<MarkdownContainerChange>();
            var recreatedOwnerBlocks = new List<Block>();
            foreach (var change in operation.ContainerChanges)
            {
                var target = toBefore ? change.BeforeChildren : change.AfterChildren;
                if (target == null) continue;
                reconciledChanges.Add(change);
                if (FindTopLevelElementBySubtree(change.Container) is { } owner &&
                    !recreatedOwnerBlocks.Contains(owner.Block))
                    recreatedOwnerBlocks.Add(owner.Block);
            }

            foreach (var change in operation.ContainerChanges)
            {
                foreach (var child in change.Container.ToArray())
                    change.Container.Remove(child);
            }

            foreach (var change in reconciledChanges)
            {
                var target = toBefore ? change.BeforeChildren : change.AfterChildren;
                foreach (var child in target!)
                    change.Container.Add(child);
            }

            // 表格列定义不属于 ContainerBlock 子块，需单独还原（插入列时 ColumnDefinitions 同步增删）
            foreach (var change in operation.TableColumnChanges)
            {
                change.Table.ColumnDefinitions.Clear();
                var target = toBefore ? change.Before : change.After;
                if (target != null)
                {
                    foreach (var definition in target)
                        change.Table.ColumnDefinitions.Add(definition);
                }

                if (FindTopLevelElementBySubtree(change.Table) is { } owner &&
                    !recreatedOwnerBlocks.Contains(owner.Block))
                    recreatedOwnerBlocks.Add(owner.Block);
            }

            var topLevel = toBefore ? operation.TopLevelBefore : operation.TopLevelAfter;
            if (topLevel != null)
            {
                ReplaceTopLevelBlocks(topLevel);
                SyncBlockElements();
            }

            foreach (var block in recreatedOwnerBlocks)
            {
                var index = _blocks.FindIndex(element => ReferenceEquals(element.Block, block));
                if (index >= 0)
                    RecreateBlockElementAt(index);
            }

            foreach (var change in operation.RunsChanges)
            {
                var paragraph = FindParagraphByBlock(change.ParagraphBlock);
                paragraph?.RestoreRuns(toBefore ? change.OldRuns : change.NewRuns);
            }

            foreach (var change in operation.TaskChanges)
            {
                var paragraph = FindParagraphByBlock(change.ParagraphBlock);
                paragraph?.RestoreTaskChecked(toBefore ? change.OldChecked : change.NewChecked);
            }

            RestoreCaretSnapshot(toBefore ? operation.CaretBefore : operation.CaretAfter);

            UpdateInsertAnchorBlock();
            if (IsMounted)
            {
                Relayout();
                Repaint();
                RepaintSelectionOverlay();
            }
        }
        finally
        {
            _undoStack.AcceptChanges = true;
        }
    }

    private void ReplaceTopLevelBlocks(IReadOnlyList<Block> target)
    {
        var current = new List<Block>(_document);
        foreach (var block in current)
            _document.Remove(block);
        foreach (var block in target)
            _document.Add(block);
    }

    internal MarkdownCaretSnapshot? CaptureCaretSnapshot()
    {
        var paragraph = SelectionManager.ActiveParagraph;
        if (paragraph == null) return null;
        var topLevel = FindTopLevelBlock(paragraph);
        if (topLevel == null) return null;

        var ordinal = -1;
        var index = 0;
        foreach (var candidate in topLevel.GetEditableParagraphs())
        {
            if (ReferenceEquals(candidate, paragraph))
            {
                ordinal = index;
                break;
            }

            index++;
        }

        return ordinal < 0
            ? null
            : new MarkdownCaretSnapshot(
                topLevel.Block, ordinal, paragraph.CaretPosition,
                paragraph.SelectionStart, paragraph.SelectionEnd);
    }

    private void RestoreCaretSnapshot(MarkdownCaretSnapshot? snapshot)
    {
        if (snapshot is not { } s)
        {
            SelectionManager.SetActiveParagraph(null);
            return;
        }

        var paragraph = ResolveCaretParagraph(s);
        if (paragraph == null)
        {
            SelectionManager.SetActiveParagraph(null);
            return;
        }

        SelectionManager.SetActiveParagraph(paragraph);
        if (s.SelectionStart == s.SelectionEnd)
            paragraph.SetSelectionRange(s.CaretPosition, s.CaretPosition);
        else
            paragraph.SetSelectionRange(s.SelectionStart, s.SelectionEnd);
    }

    private MarkdownParagraphElement? ResolveCaretParagraph(MarkdownCaretSnapshot snapshot)
    {
        var element = _blocks.FirstOrDefault(element => ReferenceEquals(element.Block, snapshot.TopLevelBlock));
        if (element == null) return null;
        return element.GetEditableParagraphs().ElementAtOrDefault(snapshot.ParagraphOrdinal);
    }

    private void UpdateInsertAnchorBlock()
    {
        if (_insertAnchorBlock != null)
        {
            foreach (var block in _document)
            {
                if (ReferenceEquals(block, _insertAnchorBlock))
                    return;
            }
        }

        _insertAnchorBlock = _document.Count > 0 ? _document.Last() : null;
    }
}