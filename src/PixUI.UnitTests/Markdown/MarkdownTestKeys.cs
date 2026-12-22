namespace PixUI.UnitTests.Markdown;

/// <summary>
/// 测试工具：与编辑器快捷键判定一致的平台修饰键（macOS 为 Meta，其余为 Control）。
/// 编辑器的剪贴板/撤销重做（TryHandleClipboardKeys/TryHandleUndoRedo）与 CodeEditSession
/// 的快捷键处理均按 UIApplication.Current.IsMacOS() 选择修饰键；
/// 测试若硬编码 Keys.Control，在 macOS 上键事件会被忽略。
/// </summary>
internal static class MarkdownTestKeys
{
    /// <summary>当前平台的修饰键（macOS=Meta，其余=Control）</summary>
    internal static Keys Modify => UIApplication.Current.IsMacOS() ? Keys.Meta : Keys.Control;
}
