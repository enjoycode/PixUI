using Markdig.Syntax;

namespace PixUI.Markdown;

internal sealed class MarkdownCodeBlockElement : MarkdownBlockElement
{
    private const float Padding = 8;
    private readonly FencedCodeBlock _codeBlock;
    private IParagraph? _paragraph;

    public MarkdownCodeBlockElement(FencedCodeBlock block) : base(block)
    {
        _codeBlock = block;
    }

    public override void Layout(float availableWidth)
    {
        _paragraph?.Dispose();
        _paragraph = BuildParagraph(Math.Max(1, availableWidth - Padding * 2));
        Width = availableWidth;
        Height = Math.Max(32, _paragraph.Height + Padding * 2);
    }

    public override void Paint(ICanvas canvas)
    {
        var bounds = Rect.FromLTWH(0, 0, Width, Height);
        canvas.DrawRRect(
            RRect.FromRectAndRadius(bounds, 4, 4),
            global::PixUI.Paint.Shared(new Color(0xFFF3F4F6)));
        if (_paragraph != null)
            canvas.DrawParagraph(_paragraph, Padding, Padding);
    }

    public override MarkdownHitTestResult? HitTest(float x, float y) =>
        x >= 0 && x <= Width && y >= 0 && y <= Height
            ? new MarkdownHitTestResult(this, x, y)
            : null;

    public override void Dispose()
    {
        _paragraph?.Dispose();
        _paragraph = null;
    }

    private IParagraph BuildParagraph(float width)
    {
        using var paragraphStyle = ParagraphStyle.Create();
        using var textStyle = TextStyle.Create();
        textStyle.Color = new Color(0xFF333333);
        textStyle.FontSize = Theme.FontSize;
        paragraphStyle.TextStyle = textStyle;
        paragraphStyle.Height = 1;

        using var builder = ParagraphBuilder.Create(paragraphStyle);
        var code = _codeBlock.Lines.ToString().TrimEnd('\r', '\n');
        builder.AddText(code);
        var paragraph = builder.Build();
        paragraph.Layout(width);
        return paragraph;
    }
}
