using System;

namespace PixUI.Live;

/// <summary>
/// 动态组件的属性定义
/// </summary>
public sealed class LivePropertyMeta
{
    public LivePropertyMeta(string name, Type runtimeType, bool isPropertyNullable, bool ctorParameter = false,
        LiveValue? initValue = null, string? editorName = null)
    {
        Name = name;
        IsCtorParameter = ctorParameter;
        InitValue = initValue;
        EditorName = editorName;

        var runtimeGenericTypeDefinition = runtimeType.IsGenericType ? runtimeType.GetGenericTypeDefinition() : null;
        //判断属性类型
        if (typeof(State).IsAssignableFrom(runtimeType))
        {
            IsPropertyNullable = isPropertyNullable;
            if (runtimeGenericTypeDefinition == typeof(State<>))
            {
                ValueType = runtimeType.GenericTypeArguments[0];
                PropertyType = LivePropertyType.StateProperty;
            }
            else
            {
                throw new NotSupportedException("Only State<T> supported");
            }
        }
        else if (runtimeGenericTypeDefinition == typeof(BindableProperty<>))
        {
            IsPropertyNullable = false;
            ValueType = runtimeType.GenericTypeArguments[0];
            PropertyType = LivePropertyType.BindableProperty;
        }
        else if (runtimeGenericTypeDefinition == typeof(StyleProperty<>))
        {
            IsPropertyNullable = false;
            ValueType = runtimeType.GenericTypeArguments[0];
            PropertyType = LivePropertyType.StyleProperty;
        }
        else
        {
            IsPropertyNullable = isPropertyNullable;
            ValueType = runtimeType;
            PropertyType = LivePropertyType.NormalProperty;
        }
    }

    public readonly string Name;
    public readonly Type ValueType;

    /// <summary>
    /// 属性是否AllowNull
    /// </summary>
    /// <remarks>
    /// 仅StateProperty及常规属性有效，BindableProperty及StyleProperty始终为false
    /// </remarks>
    public readonly bool IsPropertyNullable;

    /// <summary>
    /// 是否组件构造用的参数
    /// </summary>
    public readonly bool IsCtorParameter; // TODO:待移除,以后的所有组件支持无参构造

    public readonly LivePropertyType PropertyType;

    /// <summary>
    /// 指定属性编辑器的名称
    /// </summary>
    public readonly string? EditorName;

    /// <summary>
    /// 仅用于设计时创建实例时的初始化值
    /// </summary>
    public readonly LiveValue? InitValue;

    /// <summary>
    /// 是否可绑定至状态的属性
    /// </summary>
    public bool IsBindableProperty => PropertyType != LivePropertyType.NormalProperty;

    /// <summary>
    /// 仅接受状态值，目前仅状态属性或样式属性
    /// </summary>
    public bool OnlyForStateValue => PropertyType is LivePropertyType.StateProperty or LivePropertyType.StyleProperty;

    /// <summary>
    /// ValueType是否可空值类型
    /// </summary>
    public bool IsValueNullable => ValueType is { IsValueType: true, IsGenericType: true } &&
                                   ValueType.GetGenericTypeDefinition() == typeof(Nullable<>);

    /// <summary>
    /// 获取属性值对应的运行时值
    /// </summary>
    private object? MakeRuntimeValue(in LiveValue source, ILiveContext liveContext)
    {
        var result = source.Value;
        if (source.From == ValueSource.Const)
        {
            //已经在读取时转换类型为ValueType //TODO: check Nullable of value
            if (OnlyForStateValue && source.Value != null)
            {
                var rxType = typeof(RxValue<>).MakeGenericType(ValueType);
                result = Activator.CreateInstance(rxType, source.Value);
            }
        }
        else //FromState
        {
            result = liveContext.GetPrimitiveState(source.StateName);
        }

        if (PropertyType == LivePropertyType.BindableProperty)
        {
            var bindableType = typeof(BindableProperty<>).MakeGenericType(ValueType);
            result = Activator.CreateInstance(bindableType, result);
        }
        else if (PropertyType == LivePropertyType.StyleProperty)
        {
            var styleType = typeof(StyleProperty<>).MakeGenericType(ValueType);
            result = Activator.CreateInstance(styleType, result);
        }

        return result;
    }

    public void SetRuntimeValue(LiveWidgetMeta meta, Widget target, in LiveValue propertyValue,
        ILiveContext liveContext)
    {
        //TODO: 暂用反射
        var runtimeValue = MakeRuntimeValue(propertyValue, liveContext);
        var propInfo = meta.WidgetType.GetProperty(Name);
        propInfo!.SetValue(target, runtimeValue);
    }
}

public enum LivePropertyType
{
    NormalProperty,
    StateProperty,
    BindableProperty,
    StyleProperty,
}