namespace PixUI.Markdown;

/// <summary>
/// Markdown 编辑器控制器：由调用方创建并注入 MarkdownEditor，集中提供命令集；
/// 工具栏通过控制器关联编辑器（执行命令、共享 FocusNode 使点击工具栏后编辑区恢复聚焦），
/// 工具栏是否创建及其布局由调用方决定
/// </summary>
public sealed class MarkdownEditorController : WidgetController<MarkdownEditor>
{
    private MarkdownCommandSet? _commands;
    private int _codeBlockMaxVisibleLines = DefaultMaxVisibleLines;

    /// <summary>代码块编辑区可见行数上限的默认值</summary>
    public const int DefaultMaxVisibleLines = 15;

    /// <summary>
    /// 编辑区域（与基类 Widget 为同一实例）
    /// </summary>
    public MarkdownEditor Editor => Widget;

    /// <summary>
    /// 代码块编辑区最大可见行数：高度随代码行数增长，到该值封顶（行数不足时按实际行数），
    /// 最少 1 行；小于 1 的取值夹紧为 1。编辑器已挂接时修改立即触发重排。
    /// </summary>
    public int CodeBlockMaxVisibleLines
    {
        get => _codeBlockMaxVisibleLines;
        set
        {
            var clamped = Math.Max(1, value);
            if (clamped == _codeBlockMaxVisibleLines) return;
            _codeBlockMaxVisibleLines = clamped;
            InvalidateEditorLayout();
        }
    }

    /// <summary>
    /// 供工具栏绑定按钮的 Markdown 命令集（编辑器挂接后惰性创建）
    /// </summary>
    internal MarkdownCommandSet Commands => _commands ??= new MarkdownCommandSet(Widget);

    private void InvalidateEditorLayout()
    {
        if (Widget is not { } editor) return;
        editor.Relayout();
        editor.Repaint();
        editor.RepaintSelectionOverlay();
    }
}