namespace PixUI.Markdown;

/// <summary>
/// 工具栏两组按钮之间的竖线分隔符
/// </summary>
internal sealed class ToolbarSeparator : ToolbarItemWidget
{
    private const float SeparatorSpacing = 8;
    private const float SeparatorWidth = 1;
    private const float LineIndent = 6;

    internal ToolbarSeparator(MarkdownEditorController controller) : base(controller) { }

    protected override void OnLayout(Size maxSize) =>
        SetLayoutSize(SeparatorSpacing * 2 + SeparatorWidth, ToolbarButton.ButtonSize);

    public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
    {
        if (W <= 0 || H <= 0 || canvas.IsClipEmpty) return;

        var x = W / 2;
        canvas.DrawLine(x, LineIndent, x, H - LineIndent,
            global::PixUI.Paint.Shared(MarkdownPalette.ToolbarDivider, PaintStyle.Stroke));
    }
}