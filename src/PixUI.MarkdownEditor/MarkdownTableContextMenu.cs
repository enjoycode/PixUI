namespace PixUI.Markdown;

/// <summary>
/// 表格右键上下文菜单：相对光标所在单元格插入行/列；
/// 单项可置灰（表头行的「在上方插入行」按 GFM 语法无效）；点击菜单外或右键菜单内关闭
/// </summary>
internal sealed class MarkdownTableContextMenu : Popup, IFocusable, IMouseRegion
{
    internal const float ItemHeight = 28;
    internal const float PaddingVertical = 4;
    private const float PaddingHorizontal = 12;
    private const float CornerRadius = 4;

    // 颜色集中于 MarkdownPalette（动态转发以支持宿主换肤）
    private static Color HoverColor => MarkdownPalette.MenuHover;
    private static Color BorderColor => MarkdownPalette.MenuBorder;
    private static Color BackgroundColor => MarkdownPalette.MenuBackground;
    private static Color DisabledColor => MarkdownPalette.MenuDisabled;

    private readonly Overlay _overlay;
    private readonly FocusNode _focusNode;
    private readonly Action _hideAction;
    private readonly (string Label, bool Enabled, Action Action)[] _items;
    private readonly IParagraph[] _labels;
    private readonly MouseRegion _mouseRegion;
    private readonly float _menuWidth;
    private readonly float _menuHeight;
    private int _hoverIndex = -1;

    internal MarkdownTableContextMenu(
        Overlay overlay,
        FocusNode focusNode,
        MarkdownEditor editor,
        Action hideAction)
        : base(overlay)
    {
        _overlay = overlay;
        _focusNode = focusNode;
        _hideAction = hideAction;
        var canInsertAbove = editor.CanInsertTableRowAboveAtCaret;

        _items =
        [
            ("在左侧插入列", true, editor.InsertTableColumnLeft),
            ("在右侧插入列", true, editor.InsertTableColumnRight),
            ("在上方插入行", canInsertAbove, editor.InsertTableRowAbove),
            ("在下方插入行", true, editor.InsertTableRowBelow),
        ];

        _mouseRegion = new MouseRegion();
        _mouseRegion.PointerDown += OnPointerDown;
        _mouseRegion.PointerMove += OnPointerMove;

        var maxLabelWidth = 0f;
        _labels = new IParagraph[_items.Length];
        for (var i = 0; i < _items.Length; i++)
        {
            _labels[i] = BuildLabel(_items[i].Label, _items[i].Enabled ? Theme.TextColor : DisabledColor);
            maxLabelWidth = Math.Max(maxLabelWidth, _labels[i].MaxIntrinsicWidth);
        }

        _menuWidth = maxLabelWidth + PaddingHorizontal * 2;
        _menuHeight = _labels.Length * ItemHeight + PaddingVertical * 2;
    }

    public MouseRegion MouseRegion => _mouseRegion;

    public FocusNode FocusNode => _focusNode;

    /// <summary>锚定到右键位置（窗口坐标）：底部放不下时向上翻转，右缘超宽时向左夹紧</summary>
    internal void ShowAt(Rect anchorWindowRect)
    {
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

        for (var i = 0; i < _items.Length; i++)
        {
            var itemTop = PaddingVertical + i * ItemHeight;
            if (_items[i].Enabled && i == _hoverIndex)
                canvas.DrawRect(Rect.FromLTWH(0, itemTop, W, ItemHeight),
                    global::PixUI.Paint.Shared(HoverColor));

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
        if (_items[index].Enabled)
            _items[index].Action();
        _hideAction();
    }

    private void OnPointerMove(PointerEvent e)
    {
        var index = GetItemIndexAt(e.Y);
        if (index >= 0 && !_items[index].Enabled) index = -1;
        if (index == _hoverIndex) return;
        _hoverIndex = index;
        Repaint();
    }

    private int GetItemIndexAt(float y)
    {
        var index = (int)Math.Floor((y - PaddingVertical) / ItemHeight);
        return index >= 0 && index < _items.Length ? index : -1;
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
            if (!ContainsWindowPoint(pointerEvent.X, pointerEvent.Y))
            {
                // 菜单外按下（含右键其他单元格）：关闭并放行，编辑器可重新弹出
                _hideAction();
                return EventPreviewResult.NotProcessed;
            }

            if (pointerEvent.Buttons != PointerButtons.Left)
            {
                // 菜单内非左键按下：关闭并吞掉，避免穿透到编辑器重复弹出
                _hideAction();
                return EventPreviewResult.NoDispatch;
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