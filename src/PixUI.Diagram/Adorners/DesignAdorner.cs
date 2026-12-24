namespace PixUI.Diagram;

public class DesignAdorner
{
    public DiagramItem Target { get; }

    protected DesignAdorners Owner { get; }

    public DesignAdorner(DesignAdorners owner, DiagramItem target)
    {
        Owner = owner;
        Target = target;
    }

    /// <summary>
    /// 属主画布所在窗口的光标服务；未挂载时为 null
    /// </summary>
    protected IPlatformCursors? AdornerCursors => Owner.Target.Window?.Cursors;

    /// <summary>
    /// Point已转为控件坐标系
    /// </summary>
    protected internal virtual bool HitTest(Point pt, ref Cursor? cursor) => false;

    /// <summary>
    /// 注意：坐标系已转为目标DiagramItem的坐标系
    /// </summary>
    protected internal virtual void OnRender(ICanvas canvas) { }

    protected internal virtual void OnMouseDown(PointerEvent e) { }

    /// <summary>
    /// 注意：此时MouseButton 肯定== Left
    /// </summary>
    protected internal virtual void OnMouseMove(PointerEvent e) { } //TODO: rename to OnDragging
}