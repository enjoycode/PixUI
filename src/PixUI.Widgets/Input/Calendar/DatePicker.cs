using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace PixUI;

public sealed class DatePicker : InputBase<EditableText>
{
    public DatePicker()
    {
        Editor = new EditableText { Text = _editorText /*must assign*/ };
        Editor.FocusNode.FocusChanged += OnFocusChanged;
        _editorText.AddListener(OnTextChanged);

        _iconColor = new RxProxy<Color>(() => Editor.GetStyle().TextColor.Value);
        SuffixWidget = new Button(icon: MaterialIcons.CalendarMonth)
        {
            Style = { Fill = ButtonFill.Transparent, TextColor = _iconColor },
            OnTap = _ => SwitchPopup(),
        };
    }

    private readonly State<string> _editorText = string.Empty;

    [SetsRequiredMembers]
    public DatePicker(State<DateTime?> value) : this()
    {
        Value = value;
    }

    private readonly State<DateTime?> _value = null!;
    private readonly State<Color> _iconColor;
    private const string FORMAT = "yyyy-MM-dd";
    private bool _showing;
    private DatePickerPopup? _popup;

    public required State<DateTime?> Value
    {
        init => Bind(ref _value!, value, OnValueChanged, true);
    }

    // public State<Color>? TextColor
    // {
    //     get => Editor.TextColor;
    //     set
    //     {
    //         Editor.TextColor = value;
    //         _iconColor.NotifyValueChanged();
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
        _popup = new DatePickerPopup(Overlay!, _value, HidePopup);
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
            Editor.Text = _value.Value == null ? string.Empty : _value.Value.Value.ToString(FORMAT);
            // maybe lost focus by tap button
            if (!ReferenceEquals(e.NewFocusedWidget, SuffixWidget))
                HidePopup();
        }
        else
        {
            ShowPopup(); //TODO:属性控制是否自动弹窗
        }
    }

    private void OnValueChanged(State state)
    {
        Editor.Text = _value.Value == null ? string.Empty : _value.Value.Value.ToString(FORMAT);
    }

    private void OnTextChanged(State state)
    {
        if (DateTime.TryParseExact(Editor.Text.Value, FORMAT,
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var dateTime))
            _value.Value = dateTime;
    }

    protected override void DisposeStates()
    {
        Readonly.State?.RemoveByTarget(this);
    }
}