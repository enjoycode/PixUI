using System.Diagnostics;

namespace PixUI.Markdown;

/// <summary>
/// 剪贴板异步操作的统一包装：读剪贴板后回主线程（UIApplication.BeginInvoke）并重校验状态再落笔，
/// 失败静默吞掉并写调试日志；替代各处 async void 直写，避免编辑器/会话在 await 期间被销毁或切换后写回死状态
/// </summary>
internal static class MarkdownClipboard
{
    /// <summary>把文本写入剪贴板（fire-and-forget，异常仅记录调试日志）</summary>
    internal static void WriteText(string text)
    {
        _ = RunWriteAsync(text);
    }

    /// <summary>
    /// 读取剪贴板文本，成功后回到 UI 线程；回调前重新执行 isValid 校验，失效则丢弃
    /// </summary>
    internal static void ReadTextThen(Func<bool> isValid, Action<string> onText)
    {
        _ = RunReadAsync(isValid, onText);
    }

    private static async Task RunWriteAsync(string text)
    {
        try
        {
            await Clipboard.WriteText(text);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
        }
    }

    private static async Task RunReadAsync(Func<bool> isValid, Action<string> onText)
    {
        string? text;
        try
        {
            text = await Clipboard.ReadText();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            return;
        }

        if (string.IsNullOrEmpty(text)) return;
        var content = text;

        // 与 Clipboard 各实现一致，假定 UIApplication.Current 存在；异常统一落到 catch
        UIApplication.Current.BeginInvoke(() =>
        {
            try
            {
                if (isValid()) onText(content);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
        });
    }
}
