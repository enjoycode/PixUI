using Markdig.Syntax;

namespace PixUI.AIChatBox;

internal sealed class MarkdownUnsupported : MarkdownBlock
{
    private IParagraph? _paragraph;
    private float _availableWidth;

    internal override float Height =>
        (_paragraph?.Height ?? 0) + MarkdownBlockRenders.UnsupportedPadding * 2;

    internal override void Build(Block node, float availableWidth)
    {
        _availableWidth = availableWidth;
        _paragraph?.Dispose();
        _paragraph = MarkdownBlockRenders.BuildUnsupportedParagraph(node.GetType().Name,
            Math.Max(1, availableWidth - MarkdownBlockRenders.UnsupportedPadding * 2));
    }

    internal override void Relayout(float availableWidth)
    {
        _availableWidth = availableWidth;
        _paragraph?.Layout(Math.Max(1, availableWidth - MarkdownBlockRenders.UnsupportedPadding * 2));
    }

    internal override void OnPaint(ICanvas canvas, ChatBoxController controller)
    {
        MarkdownBlockRenders.PaintUnsupportedBackground(canvas, _availableWidth, Height);
        if (_paragraph != null)
            canvas.DrawParagraph(_paragraph, MarkdownBlockRenders.UnsupportedPadding,
                MarkdownBlockRenders.UnsupportedPadding);
    }

    internal override void Dispose() => _paragraph?.Dispose();
}
