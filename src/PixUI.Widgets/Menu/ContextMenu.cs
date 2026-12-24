using System;

namespace PixUI;

public static class ContextMenu
{
    /// <summary>
    /// 显示上下文菜单——弹出位置取窗口最后鼠标坐标
    /// </summary>
    public static void ShowContextMenu(this UIWindow? window, MenuItem[] menuItems)
    {
        var controller = new MenuController();
        controller.ShowContextMenu(menuItems, window ?? throw new InvalidOperationException(
            "ShowContextMenu requires a mounted anchor widget (Window is null)"));
    }
}