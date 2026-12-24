using Markdig.Syntax;

namespace PixUI.Markdown;

internal enum MarkdownCodeBlockAction
{
    Copy,
    TogglePreview,
    SelectLanguage
}

internal sealed class MarkdownCodeBlockElement : MarkdownBlockElement
{
    internal const float HeaderHeight = 32;

    private const float Padding = 8;
    private const float ChevronSize = 8;
    private const float ChevronGap = 4;
    internal const string DefaultLanguageDisplay = "text";

    private readonly FencedCodeBlock _codeBlock;
    private MarkdownEditorController? _controller;
    private IMarkdownCodePreviewRenderer? _previewRenderer;
    private Action? _onCodeChanged;
    private CodeEditSession? _session;
    private IParagraph? _languageParagraph;
    private IParagraph? _previewErrorParagraph;
    private IParagraph? _copyLabel;
    private IParagraph? _previewLabel;
    private IParagraph? _codeLabel;
    private IPicture? _previewPicture;
    private string? _renderedPreviewSource;
    private float _renderedPreviewWidth = -1;
    private float _editorHeight;
    private bool _showPreview;

    /// <summary>内嵌编辑会话（供测试与外部查询状态）</summary>
    internal CodeEditSession? Session => _session;

    public MarkdownCodeBlockElement(FencedCodeBlock block) : base(block)
    {
        _codeBlock = block;
        BuildLanguageParagraph();
    }

    internal bool IsEditorArea(float y) => y >= HeaderHeight;
    internal bool IsMermaid => string.Equals(Language, "mermaid", StringComparison.OrdinalIgnoreCase);
    internal string CodeSource => GetSource(_codeBlock);
    private string? Language => GetLanguage(_codeBlock.Info);
    internal string? CurrentLanguage => Language;
    internal string DisplayLanguage => Language ?? DefaultLanguageDisplay;

    internal void InitializeEditor(
        MarkdownEditorController controller, Action onCodeChanged, IMarkdownCodePreviewRenderer? previewRenderer)
    {
        _controller = controller;
        _previewRenderer = previewRenderer;
        _onCodeChanged = onCodeChanged;
        _session ??= CreateSession();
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
            _session ??= CreateSession();
            _editorHeight = CalculateEditorHeight();
        }

        Height = HeaderHeight + _editorHeight;
    }

    public override void Paint(ICanvas canvas)
    {
        var bounds = Rect.FromLTWH(0, 0, Width, Height);
        canvas.Save();
        canvas.ClipRRect(RRect.FromRectAndRadius(bounds, 4, 4), antialias: true);
        canvas.DrawRRect(
            RRect.FromRectAndRadius(bounds, 4, 4),
            global::PixUI.Paint.Shared(MarkdownPalette.CodeBackground));
        canvas.DrawLine(0, HeaderHeight, Width, HeaderHeight,
            global::PixUI.Paint.Shared(MarkdownPalette.CodeBorder, PaintStyle.Stroke, 1));

        if (_languageParagraph != null)
        {
            canvas.DrawParagraph(_languageParagraph, Padding, 8);
            PaintLanguageChevron(canvas);
        }

        PaintButton(canvas, CopyButtonRect, GetCachedLabel(ref _copyLabel, "Copy"));
        if (IsMermaid)
            PaintButton(canvas, PreviewButtonRect, _showPreview
                ? GetCachedLabel(ref _codeLabel, "Code")
                : GetCachedLabel(ref _previewLabel, "Preview"));

        if (_showPreview)
            PaintPreview(canvas);
        else
            _session?.PaintCodeArea(canvas, HeaderHeight, Width, _editorHeight);

        canvas.DrawRRect(
            RRect.FromRectAndRadius(Rect.FromLTWH(0.5f, 0.5f, Width - 1, Height - 1), 4, 4),
            global::PixUI.Paint.Shared(MarkdownPalette.CodeBorder, PaintStyle.Stroke, 1));

        canvas.Restore();
    }

    public override MarkdownHitTestResult? HitTest(float x, float y)
    {
        if (x < 0 || x > Width || y < 0 || y > Height)
            return null;

        if (LanguageButtonRect.Contains(x, y))
            return new MarkdownHitTestResult(this, x, y, MarkdownCodeBlockAction.SelectLanguage);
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

        if (_showPreview)
            RenderPreviewIfNeeded(force: true);
        else
            ClearPreviewError();
    }

    /// <summary>
    /// 切换语言：同步写回围栏 Info 并重建高亮器与语言标签；
    /// 若正处于 mermaid 预览态而新语言不是 mermaid，则回退代码视图
    /// </summary>
    internal void SetLanguage(string language)
    {
        if (string.Equals(Language, language, StringComparison.OrdinalIgnoreCase)) return;
        _codeBlock.Info = language;
        _session?.SetLanguage(language);
        if (_showPreview && !IsMermaid)
        {
            _showPreview = false;
            ClearPreviewError();
        }

        BuildLanguageParagraph();
    }

    internal bool TryBeginEdit(float x, float y)
    {
        if (_showPreview || y < HeaderHeight) return false;
        _session ??= CreateSession();
        _session.Activate();
        _session.PlaceCaretAt(x, y - HeaderHeight);
        return true;
    }

    internal bool TryUpdateEditSelection(float x, float y)
    {
        if (_session == null || !_session.IsActive || _showPreview || y < HeaderHeight) return false;
        _session.UpdateSelectionAt(x, y - HeaderHeight);
        return true;
    }

    internal MarkdownCodeKeyResult HandleEditKeyDown(KeyEvent e)
    {
        if (_session == null || !_session.IsActive) return MarkdownCodeKeyResult.NotHandled;
        // 只读模式：吞掉会修改代码内容的按键（含剪切/粘贴/撤销重做组合），复制/全选/移动/选择键放行
        if (IsReadonly && IsModifyingCodeKey(e)) return MarkdownCodeKeyResult.Content;
        return _session.HandleKeyDown(e);
    }

    internal bool HandleEditTextInput(string text)
    {
        if (IsReadonly) return true; // 只读模式：吞掉输入，防止漏到段落插入
        if (_session == null || !_session.IsActive || _showPreview) return false;
        return _session.HandleTextInput(text);
    }

    private bool IsReadonly => _controller?.Editor.Readonly == true;

    /// <summary>CodeEditSession 中会修改代码内容的按键：退格/删除/回车/Tab 及剪切/粘贴/撤销/重做组合键</summary>
    private bool IsModifyingCodeKey(KeyEvent e)
    {
        switch (e.KeyCode)
        {
            case Keys.Back:
            case Keys.Delete:
            case Keys.Return:
            case Keys.Tab:
                return true;
        }

        var modifyKey = (_controller?.Editor?.Window?.App.IsMacOS() ?? false) ? Keys.Meta : Keys.Control;
        if ((e.KeyData & modifyKey) == 0) return false;
        switch (e.KeyCode)
        {
            case Keys.X:
            case Keys.V:
            case Keys.Y:
            case Keys.Z:
                return true;
            default:
                return false;
        }
    }

    internal bool TryGetTextInputRect(out Rect rect)
    {
        rect = default;
        if (_session == null || !_session.IsActive || _showPreview) return false;
        rect = _session.GetCaretRect(HeaderHeight, Width, _editorHeight);
        return true;
    }

    internal Offset ScrollCode(float dx, float dy) => _session?.ScrollBy(dx, dy) ?? Offset.Empty;

    internal void DeactivateCodeSession() => _session?.Deactivate();

    internal void PaintCodeOverlay(ICanvas canvas)
    {
        if (_session == null || _showPreview) return;
        _session.PaintSelectionAndCaret(canvas, HeaderHeight, Width, _editorHeight);
    }

    public override void Dispose()
    {
        _session?.Dispose();
        _session = null;
        _languageParagraph?.Dispose();
        _languageParagraph = null;
        _previewErrorParagraph?.Dispose();
        _previewErrorParagraph = null;
        _copyLabel?.Dispose();
        _copyLabel = null;
        _previewLabel?.Dispose();
        _previewLabel = null;
        _codeLabel?.Dispose();
        _codeLabel = null;
        DisposePreviewPicture();
    }

    private float CalculateEditorHeight()
    {
        // 高度随行数增长：最少 1 行，最多 Controller.CodeBlockMaxVisibleLines 行（超出部分编辑区内滚动）
        var maxLines = _controller?.CodeBlockMaxVisibleLines ?? MarkdownEditorController.DefaultMaxVisibleLines;
        var visibleLines = Math.Clamp(Math.Max(1, _codeBlock.Lines.Count), 1, maxLines);
        return CodeEditSession.ContentHeight(visibleLines);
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

    private void PaintButton(ICanvas canvas, Rect rect, IParagraph label)
    {
        canvas.DrawRRect(
            RRect.FromRectAndRadius(rect, 3, 3),
            global::PixUI.Paint.Shared(MarkdownPalette.CodeButtonBackground));
        canvas.DrawParagraph(label, rect.Left + 6, rect.Top + 3);
    }

    // 按钮文字段落在首绘时构建并缓存，避免每帧 ParagraphBuilder 分配
    private IParagraph GetCachedLabel(ref IParagraph? cache, string text) =>
        cache ??= BuildLabel(text, Theme.TextColor);

    private void BuildLanguageParagraph()
    {
        _languageParagraph?.Dispose();
        _languageParagraph = BuildLabel(DisplayLanguage, Theme.TextColor);
    }

    /// <summary>头部左上语言标签（含下拉箭头）的命中区域</summary>
    internal Rect LanguageButtonRect =>
        _languageParagraph == null
            ? Rect.Empty
            : Rect.FromLTWH(Padding, 5, _languageParagraph.MaxIntrinsicWidth + ChevronGap + ChevronSize + 4, 22);

    private void PaintLanguageChevron(ICanvas canvas)
    {
        if (_languageParagraph == null) return;
        var paint = global::PixUI.Paint.Shared(Theme.TextColor, PaintStyle.Stroke, 1.5f);
        var x = Padding + _languageParagraph.MaxIntrinsicWidth + ChevronGap;
        var centerY = 8 + _languageParagraph.Height / 2;
        canvas.DrawLine(x, centerY - 1.5f, x + ChevronSize / 2, centerY + 2, paint);
        canvas.DrawLine(x + ChevronSize / 2, centerY + 2, x + ChevronSize, centerY - 1.5f, paint);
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

    internal static string GetSource(FencedCodeBlock block) =>
        block.Lines.ToString().TrimEnd((char)13, (char)10);

    internal static string? GetLanguage(string? info)
    {
        if (string.IsNullOrWhiteSpace(info)) return null;
        return info.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
    }

    private CodeEditSession CreateSession()
    {
        return new CodeEditSession(_codeBlock, GetLanguage(_codeBlock.Info), () =>
        {
            RefreshPreview();
            _onCodeChanged?.Invoke();
        }, () => _controller?.Editor?.Window);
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