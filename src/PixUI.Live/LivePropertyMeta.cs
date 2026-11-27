using System;

namespace PixUI.Live;

/// <summary>
/// 动态组件的属性定义
/// </summary>
public sealed class LivePropertyMeta
{
    public LivePropertyMeta(string name, Type runtimeType, bool allowNull, bool initSetter = false,
        LiveValue? initValue = null, string? editorName = null)
    {
        Name = name;
        AllowNull = allowNull;
        IsInitSetter = initSetter;
        InitValue = initValue;
        EditorName = editorName;
        //判断是否状态类型
        if (typeof(State).IsAssignableFrom(runtimeType))
        {
            if (runtimeType.IsGenericType && runtimeType.GetGenericTypeDefinition() == typeof(State<>))
            {
                ValueType = runtimeType.GenericTypeArguments[0];
                IsState = true;
            }
            else
            {
                throw new NotSupportedException("Only State<> supported");
            }
        }
        else
        {
            ValueType = runtimeType;
            IsState = false;
        }
    }

    public readonly string Name;
    public readonly Type ValueType;
    public readonly bool AllowNull;
    public readonly bool IsInitSetter;
    public readonly bool IsState;
    public readonly string? EditorName; //指定属性编辑器的名称

    /// <summary>
    /// 仅用于设计时创建实例时的初始化值
    /// </summary>
    public readonly LiveValue? InitValue;

    /// <summary>
    /// ValueType是否可空值类型
    /// </summary>
    public bool IsNullableValueType => ValueType is { IsValueType: true, IsGenericType: true } &&
                                       ValueType.GetGenericTypeDefinition() == typeof(Nullable<>);

    private object? GetRuntimeValue(in LiveValue source, ILiveContext liveContext)
    {
        if (source.From == ValueSource.Const)
        {
            //已经在读取时转换类型为ValueType
            if (IsState && source.Value != null) //TODO: check Nullable of value
            {
                var rxType = typeof(RxValue<>).MakeGenericType(ValueType);
                return Activator.CreateInstance(rxType, source.Value);
            }

            return source.Value;
        }

        if (source.From == ValueSource.State)
        {
            return liveContext.GetPrimitiveState(source.StateName);
        }

        throw new NotImplementedException();
    }

    public void SetRuntimeValue(LiveWidgetMeta meta, Widget target, in LiveValue propertyValue,
        ILiveContext liveContext)
    {
        //TODO: emit 优化，暂用反射

        var runtimeValue = GetRuntimeValue(propertyValue, liveContext);
        var propInfo = meta.WidgetType.GetProperty(Name);
        propInfo!.SetValue(target, runtimeValue);
    }
}