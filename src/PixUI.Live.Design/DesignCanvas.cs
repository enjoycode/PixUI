namespace PixUI.Live.Design;

public sealed class DesignCanvas : View, ILiveContext
{
    public DesignCanvas(DesignController controller)
    {
        _designController = controller;
        _designController.DesignCanvas = this;

        Child = new Container
        {
            FillColor = new Color(0xFFA2A2A2),
            Padding = EdgeInsets.All(10),
            Child = new Card
            {
                Elevation = 10,
                Child = new Transform(Matrix4.CreateIdentity())
                {
                    Child = new DesignElement(controller, string.Empty)
                }
            }
        };
    }

    private readonly DesignController _designController;

    LiveState? ILiveContext.FindState(string name) => _designController.FindState(name);

    UIWindow? ILiveContext.Window => Window;

    protected internal override void BeforePaint(ICanvas canvas, bool onlyTransform = false,
        IDirtyArea? dirtyArea = null)
    {
        canvas.Save();
        canvas.Translate(X, Y);
        //注意忽略onlyTransform参数始终clip
        canvas.ClipRect(Rect.FromLTWH(0, 0, W, H), ClipOp.Intersect, false);
    }

    protected internal override void AfterPaint(ICanvas canvas)
    {
        canvas.Restore();
    }
}