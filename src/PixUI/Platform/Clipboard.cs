using System.Diagnostics;

namespace PixUI;

public interface IPlatformClipboard
{
    /// <param name="owner">请求方窗口（Win 平台经其取 HWND；其余平台可忽略）</param>
    ValueTask<string?> ReadText(UIWindow? owner);

    ValueTask WriteText(UIWindow? owner, string text);
}

/// <summary>
/// 剪贴板展示入口——UIWindow 接收者；widget 调用点经 Widget.Window（未挂载为 null）。
/// 窗口为 null/未挂接时优雅跳过（Write 丢弃、Read 返回 null）。
/// </summary>
public static class ClipboardExtensions
{
    #region ====UIWindow? 接收者（显式窗口）====

    public static ValueTask ClipboardWriteText(this UIWindow? window, string text)
    {
        if (window?.App is { } app && app.ClipboardProvider is { } provider)
            return provider.WriteText(window, text);
        Debug.WriteLine("ClipboardWriteText skipped: no owner window");
        return ValueTask.CompletedTask;
    }

    public static ValueTask<string?> ClipboardReadText(this UIWindow? window)
    {
        if (window?.App is { } app && app.ClipboardProvider is { } provider)
            return provider.ReadText(window);
        Debug.WriteLine("ClipboardReadText skipped: no owner window");
        return new ValueTask<string?>((string?)null);
    }

    #endregion
}
