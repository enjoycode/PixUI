namespace PixUI.Markdown;

/// <summary>
/// Markdown 编辑器控制器：由调用方创建并注入 MarkdownEditor，集中提供命令集；
/// 工具栏通过控制器关联编辑器（执行命令、共享 FocusNode 使点击工具栏后编辑区恢复聚焦），
/// 工具栏是否创建及其布局由调用方决定
/// </summary>
public sealed class MarkdownEditorController : WidgetController<MarkdownEditor>
{
    private MarkdownCommandSet? _commands;

    /// <summary>
    /// 编辑区域（与基类 Widget 为同一实例）
    /// </summary>
    public MarkdownEditor Editor => Widget;

    /// <summary>
    /// 供工具栏绑定按钮的 Markdown 命令集（编辑器挂接后惰性创建）
    /// </summary>
    internal MarkdownCommandSet Commands => _commands ??= new MarkdownCommandSet(Widget);
}