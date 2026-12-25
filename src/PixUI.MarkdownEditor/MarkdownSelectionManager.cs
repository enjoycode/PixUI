namespace PixUI.Markdown;

public sealed class MarkdownSelectionManager
{
    private readonly MarkdownEditor _editor;
    private float? _preferredCaretX;
    private MarkdownTableBlockElement? _activeTableBoundary;
    private bool _isTableTailBoundary;
    private SelectionPoint? _selectionAnchor;
    private SelectionPoint? _selectionFocus;
    private MarkdownCrossBlockSelection? _crossBlockSelection;
    private readonly HashSet<MarkdownBlockElement> _selectedBlocks = [];

    private bool _isSelecting;

    // 当前实际绘制了选区高亮的段落（替代全量遍历清除）
    private readonly List<MarkdownParagraphElement> _selectionVisuals = [];

    internal MarkdownSelectionManager(MarkdownEditor editor) { _editor = editor; }

    public MarkdownParagraphElement? ActiveParagraph { get; private set; }
    public bool HasFocus { get; private set; }
    public int? CaretPosition => ActiveParagraph?.CaretPosition;
    public int? SelectionStart => ActiveParagraph?.SelectionStart;
    public int? SelectionEnd => ActiveParagraph?.SelectionEnd;

    public bool HasSelection =>
        _crossBlockSelection != null ||
        (ActiveParagraph != null && ActiveParagraph.SelectionStart != ActiveParagraph.SelectionEnd);

    internal bool HasCrossBlockSelection => _crossBlockSelection != null;
    internal bool IsSelecting => _isSelecting;

    internal bool IsSelectingFromBlock(MarkdownBlockElement block) =>
        _isSelecting && _selectionAnchor is { } anchor && ReferenceEquals(anchor.Block, block);

    internal MarkdownTableBlockElement? ActiveTableBoundary => _activeTableBoundary;
    internal bool IsTableTailBoundary => _isTableTailBoundary;

    /// <summary>
    /// 活动段落变化时触发（含置空），供工具栏等控件同步显示状态
    /// </summary>
    internal event Action? ActiveParagraphChanged;

    /// <summary>跨块选区覆盖的顶层块索引区间（无跨块选区时返回 0..-1）</summary>
    internal void GetCrossBlockTopLevelRange(out int startIndex, out int endIndex)
    {
        if (_crossBlockSelection is { } selection)
        {
            startIndex = selection.StartBlockIndex;
            endIndex = selection.EndBlockIndex;
            return;
        }

        startIndex = 0;
        endIndex = -1;
    }

    internal void SetActiveParagraph(MarkdownParagraphElement? paragraph)
        => SetActiveParagraph(paragraph, preservePreferredCaretX: false);

    private void SetActiveParagraph(MarkdownParagraphElement? paragraph, bool preservePreferredCaretX)
    {
        ClearCrossBlockSelection();
        if (!preservePreferredCaretX)
            _preferredCaretX = null;
        var clearedBoundary = _activeTableBoundary != null;
        _activeTableBoundary = null;
        if (ReferenceEquals(ActiveParagraph, paragraph))
        {
            if (clearedBoundary) _editor.RepaintSelectionOverlay();
            return;
        }

        if (ActiveParagraph is { } oldParagraph)
        {
            oldParagraph.ClearSelection();
            _selectionVisuals.Remove(oldParagraph);
        }

        ActiveParagraph = paragraph;
        ActiveParagraphChanged?.Invoke();
        _editor.RepaintSelectionOverlay();
    }

    internal void SetFocused(bool focused)
    {
        if (HasFocus == focused) return;
        HasFocus = focused;
        _editor.RepaintSelectionOverlay();
    }

    internal void EndSelection() => _isSelecting = false;

    internal bool DeleteCrossBlockSelection(MarkdownCrossBlockSelection selection) =>
        _editor.DeleteCrossBlockSelection(selection);

    /// <summary>
    /// 删除当前选区（段落子范围或跨块选区）；无选区时返回 false
    /// </summary>
    internal bool DeleteSelection()
    {
        _preferredCaretX = null;
        if (_crossBlockSelection is { } selection)
            return _editor.DeleteCrossBlockSelection(selection);

        var paragraph = ActiveParagraph;
        if (paragraph == null || paragraph.SelectionStart == paragraph.SelectionEnd)
            return false;

        paragraph.DeleteTextRange(paragraph.SelectionStart, paragraph.SelectionEnd);
        return true;
    }

    /// <summary>
    /// 提取当前选区的 Markdown 文本：整块与部分选区均按 Markdown 序列化，保留行内格式
    /// </summary>
    internal string GetSelectedMarkdown()
    {
        if (_crossBlockSelection is { } selection)
            return BuildCrossBlockMarkdown(selection);

        if (ActiveParagraph is { } paragraph && paragraph.SelectionStart != paragraph.SelectionEnd)
            return SerializeParagraphSelection(paragraph, paragraph.SelectionStart, paragraph.SelectionEnd);

        return string.Empty;
    }

    private string BuildCrossBlockMarkdown(MarkdownCrossBlockSelection selection)
    {
        var parts = new List<string>();
        if (selection.StartBlockIndex == selection.EndBlockIndex)
        {
            var element = _editor.Blocks[selection.StartBlockIndex];
            if (selection.ParagraphRanges.Count == 0)
            {
                AddPart(parts, _editor.SerializeBlock(element.Block));
            }
            else
            {
                foreach (var paragraph in element.GetEditableParagraphs())
                {
                    if (selection.ParagraphRanges.TryGetValue(paragraph, out var range))
                        AddPart(parts, SerializeParagraphSelection(paragraph, range.Start, range.End));
                }
            }

            return string.Join("\n\n", parts);
        }

        for (var index = selection.StartBlockIndex;
             index <= selection.EndBlockIndex && index < _editor.Blocks.Count;
             index++)
        {
            var element = _editor.Blocks[index];
            if (element is MarkdownParagraphElement paragraph)
            {
                if (selection.ParagraphRanges.TryGetValue(paragraph, out var range))
                    AddPart(parts, SerializeParagraphSelection(paragraph, range.Start, range.End));
                continue;
            }

            AddPart(parts, _editor.SerializeBlock(element.Block));
        }

        return string.Join("\n\n", parts);
    }

    private string SerializeParagraphSelection(
        MarkdownParagraphElement paragraph, int start, int end)
    {
        if (start <= 0 && end >= paragraph.Text.Length)
            return _editor.SerializeBlock(paragraph.Block);
        return _editor.SerializeInline(paragraph.BuildRangeInlineTree(start, end));
    }

    private static void AddPart(List<string> parts, string part)
    {
        if (part.Length > 0)
            parts.Add(part);
    }

    internal void BeginSelection(MarkdownParagraphElement paragraph, float x, float y)
    {
        _preferredCaretX = null;
        ClearCrossBlockSelection();
        SetActiveParagraph(paragraph);
        paragraph.BeginSelection(x, y);
        _selectionVisuals.Remove(paragraph);
        var topLevelBlock = _editor.FindTopLevelBlock(paragraph) ?? paragraph;
        _selectionAnchor = _selectionFocus =
            new SelectionPoint(topLevelBlock, paragraph, paragraph.CaretPosition, false);
        _isSelecting = true;
        _editor.RepaintSelectionOverlay();
    }

    internal void BeginBlockSelection(MarkdownBlockElement block, float y)
    {
        _preferredCaretX = null;
        SetActiveParagraph(null);
        var after = y >= block.Top + block.Height / 2;
        // 命中元素可能是嵌套原子块（如引用内分隔线）：端点记录顶层属主 + 嵌套目标
        var topLevel = _editor.ResolveTopLevelElement(block);
        _selectionAnchor = _selectionFocus = new SelectionPoint(topLevel, null, 0, after,
            ReferenceEquals(topLevel, block) ? null : block);
        _isSelecting = true;
    }

    internal void UpdateSelectionOnParagraph(MarkdownParagraphElement paragraph, float x, float y)
    {
        if (!_isSelecting || _selectionAnchor is not { } anchor) return;
        var block = _editor.FindTopLevelBlock(paragraph) ?? paragraph;
        var focus = new SelectionPoint(block, paragraph, paragraph.GetCaretPositionAt(x, y), false);
        _selectionFocus = focus;

        if (ReferenceEquals(anchor.Block, block) && ReferenceEquals(anchor.Paragraph, paragraph))
        {
            ResetSelectionVisuals();
            SetActiveParagraphForSelection(paragraph);
            ApplyVisualSelection(paragraph, anchor.Position, focus.Position);
            _crossBlockSelection = null;
            _selectedBlocks.Clear();
        }
        else
        {
            ApplyCrossBlockSelection(anchor, focus);
        }

        _editor.RepaintSelectionOverlay();
    }

    internal void UpdateSelectionOnBlock(MarkdownBlockElement block, float y)
    {
        if (!_isSelecting || _selectionAnchor is not { } anchor) return;
        var topLevel = _editor.ResolveTopLevelElement(block);
        var blockIndex = _editor.IndexOfBlock(topLevel);
        var anchorIndex = _editor.IndexOfBlock(anchor.Block);
        var after = blockIndex > anchorIndex ||
                    (blockIndex == anchorIndex && y >= block.Top + block.Height / 2);
        var focus = new SelectionPoint(topLevel, null, 0, after,
            ReferenceEquals(topLevel, block) ? null : block);
        _selectionFocus = focus;
        ApplyCrossBlockSelection(anchor, focus);
        _editor.RepaintSelectionOverlay();
    }

    private void ApplyCrossBlockSelection(SelectionPoint anchor, SelectionPoint focus)
    {
        ResetSelectionVisuals();
        if (!TryCreateCrossBlockSelection(anchor, focus, out var selection))
        {
            _crossBlockSelection = null;
            _selectedBlocks.Clear();
            SetActiveParagraphForSelection(null);
            return;
        }

        _crossBlockSelection = selection;
        _selectedBlocks.Clear();
        foreach (var block in selection.SelectedBlocks)
        {
            if (block is not MarkdownParagraphElement paragraph || paragraph.Text.Length == 0)
                _selectedBlocks.Add(block);
        }

        foreach (var range in selection.ParagraphRanges)
            ApplyVisualSelection(range.Key, range.Value.Start, range.Value.End);

        SetActiveParagraphForSelection(focus.Paragraph);
    }

    private bool TryCreateCrossBlockSelection(
        SelectionPoint anchor,
        SelectionPoint focus,
        out MarkdownCrossBlockSelection selection)
    {
        var anchorIndex = _editor.IndexOfBlock(anchor.Block);
        var focusIndex = _editor.IndexOfBlock(focus.Block);
        if (anchorIndex < 0 || focusIndex < 0)
        {
            selection = default!;
            return false;
        }

        Dictionary<MarkdownParagraphElement, (int Start, int End)>? sameBlockRanges = null;
        SelectionPoint start;
        SelectionPoint end;
        if (anchorIndex == focusIndex)
        {
            if (ReferenceEquals(anchor.Paragraph, focus.Paragraph) && anchor.Paragraph != null)
            {
                selection = default!;
                return false;
            }

            if (anchor.Paragraph != null && focus.Paragraph != null)
            {
                if (!TryCreateSameBlockParagraphSelection(anchor, focus, out start, out end, out sameBlockRanges))
                {
                    selection = default!;
                    return false;
                }
            }
            else if (anchor.Paragraph != null)
            {
                // 保留段落锚点与焦点端的嵌套原子目标（如引用内段落 + 引用内分隔线）
                start = anchor;
                end = new SelectionPoint(focus.Block, null, 0, true, focus.AtomicBlock);
            }
            else if (focus.Paragraph != null)
            {
                start = new SelectionPoint(anchor.Block, null, 0, false, anchor.AtomicBlock);
                end = focus;
            }
            else if (anchor.AfterBlock != focus.AfterBlock)
            {
                start = anchor.AfterBlock ? focus : anchor;
                end = anchor.AfterBlock ? anchor : focus;
            }
            else
            {
                selection = default!;
                return false;
            }
        }
        else
        {
            var normalizedAnchor = NormalizeAtomicEndpoint(anchor, focusIndex);
            var normalizedFocus = NormalizeAtomicEndpoint(focus, anchorIndex);
            if (anchorIndex < focusIndex)
            {
                start = normalizedAnchor;
                end = normalizedFocus;
            }
            else
            {
                start = normalizedFocus;
                end = normalizedAnchor;
            }
        }

        var startIndex = _editor.IndexOfBlock(start.Block);
        var endIndex = _editor.IndexOfBlock(end.Block);
        var selectedBlocks = new HashSet<MarkdownBlockElement>();
        if (startIndex == endIndex)
        {
            // 同一顶层块内：两端各自独立加入目标（嵌套原子块可单独成选区；顶层时 TargetBlock 即块自身）
            if (start.Paragraph == null && !start.AfterBlock)
                selectedBlocks.Add(start.TargetBlock);
            if (end.Paragraph == null && end.AfterBlock)
                selectedBlocks.Add(end.TargetBlock);
        }
        else
        {
            for (var index = startIndex + 1; index < endIndex; index++)
                selectedBlocks.Add(_editor.Blocks[index]);
            if (start.Paragraph == null && !start.AfterBlock)
                selectedBlocks.Add(start.TargetBlock);
            if (end.Paragraph == null && end.AfterBlock)
                selectedBlocks.Add(end.TargetBlock);
        }

        var paragraphRanges = new Dictionary<MarkdownParagraphElement, (int Start, int End)>();
        for (var index = startIndex; index <= endIndex; index++)
        {
            if (_editor.Blocks[index] is not MarkdownParagraphElement paragraph) continue;

            var from = index == startIndex && ReferenceEquals(start.Paragraph, paragraph)
                ? start.Position
                : 0;
            var to = index == endIndex && ReferenceEquals(end.Paragraph, paragraph)
                ? end.Position
                : paragraph.Text.Length;
            if (to > from)
                paragraphRanges[paragraph] = (from, to);
            if (index > startIndex && index < endIndex)
                selectedBlocks.Add(paragraph);
        }

        if (sameBlockRanges != null)
        {
            foreach (var range in sameBlockRanges)
                paragraphRanges[range.Key] = range.Value;
        }

        selection = new MarkdownCrossBlockSelection(
            startIndex,
            endIndex,
            start.Paragraph,
            start.Position,
            end.Paragraph,
            end.Position,
            selectedBlocks.ToArray(),
            paragraphRanges);
        return startIndex != endIndex || selectedBlocks.Count > 0 || paragraphRanges.Count > 0;
    }

    private static bool TryCreateSameBlockParagraphSelection(
        SelectionPoint anchor, SelectionPoint focus,
        out SelectionPoint start, out SelectionPoint end,
        out Dictionary<MarkdownParagraphElement, (int Start, int End)> ranges)
    {
        ranges = new Dictionary<MarkdownParagraphElement, (int Start, int End)>();
        start = default;
        end = default;
        var block = anchor.Block;
        var paragraphs = block.GetEditableParagraphs().ToArray();
        var anchorIndex = Array.FindIndex(paragraphs, p => ReferenceEquals(p, anchor.Paragraph));
        var focusIndex = Array.FindIndex(paragraphs, p => ReferenceEquals(p, focus.Paragraph));
        if (anchorIndex < 0 || focusIndex < 0) return false;

        var forward = anchorIndex < focusIndex ||
                      (anchorIndex == focusIndex && anchor.Position <= focus.Position);
        if (!forward)
        {
            (anchor, focus) = (focus, anchor);
            (anchorIndex, focusIndex) = (focusIndex, anchorIndex);
        }

        for (var index = anchorIndex; index <= focusIndex; index++)
        {
            var paragraph = paragraphs[index];
            var from = ReferenceEquals(paragraph, anchor.Paragraph) ? anchor.Position : 0;
            var to = ReferenceEquals(paragraph, focus.Paragraph) ? focus.Position : paragraph.Text.Length;
            if (to > from)
                ranges[paragraph] = (from, to);
        }

        start = new SelectionPoint(block, anchor.Paragraph, anchor.Position, false);
        end = new SelectionPoint(block, focus.Paragraph, focus.Position, false);
        return true;
    }

    private SelectionPoint NormalizeAtomicEndpoint(SelectionPoint point, int otherBlockIndex)
    {
        if (point.Block is MarkdownParagraphElement paragraph &&
            ReferenceEquals(point.Paragraph, paragraph))
            return point;

        var blockIndex = _editor.IndexOfBlock(point.Block);
        return new SelectionPoint(point.Block, null, 0, blockIndex > otherBlockIndex, point.AtomicBlock);
    }

    private void SetActiveParagraphForSelection(MarkdownParagraphElement? paragraph)
    {
        _preferredCaretX = null;
        _activeTableBoundary = null;
        if (ReferenceEquals(ActiveParagraph, paragraph)) return;
        if (_crossBlockSelection == null && ActiveParagraph is { } oldParagraph)
        {
            oldParagraph.ClearSelection();
            _selectionVisuals.Remove(oldParagraph);
        }

        ActiveParagraph = paragraph;
    }

    private void ResetSelectionVisuals()
    {
        if (_selectionVisuals.Count == 0) return;
        foreach (var paragraph in _selectionVisuals)
            paragraph.ClearSelection();
        _selectionVisuals.Clear();
    }

    private void ApplyVisualSelection(MarkdownParagraphElement paragraph, int start, int end)
    {
        paragraph.SetSelectionRange(start, end);
        if (start != end)
        {
            if (!_selectionVisuals.Contains(paragraph))
                _selectionVisuals.Add(paragraph);
        }
        else
        {
            _selectionVisuals.Remove(paragraph);
        }
    }

    private void ClearCrossBlockSelection()
    {
        if (_crossBlockSelection != null || _selectionVisuals.Count > 0)
            ResetSelectionVisuals();
        _crossBlockSelection = null;
        _selectionAnchor = null;
        _selectionFocus = null;
        _selectedBlocks.Clear();
        _isSelecting = false;
    }

    internal bool InsertText(string text)
    {
        _preferredCaretX = null;
        if (_crossBlockSelection is { } selection)
        {
            if (!_editor.DeleteCrossBlockSelection(selection)) return false;
        }

        var clearedBoundary = ClearTableBoundary();
        return (ActiveParagraph?.InsertText(text) ?? false) || clearedBoundary;
    }

    internal bool DeleteBackward()
    {
        _preferredCaretX = null;
        if (_crossBlockSelection is { } selection)
            return _editor.DeleteCrossBlockSelection(selection);

        var clearedBoundary = ClearTableBoundary();
        var paragraph = ActiveParagraph;
        if (paragraph == null) return clearedBoundary;
        if (paragraph.DeleteBackward()) return true;
        if (paragraph.IsCaretAtStart)
        {
            if (_editor.MergeParagraphIntoPrevious(paragraph)) return true;
            if (_editor.DeleteEmptyParagraphIntoPrevious(paragraph)) return true;
        }

        return clearedBoundary;
    }

    internal bool DeleteForward()
    {
        _preferredCaretX = null;
        if (_crossBlockSelection is { } selection)
            return _editor.DeleteCrossBlockSelection(selection);

        var clearedBoundary = ClearTableBoundary();
        return (ActiveParagraph?.DeleteForward() ?? false) || clearedBoundary;
    }

    internal bool MoveCaret(int delta)
    {
        _preferredCaretX = null;
        if (_crossBlockSelection != null)
            return CollapseCrossBlockSelection(toEnd: delta > 0);

        var paragraph = ActiveParagraph;
        if (paragraph == null) return false;
        if (_activeTableBoundary != null)
            return MoveFromTableBoundary(paragraph, delta);
        if (paragraph.MoveCaret(delta)) return true;

        if (_editor.FindDirectOwner(paragraph) is MarkdownTableBlockElement table)
        {
            var tableParagraphs = table.GetEditableParagraphs().ToList();
            if (delta < 0 && ReferenceEquals(tableParagraphs.FirstOrDefault(), paragraph))
            {
                SetTableBoundary(table, paragraph, atTail: false);
                return true;
            }

            if (delta > 0 && ReferenceEquals(tableParagraphs.LastOrDefault(), paragraph))
            {
                SetTableBoundary(table, paragraph, atTail: true);
                return true;
            }
        }

        var next = _editor.FindAdjacentEditableParagraph(paragraph, delta < 0);
        if (next == null) return false;
        SetActiveParagraph(next);
        next.MoveCaretToParagraphEdge(delta < 0);
        return true;
    }

    internal bool MoveCaretVertical(int delta)
    {
        if (_crossBlockSelection != null)
            return CollapseCrossBlockSelection(toEnd: delta > 0);

        var clearedBoundary = ClearTableBoundary();
        if (clearedBoundary) _preferredCaretX = null;

        var paragraph = ActiveParagraph;
        if (paragraph == null) return clearedBoundary;

        if (HasSelection)
        {
            _preferredCaretX = null;
            return paragraph.MoveCaret(delta < 0 ? -1 : 1) || clearedBoundary;
        }

        var globalX = _preferredCaretX ?? paragraph.Left + paragraph.GetCaretX();
        _preferredCaretX = globalX;
        if (paragraph.TryMoveCaretVertical(delta, globalX - paragraph.Left, out var atBoundary))
            return true;
        if (!atBoundary) return clearedBoundary;

        var adjacent = _editor.FindVerticalAdjacentEditableParagraph(paragraph, delta < 0, globalX);
        if (adjacent == null) return clearedBoundary;

        SetActiveParagraph(adjacent, preservePreferredCaretX: true);
        adjacent.MoveCaretToVerticalEdge(delta < 0, globalX - adjacent.Left);
        return true;
    }

    internal bool MoveCaretToLineEdge(bool toEnd)
    {
        _preferredCaretX = null;
        var clearedBoundary = ClearTableBoundary();
        return (ActiveParagraph?.MoveCaretToLineEdge(toEnd) ?? false) || clearedBoundary;
    }

    internal bool MoveCaretToCellEdge(bool toEnd)
    {
        _preferredCaretX = null;
        var clearedBoundary = ClearTableBoundary();
        var paragraph = ActiveParagraph;
        if (paragraph == null) return clearedBoundary;

        var container = _editor.FindTopLevelBlock(paragraph)?.GetParagraphsInContainer(paragraph);
        var target = container is { Count: > 0 }
            ? (toEnd ? container[^1] : container[0])
            : paragraph;
        var changedParagraph = !ReferenceEquals(target, paragraph);
        if (changedParagraph)
            SetActiveParagraph(target);

        return target.MoveCaretToParagraphEdge(toEnd) || changedParagraph || clearedBoundary;
    }

    /// <summary>
    /// 光标/表格边界光标在编辑器内容坐标系中的矩形；未聚焦或无光标时返回 false，
    /// 活动段落尚未布局（坐标不可靠）时同样返回 false，跟随滚动待布局完成后再执行
    /// </summary>
    internal bool TryGetCaretContentRect(out Rect rect)
    {
        rect = default;
        if (!HasFocus) return false;

        if (_activeTableBoundary is { } table)
        {
            const float caretWidth = 1.5f;
            var left = IsTableTailBoundary ? Math.Max(0, table.Width - caretWidth) : 0;
            rect = Rect.FromLTWH(left, table.Top, caretWidth, table.Height);
            return true;
        }

        if (ActiveParagraph is not { } paragraph || paragraph.Height <= 0) return false;

        var caret = paragraph.GetCaretRect();
        rect = Rect.FromLTWH(
            paragraph.Left + caret.Left,
            paragraph.Top + caret.Top,
            caret.Width,
            caret.Height);
        return true;
    }

    internal bool TryGetTextInputRect(out Rect rect)
    {
        rect = default;
        return TryGetCaretContentRect(out var caretRect) &&
               TryBuildWindowRect(caretRect.Left, caretRect.Top, caretRect.Width, caretRect.Height, out rect);
    }

    private bool TryBuildWindowRect(float left, float top, float width, float height, out Rect rect)
    {
        rect = default;
        // LocalToWindow 只处理父级滚动偏移，编辑器自身视口滚动需在此手动扣除（内容坐标 → 视口坐标）
        var offsetY = _editor.ScrollOffsetY;
        var topLeft = _editor.LocalToWindow(left, top - offsetY);
        var bottomRight = _editor.LocalToWindow(left + width, top + height - offsetY);
        if (bottomRight.X <= topLeft.X || bottomRight.Y <= topLeft.Y) return false;

        rect = Rect.FromLTWH(topLeft.X, topLeft.Y, bottomRight.X - topLeft.X, bottomRight.Y - topLeft.Y);
        return true;
    }

    internal void PaintOverlay(ICanvas canvas)
    {
        if (_crossBlockSelection != null)
        {
            _editor.PaintOverlay(canvas, null, false);
            foreach (var block in _selectedBlocks)
                _editor.PaintBlockSelectionOverlay(canvas, block);
            return;
        }

        if (_activeTableBoundary == null)
        {
            _editor.PaintOverlay(canvas, ActiveParagraph, HasFocus);
            return;
        }

        _editor.PaintOverlay(canvas, null, false);
        if (HasFocus)
            _editor.PaintTableBoundaryCaret(canvas, _activeTableBoundary, _isTableTailBoundary);
    }

    internal void CompleteCrossBlockDeletion(MarkdownParagraphElement? paragraph)
    {
        ClearCrossBlockSelection();
        SetActiveParagraph(paragraph);
        paragraph?.ClearSelection();
    }

    private bool CollapseCrossBlockSelection(bool toEnd)
    {
        var selection = _crossBlockSelection!;
        var paragraph = toEnd
            ? selection.EndParagraph ?? _editor.GetAllEditableParagraphs()
                .FirstOrDefault(item =>
                    _editor.IndexOfBlock(_editor.FindTopLevelBlock(item)!) > selection.EndBlockIndex)
            : selection.StartParagraph ?? _editor.GetAllEditableParagraphs()
                .Where(item => _editor.IndexOfBlock(_editor.FindTopLevelBlock(item)!) < selection.StartBlockIndex)
                .LastOrDefault();
        paragraph ??= toEnd ? selection.StartParagraph : selection.EndParagraph;
        ClearCrossBlockSelection();
        SetActiveParagraph(paragraph);
        if (paragraph == null) return false;

        var position = toEnd
            ? ReferenceEquals(paragraph, selection.EndParagraph)
                ? selection.EndPosition
                : 0
            : ReferenceEquals(paragraph, selection.StartParagraph)
                ? selection.StartPosition
                : paragraph.Text.Length;
        paragraph.SetSelectionRange(position, position);
        _editor.RepaintSelectionOverlay();
        return true;
    }

    private void SetTableBoundary(
        MarkdownTableBlockElement table,
        MarkdownParagraphElement paragraph,
        bool atTail)
    {
        SetActiveParagraph(paragraph);
        paragraph.MoveCaretToParagraphEdge(atTail);
        _activeTableBoundary = table;
        _isTableTailBoundary = atTail;
        _editor.RepaintSelectionOverlay();
    }

    private bool MoveFromTableBoundary(MarkdownParagraphElement paragraph, int delta)
    {
        var atTail = _isTableTailBoundary;
        var movingIntoTable = atTail ? delta < 0 : delta > 0;
        if (movingIntoTable)
        {
            _activeTableBoundary = null;
            paragraph.MoveCaretToParagraphEdge(atTail);
            _editor.RepaintSelectionOverlay();
            return true;
        }

        var adjacent = _editor.FindAdjacentEditableParagraph(paragraph, delta < 0);
        if (adjacent == null) return false;
        SetActiveParagraph(adjacent);
        adjacent.MoveCaretToParagraphEdge(delta < 0);
        return true;
    }

    private bool ClearTableBoundary()
    {
        if (_activeTableBoundary == null) return false;
        _activeTableBoundary = null;
        _editor.RepaintSelectionOverlay();
        return true;
    }
}

internal readonly record struct SelectionPoint(
    MarkdownBlockElement Block,
    MarkdownParagraphElement? Paragraph,
    int Position,
    bool AfterBlock,
    MarkdownBlockElement? AtomicBlock = null)
{
    /// <summary>选区端点实际指向的块元素：嵌套原子块自身，或无嵌套时的顶层元素</summary>
    internal MarkdownBlockElement TargetBlock => AtomicBlock ?? Block;
}

internal sealed record MarkdownCrossBlockSelection(
    int StartBlockIndex,
    int EndBlockIndex,
    MarkdownParagraphElement? StartParagraph,
    int StartPosition,
    MarkdownParagraphElement? EndParagraph,
    int EndPosition,
    IReadOnlyList<MarkdownBlockElement> SelectedBlocks,
    IReadOnlyDictionary<MarkdownParagraphElement, (int Start, int End)> ParagraphRanges);