namespace PixUI.MarkdownRender;

/// <summary>
/// 代码块共享外壳与摆放：背景/头部分隔线（PaintChrome）、外框（PaintBorder）、
/// 语言标签段落（BuildLanguageLabel）、预览图片摆放（PaintPreviewPicture）、静态高亮行（PaintStaticLines）。
/// 度量拍板：HeaderHeight=32、Padding=8（编辑器现值；聊天侧旧值 20/2 废弃）。
/// 外框独立为 PaintBorder：编辑器代码区背景铺满至边缘，宿主须在内容之后绘制外框，否则被覆盖。
/// </summary>
public static class MarkdownCodeRender
{
    /// <summary>代码块头部高度（语言标签/按钮区）</summary>
    public const float HeaderHeight = 32;

    /// <summary>代码块内边距：编辑器=内容内边距；聊天=块与背景间的边距</summary>
    public const float Padding = 8;

    /// <summary>静态行空行高度（段落为 null 时）</summary>
    public const float EmptyLineHeight = 16;

    /// <summary>代码区内容内下边距：末行（或预览图片）到背景底边的距离；
    /// 编辑器 CodeEditSession.BottomPadding 同值，聊天侧在块高中预留（防末行贴边框）</summary>
    public const float ContentBottomPadding = 8;

    private const float CornerRadius = 4;

    /// <summary>背景 RRect（Palette.CodeBackground）+ 头部分隔线（Palette.CodeBorder，withHeader 时）；
    /// 以 (0,0,width,height) 绘制，裁剪由宿主负责</summary>
    public static void PaintChrome(ICanvas canvas, float width, float height, bool withHeader)
    {
        if (width <= 0 || height <= 0) return;

        canvas.DrawRRect(
            RRect.FromRectAndRadius(Rect.FromLTWH(0, 0, width, height), CornerRadius, CornerRadius),
            Paint.Shared(MarkdownPalette.CodeBackground));
        if (withHeader)
            canvas.DrawLine(0, HeaderHeight, width, HeaderHeight,
                Paint.Shared(MarkdownPalette.CodeBorder, PaintStyle.Stroke, 1));
    }

    /// <summary>外框（Palette.CodeBorder，向内收半线宽）：宿主在内容绘制后调用，避免被代码区背景覆盖</summary>
    public static void PaintBorder(ICanvas canvas, float width, float height)
    {
        if (width <= 0 || height <= 0) return;

        canvas.DrawRRect(
            RRect.FromRectAndRadius(Rect.FromLTWH(0.5f, 0.5f, width - 1, height - 1), CornerRadius, CornerRadius),
            Paint.Shared(MarkdownPalette.CodeBorder, PaintStyle.Stroke, 1));
    }

    /// <summary>语言标签段落（Theme.TextColor + Theme.FontSize，Height=1，不限宽排版）：调用方 Dispose</summary>
    public static IParagraph BuildLanguageLabel(string text)
    {
        using var paragraphStyle = ParagraphStyle.Create();
        paragraphStyle.Height = 1;
        using var textStyle = TextStyle.Create();
        textStyle.Color = Theme.TextColor;
        textStyle.FontSize = Theme.FontSize;

        using var builder = ParagraphBuilder.Create(paragraphStyle);
        builder.PushStyle(textStyle);
        builder.AddText(text);
        builder.Pop();
        var paragraph = builder.Build();
        paragraph.Layout(float.MaxValue);
        return paragraph;
    }

    /// <summary>预览图片摆放：scale = min(1, max(1, width − 2×Padding) / srcW)，原点 (Padding, headerHeight + Padding)</summary>
    public static void PaintPreviewPicture(ICanvas canvas, IPicture picture, float width, float headerHeight)
    {
        var source = picture.CullRect;
        if (source.Width <= 0 || source.Height <= 0) return;

        var scale = Math.Min(1f, Math.Max(1f, width - Padding * 2) / source.Width);
        canvas.DrawPicture(picture, Matrix3.CreateScaleTranslation(scale, scale, Padding, headerHeight + Padding));
    }

    /// <summary>静态高亮行绘制：逐段落按 (x, top) 起依次下移绘制，null 为空行（按 EmptyLineHeight 推进）</summary>
    public static void PaintStaticLines(ICanvas canvas, IReadOnlyList<IParagraph?> lines, float x, float top)
    {
        var y = top;
        foreach (var line in lines)
        {
            if (line != null)
                canvas.DrawParagraph(line, x, y);
            y += line?.Height ?? EmptyLineHeight;
        }
    }
}