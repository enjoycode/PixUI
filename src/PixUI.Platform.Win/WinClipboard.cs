using System.Runtime.InteropServices;

namespace PixUI.Platform.Win;

/// <summary>
/// Win 剪贴板：纯 Win32 即时模式文本读写（CF_UNICODETEXT）。
/// OpenClipboard 传 IntPtr.Zero——不绑定任何窗口 HWND（无延迟渲染/无变更监听/无所有权跟踪需求），
/// 与其余平台的应用级 provider 形态一致。仅限 UI 线程调用。
/// </summary>
internal sealed class WinClipboard : IPlatformClipboard
{
    private const int OpenRetryCount = 10; // 剪贴板可能被其他进程瞬时占用
    private const int OpenRetryDelayMs = 100;

    public async ValueTask<string?> ReadText()
    {
        if (!await TryOpenClipboardAsync())
        {
            Log.Warn("Cannot open clipboard");
            return null;
        }

        try
        {
            // hMem 归剪贴板所有，切勿 GlobalFree
            var hMem = WinApi.Win32GetClipboardData((uint)ClipboardFormats.CF_UNICODETEXT);
            if (hMem == IntPtr.Zero)
                return null;

            var src = WinApi.Win32GlobalLock(hMem);
            if (src == IntPtr.Zero)
                return null;
            try
            {
                return Marshal.PtrToStringUni(src);
            }
            finally
            {
                WinApi.Win32GlobalUnlock(hMem);
            }
        }
        finally
        {
            WinApi.Win32CloseClipboard();
        }
    }

    public async ValueTask WriteText(string text)
    {
        if (!await TryOpenClipboardAsync())
        {
            Log.Warn("Cannot open clipboard");
            return;
        }

        try
        {
            WinApi.Win32EmptyClipboard(); // 必需：清空旧内容并确立所有权，才能 SetClipboardData

            if (string.IsNullOrEmpty(text))
                return; // 空文本 = 清空剪贴板（与 OLE 剪贴板 SetDataAsync(null)==Clear 语义一致）

            unsafe
            {
                fixed (char* src = text)
                {
                    var srcSpan = new Span<byte>(src, text.Length * 2);
                    var hMem = WinApi.CopyToMoveableMemory(srcSpan, true);
                    if (WinApi.Win32SetClipboardData((uint)ClipboardFormats.CF_UNICODETEXT, hMem) == IntPtr.Zero)
                    {
                        // 失败时内存仍归应用所有，必须手动释放；成功则所有权移交剪贴板，不得释放
                        WinApi.Win32GlobalFree(hMem);
                        Log.Warn("SetClipboardData failed");
                    }
                }
            }
        }
        finally
        {
            WinApi.Win32CloseClipboard();
        }
    }

    /// <summary>他进程占用剪贴板时 OpenClipboard 会失败,重试（10×100ms）。</summary>
    private static async ValueTask<bool> TryOpenClipboardAsync()
    {
        for (var i = 0; i < OpenRetryCount; i++)
        {
            if (WinApi.Win32OpenClipboard(IntPtr.Zero))
                return true;
            if (i < OpenRetryCount - 1)
                await Task.Delay(OpenRetryDelayMs);
        }
        return false;
    }
}