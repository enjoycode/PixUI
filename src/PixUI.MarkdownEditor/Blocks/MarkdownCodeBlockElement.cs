using Markdig.Syntax;

namespace PixUI.Markdown;

internal enum MarkdownCodeBlockAction
{
    Copy,
    TogglePreview
}

internal sealed class MarkdownCodeBlockElement : MarkdownBlockElement
{
    internal const float HeaderHeight = 32;

    private const float Padding = 8;
    private const float MinimumEditorHeight = 80;
    private const float MaximumEditorHeight = 320;

    private readonly FencedCodeBlock _codeBlock;
    private IMarkdownCodePreviewRenderer? _previewRenderer;
    private MarkdownCodeBlockEditorHost? _host;
    private IParagraph? _fallbackParagraph;
    private IParagraph? _languageParagraph;
    private IParagraph? _previewErrorParagraph;
    private IPicture? _previewPicture;
    private string? _renderedPreviewSource;
    private float _renderedPreviewWidth = -1;
    private float _editorHeight;
    private bool _showPreview;

    public MarkdownCodeBlockElement(FencedCodeBlock block) : base(block)
    {
        _codeBlock = block;
        BuildLanguageParagraph();
    }

    internal MarkdownCodeBlockEditorHost? Host => _host;
    internal bool IsEditorArea(float y) => y >= HeaderHeight;
    internal bool IsMermaid => string.Equals(Language, "mermaid", StringComparison.OrdinalIgnoreCase);
    internal string CodeSource => MarkdownCodeBlockEditorHost.GetSource(_codeBlock);
    private string? Language => MarkdownCodeBlockEditorHost.GetLanguage(_codeBlock.Info);

    internal void InitializeEditor(Action onCodeChanged, IMarkdownCodePreviewRenderer? previewRenderer)
    {
        if (_host != null) return;
        _previewRenderer = previewRenderer;
        _host = new MarkdownCodeBlockEditorHost(_codeBlock, Top + HeaderHeight, () =>
        {
            RefreshPreview();
            onCodeChanged();
        });
    }

    public override void Layout(float availableWidth)
    {
        Width = availableWidth;
        if (_showPreview)
        {
            RenderPreviewIfNeeded();
            _editorHeight = Math.Max(48, GetPreviewHeight());
        }
        else
        {
            _editorHeight = CalculateEditorHeight();
            _host?.SetBlockTop(Top + HeaderHeight);
            _host?.PerformLayout(new Size(availableWidth, _editorHeight));
        }

        Height = HeaderHeight + _editorHeight + Padding;
        if (_host == null)
        {
            _fallbackParagraph?.Dispose();
            _fallbackParagraph = BuildParagraph(Math.Max(1, availableWidth - Padding * 2));
            Height = Math.Max(HeaderHeight + 32, HeaderHeight + _fallbackParagraph.Height + Padding * 2);
        }
    }

    public override void Paint(ICanvas canvas)
    {
        var bounds = Rect.FromLTWH(0, 0, Width, Height);
        canvas.DrawRRect(
            RRect.FromRectAndRadius(bounds, 4, 4),
            global::PixUI.Paint.Shared(new Color(0xFFF3F4F6)));
        canvas.DrawLine(0, HeaderHeight, Width, HeaderHeight,
            global::PixUI.Paint.Shared(new Color(0xFFD8DDE3), PaintStyle.Stroke, 1));

        if (_languageParagraph != null)
            canvas.DrawParagraph(_languageParagraph, Padding, 8);

        PaintButton(canvas, CopyButtonRect, "Copy");
        if (IsMermaid)
            PaintButton(canvas, PreviewButtonRect, _showPreview ? "Code" : "Preview");

        if (_showPreview)
        {
            PaintPreview(canvas);
        }
        else if (_host == null && _fallbackParagraph != null)
        {
            canvas.DrawParagraph(_fallbackParagraph, Padding, HeaderHeight + Padding);
        }
    }

    public override MarkdownHitTestResult? HitTest(float x, float y)
    {
        if (x < 0 || x > Width || y < 0 || y > Height)
            return null;

        if (CopyButtonRect.Contains(x, y))
            return new MarkdownHitTestResult(this, x, y, MarkdownCodeBlockAction.Copy);
        if (IsMermaid && PreviewButtonRect.Contains(x, y))
            return new MarkdownHitTestResult(this, x, y, MarkdownCodeBlockAction.TogglePreview);
        return new MarkdownHitTestResult(this, x, y);
    }

    internal void TogglePreview()
    {
        if (!IsMermaid) return;
        _showPreview = !_showPreview;
        if (_host != null)
            _host.IsVisible = !_showPreview;

        if (_showPreview)
            RenderPreviewIfNeeded(force: true);
        else
            ClearPreviewError();
    }

    public override void Dispose()
    {
        _host?.Dispose();
        _host = null;
        _fallbackParagraph?.Dispose();
        _fallbackParagraph = null;
        _languageParagraph?.Dispose();
        _languageParagraph = null;
        _previewErrorParagraph?.Dispose();
        _previewErrorParagraph = null;
        DisposePreviewPicture();
    }

    private float CalculateEditorHeight()
    {
        var lineCount = Math.Max(1, _codeBlock.Lines.Count);
        return Math.Clamp(lineCount * 20 + 20, MinimumEditorHeight, MaximumEditorHeight);
    }

    private float GetPreviewHeight()
    {
        if (_previewPicture != null)
        {
            var source = _previewPicture.CullRect;
            if (source.Width > 0 && source.Height > 0)
            {
                var scale = Math.Min(1, Math.Max(1, Width - Padding * 2) / source.Width);
                return source.Height * scale + Padding * 2;
            }
        }

        return Math.Max(48, _previewErrorParagraph?.Height ?? 0) + Padding * 2;
    }

    private void PaintPreview(ICanvas canvas)
    {
        if (_previewPicture != null)
        {
            var source = _previewPicture.CullRect;
            if (source.Width <= 0 || source.Height <= 0) return;

            var scale = Math.Min(1, Math.Max(1, Width - Padding * 2) / source.Width);
            canvas.DrawPicture(
                _previewPicture,
                Matrix3.CreateScaleTranslation(scale, scale, Padding, HeaderHeight + Padding));
            return;
        }

        if (_previewErrorParagraph != null)
            canvas.DrawParagraph(_previewErrorParagraph, Padding, HeaderHeight + Padding);
    }

    private void PaintButton(ICanvas canvas, Rect rect, string label)
    {
        canvas.DrawRRect(
            RRect.FromRectAndRadius(rect, 3, 3),
            global::PixUI.Paint.Shared(new Color(0xFFE2E6EA)));
        using var paragraph = BuildLabel(label, Theme.TextColor);
        canvas.DrawParagraph(paragraph, rect.Left + 6, rect.Top + 3);
    }

    private void BuildLanguageParagraph()
    {
        if (string.IsNullOrEmpty(Language)) return;
        _languageParagraph?.Dispose();
        _languageParagraph = BuildLabel(Language, Theme.TextColor);
    }

    private static IParagraph BuildLabel(string text, Color color)
    {
        using var paragraphStyle = ParagraphStyle.Create();
        using var textStyle = TextStyle.Create();
        paragraphStyle.Height = 1;
        textStyle.Color = color;
        textStyle.FontSize = Theme.FontSize;

        using var builder = ParagraphBuilder.Create(paragraphStyle);
        builder.PushStyle(textStyle);
        builder.AddText(text);
        builder.Pop();
        var paragraph = builder.Build();
        paragraph.Layout(float.MaxValue);
        return paragraph;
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
        builder.AddText(CodeSource);
        var paragraph = builder.Build();
        paragraph.Layout(width);
        return paragraph;
    }

    private void RenderPreviewIfNeeded(bool force = false)
    {
        var source = CodeSource;
        var width = Math.Max(1, Width - Padding * 2);
        if (!force && _renderedPreviewSource == source &&
            Math.Abs(_renderedPreviewWidth - width) < 0.1f)
            return;

        DisposePreviewPicture();
        ClearPreviewError();
        _renderedPreviewSource = source;
        _renderedPreviewWidth = width;

        if (_previewRenderer == null)
        {
            SetPreviewError("No Mermaid preview renderer is configured.");
            return;
        }

        if (!_previewRenderer.CanRender(Language ?? string.Empty))
        {
            SetPreviewError($"No preview renderer is available for '{Language}'.");
            return;
        }

        var result = _previewRenderer.Render(Language!, source, width);
        if (result.IsSuccess)
            _previewPicture = result.Picture;
        else
        {
            result.Picture?.Dispose();
            SetPreviewError(result.Error ?? "The preview renderer returned no image.");
        }
    }

    private void SetPreviewError(string message)
    {
        _previewErrorParagraph?.Dispose();
        _previewErrorParagraph = BuildLabel(message, Colors.DarkGray);
    }

    private void ClearPreviewError()
    {
        _previewErrorParagraph?.Dispose();
        _previewErrorParagraph = null;
    }

    private void RefreshPreview()
    {
        DisposePreviewPicture();
        _renderedPreviewSource = null;
        if (_showPreview)
            RenderPreviewIfNeeded(force: true);
    }

    private void DisposePreviewPicture()
    {
        _previewPicture?.Dispose();
        _previewPicture = null;
    }

    private Rect CopyButtonRect => Rect.FromLTWH(Width - 60, 5, 52, 22);
    private Rect PreviewButtonRect => Rect.FromLTWH(Width - 122, 5, 56, 22);
}
