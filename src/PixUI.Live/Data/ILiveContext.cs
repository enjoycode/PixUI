using System;
using System.Threading.Tasks;

namespace PixUI.Live;

/// <summary>
/// 设计时的DesignCanvas及运行时的LiveWidget实现此接口，用于获取状态数据
/// </summary>
public interface ILiveContext
{
    /// <summary>
    /// 根据名称找到设计时的状态
    /// </summary>
    /// <param name="name">eg: name or row.Name</param>
    LiveState? FindState(string name);

    /// <summary>
    /// 所属窗口——实现者均为已挂载widget（设计时DesignCanvas/运行时LiveWidget）
    /// </summary>
    UIWindow? Window { get; }
}

public static class LiveContextExtensions
{
    /// <summary>
    /// 获取运行时数据集
    /// </summary>
    /// <param name="context"></param>
    /// <param name="name">数据集状态的名称</param>
    public static ValueTask<object?> GetDataSource(this ILiveContext context, string name)
    {
        var state = context.FindState(name);
        if (state == null || state.Type != LiveStateType.DataTable || state.Value == null)
            return new ValueTask<object?>();

        return ((ILiveDataTable)state.Value).GetRuntimeValue(context);
    }

    /// <summary>
    /// 获取运行时基元类型的状态实例
    /// </summary>
    /// <param name="context"></param>
    /// <param name="name">定义的状态名称</param>
    public static State GetPrimitiveState(this ILiveContext context, string name)
    {
        var state = context.FindState(name);
        if (state == null)
#if DEBUG
            throw new Exception($"Can't find state: {name}");
#else
            return State.Empty;
#endif
        if (state.Type is LiveStateType.DataTable or LiveStateType.DataRow)
            throw new Exception($"State is not primitive type: {name}");
        return ((ILivePrimitive)state.Value!).GetRuntimeState(context, state);
    }

    /// <summary>
    /// 组件监听数据集变更
    /// </summary>
    public static void BindToDataSource(this ILiveContext context, IDataSourceBinder widget, string? dataSource)
    {
        if (string.IsNullOrEmpty(dataSource)) return;
        var state = context.FindState(dataSource);
        if (state is not { Type: LiveStateType.DataTable } || state.Value is not ILiveDataTable dataTable) return;

        dataTable.DataChanged += widget.OnDataChanged;
        widget.CurrentRowChanged += dataTable.OnCurrentRowChanged;
    }

    /// <summary>
    /// 组件取消监听数据集变更
    /// </summary>
    public static void UnbindFromDataSource(this ILiveContext context, IDataSourceBinder widget, string? dataSource)
    {
        if (string.IsNullOrEmpty(dataSource)) return;

        var state = context.FindState(dataSource);
        if (state is not { Type: LiveStateType.DataTable } || state.Value is not ILiveDataTable dataTable) return;

        dataTable.DataChanged -= widget.OnDataChanged;
        widget.CurrentRowChanged -= dataTable.OnCurrentRowChanged;
    }
}