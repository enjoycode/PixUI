using System.Globalization;
using System.Numerics;

namespace PixUI;

[BindableWidget]
public sealed partial class NumberInput<T> : InputBase<EditableText> where T : struct, INumber<T>, IMinMaxValue<T>
{
    public NumberInput()
    {
        Editor = new EditableText { Text = string.Empty /*must assign*/ };
        Editor.PreviewInput = OnPreviewInput;
        Editor.CommitChanges = OnCommitChanges;
    }

    public NumberInput(T? value) : this()
    {
        NullableNumber = value;
    }

    public NumberInput(State<T?> value) : this()
    {
        NullableNumber = value;
    }

    public NumberInput(State<T> value) : this()
    {
        Number = value;
    }

    public BindableProperty<T> Number
    {
        get => NullableNumber.Value ?? default;
        set
        {
            if (value.State == null) NullableNumber = value.Value;
            else NullableNumber = value.State.ToNullable();
        }
    }

    [BindableProperty(listener: "OnNullableValueChanged")]
    public partial BindableProperty<T?> NullableNumber { get; set; }

    public override BindableProperty<bool> Readonly
    {
        get => Editor.Readonly;
        set => Editor.Readonly = value;
    }

    //TODO: Formatter property
    public int Decimals { get; init; } = 0;

    private bool OnPreviewInput(string text)
    {
        if (!T.TryParse(text, CultureInfo.CurrentCulture, out _))
            return false;

        //TODO:检查超出值范围
        //TODO:检查小数范围
        return true;
    }

    private void OnCommitChanges(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            NullableNumber = default;
            return;
        }

        if (!T.TryParse(text, CultureInfo.CurrentCulture, out var result))
            return;

        NullableNumber = result;
    }

    private void OnNullableValueChanged(State? state)
    {
        Editor.Text = NullableNumber.ToString();
    }
}