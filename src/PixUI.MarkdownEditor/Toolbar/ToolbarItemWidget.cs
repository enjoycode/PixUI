namespace PixUI.Markdown;

/// <summary>
/// 工具栏项基类：经控制器共享编辑器的 FocusNode，点击工具栏项后焦点回到编辑区域；位置由工具栏布局时设置
/// </summary>
public abstract class ToolbarItemWidget : Widget, IFocusable
{
    private readonly MarkdownEditorController _controller;
    private Point _location;

    protected ToolbarItemWidget(MarkdownEditorController controller) => _controller = controller;

    public FocusNode FocusNode => _controller.Editor.FocusNode;

    protected override Point LayoutLocation => _location;

    /// <summary>
    /// 布局测量出的宽度，供工具栏做换行布局计算
    /// </summary>
    internal float ItemWidth => LayoutSize.Width;

    internal void SetItemLocation(float x, float y) => _location = new Point(x, y);
}