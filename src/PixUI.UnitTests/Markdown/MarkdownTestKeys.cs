using System;

namespace PixUI.UnitTests.Markdown;

/// <summary>
/// 测试工具：与编辑器快捷键判定一致的平台修饰键（macOS 为 Meta，其余为 Control）。
/// 编辑器的剪贴板/撤销重做（TryHandleClipboardKeys/TryHandleUndoRedo）与 CodeEditSession
/// 的快捷键处理均按所属窗口→app 的 IsMacOS() 选择修饰键；无头测试应用不覆写 IsMacOS，
/// 其基实现即静态 OperatingSystem.IsMacOS() 探测——测试环境无 Blazor 覆写面，语义等价。
/// </summary>
internal static class MarkdownTestKeys
{
    /// <summary>当前平台的修饰键（macOS=Meta，其余=Control）</summary>
    internal static Keys Modify => OperatingSystem.IsMacOS() ? Keys.Meta : Keys.Control;
}
