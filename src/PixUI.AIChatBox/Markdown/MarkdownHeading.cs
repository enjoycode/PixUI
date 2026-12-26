using Markdig.Syntax;

namespace PixUI.AIChatBox;

internal sealed class MarkdownHeading : MarkdownBlock
{
    private IParagraph? _paragraph;
    private IReadOnlyList<MarkdownSpan> _spans = [];

    internal override float Height => _paragraph?.Height ?? 0;

    private float Width => _paragraph?.LongestLine ?? 0;

    internal override void Build(Block node, float availableWidth)
    {
        _paragraph?.Dispose();
        _paragraph = null;
        var headingNode = (HeadingBlock)node;
        if (headingNode.Inline == null) return;

        _spans = MarkdownInlineWalker.Walk(headingNode.Inline);
        _paragraph = MarkdownTypography.BuildParagraph(_spans, availableWidth, TextAlign.Left, headingNode.Level);
    }

    internal override void Relayout(float availableWidth)
    {
        if (_paragraph == null || (_paragraph.Lines <= 1 && Width <= availableWidth)) return;
        _paragraph?.Layout(availableWidth);
    }

    internal override void OnPaint(ICanvas canvas, ChatBoxController controller)
    {
        if (_paragraph == null) return;

        canvas.DrawParagraph(_paragraph, 0, 0);
        MarkdownTypography.PaintStrikethrough(canvas, _paragraph, _spans);
    }

    internal override void Dispose() => _paragraph?.Dispose();
}
