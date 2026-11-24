using System.Globalization;

namespace PixUI;

[BindableWidget]
public sealed partial class ColorPicker : InputBase<EditableText>
{
    public ColorPicker()
    {
        Editor = new EditableText();
        Editor.CommitChanges = OnCommitChanges;

        PrefixWidget = new ColorRect().RefBy(ref _colorBox);
        SuffixWidget = new Button(icon: MaterialIcons.ColorLens)
        {
            Style = { Fill = ButtonFill.Transparent, TextColor = Colors.Black, },
            OnTap = _ => SwitchPopup(),
        };
    }

    public ColorPicker(Color? color)
    {
        NullableColor = color;
    }

    public ColorPicker(State<Color> state) : this()
    {
        Editor.Readonly = state.Readonly;
        Color = state;
    }

    public ColorPicker(State<Color?> state) : this()
    {
        Editor.Readonly = state.Readonly;
        NullableColor = state;
    }

    private readonly ColorRect _colorBox = null!;
    private bool _showing;
    private ColorPickerPopup? _popup;

    protected override EdgeInsets Padding => EdgeInsets.Only(4, 4, 0, 4);

    public BindableProperty<Color> Color
    {
        get => NullableColor.Value ?? PixUI.Color.Empty;
        set
        {
            if (value.State == null) NullableColor = value.Value;
            else NullableColor = value.State.ToNullable();
        }
    }

    [BindableProperty(listener: "OnValueChanged")]
    public partial BindableProperty<Color?> NullableColor { get; set; }

    public override BindableProperty<bool> Readonly
    {
        get => Editor.Readonly;
        set => Editor.Readonly = value;
    }

    private void OnValueChanged(State? state)
    {
        Editor.Text = NullableColor.Value?.ToHexString() ?? string.Empty;
        _colorBox.Color = NullableColor.Value;
    }

    private void OnCommitChanges(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            NullableColor = default;
            return;
        }

        if (uint.TryParse(text, NumberStyles.HexNumber, null, out var value))
        {
            NullableColor = new Color(value);
        }
        else
        {
            Notification.Warn("Color hex格式错误");
            OnValueChanged(null); //restore it
        }
    }

    protected override void OnUnmounted() => HidePopup();

    private void SwitchPopup()
    {
        if (_showing) HidePopup();
        else ShowPopup();
    }

    private void ShowPopup()
    {
        if (_showing) return;
        _showing = true;
        var state = new RxProxy<Color>(() => NullableColor.Value ?? PixUI.Color.Empty, v => NullableColor = v);
        _popup = new ColorPickerPopup(Overlay!, state, HidePopup);
        _popup.Show(this, new Offset(-4, 0), Popup.DefaultTransitionBuilder);
    }

    private void HidePopup()
    {
        if (!_showing) return;
        _showing = false;

        _popup?.Hide();
        _popup = null;
    }

    private class ColorRect : Widget
    {
        private const float SIZE = 16;
        private const float RADIUS = 3;

        internal Color? Color
        {
            get;
            set
            {
                field = value;
                Repaint();
            }
        }

        protected override void OnLayout(Size maxSize)
        {
            SetLayoutSize(SIZE, SIZE);
        }

        public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
        {
            var rect = Rect.FromLTWH(0, 0, W, H);
            var roundRect = RRect.FromRectAndRadius(rect, RADIUS, RADIUS);
            canvas.Save();
            canvas.ClipRRect(roundRect, ClipOp.Intersect, true);

            OpacitySlider.DrawChessBoards(canvas, rect);

            if (Color.HasValue)
            {
                var paint = Paint.Shared(Color.Value);
                canvas.DrawRect(rect, paint);
            }

            canvas.Restore();
        }
    }
}