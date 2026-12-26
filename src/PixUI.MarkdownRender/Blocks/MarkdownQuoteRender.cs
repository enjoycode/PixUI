namespace PixUI.MarkdownRender;

/// <summary>
/// 引用块共享度量与绘制：左竖条 + 底色（拍板：底色保留并自定义为冷灰 0xFFF5F7FA，可置 null 关闭）
/// + 嵌套缩进/子块间距（两侧已对齐）。子块布局/命中/容器操作仍归各宿主容器，本类只提供度量与绘制。
/// </summary>
public static class MarkdownQuoteRender
{
    public const float QuoteBarWidth = 3;
    public const float QuotePadding = 8;
    public const float NestedQuoteIndentExtra = 4;
    public const float ChildSpacing = 2;

    /// <summary>子块水平内缩：竖条宽 +（嵌套引用 ? 附加缩进 : 0）</summary>
    public static float ChildInset(bool isNestedQuote) =>
        QuoteBarWidth + (isNestedQuote ? NestedQuoteIndentExtra : 0);

    /// <summary>整块底色（先于竖条绘制；Palette.QuoteBackground 为 null 时跳过）</summary>
    public static void PaintBackground(ICanvas canvas, float width, float height)
    {
        if (MarkdownPalette.QuoteBackground is { } background)
            canvas.DrawRect(Rect.FromLTWH(0, 0, width, height), Paint.Shared(background));
    }

    public static void PaintBar(ICanvas canvas, float height)
    {
        canvas.DrawRect(Rect.FromLTWH(0, 0, QuoteBarWidth, height), Paint.Shared(MarkdownPalette.QuoteBar));
    }
}
