using System.Runtime.CompilerServices;
#if !DEBUG
using System.Runtime.InteropServices;
#endif

namespace PixUI;

public abstract class State : IDisposable
{
    private ListenerInfo[]? _listeners;
    private int _count;
    private const int DefaultInitialCapacity = 2;

    public abstract bool Readonly { get; }
    
    public abstract object? BoxedValue { get; }

    protected virtual bool Listenable => true;

    public void AddListener(object listener, Action<object, State> action)
    {
        if (!Listenable) return;
        _listeners ??= new ListenerInfo[DefaultInitialCapacity];

        if (_count >= _listeners.Length)
        {
            var newSize = _count == DefaultInitialCapacity
                ? DefaultInitialCapacity * 2
                : (int)(_count * 1.5);

            var dest = new ListenerInfo[newSize];
            Array.Copy(_listeners, 0, dest, 0, _count);
            _listeners = dest;
        }

        UnsafeGetEntryRef(_count) = new ListenerInfo(listener, action);
        _count++;
    }

    public void RemoveListener(object listener, Action<object, State> action)
    {
        if (!Listenable || _listeners == null) return;
        for (var i = _count - 1; i >= 0; i--)
        {
            ref var item = ref UnsafeGetEntryRef(i);
            if (ReferenceEquals(item.Listener, listener) && ReferenceEquals(item.Action, action))
                RemoveAt(i);
        }
    }

    public void RemoveAllListener(object listener)
    {
        if (!Listenable || _listeners == null) return;
        for (var i = _count - 1; i >= 0; i--)
        {
            ref var entry = ref UnsafeGetEntryRef(i);
            if (ReferenceEquals(entry.Listener, listener))
                RemoveAt(i);
        }
    }

    private void RemoveAt(int index)
    {
        if (index >= _count || index < 0) throw new IndexOutOfRangeException();

        --_count;
        if (index < _count)
            Array.Copy(_listeners!, index + 1, _listeners!, index, _count - index);

        UnsafeGetEntryRef(_count) = default;
    }

    public void NotifyValueChanged()
    {
        if (_listeners == null) return;
        for (var i = 0; i < _count; i++)
        {
            ref var entry = ref UnsafeGetEntryRef(i);
            entry.Action.Invoke(entry.Listener, this);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ref ListenerInfo UnsafeGetEntryRef(int index)
    {
#if !DEBUG
        // This type is performance critical: in release mode, skip any bound check the JIT compiler couldn't elide.
        // The index parameter should always be correct when calling this method: no unchecked user input should get here.
        return ref Unsafe.Add(ref MemoryMarshal.GetArrayDataReference(_listeners!), (uint)index);
#else
        return ref _listeners![index];
#endif
    }

    private readonly struct ListenerInfo
    {
        public ListenerInfo(object listener, Action<object, State> action)
        {
            Listener = listener;
            Action = action;
        }

        public readonly object Listener;
        public readonly Action<object, State> Action;
    }

    public static State<TValue> Unset<TValue>(TValue value) => new UnsetState<TValue>(value);
    public static State<TValue> DefaultStyle<TValue>(TValue value) => new DefaultStyle<TValue>(value);

    public virtual void Dispose()
    {
        GC.SuppressFinalize(this);
        if (_listeners == null) return;
        for (var i = _count - 1; i >= 0; i--)
        {
            UnsafeGetEntryRef(i) = default;
        }

        _count = 0;
    }
}

public abstract class State<T> : State
{
    public static State<T?> Default() => new RxValue<T?>(default);

    public abstract T Value { get; set; }

    public override string ToString() => Value?.ToString() ?? string.Empty;

    /// <summary>
    /// 转换为State&lt;string&gt;的计算属性
    /// </summary>
    public State<string> ToStateOfString(Func<T, string>? formatter = null, Func<string, T>? parser = null) =>
        RxComputed<string>.MakeAsString(this, formatter, parser);

    /// <summary>
    /// 转换为State&lt;bool&gt;的计算属性
    /// </summary>
    public State<bool> ToStateOfBool(Func<T, bool> getter) => RxComputed<bool>.Make(this, getter);

    public State<R> ToComputed<R>(Func<T, R> getter, Action<R>? setter = null /*, Func<bool>? notifier = null*/) =>
        RxComputed<R>.Make(this, getter, setter /*, notifier*/);

    public State<R> ToComputed<T1, R>(State<T1> other, Func<T, T1, R> getter, Action<R>? setter = null) =>
        RxComputed<R>.Make(this, other, getter, setter);

    public static implicit operator State<T>(T value) => new RxValue<T>(value);

#if __WEB__
        //TODO:临时解决隐式转换
        public static State<T> op_Implicit_From<T>(T value) {
            return new RxValue<T>(value);
        }
#endif
}

/// <summary>
/// 用于BindableProperty or StyleProperty解除绑定的状态
/// </summary>
/// <typeparam name="T"></typeparam>
internal sealed class UnsetState<T> : State<T>
{
    public UnsetState(T value)
    {
        _value = value;
    }

    private readonly T _value;

    public override object? BoxedValue => _value;
    public override bool Readonly => true;
    protected override bool Listenable => false;

    public override T Value
    {
        get => _value;
        set => throw new InvalidOperationException("UnbindState cannot change the value.");
    }
}

/// <summary>
/// 用于主题的默认样式
/// </summary>
public sealed class DefaultStyle<T> : State<T>
{
    public DefaultStyle(T value)
    {
        _value = value;
    }

    private readonly T _value;
    public override object? BoxedValue => _value;
    public override bool Readonly => true;
    protected override bool Listenable => false;

    public override T Value
    {
        get => _value;
        set => throw new InvalidOperationException("DefaultStyle cannot change the value.");
    }

    public static implicit operator DefaultStyle<T>(T value) => new(value);
    public static implicit operator T(DefaultStyle<T> style) => style.Value;
}

public static class StateExtensions
{
    /// <summary>
    /// 简化生成反转bool值的计算状态
    /// </summary>
    public static State<bool> ToReversed(this State<bool> s) =>
        RxComputed<bool>.Make(s, v => !v, v => s.Value = !v);

    public static State<T?> ToNullable<T>(this State<T> s) where T : struct =>
        RxComputed<T?>.MakeNullable(s);

    public static State<T> ToNoneNullable<T>(this State<T?> s) where T : struct =>
        RxComputed<T>.Make(s, v => v ?? default(T), v => s.Value = v);

    public static State<T> ToNoneNullable<T>(this State<T?> s, T defaultValue) where T : struct =>
        RxComputed<T>.Make(s, v => v ?? defaultValue, v => s.Value = v);

    public static State<T> ToNoneNullable<T>(this State<T?> s, T defaultValue) where T : class =>
        RxComputed<T>.Make(s, v => v ?? defaultValue, v => s.Value = v);

    public static State<string> ToNoneNullable(this State<string?> s) =>
        RxComputed<string>.Make(s, v => v ?? string.Empty, v => s.Value = v);
}