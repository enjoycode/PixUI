using System.Diagnostics;

namespace PixUI.Markdown;

/// <summary>
/// 剪贴板异步操作的统一包装：读剪贴板后经所属窗口的应用回UI线程（调用方传入经部件窗口解析的
/// UIWindow；无窗口时读写优雅跳过、投递内联兜底）并重校验状态再落笔，失败静默吞掉并写调试日志；
/// 替代各处 async void 直写，避免编辑器/会话在 await 期间被销毁或切换后写回死状态
/// </summary>
internal static class MarkdownClipboard
{
    /// <summary>把文本写入剪贴板（fire-and-forget，异常仅记录调试日志）</summary>
    internal static void WriteText(UIWindow? win, string text)
    {
        _ = RunWriteAsync(win, text);
    }

    /// <summary>
    /// 读取剪贴板文本，成功后经 win.App.BeginInvoke 回UI线程；回调前重新执行 isValid 校验，失效则丢弃
    /// </summary>
    /// <param name="win">UI线程调用点解析的所属窗口；为 null 时读写优雅跳过</param>
    internal static void ReadTextThen(UIWindow? win, Func<bool> isValid, Action<string> onText)
    {
        _ = RunReadAsync(win, isValid, onText);
    }

    private static async Task RunWriteAsync(UIWindow? win, string text)
    {
        try
        {
            await win.Clipboard.WriteText(text);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
        }
    }

    private static async Task RunReadAsync(UIWindow? win, Func<bool> isValid, Action<string> onText)
    {
        string? text;
        try
        {
            text = await win.Clipboard.ReadText();
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
            return;
        }

        if (string.IsNullOrEmpty(text)) return;
        var content = text;

        void Deliver()
        {
            try
            {
                if (isValid()) onText(content);
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
            }
        }

        //经所属窗口→app反向引用路由：无头应用同线程内联/跨线程入队，平台应用经各自UI机制编组；
        //不采用ambient SynchronizationContext——测试宿主(如NUnit)会注入自有上下文，裸无头又无ambient，
        //均不能作为UI路由依据
        var app = win?.App;
        if (app is not null)
            app.BeginInvoke(Deliver);
        else
            Deliver();
    }
}