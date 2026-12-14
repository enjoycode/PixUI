namespace PixUI.Markdown;

public sealed class MarkdownSelectionManager
{
    private readonly MarkdownEditor _editor;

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

    internal bool IsCaretAtEnd => ActiveParagraph?.IsCaretAtEnd ?? false;

    internal void SetActiveParagraph(MarkdownParagraphElement? paragraph)
    {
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

    internal bool InsertText(string text) => ActiveParagraph?.InsertText(text) ?? false;

    internal bool DeleteBackward()
    {
        var paragraph = ActiveParagraph;
        if (paragraph == null) return false;
        if (paragraph.DeleteBackward()) return true;
        return paragraph.IsCaretAtStart && _editor.MergeParagraphIntoPrevious(paragraph);
    }

    internal bool DeleteForward() => ActiveParagraph?.DeleteForward() ?? false;

    internal bool MoveCaret(int delta) => ActiveParagraph?.MoveCaret(delta) ?? false;

    internal bool MoveCaretToLineEdge(bool toEnd) =>
        ActiveParagraph?.MoveCaretToLineEdge(toEnd) ?? false;

    internal bool MoveCaretToCellEdge(bool toEnd)
    {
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
