using Markdig.Syntax;

namespace PixUI.Markdown;

/// <summary>
/// 未支持块占位：块工厂对未知块类型（如引用块 QuoteBlock、HtmlBlock）的兜底，
/// 渲染「[块类型]暂未支持」警示底色占位，避免文档因个别块类型解析失败而整体崩溃；
/// 文档内容与序列化保留，仅渲染占位、不可编辑（整块选择/删除走通用路径）
/// </summary>
internal sealed class MarkdownUnsupportedBlockElement : MarkdownBlockElement
{
    private const float PlaceholderPadding = 4;
    private readonly string _placeholderText;
    private IParagraph? _paragraph;
    private float _laidOutWidth = -1f;

    public MarkdownUnsupportedBlockElement(Block block) : base(block)
    {
        _placeholderText = $"[{block.GetType().Name}]暂未支持";
    }

    public override void Layout(float availableWidth)
    {
        var width = Math.Max(1, availableWidth);
        // 宽度未变且段落缓存有效时复用既有排版
        if (_paragraph == null || Math.Abs(width - _laidOutWidth) > 0.01f)
        {
            _paragraph?.Dispose();
            _paragraph = BuildPlaceholderParagraph(width);
            _laidOutWidth = width;
        }

        Width = width;
        Height = _paragraph.Height + PlaceholderPadding * 2;
    }

    public override void Paint(ICanvas canvas)
    {
        if (_paragraph == null)
            Layout(Math.Max(1, Width));

        canvas.DrawRect(Rect.FromLTWH(0, 0, Width, Height),
            global::PixUI.Paint.Shared(MarkdownPalette.UnsupportedBlockBackground));
        if (_paragraph != null)
            canvas.DrawParagraph(_paragraph!, 0, PlaceholderPadding);
    }

    public override MarkdownHitTestResult? HitTest(float x, float y) =>
        x >= 0 && x <= Width && y >= 0 && y <= Height
            ? new MarkdownHitTestResult(this, x, y)
            : null;

    public override void Dispose()
    {
        _paragraph?.Dispose();
        _paragraph = null;
        _laidOutWidth = -1f;
    }

    private IParagraph BuildPlaceholderParagraph(float width)
    {
        using var paragraphStyle = ParagraphStyle.Create();
        using var textStyle = TextStyle.Create();
        textStyle.FontSize = Theme.FontSize;
        textStyle.Color = Theme.TextColor;
        paragraphStyle.TextStyle = textStyle;
        paragraphStyle.Height = 1;

        using var builder = ParagraphBuilder.Create(paragraphStyle);
        builder.AddText(_placeholderText);
        var paragraph = builder.Build();
        paragraph.Layout(width);
        return paragraph;
    }
}
