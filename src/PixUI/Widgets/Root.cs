namespace PixUI;

/// <summary>
/// 每个窗体的根节点
/// </summary>
public sealed class Root : SingleChildWidget, IRootWidget
{
    /// <summary>本根节点所属窗口（IRootWidget.Owner 的直接实现）</summary>
    public UIWindow Owner { get; }

    internal Root(UIWindow window, Widget child)
    {
        Owner = window;
        IsMounted = false; //set to true on FirstShow
        Child = child;
    }

    /// <summary>
    /// 在首秀前设置
    /// </summary>
    public void Mount()
    {
        if (IsMounted) return;

        IsMounted = true;
        var visitor = new MountChildrenVisitor();
        VisitChildren(ref visitor);
    }

    protected override void OnLayout(Size maxSize)
    {
        SetLayoutLocation(0, 0);
        SetLayoutSize(Owner.Width, Owner.Height);
        Child!.PerformLayout(new(Owner.Width, Owner.Height));
    }

    protected internal override void OnChildSizeChanged(Widget child, float dx, float dy, AffectsByRelayout affects)
    {
        //do nothing
    }

    protected override void DisposeInternal()
    {
        Owner.ToolTipService.Dispose();
        base.DisposeInternal();
    }

    public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
    {
        canvas.Clear(Owner.BackgroundColor);
        base.OnPaint(canvas, area);
    }
}