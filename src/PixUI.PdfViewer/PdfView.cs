namespace PixUI.PdfViewer;

public sealed class PdfView : Widget
{
    public PdfView(PdfViewController controller)
    {
        _controller = controller;
        _controller.InitView(this);
    }

    private readonly PdfViewController _controller;

    protected override void OnLayout(Size maxSize)
    {
        SetLayoutSize(maxSize.Width, maxSize.Height);
    }

    protected override void BeforePaint(ICanvas canvas, bool onlyTransform = false, IDirtyArea? dirtyArea = null)
    {
        canvas.Translate(X, Y);
        if (!onlyTransform)
        {
            canvas.Save();
            canvas.ClipRect(Rect.FromLTWH(0, 0, W, H), ClipOp.Intersect, false);
        }
    }

    protected override void AfterPaint(ICanvas canvas)
    {
        canvas.Restore();
        canvas.Translate(-X, -Y);
    }

    public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
    {
        //TODO: 待完成，目前仅测试
        if (!_controller.TryGetRenderedPage(0, out var page))
            return;

        var windowRatio = Window!.ScaleFactor; //OnPaint 隐含已挂载
        var pageWidth = page.Width / windowRatio;
        var pageHeight = page.Height / windowRatio;
        canvas.DrawRect(Rect.FromLTWH(0, 0, pageWidth, pageHeight),
            PixUI.Paint.Shared(Colors.Red, PaintStyle.Stroke, 1));
        canvas.DrawImage(page, Rect.FromLTWH(0, 0, pageWidth, pageHeight));
    }
}