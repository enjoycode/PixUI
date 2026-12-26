namespace PixUI.MarkdownRender;

/// <summary>
/// 分隔线（thematic break）与未支持块占位的共享绘制：
/// 分隔线两侧现值一致（高 16、LightGray 1px 横线）；占位统一为「[类型名]暂未支持」+ 琥珀半透明底。
/// </summary>
public static class MarkdownBlockRenders
{
    public const float RuleHeight = 16;

    public static void PaintThematicBreak(ICanvas canvas, float width)
    {
        canvas.DrawLine(0, RuleHeight / 2, width, RuleHeight / 2,
            Paint.Shared(MarkdownPalette.HorizontalRule, PaintStyle.Stroke));
    }

    public const float UnsupportedPadding = 4;

    /// <summary>占位文案段落：「[类型名]暂未支持」（Theme 文字色/字号，行高 1）；调用方 Dispose</summary>
    public static IParagraph BuildUnsupportedParagraph(string blockTypeName, float width)
    {
        var spans = new List<MarkdownSpan> { new($"[{blockTypeName}]暂未支持", MarkdownInlineFormat.None) };
        return MarkdownTypography.BuildParagraph(spans, width);
    }

    public static void PaintUnsupportedBackground(ICanvas canvas, float width, float height)
    {
        canvas.DrawRect(Rect.FromLTWH(0, 0, width, height),
            Paint.Shared(MarkdownPalette.UnsupportedBlockBackground));
    }
}
