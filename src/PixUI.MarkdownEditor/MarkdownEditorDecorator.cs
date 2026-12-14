namespace PixUI.Markdown;

internal sealed class MarkdownEditorDecorator : FlowDecorator<MarkdownEditor>
{
    internal MarkdownEditorDecorator(MarkdownEditor editor) : base(editor, false) { }

    protected override void PaintCore(ICanvas canvas)
    {
        var bounds = Target.LayoutBounds;
        canvas.ClipRect(Rect.FromLTWH(0, 0, bounds.Width, bounds.Height), ClipOp.Intersect, false);
        Target.SelectionManager.PaintOverlay(canvas);
    }
}
