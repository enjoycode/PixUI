namespace PixUI.Markdown;

internal sealed class MarkdownEditorDecorator : FlowDecorator<MarkdownEditor>
{
    internal MarkdownEditorDecorator(MarkdownEditor editor) : base(editor, false) { }

    protected override void PaintCore(ICanvas canvas)
    {
        var bounds = Target.LayoutBounds;
        canvas.ClipRect(Rect.FromLTWH(0, 0, bounds.Width, bounds.Height), ClipOp.Intersect, false);
        // 叠加层按内容坐标绘制，先平移视口滚动偏移（裁剪仍按视口坐标）
        canvas.Translate(0, -Target.ScrollOffsetY);
        Target.SelectionManager.PaintOverlay(canvas);
    }
}