using System;
using System.Globalization;

namespace PixUI;

[BindableWidget]
public sealed partial class DatePicker : InputBase<EditableText>
{
    public DatePicker()
    {
        Editor = new EditableText { Text = "" /*must assign*/ };
        Editor.CommitChanges = OnCommitChanges;
        Editor.FocusNode.FocusChanged += OnFocusChanged;

        SuffixWidget = new Button(icon: MaterialIcons.CalendarMonth)
        {
            Style = { Fill = ButtonFill.Transparent, TextColor = Theme.TextColor },
            OnTap = _ => SwitchPopup(),
        }.RefBy(ref _button);
    }

    public DatePicker(DateTime? dateTime) : this()
    {
        NullableDate = dateTime;
    }

    public DatePicker(State<DateTime> value) : this()
    {
        Date = value;
    }

    public DatePicker(State<DateTime?> value) : this()
    {
        NullableDate = value;
    }

    private readonly Button _button = null!;
    private const string FORMAT = "yyyy-MM-dd";
    private bool _showing;
    private DatePickerPopup? _popup;

    public BindableProperty<DateTime> Date
    {
        get => NullableDate.Value ?? default;
        set
        {
            if (value.State == null) NullableDate = value.Value;
            else NullableDate = value.State.ToNullable();
        }
    }

    [BindableProperty(listener: "OnValueChanged")]
    public partial BindableProperty<DateTime?> NullableDate { get; set; }

    // public State<Color>? TextColor
    // {
    //     get => Editor.TextColor;
    //     set
    //     {
    //         Editor.TextColor = value;
    //         _button.TextColor = value;
    //     }
    // }

    protected override EdgeInsets Padding => EdgeInsets.Only(4, 4, 0, 4);

    public override BindableProperty<bool> Readonly
    {
        get;
        set => SetBindableProperty(ref field, value, Repaint);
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
        var state = NullableDate.State ?? new RxProxy<DateTime?>(() => NullableDate.Value, v => NullableDate = v);
        _popup = new DatePickerPopup(Overlay!, state, HidePopup);
        _popup.Show(this, new Offset(-4, 0), Popup.DefaultTransitionBuilder);
    }

    private void HidePopup()
    {
        if (!_showing) return;
        _showing = false;

        _popup?.Hide();
        _popup = null;
    }

    private void OnFocusChanged(FocusChangedEvent e)
    {
        if (!e.IsFocused)
        {
            // restore edit text to DateTime format
            Editor.Text = GetEditorText();
            // maybe lost focus by tap button
            if (!ReferenceEquals(e.NewFocusedWidget, SuffixWidget))
                HidePopup();
        }
        else
        {
            ShowPopup(); //TODO:属性控制是否自动弹窗
        }
    }

    private void OnValueChanged(State? state)
    {
        Editor.Readonly = NullableDate.State?.Readonly ?? false;
        Editor.Text = GetEditorText();
    }

    private string GetEditorText() =>
        NullableDate.Value?.ToString(FORMAT, CultureInfo.CurrentCulture) ?? string.Empty;

    private void OnCommitChanges(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            NullableDate = default;
            return;
        }

        if (DateTime.TryParseExact(text, FORMAT, CultureInfo.CurrentCulture,
                DateTimeStyles.None, out var value))
            NullableDate = value;
        else
            OnValueChanged(null); //restore it
    }

    protected override void DisposeInternal()
    {
        Readonly.State?.RemoveByTarget(this);
        base.DisposeInternal();
    }
}