using System;
using PixUI.Live.Utils;

namespace PixUI.Live;

/// <summary>
/// 动态组件的属性定义
/// </summary>
public sealed class LivePropertyMeta
{
    public LivePropertyMeta(string name, Type widgetType, Type runtimeType, bool ctorParameter = false,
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
            ValueType = runtimeType.GenericTypeArguments[0];
            PropertyType = LivePropertyType.BindableProperty;
        }
        else if (runtimeGenericTypeDefinition == typeof(StyleProperty<>))
        {
            ValueType = runtimeType.GenericTypeArguments[0];
            PropertyType = LivePropertyType.StyleProperty;
        }
        else
        {
            ValueType = runtimeType;
            PropertyType = LivePropertyType.NormalProperty;
        }

        //判断属性值是否允许空
        var propInfo = widgetType.GetProperty(Name);
        if (propInfo == null)
            throw new NotSupportedException($"Property {widgetType.Name}.{Name} does not exist");

        ReflectionUtils.GetPropertyNullableInfo(propInfo, out var isPropertyNullable, out var isGenericNullable);
        AllowNull = isPropertyNullable || isGenericNullable;
        IsNullableValue = AllowNull && ValueType.IsValueType;
    }

    public readonly string Name;
    public readonly Type ValueType;

    /// <summary>
    /// ValueType是否可空值类型
    /// </summary>
    public readonly bool IsNullableValue;

    /// <summary>
    /// 属性值是否AllowNull, 不管是否引用类型还是值类型
    /// </summary>
    public readonly bool AllowNull;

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