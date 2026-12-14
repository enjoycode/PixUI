namespace PixUI.Markdown;

public sealed class MarkdownSelectionManager
{
    private readonly MarkdownEditor _editor;
    private float? _preferredCaretX;
    private MarkdownTableBlockElement? _activeTableBoundary;
    private bool _isTableTailBoundary;

    internal MarkdownSelectionManager(MarkdownEditor editor)
    {
        _editor = editor;
    }

    public MarkdownParagraphElement? ActiveParagraph { get; private set; }
    public bool HasFocus { get; private set; }
    public int? CaretPosition => ActiveParagraph?.CaretPosition;
    public int? SelectionStart => ActiveParagraph?.SelectionStart;
    public int? SelectionEnd => ActiveParagraph?.SelectionEnd;
    public bool HasSelection =>
        ActiveParagraph != null && ActiveParagraph.SelectionStart != ActiveParagraph.SelectionEnd;
    internal MarkdownTableBlockElement? ActiveTableBoundary => _activeTableBoundary;
    internal bool IsTableTailBoundary => _isTableTailBoundary;

    internal void SetActiveParagraph(MarkdownParagraphElement? paragraph)
        => SetActiveParagraph(paragraph, preservePreferredCaretX: false);

    private void SetActiveParagraph(MarkdownParagraphElement? paragraph, bool preservePreferredCaretX)
    {
        if (!preservePreferredCaretX)
            _preferredCaretX = null;
        var clearedBoundary = _activeTableBoundary != null;
        _activeTableBoundary = null;
        if (ReferenceEquals(ActiveParagraph, paragraph))
        {
            if (clearedBoundary) _editor.RepaintSelectionOverlay();
            return;
        }
        ActiveParagraph?.ClearSelection();
        ActiveParagraph = paragraph;
        _editor.RepaintSelectionOverlay();
    }

    internal void SetFocused(bool focused)
    {
        if (HasFocus == focused) return;
        HasFocus = focused;
        _editor.RepaintSelectionOverlay();
    }

    internal void BeginSelection(MarkdownParagraphElement paragraph, float x, float y)
    {
        SetActiveParagraph(paragraph);
        paragraph.BeginSelection(x, y);
        _editor.RepaintSelectionOverlay();
    }

    internal void UpdateSelection(float x, float y)
    {
        if (ActiveParagraph == null) return;
        ActiveParagraph.UpdateSelection(x, y);
        _editor.RepaintSelectionOverlay();
    }

    internal bool InsertText(string text)
    {
        _preferredCaretX = null;
        var clearedBoundary = ClearTableBoundary();
        return (ActiveParagraph?.InsertText(text) ?? false) || clearedBoundary;
    }

    internal bool DeleteBackward()
    {
        _preferredCaretX = null;
        var clearedBoundary = ClearTableBoundary();
        var paragraph = ActiveParagraph;
        if (paragraph == null) return clearedBoundary;
        if (paragraph.DeleteBackward()) return true;
        return (paragraph.IsCaretAtStart && _editor.MergeParagraphIntoPrevious(paragraph)) || clearedBoundary;
    }

    internal bool DeleteForward()
    {
        _preferredCaretX = null;
        var clearedBoundary = ClearTableBoundary();
        return (ActiveParagraph?.DeleteForward() ?? false) || clearedBoundary;
    }

    internal bool MoveCaret(int delta)
    {
        _preferredCaretX = null;
        var paragraph = ActiveParagraph;
        if (paragraph == null) return false;
        if (_activeTableBoundary != null)
            return MoveFromTableBoundary(paragraph, delta);
        if (paragraph.MoveCaret(delta)) return true;

        if (_editor.FindTopLevelBlock(paragraph) is MarkdownTableBlockElement table)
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

    internal void PaintOverlay(ICanvas canvas)
    {
        if (_activeTableBoundary == null)
        {
            _editor.PaintOverlay(canvas, ActiveParagraph, HasFocus);
            return;
        }

        _editor.PaintOverlay(canvas, null, false);
        if (HasFocus)
            _editor.PaintTableBoundaryCaret(canvas, _activeTableBoundary, _isTableTailBoundary);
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
