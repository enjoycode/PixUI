namespace PixUI.UnitTests;

/// <summary>
/// 布局单元测试公共辅助方法
/// </summary>
public static class LayoutUtils
{
    public static Container CreateChild(State<float?> width, State<float?> height)
    {
        var child = new Container();
        child.Width = width;
        child.Height = height;
        return child;
    }

    /// <summary>
    /// 无头测试驱动子组件尺寸变更: 按原可用尺寸重布局子组件后通知上级,
    /// 等价于InvalidQueue.RelayoutWidget的处理流程(未挂载至Root时Relayout不会自动触发)
    /// </summary>
    public static void RelayoutChildAndNotifyParent(Widget child, float oldWidth, float oldHeight)
    {
        var affects = AffectsByRelayout.Default;
        affects.Widget = child;
        affects.OldX = child.X;
        affects.OldY = child.Y;
        affects.OldW = oldWidth;
        affects.OldH = oldHeight;
        child.PerformLayout(child.AvailableSize);
        child.TryNotifyParentIfSizeChanged(oldWidth, oldHeight, affects);
    }
}
