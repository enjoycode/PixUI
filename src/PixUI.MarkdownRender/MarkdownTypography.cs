using System.Globalization;

namespace PixUI.MarkdownRender;

/// <summary>
/// 共享 Markdown 排版：标题字号规则、行内格式 → ITextStyle、段落构建、删除线绘制。
/// 聊天侧旧 ContainerInlineBuilder/ChatBoxTheme 文本样式区与编辑器侧旧 BuildParagraph/CreateTextStyle 均归并于此；
/// 旧 ChatBoxTheme.GetTextStyle 改写共享静态 ITextStyle 实例的问题随「工厂每次新建 style」修复。
/// </summary>
public static class MarkdownTypography
{
    /// <summary>标题字号倍率（索引 = 级别，0 = 正文，6 = H6 回正文字号 + 加粗；拍板：编辑器乘法系，与旧编辑器七元素数组一致）</summary>
    public static float[] HeadingFontScale { get; } = [1f, 2.0f, 1.6f, 1.35f, 1.2f, 1.1f, 1.0f];

    public static float HeadingFontSize(int headingLevel) =>
        headingLevel is > 0 and <= 6
            ? (float)Theme.FontSize * HeadingFontScale[headingLevel]
            : Theme.FontSize;

    public static ITextStyle CreateTextStyle(MarkdownInlineFormat format, string? linkUrl, int headingLevel)
    {
        var style = TextStyle.Create();
        style.FontSize = HeadingFontSize(headingLevel);
        style.Color = linkUrl != null
            ? MarkdownPalette.InlineLinkColor
            : (format & MarkdownInlineFormat.Code) != 0
                ? MarkdownPalette.InlineCodeColor
                : Theme.TextColor;
        var bold = (format & MarkdownInlineFormat.Bold) != 0 || headingLevel > 0;
        style.FontStyle = new FontStyle(
            bold ? FontWeight.Bold : FontWeight.Normal,
            (format & MarkdownInlineFormat.Italic) != 0 ? FontSlant.Italic : FontSlant.Upright);
        return style;
    }

    /// <summary>
    /// 构建段落：ParagraphStyle.Height=1（拍板：编辑器现值）、TextAlign=align。
    /// 返回的 IParagraph 由调用方 Dispose。
    /// </summary>
    public static IParagraph BuildParagraph(IReadOnlyList<MarkdownSpan> spans, float width,
        TextAlign align = TextAlign.Left, int headingLevel = 0)
    {
        using var paragraphStyle = ParagraphStyle.Create();
        using var defaultStyle = CreateTextStyle(MarkdownInlineFormat.None, null, headingLevel);
        paragraphStyle.TextStyle = defaultStyle;
        paragraphStyle.Height = 1;
        paragraphStyle.TextAlign = align;

        using var builder = ParagraphBuilder.Create(paragraphStyle);
        foreach (var span in spans)
        {
            if (span.Text.Length == 0) continue;

            using var style = CreateTextStyle(span.Format, span.LinkUrl, headingLevel);
            builder.PushStyle(style);
            builder.AddText(span.Text.AsSpan());
            builder.Pop();
        }

        var paragraph = builder.Build();
        paragraph.Layout(width);
        return paragraph;
    }

    /// <summary>
    /// 删除线绘制：逐 Strike 段经 GetRectForPosition 取字形矩形，y = top + height×0.55 画线。
    /// 编辑器旧 PaintStrikethrough 迁出为共享助手；聊天侧接入后获得真删除线（旧版渲染为粗斜体）。
    /// </summary>
    public static void PaintStrikethrough(ICanvas canvas, IParagraph paragraph, IReadOnlyList<MarkdownSpan> spans)
    {
        var paint = Paint.Shared(Theme.TextColor, PaintStyle.Stroke);
        var offset = 0;
        foreach (var span in spans)
        {
            if ((span.Format & MarkdownInlineFormat.Strike) != 0)
            {
                foreach (var characterStart in StringInfo.ParseCombiningCharacters(span.Text))
                {
                    var rect = paragraph.GetRectForPosition(offset + characterStart,
                        BoxHeightStyle.Max, BoxWidthStyle.Tight).Rect;
                    if (rect.Width <= 0 || rect.Height <= 0) continue;

                    var y = rect.Top + rect.Height * 0.55f;
                    canvas.DrawLine(rect.Left, y, rect.Right, y, paint);
                }
            }

            offset += span.Text.Length;
        }
    }
}