using System;

namespace PixUI;

[StylableWidget<ButtonStyle>, BindableWidget]
public sealed partial class Button : Widget, IMouseRegion, IFocusable, ISizable
{
    public Button()
    {
        Height = DefaultHeight; //TODO: 默认字体高+padding

        MouseRegion = new MouseRegion(() => Cursors.Hand);
        MouseRegion.PointerTap += OnPointerTap;
        MouseRegion.PointerDown += OnPointerDown;
        MouseRegion.PointerUp += OnPointerUp;

        FocusNode = new FocusNode();
        _hoverDecoration = new HoverDecoration(this, GetHoverShaper, GetHoverBounds);
        _hoverDecoration.AttachHoverChangedEvent(this);
    }

    public Button(BindableProperty<string>? text = null, BindableProperty<IconData>? icon = null) : this()
    {
        if (text != null) Text = text.Value;
        if (icon != null) Icon = icon.Value;
    }

    public const float DefaultHeight = 30;
    internal const float StandardRadius = 4;

    private Text? _textWidget; //TODO:考虑移除(另单独实现ContentButton)
    private Icon? _iconWidget; //TODO:考虑移除(另单独实现ContentButton)
    private bool _drawMask;
    private Action<PointerEvent>? _tapAction;
    private readonly HoverDecoration _hoverDecoration;

    [BindableProperty(defaultValue: "string.Empty", listener: "OnTextChanged")]
    public partial BindableProperty<string> Text { get; set; }

    [BindableProperty(listener: "OnIconChanged")]
    public partial BindableProperty<IconData> Icon { get; set; }

    [BindableProperty(defaultValue: "true", listener: "OnEnabledChanged")]
    public partial BindableProperty<bool> Enabled { get; set; }

    [BindableProperty(validator: "{0} >= 0", listener: "Relayout")]
    public partial BindableProperty<float?> Width { get; set; }

    [BindableProperty(validator: "{0} >= 0", listener: "Relayout")]
    public partial BindableProperty<float?> Height { get; set; }

    public MouseRegion MouseRegion { get; }
    public FocusNode FocusNode { get; }

    public Action<PointerEvent> OnTap
    {
        set => _tapAction = value;
    }

    #region ====EventHandlers====

    private void OnTextChanged(State? state)
    {
        if (string.IsNullOrEmpty(Text.Value))
        {
            if (_textWidget != null)
            {
                _textWidget.Parent = null;
                _textWidget.Dispose();
                _textWidget = null;
            }
        }
        else
        {
            var style = GetStyle();
            if (_textWidget == null)
            {
                _textWidget = new Text();
                _textWidget.Parent = this;
                if (!style.IsDefault)
                {
                    _textWidget.Style.TextColor = style.TextColor;
                    _textWidget.Style.FontSize = style.FontSize;
                }
                else
                {
                    _textWidget.Style.TextColor =
                        style.Fill.Value == ButtonFill.Solid ? Theme.BackgroundColor : Theme.TextColor;
                }
            }

            _textWidget.Text = Text.Value;
        }

        Relayout();
    }

    private void OnIconChanged(State? state)
    {
        if (Icon.Value.IsEmpty)
        {
            if (_iconWidget != null)
            {
                _iconWidget.Parent = null;
                _iconWidget.Dispose();
                _iconWidget = null;
            }
        }
        else
        {
            var style = GetStyle();
            if (_iconWidget == null)
            {
                _iconWidget = new Icon();
                _iconWidget.Parent = this;
                if (!style.IsDefault)
                {
                    _iconWidget.Style.Color = style.TextColor;
                    _iconWidget.Style.Size = style.FontSize;
                }
                else
                {
                    _iconWidget.Style.Color =
                        style.Fill.Value == ButtonFill.Solid ? Theme.BackgroundColor : Theme.TextColor;
                }
            }

            _iconWidget.Data = Icon.Value;
        }

        Relayout();
    }

    internal void OnFontSizeChanged()
    {
        var style = GetStyle();
        _textWidget?.Style.FontSize = style.FontSize;
        _iconWidget?.Style.Size = style.FontSize;
        Relayout();
    }

    internal void OnFontWeightChanged() { }

    internal void OnFillChanged()
    {
        var style = GetStyle();
        if (IsLocalStyle && style.TextColor.IsBinding)
            return;

        var textColor = style.Fill.Value == ButtonFill.Solid ? Theme.BackgroundColor : Theme.TextColor;
        _textWidget?.Style.TextColor = textColor;
        _iconWidget?.Style.Color = textColor;
        Repaint();
    }

    internal void OnTextColorChanged()
    {
        var style = GetStyle();
        _textWidget?.Style.TextColor = style.TextColor;
        _iconWidget?.Style.Color = style.TextColor;
    }

    private void OnEnabledChanged(State? state)
    {
        //考虑修改MouseRegion的光标，并且禁止Hover装饰
        Repaint();
    }

    private void OnPointerTap(PointerEvent e)
    {
        if (!Enabled.Value) return;

        _tapAction?.Invoke(e);
    }

    private void OnPointerDown(PointerEvent e)
    {
        if (e.Buttons != PointerButtons.Left) return;

        _drawMask = true;
        Repaint();
    }

    private void OnPointerUp(PointerEvent e)
    {
        if (e.Buttons != PointerButtons.Left) return;

        _drawMask = false;
        Repaint();
    }

    #endregion

    #region ====HoverDecoration====

    private ShapeBorder GetHoverShaper()
    {
        switch (GetStyle().Shape.Value)
        {
            case ButtonShape.Square:
                return new RoundedRectangleBorder(); //TODO: use RectangleBorder
            case ButtonShape.Standard:
                return new RoundedRectangleBorder(null, BorderRadius.All(Radius.Circular(StandardRadius)));
            case ButtonShape.Pills:
                return new RoundedRectangleBorder(null, BorderRadius.All(Radius.Circular(H / 2)));
            default:
                throw new NotImplementedException();
        }
    }

    private Rect GetHoverBounds()
    {
        //Icon only 特殊处理
        if (_iconWidget != null && _textWidget == null && GetStyle().Fill.Value == ButtonFill.Transparent)
            return Rect.FromLTWH(_iconWidget.X, _iconWidget.Y, _iconWidget.W, _iconWidget.H);
        return Rect.FromLTWH(0, 0, W, H);
    }

    #endregion

    #region ====Overrides====

    public override void VisitChildren<TVisitor>(ref TVisitor visitor)
    {
        if (_textWidget != null && visitor.Visit(_textWidget)) return;
        if (_iconWidget != null) visitor.Visit(_iconWidget);
    }

    public override float? GetWidth() => Width.Value;
    public override float? GetHeight() => Height.Value;

    /// <summary>
    /// 没有指定宽高充满可用空间, 仅指定高则使用Icon+Text的宽度
    /// </summary>
    protected override void OnLayout(Size maxSize)
    {
        var width = maxSize.Width;
        var height = maxSize.Height;

        _iconWidget?.PerformLayout(new(width, height));
        _textWidget?.PerformLayout(new(width - (_iconWidget?.W ?? 0), height));
        var contentWidth = (_iconWidget?.W ?? 0) + (_textWidget?.W ?? 0);
        SetLayoutSize(Width.Value == null ? Math.Max(DefaultHeight, contentWidth + 16 /*padding*/) : width, height);

        //TODO: 根据icon位置计算
        // var contentHeight = Math.Max(_iconWidget?.H ?? 0, _textWidget?.H ?? 0);
        var contentOffsetX = (W - contentWidth) / 2;
        // var contentOffsetY = (H - contentHeight) / 2;
        _iconWidget?.SetLayoutLocation(contentOffsetX, (H - _iconWidget!.H) / 2);
        _textWidget?.SetLayoutLocation(contentOffsetX + (_iconWidget?.W ?? 0), (H - _textWidget!.H) / 2);
    }

    public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
    {
        var style = GetStyle();
        PaintShape(canvas, style);

        if (_iconWidget != null)
        {
            canvas.Translate(_iconWidget.X, _iconWidget.Y);
            _iconWidget.OnPaint(canvas, area);
            canvas.Translate(-_iconWidget.X, -_iconWidget.Y);
        }

        if (_textWidget != null)
        {
            canvas.Translate(_textWidget.X, _textWidget.Y);
            _textWidget.OnPaint(canvas, area);
            canvas.Translate(-_textWidget.X, -_textWidget.Y);
        }

        if (!Enabled.Value)
            PaintMask(canvas, Colors.Gray.WithAlpha(128), style);
        else if (_drawMask)
            PaintMask(canvas, Colors.Gray.WithAlpha(128), style);
    }

    private void PaintShape(ICanvas canvas, ButtonStyle style)
    {
        if (style.Fill.Value == ButtonFill.Transparent) return;

        var paint = Paint.Shared();
        paint.Style = style.Fill.Value == ButtonFill.Solid ? PaintStyle.Fill : PaintStyle.Stroke;
        //paint.StrokeWidth = style.Fill == ButtonFill.Outline ? (_borderWidth?.Value ?? 2) : 0;
        paint.IsAntialias = style.Shape.Value != ButtonShape.Square;
        paint.Color = style.FillColor.Value;

        switch (style.Shape.Value)
        {
            case ButtonShape.Square:
                canvas.DrawRect(Rect.FromLTWH(0, 0, W, H), paint);
                break;
            case ButtonShape.Standard:
            {
                var rrect = RRect.FromRectAndRadius(Rect.FromLTWH(0, 0, W, H),
                    StandardRadius, StandardRadius);
                canvas.DrawRRect(rrect, paint);
                break;
            }
            case ButtonShape.Pills:
            {
                var radius = H / 2;
                var rrect = RRect.FromRectAndRadius(Rect.FromLTWH(0, 0, W, H),
                    radius, radius);
                canvas.DrawRRect(rrect, paint);
                break;
            }
        }
    }

    private void PaintMask(ICanvas canvas, Color color, ButtonStyle style)
    {
        var paint = Paint.Shared(color);
        paint.IsAntialias = style.Shape.Value != ButtonShape.Square;

        var x = 0f;
        var y = 0f;
        var w = W;
        var h = H;
        if (_iconWidget != null && _textWidget == null && style.Fill.Value == ButtonFill.Transparent)
        {
            x = _iconWidget.X;
            y = _iconWidget.Y;
            w = _iconWidget.W;
            h = _iconWidget.H;
        }

        switch (style.Shape.Value)
        {
            case ButtonShape.Standard:
            {
                var rrect = RRect.FromRectAndRadius(Rect.FromLTWH(x, y, w, h),
                    StandardRadius, StandardRadius);
                canvas.DrawRRect(rrect, paint);
                break;
            }
            case ButtonShape.Pills:
            {
                var rrect = RRect.FromRectAndRadius(Rect.FromLTWH(x, y, w, h),
                    h / 2f, h / 2f);
                canvas.DrawRRect(rrect, paint);
                break;
            }
            default:
                canvas.DrawRect(Rect.FromLTWH(x, y, w, h), paint);
                break;
        }
    }

    protected override void OnUnmounted()
    {
        base.OnUnmounted();
        _hoverDecoration.Hide();
    }

    public override string ToString()
    {
        if (DebugLabel != null || string.IsNullOrEmpty(Text.Value))
            return base.ToString();
        return $"{nameof(Button)}[\"{Text.Value}\"]";
    }

    protected override void DisposeInternal()
    {
        _textWidget?.Dispose();
        _iconWidget?.Dispose();
        base.DisposeInternal();
    }

    #endregion
}

[StyleObject<Button>]
public sealed partial class ButtonStyle : BaseTextStyle<Button, ButtonStyle>, IStyle<ButtonStyle>
{
    public static ButtonStyle? Default { get; set; }

    protected override Color DefaultTextColor => Colors.White;

    //TODO: change to Shape property for lerp & BorderWidth & BorderColor

    [BindableProperty(defaultValue: "ButtonFill.Solid", listener: "OnFillChanged")]
    public partial BindableProperty<ButtonFill> Fill { get; set; }

    [BindableProperty(defaultValue: "ButtonShape.Standard")]
    public partial BindableProperty<ButtonShape> Shape { get; set; }

    [BindableProperty(defaultValue: "new Color(0xFF3880FF)")]
    public partial BindableProperty<Color> FillColor { get; set; }

    private static void OnFillChanged(Button widget) => widget.OnFillChanged();

    protected override void OnFontSizeChanged(Button widget) => widget.OnFontSizeChanged();

    protected override void OnFontWeightChanged(Button widget) => widget.OnFontWeightChanged();

    protected override void OnTextColorChanged(Button widget) => widget.OnTextColorChanged();
}