using System.Diagnostics;

namespace PixUI;

public interface IPlatformClipboard
{
    /// <summary>读取剪贴板文本，不可用时返回 null。仅限 UI 线程调用。</summary>
    ValueTask<string?> ReadText();

    /// <summary>写入文本；空/NULL 视为清空剪贴板。仅限 UI 线程调用。</summary>
    ValueTask WriteText(string text);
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
            return provider.WriteText(text);
        Debug.WriteLine("ClipboardWriteText skipped: no owner window");
        return ValueTask.CompletedTask;
    }

    public static ValueTask<string?> ClipboardReadText(this UIWindow? window)
    {
        if (window?.App is { } app && app.ClipboardProvider is { } provider)
            return provider.ReadText();
        Debug.WriteLine("ClipboardReadText skipped: no owner window");
        return new ValueTask<string?>((string?)null);
    }

    #endregion
}
