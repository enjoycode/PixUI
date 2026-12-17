namespace PixUI.Markdown;

/// <summary>
/// 标题级别选择菜单：正文 + H1-H6，高亮当前级别；当前块不可转换时整体置灰
/// </summary>
internal sealed class ToolbarHeadingMenu : Popup, IFocusable, IMouseRegion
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
    private static Color DisabledColor => MarkdownPalette.MenuDisabled;

    private readonly ToolbarHeadingDropDown _dropDown;
    private readonly SetHeadingCommand _command;
    private readonly Action _hideAction;
    private readonly int _currentLevel;
    private readonly bool _canConvert;
    private readonly IParagraph[] _labels;
    private readonly MouseRegion _mouseRegion;
    private readonly float _menuWidth;
    private readonly float _menuHeight;
    private int _hoverIndex = -1;

    internal ToolbarHeadingMenu(
        Overlay overlay,
        ToolbarHeadingDropDown dropDown,
        SetHeadingCommand command,
        Action hideAction)
        : base(overlay)
    {
        _dropDown = dropDown;
        _command = command;
        _hideAction = hideAction;
        AutoFitInWindowWidth = true;

        _canConvert = command.CanExecute();
        _currentLevel = dropDown.CurrentLevel;

        _mouseRegion = new MouseRegion();
        _mouseRegion.PointerDown += OnPointerDown;
        _mouseRegion.PointerMove += OnPointerMove;

        var maxLabelWidth = 0f;
        _labels = new IParagraph[ToolbarHeadingDropDown.ItemLabels.Length];
        for (var i = 0; i < _labels.Length; i++)
        {
            _labels[i] = BuildLabel(ToolbarHeadingDropDown.ItemLabels[i],
                _canConvert ? Theme.TextColor : DisabledColor);
            maxLabelWidth = Math.Max(maxLabelWidth, _labels[i].MaxIntrinsicWidth);
        }

        _menuWidth = maxLabelWidth + PaddingHorizontal * 2;
        _menuHeight = _labels.Length * ItemHeight + PaddingVertical * 2;
    }

    public MouseRegion MouseRegion => _mouseRegion;

    public FocusNode FocusNode => _dropDown.FocusNode;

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
            if (_canConvert)
            {
                if (i == _hoverIndex && i != _currentLevel)
                    canvas.DrawRect(Rect.FromLTWH(0, itemTop, W, ItemHeight),
                        global::PixUI.Paint.Shared(HoverColor));
                if (i == _currentLevel)
                    canvas.DrawRect(Rect.FromLTWH(0, itemTop, W, ItemHeight),
                        global::PixUI.Paint.Shared(CurrentColor));
            }

            var label = _labels[i];
            canvas.DrawParagraph(label, PaddingHorizontal, itemTop + (ItemHeight - label.Height) / 2);
        }
    }

    private void OnPointerDown(PointerEvent e)
    {
        if (e.Buttons != PointerButtons.Left) return;
        e.StopPropagate();
        if (!_canConvert) return;
        var index = GetItemIndexAt(e.Y);
        if (index < 0) return;
        _command.Select(index == 0 ? (int?)null : index);
        _command.Execute();
        _hideAction();
    }

    private void OnPointerMove(PointerEvent e)
    {
        var index = _canConvert ? GetItemIndexAt(e.Y) : -1;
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
            if (_dropDown.ContainsWindowPoint(pointerEvent.X, pointerEvent.Y))
            {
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
