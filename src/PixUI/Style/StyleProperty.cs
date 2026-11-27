namespace PixUI;

/// <summary>
/// 样式属性
/// </summary>
/// <remarks>
/// 用于包装样式属性的状态，防止直接设置主题默认的State.Value
/// </remarks>
public readonly struct StyleProperty<T> : IEquatable<StyleProperty<T>> //where T : IEquatable<T>
{
    public StyleProperty(State<T> state) //public for reflection
    {
        _state = state;
    }

    private readonly State<T> _state;

    public T Value => _state.Value;

    internal State<T> State => _state;

    public bool IsDefault => _state is DefaultStyle<T>;

    public void OnOwnerDispose(Widget owner) => _state.RemoveAllListener(owner);

    public BindableProperty<T> ToBindableProperty() => new(_state);

    public static implicit operator StyleProperty<T>(T value) => new(value);

    public static implicit operator StyleProperty<T>(State<T> state) => new(state);

    public static implicit operator StyleProperty<T>(BindableProperty<T> bindable) => bindable.State ?? bindable.Value;

    public static implicit operator T(StyleProperty<T> styleProperty) => styleProperty.Value;

    public override string ToString() => _state != null ? _state.ToString() : string.Empty;

    public bool Equals(StyleProperty<T> other) => _state.Equals(other._state);

    public override bool Equals(object? obj) => obj is StyleProperty<T> other && Equals(other);

    public override int GetHashCode() => _state.GetHashCode();
}