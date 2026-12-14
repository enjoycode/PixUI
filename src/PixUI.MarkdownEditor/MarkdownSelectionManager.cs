namespace PixUI.Markdown;

public sealed class MarkdownSelectionManager
{
    private readonly MarkdownEditor _editor;
    private float? _preferredCaretX;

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

    internal void SetActiveParagraph(MarkdownParagraphElement? paragraph)
        => SetActiveParagraph(paragraph, preservePreferredCaretX: false);

    private void SetActiveParagraph(MarkdownParagraphElement? paragraph, bool preservePreferredCaretX)
    {
        if (!preservePreferredCaretX)
            _preferredCaretX = null;
        if (ReferenceEquals(ActiveParagraph, paragraph)) return;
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
        return ActiveParagraph?.InsertText(text) ?? false;
    }

    internal bool DeleteBackward()
    {
        _preferredCaretX = null;
        var paragraph = ActiveParagraph;
        if (paragraph == null) return false;
        if (paragraph.DeleteBackward()) return true;
        return paragraph.IsCaretAtStart && _editor.MergeParagraphIntoPrevious(paragraph);
    }

    internal bool DeleteForward()
    {
        _preferredCaretX = null;
        return ActiveParagraph?.DeleteForward() ?? false;
    }

    internal bool MoveCaret(int delta)
    {
        _preferredCaretX = null;
        var paragraph = ActiveParagraph;
        if (paragraph == null) return false;
        if (paragraph.MoveCaret(delta)) return true;

        var next = _editor.FindAdjacentEditableParagraph(paragraph, delta < 0);
        if (next == null) return false;
        SetActiveParagraph(next);
        next.MoveCaretToParagraphEdge(delta < 0);
        return true;
    }

    internal bool MoveCaretVertical(int delta)
    {
        var paragraph = ActiveParagraph;
        if (paragraph == null) return false;

        if (HasSelection)
        {
            _preferredCaretX = null;
            return paragraph.MoveCaret(delta < 0 ? -1 : 1);
        }

        var globalX = _preferredCaretX ?? paragraph.Left + paragraph.GetCaretX();
        _preferredCaretX = globalX;
        if (paragraph.TryMoveCaretVertical(delta, globalX - paragraph.Left, out var atBoundary))
            return true;
        if (!atBoundary) return false;

        var adjacent = _editor.FindVerticalAdjacentEditableParagraph(paragraph, delta < 0, globalX);
        if (adjacent == null) return false;

        SetActiveParagraph(adjacent, preservePreferredCaretX: true);
        adjacent.MoveCaretToVerticalEdge(delta < 0, globalX - adjacent.Left);
        return true;
    }

    internal bool MoveCaretToLineEdge(bool toEnd)
    {
        _preferredCaretX = null;
        return ActiveParagraph?.MoveCaretToLineEdge(toEnd) ?? false;
    }

    internal bool MoveCaretToCellEdge(bool toEnd)
    {
        _preferredCaretX = null;
        var paragraph = ActiveParagraph;
        if (paragraph == null) return false;

        var container = _editor.FindTopLevelBlock(paragraph)?.GetParagraphsInContainer(paragraph);
        var target = container is { Count: > 0 }
            ? (toEnd ? container[^1] : container[0])
            : paragraph;
        var changedParagraph = !ReferenceEquals(target, paragraph);
        if (changedParagraph)
            SetActiveParagraph(target);

        return target.MoveCaretToParagraphEdge(toEnd) || changedParagraph;
    }

    internal void PaintOverlay(ICanvas canvas) =>
        _editor.PaintOverlay(canvas, ActiveParagraph, HasFocus);
}
