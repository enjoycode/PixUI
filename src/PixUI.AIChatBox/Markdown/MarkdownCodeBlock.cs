using Markdig.Syntax;

namespace PixUI.AIChatBox;

/// <summary>
/// 聊天侧围栏代码块：外壳/标签/预览摆放/静态高亮行走共享 MarkdownCodeRender；
/// token 走 MarkdownCodeHighlighter（LightPlus，增量缓存）；mermaid 走 IMarkdownCodePreviewRenderer
/// （MermaidCodePreviewRenderer：IPicture，未实现图形类型回退 ascii TextOnly）。
/// 流式门槛：围栏未闭合（IsOpen）时不渲染 mermaid。
/// </summary>
internal sealed class MarkdownCodeBlock : MarkdownBlock
{
    private readonly List<IParagraph?> _lines = [];
    private readonly IMarkdownCodePreviewRenderer _previewRenderer = new MermaidCodePreviewRenderer();
    private MarkdownCodeHighlighter? _highlighter;
    private string? _highlighterLanguage;
    private string? _language;
    private IParagraph? _languageParagraph;
    private IPicture? _picture;
    private float _availableWidth;

    internal override float Height =>
        ContentExtent
        + MarkdownCodeRender.HeaderHeight
        + MarkdownCodeRender.ContentBottomPadding
        + MarkdownCodeRender.Padding * 2;

    /// <summary>内容extent高：代码行取行高累计；预览图取缩放后高加其顶部内边距（摆放原点 y = 头部 + Padding）</summary>
    private float ContentExtent => _picture != null
        ? _picture.CullRect.Height * PictureScale + MarkdownCodeRender.Padding
        : _lines.Sum(l => l?.Height ?? MarkdownCodeRender.EmptyLineHeight);

    private float PictureScale
    {
        get
        {
            if (_picture == null) return 1f;
            var width = _picture.CullRect.Width;
            return width > 0
                ? Math.Min(1f, Math.Max(1f, _availableWidth - MarkdownCodeRender.Padding * 2) / width)
                : 1f;
        }
    }

    internal override void Build(Block node, float availableWidth)
    {
        _availableWidth = availableWidth;
        foreach (var oldLine in _lines)
            oldLine?.Dispose();
        _lines.Clear();
        _picture?.Dispose();
        _picture = null;

        var codeNode = (FencedCodeBlock)node;
        _language = codeNode.Info;
        BuildLanguageParagraph();

        if (codeNode.Lines.Count == 0) return;
        if (TryBuildMermaid(codeNode)) return;

        //TODO: 因仅追加考虑只处理追加的行
        BuildCodeLines(codeNode);
    }

    private bool TryBuildMermaid(FencedCodeBlock codeNode)
    {
        if (codeNode.IsOpen) return false;
        var language = _language;
        if (language == null || !_previewRenderer.CanRender(language)) return false;

        var result = _previewRenderer.Render(language, codeNode.Lines.ToString(), _availableWidth);
        if (result.IsSuccess)
        {
            _picture = result.Picture;
            return true;
        }

        result.Picture?.Dispose();
        if (result.Text != null)
        {
            BuildAsciiMermaid(result.Text);
            return true;
        }

        // Error 或空文本：回退普通高亮渲染（旧行为：渲染异常 → false）
        return false;
    }

    private void BuildAsciiMermaid(string ascii)
    {
        using var paragraphStyle = ParagraphStyle.Create();
        paragraphStyle.Height = 1;
        using var textStyle = TextStyle.Create();
        textStyle.FontSize = Theme.FontSize;
        textStyle.Color = MarkdownCodeHighlighter.DefaultColor;
        paragraphStyle.TextStyle = textStyle;
        using var builder = ParagraphBuilder.Create(paragraphStyle);
        builder.AddText(ascii);
        var paragraph = builder.Build();
        paragraph.Layout(float.MaxValue);
        _lines.Add(paragraph);
    }

    private void BuildLanguageParagraph()
    {
        _languageParagraph?.Dispose();
        _languageParagraph = null;
        if (string.IsNullOrEmpty(_language)) return;
        _languageParagraph = MarkdownCodeRender.BuildLanguageLabel(_language);
    }

    private void BuildCodeLines(FencedCodeBlock node)
    {
        EnsureHighlighter();
        var highlighter = _highlighter!;

        var texts = new string[node.Lines.Count];
        for (var i = 0; i < node.Lines.Count; i++)
        {
            var slice = node.Lines.Lines[i].Slice;
            var text = slice.Text;
            texts[i] = text != null && !slice.IsEmpty
                ? text.Substring(slice.Start, slice.Length)
                : string.Empty;
        }

        highlighter.TokenizeRange(texts, 0, texts.Length);
        for (var i = 0; i < texts.Length; i++)
            _lines.Add(texts[i].Length == 0 ? null : BuildLineParagraph(texts[i], highlighter.GetTokens(i)));
    }

    private void EnsureHighlighter()
    {
        if (_highlighter != null && _highlighterLanguage == _language) return;
        _highlighter = new MarkdownCodeHighlighter(_language);
        _highlighterLanguage = _language;
    }

    private IParagraph BuildLineParagraph(string text, CodeLineTokens? tokens)
    {
        using var paragraphStyle = ParagraphStyle.Create();
        paragraphStyle.MaxLines = 1;
        paragraphStyle.Height = 1;
        using var baseStyle = TextStyle.Create();
        baseStyle.FontSize = Theme.FontSize;
        baseStyle.Color = MarkdownCodeHighlighter.DefaultColor;
        paragraphStyle.TextStyle = baseStyle;

        using var builder = ParagraphBuilder.Create(paragraphStyle);
        if (tokens == null || tokens.Spans.Length == 0)
        {
            builder.PushStyle(baseStyle);
            builder.AddText(text);
        }
        else
        {
            foreach (var span in tokens.Spans)
            {
                using var spanStyle = TextStyle.Create();
                spanStyle.FontSize = Theme.FontSize;
                spanStyle.Color = span.Color;
                builder.PushStyle(spanStyle);
                builder.AddText(text[span.Start..(span.Start + span.Length)]);
                builder.Pop();
            }
        }

        var paragraph = builder.Build();
        paragraph.Layout(float.PositiveInfinity);
        return paragraph;
    }

    internal override void Relayout(float availableWidth)
    {
        _availableWidth = availableWidth;
    }

    internal override void OnPaint(ICanvas canvas, ChatBoxController controller)
    {
        var backgroundWidth = _availableWidth - MarkdownCodeRender.Padding * 2;
        var backgroundHeight = Height - MarkdownCodeRender.Padding * 2;

        // 背景/边框/裁剪用布局宽度：嵌套上下文（引用/列表内）跟随子块宽度
        canvas.Save();
        canvas.Translate(MarkdownCodeRender.Padding, MarkdownCodeRender.Padding);
        canvas.ClipRect(Rect.FromLTWH(0, 0, backgroundWidth, backgroundHeight));
        MarkdownCodeRender.PaintChrome(canvas, backgroundWidth, backgroundHeight, withHeader: true);

        if (_languageParagraph != null)
            canvas.DrawParagraph(_languageParagraph, 5, 8);

        if (_picture != null)
            MarkdownCodeRender.PaintPreviewPicture(canvas, _picture, _availableWidth, MarkdownCodeRender.HeaderHeight);
        else
            MarkdownCodeRender.PaintStaticLines(canvas, _lines, 5, MarkdownCodeRender.HeaderHeight);

        MarkdownCodeRender.PaintBorder(canvas, backgroundWidth, backgroundHeight);
        canvas.Restore();
    }

    internal override void Dispose()
    {
        foreach (var line in _lines)
            line?.Dispose();
        _lines.Clear();
        _languageParagraph?.Dispose();
        _languageParagraph = null;

        _picture?.Dispose();
        _picture = null;
    }
}