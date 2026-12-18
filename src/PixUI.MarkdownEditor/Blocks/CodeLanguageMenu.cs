namespace PixUI.Markdown;

/// <summary>
/// 代码块语言选择菜单：点击代码块左上语言标签弹出，选择后同步围栏语言并重建语法高亮；高亮当前语言
/// </summary>
internal sealed class CodeLanguageMenu : Popup, IFocusable, IMouseRegion
{
    internal const float ItemHeight = 28;
    internal const float PaddingVertical = 4;
    private const float PaddingHorizontal = 12;
    private const float CornerRadius = 4;

    // 颜色集中于 MarkdownPalette（动态转发以支持宿主换肤）
    private static Color HoverColor => MarkdownPalette.MenuHover;
    private static Color CurrentColor => MarkdownPalette.MenuCurrent;
    private static Color BorderColor => MarkdownPalette.MenuBorder;
    private static Color BackgroundColor => MarkdownPalette.MenuBackground;

    /// <summary>菜单可选的常用语言（text 为未指定语言时的兜底占位）</summary>
    internal static readonly string[] Languages =
    [
        "text", "csharp", "json", "javascript", "typescript",
        "python", "html", "css", "yaml", "shell", "mermaid"
    ];

    private readonly string _currentLanguage;
    private readonly Overlay _overlay;
    private readonly FocusNode _focusNode;
    private readonly Action<string> _selectAction;
    private readonly Action _hideAction;
    private readonly IParagraph[] _labels;
    private readonly MouseRegion _mouseRegion;
    private readonly float _menuWidth;
    private readonly float _menuHeight;
    private readonly int _currentIndex;
    private Rect _anchorWindowRect;
    private int _hoverIndex = -1;

    internal CodeLanguageMenu(
        Overlay overlay,
        string currentLanguage,
        FocusNode focusNode,
        Action<string> selectAction,
        Action hideAction)
        : base(overlay)
    {
        _currentLanguage = currentLanguage;
        _overlay = overlay;
        _focusNode = focusNode;
        _selectAction = selectAction;
        _hideAction = hideAction;

        _mouseRegion = new MouseRegion();
        _mouseRegion.PointerDown += OnPointerDown;
        _mouseRegion.PointerMove += OnPointerMove;

        var maxLabelWidth = 0f;
        _labels = new IParagraph[Languages.Length];
        _currentIndex = -1;
        for (var i = 0; i < Languages.Length; i++)
        {
            _labels[i] = BuildLabel(Languages[i], Theme.TextColor);
            maxLabelWidth = Math.Max(maxLabelWidth, _labels[i].MaxIntrinsicWidth);
            if (string.Equals(Languages[i], _currentLanguage, StringComparison.OrdinalIgnoreCase))
                _currentIndex = i;
        }

        _menuWidth = maxLabelWidth + PaddingHorizontal * 2;
        _menuHeight = _labels.Length * ItemHeight + PaddingVertical * 2;
    }

    public MouseRegion MouseRegion => _mouseRegion;

    public FocusNode FocusNode => _focusNode;

    /// <summary>锚定到语言标签（窗口坐标）下方：底部放不下时向上翻转，右缘超宽时向左夹紧</summary>
    internal void ShowAt(Rect anchorWindowRect)
    {
        _anchorWindowRect = anchorWindowRect;
        Show();

        var window = _overlay.Window;
        var x = anchorWindowRect.Left;
        var y = anchorWindowRect.Bottom;
        if (x + _menuWidth > window.Width)
            x = Math.Max(0, window.Width - _menuWidth);
        if (y + _menuHeight > window.Height)
            y = Math.Max(0, anchorWindowRect.Top - _menuHeight);
        UpdatePosition(x, y);
    }

    protected override void OnLayout(Size maxSize) => SetLayoutSize(_menuWidth, _menuHeight);

    public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
    {
        if (W <= 0 || H <= 0 || canvas.IsClipEmpty) return;

        var bounds = RRect.FromRectAndRadius(Rect.FromLTWH(0, 0, W, H), CornerRadius, CornerRadius);
        canvas.DrawRRect(bounds, global::PixUI.Paint.Shared(BackgroundColor));
        canvas.DrawRRect(bounds, global::PixUI.Paint.Shared(BorderColor, PaintStyle.Stroke));

        for (var i = 0; i < _labels.Length; i++)
        {
            var itemTop = PaddingVertical + i * ItemHeight;
            if (i == _hoverIndex && i != _currentIndex)
                canvas.DrawRect(Rect.FromLTWH(0, itemTop, W, ItemHeight),
                    global::PixUI.Paint.Shared(HoverColor));
            if (i == _currentIndex)
                canvas.DrawRect(Rect.FromLTWH(0, itemTop, W, ItemHeight),
                    global::PixUI.Paint.Shared(CurrentColor));

            var label = _labels[i];
            canvas.DrawParagraph(label, PaddingHorizontal, itemTop + (ItemHeight - label.Height) / 2);
        }
    }

    private void OnPointerDown(PointerEvent e)
    {
        if (e.Buttons != PointerButtons.Left) return;
        e.StopPropagate();
        var index = GetItemIndexAt(e.Y);
        if (index < 0) return;
        _selectAction(Languages[index]);
        _hideAction();
    }

    private void OnPointerMove(PointerEvent e)
    {
        var index = GetItemIndexAt(e.Y);
        if (index == _hoverIndex) return;
        _hoverIndex = index;
        Repaint();
    }

    private int GetItemIndexAt(float y)
    {
        var index = (int)Math.Floor((y - PaddingVertical) / ItemHeight);
        return index >= 0 && index < _labels.Length ? index : -1;
    }

    private bool ContainsWindowPoint(float x, float y)
    {
        var origin = LocalToWindow(0, 0);
        return x >= origin.X && x < origin.X + W && y >= origin.Y && y < origin.Y + H;
    }

    public override EventPreviewResult PreviewEvent(EventType type, object? e)
    {
        if (type == EventType.PointerDown && e is PointerEvent pointerEvent)
        {
            if (_anchorWindowRect.Contains(pointerEvent.X, pointerEvent.Y))
            {
                // 再次点击语言标签关闭菜单，事件被吞掉以免编辑器重复弹出
                _hideAction();
                return EventPreviewResult.NoDispatch;
            }

            if (!ContainsWindowPoint(pointerEvent.X, pointerEvent.Y))
            {
                _hideAction();
                return EventPreviewResult.NotProcessed;
            }
        }
        else if (type == EventType.MoveOutWindow)
        {
            _hideAction();
        }

        return base.PreviewEvent(type, e);
    }

    protected override void DisposeInternal()
    {
        foreach (var label in _labels)
            label.Dispose();
        base.DisposeInternal();
    }

    private static IParagraph BuildLabel(string text, Color color)
    {
        using var paragraphStyle = ParagraphStyle.Create();
        using var textStyle = TextStyle.Create();
        textStyle.Color = color;
        textStyle.FontSize = Theme.FontSize;
        paragraphStyle.TextStyle = textStyle;
        paragraphStyle.Height = 1;

        using var builder = ParagraphBuilder.Create(paragraphStyle);
        builder.AddText(text);
        var paragraph = builder.Build();
        paragraph.Layout(float.MaxValue);
        return paragraph;
    }
}
