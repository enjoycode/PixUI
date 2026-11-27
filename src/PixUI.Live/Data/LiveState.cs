using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace PixUI.Live;

public interface ILiveStateValue
{
    /// <summary>
    /// 运行时从其他状态值复制，一般用于视图间传值
    /// </summary>
    void CopyFrom(ILiveContext otherCtx, LiveState otherState);

    /// <summary>
    /// 运行时手动通知状态变更
    /// </summary>
    void NotifyStateChanged();
}

/// <summary>
/// 基元类型状态值
/// </summary>
public interface ILivePrimitive : ILiveStateValue
{
    /// <summary>
    /// 获取设计时的值
    /// </summary>
    object? GetDesignValue(ILiveContext ctx);

    /// <summary>
    /// 获取运行时状态
    /// </summary>
    /// <param name="ctx"></param>
    /// <param name="state">设计时的状态</param>
    /// <returns>运行时的状态</returns>
    State GetRuntimeState(ILiveContext ctx, LiveState state);
}

/// <summary>
/// 数据表状态值
/// </summary>
public interface ILiveDataTable : ILiveStateValue, IWithChildStates
{
    /// <summary>
    /// 数据变更事件，用于通知绑定的组件刷新数据或重置相关配置
    /// </summary>
    event Action<bool> DataChanged;

    /// <summary>
    /// 获取运行时的值
    /// </summary>
    ValueTask<object?> GetRuntimeValue(ILiveContext liveContext);

    /// <summary>
    /// 当前行变更
    /// </summary>
    void OnCurrentRowChanged(IDataSourceBinder widget, object? dataRow);
}

/// <summary>
/// 数据行状态值
/// </summary>
public interface ILiveDataRow : ILiveStateValue, IWithChildStates { }

/// <summary>
/// 具有子级状态的状态值
/// </summary>
public interface IWithChildStates
{
    IEnumerable<LiveState> GetChildStates(ILiveContext context, LiveState parent);
}

public enum LiveStateType : byte
{
    //Do not change value, because some serializer write value
    Int = 0,
    String = 1,
    Float = 2,
    Double = 3,
    DateTime = 4,
    DataTable = 10,
    DataRow = 11,
}

/// <summary>
/// 设计时的状态
/// </summary>
public sealed class LiveState
{
    public string Name { get; init; } = null!;
    public LiveStateType Type { get; set; }
    public ILiveStateValue? Value { get; set; }
    public bool AllowNull { get; set; }

    /// <summary>
    /// 根据状态类型(LiveStateType)获取相应的运行时类型(Type)
    /// </summary>
    public Type GetTypeOfPrimitiveState()
    {
        if (Type is LiveStateType.DataTable or LiveStateType.DataRow)
            throw new NotSupportedException("Only for primitive value state");

        var valueType = Type switch
        {
            LiveStateType.Int => typeof(int),
            LiveStateType.String => typeof(string),
            LiveStateType.DateTime => typeof(DateTime),
            LiveStateType.Float => typeof(float),
            LiveStateType.Double => typeof(double),
            _ => throw new NotImplementedException()
        };
        if (AllowNull && Type != LiveStateType.String)
            valueType = typeof(Nullable<>).MakeGenericType(valueType);
        return valueType;
    }

    /// <summary>
    /// 根据属性值类型获取相应的LiveStateType
    /// </summary>
    public static LiveStateType GetStateTypeByValueType(LivePropertyMeta propertyMeta, out bool allowNull)
    {
        var valueType = propertyMeta.ValueType;
        allowNull = false;
        if (propertyMeta.IsNullableValueType)
        {
            valueType = valueType.GenericTypeArguments[0];
            allowNull = true;
        }

        return GetStateTypeByValueType(valueType);
    }

    public static LiveStateType GetStateTypeByValueType(Type noneNullableValueType)
    {
        LiveStateType stateType;
        if (noneNullableValueType == typeof(string))
            stateType = LiveStateType.String;
        else if (noneNullableValueType == typeof(int))
            stateType = LiveStateType.Int;
        else if (noneNullableValueType == typeof(DateTime))
            stateType = LiveStateType.DateTime;
        else if (noneNullableValueType == typeof(float))
            stateType = LiveStateType.Float;
        else if (noneNullableValueType == typeof(double))
            stateType = LiveStateType.Double;
        else
            throw new NotImplementedException($"ValueType: {noneNullableValueType} to LiveStateType");

        return stateType;
    }
}