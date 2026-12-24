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
/// 扩展属性直接暴露 IPlatformClipboard：接口演进不再需要同步这里的转发方法；
/// 窗口为 null/未挂接时落到空实现兜底（Write 丢弃、Read 返回 null）。
/// </summary>
public static class ClipboardExtensions
{
    #region ====UIWindow? 接收者（显式窗口）====

    extension(UIWindow? window)
    {
        /// <summary>
        /// 经所属窗口→app 路由的剪贴板服务；未挂载时为空实现兜底。
        /// 注意：实例成员优先于扩展成员——若将来 UIWindow 新增实例 Clipboard 成员，会静默遮蔽此扩展属性。
        /// </summary>
        public IPlatformClipboard Clipboard =>
            window?.App is { } app && app.ClipboardProvider is { } provider
                ? provider
                : NoOpClipboard.Instance;
    }

    #endregion
}

/// <summary>
/// 空剪贴板：保持窗口未挂载时的优雅跳过语义（Write 丢弃、Read 返回 null）。
/// </summary>
internal sealed class NoOpClipboard : IPlatformClipboard
{
    internal static readonly NoOpClipboard Instance = new();

    private NoOpClipboard() { }

    public ValueTask<string?> ReadText()
    {
        Debug.WriteLine("Clipboard read skipped: no owner window");
        return new ValueTask<string?>((string?)null);
    }

    public ValueTask WriteText(string text)
    {
        Debug.WriteLine("Clipboard write skipped: no owner window");
        return ValueTask.CompletedTask;
    }
}