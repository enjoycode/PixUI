namespace PixUI.Markdown;

/// <summary>
/// 编辑器顶部工具栏：由 ToolbarButton 与 ToolbarSeparator 组合而成，按钮绑定控制器提供的 MarkdownCommand；
/// 工具栏项共享编辑器的 FocusNode，点击后编辑区域恢复聚焦；是否创建工具栏及其布局由调用方决定
/// </summary>
public sealed class MarkdownEditorToolbar : MultiChildWidget<ToolbarItemWidget>, IFocusable
{
    private const float HorizontalPadding = 8;
    private const float VerticalPadding = 4;
    private const float ButtonSpacing = 4;

    private readonly MarkdownEditorController _controller;

    public MarkdownEditorToolbar(MarkdownEditorController controller)
    {
        _controller = controller;
        var commands = controller.Commands;
        Children.Add(new ToolbarHeadingDropDown(controller));
        Children.Add(new ToolbarSeparator(controller));
        Children.Add(new ToolbarButton(controller, commands.ToggleBold, "B", FontWeight.Bold, FontSlant.Upright));
        Children.Add(new ToolbarButton(controller, commands.ToggleItalic, "I", FontWeight.Normal, FontSlant.Italic));
        Children.Add(new ToolbarButton(controller, commands.ToggleStrikethrough, "S", strikeThrough: true));
        Children.Add(new ToolbarSeparator(controller));
        Children.Add(new ToolbarButton(controller, commands.InsertTable, ToolbarVectorIcon.Table));
        Children.Add(new ToolbarButton(controller, commands.InsertCodeBlock, ToolbarVectorIcon.Code));
        Children.Add(new ToolbarButton(controller, commands.InsertTaskList, ToolbarVectorIcon.Checklist));
        Children.Add(new ToolbarButton(controller, commands.InsertParagraph, "\u00B6"));
    }

    public FocusNode FocusNode => _controller.Editor.FocusNode;

    public override bool IsOpaque => true;

    protected override void OnLayout(Size maxSize)
    {
        var x = HorizontalPadding;
        var y = VerticalPadding;
        var rowHeight = ToolbarButton.ButtonSize;
        var maxX = Math.Max(HorizontalPadding, maxSize.Width - HorizontalPadding);

        foreach (var child in Children)
        {
            child.PerformLayout(float.PositiveInfinity, rowHeight);
            var width = child.ItemWidth;
            if (x > HorizontalPadding && x + width > maxX)
            {
                x = HorizontalPadding;
                y += rowHeight + ButtonSpacing;
            }

            child.SetItemLocation(x, y);
            x += width + ButtonSpacing;
        }

        SetLayoutSize(maxSize.Width, y + rowHeight + VerticalPadding);
    }

    public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
    {
        if (W <= 0 || H <= 0 || canvas.IsClipEmpty) return;

        canvas.DrawRect(Rect.FromLTWH(0, 0, W, H), global::PixUI.Paint.Shared(MarkdownPalette.ToolbarBackground));
        canvas.DrawLine(0, H, W, H, global::PixUI.Paint.Shared(MarkdownPalette.ToolbarDivider));
        PaintChildren(canvas, area);
    }

    protected override void DisposeInternal()
    {
        foreach (var child in Children)
            child.Dispose();
        base.DisposeInternal();
    }
}