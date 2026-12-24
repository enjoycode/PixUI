namespace PixUI;

/// <summary>
/// 实现此接口的Widget接收处理Mouse事件
/// </summary>
public interface IMouseRegion
{
    public MouseRegion MouseRegion { get; }
}

public interface IDraggable : IMouseRegion, IDataTransferItem
{
    bool AllowDrag();

    void OnDragStart(DragEvent dragEvent);

    void OnDragEnd(DragEvent dragEvent);
}

public interface IDroppable : IMouseRegion
{
    bool AllowDrop(DragEvent dragEvent);

    void OnDragOver(DragEvent dragEvent, Point local);

    void OnDragLeave(DragEvent dragEvent);

    void OnDrop(DragEvent dragEvent, Point local);
}

/// <summary>
/// Resolves tooltip candidates for points within a mouse-region widget.
/// </summary>
public interface ITooltipProvider : IMouseRegion
{
    /// <summary>
    /// Returns the tooltip candidate at a point in the owning widget's local coordinates.
    /// </summary>
    ToolTipCandidate? GetToolTipCandidate(Point localPosition);
}

public sealed class MouseRegion
{
    /// <summary>
    /// Hover时的Cursor
    /// </summary>
    public readonly Func<Cursor>? Cursor;

    /// <summary>
    /// false会继续检测子级嵌套的MouseRegion
    /// </summary>
    public bool Opaque { get; set; }

    public event Action<PointerEvent>? PointerDown;
    public event Action<PointerEvent>? PointerUp;
    public event Action<PointerEvent>? PointerMove;
    public event Action<PointerEvent>? PointerTap;

    /// <summary>
    /// 平台原生点击次数>=2(左键)时激发,即双击的第二次按下
    /// </summary>
    public event Action<PointerEvent>? PointerDoubleClick;

    public event Action<bool>? HoverChanged;

    public MouseRegion(Func<Cursor>? cursor = null, bool opaque = true)
    {
        Cursor = cursor;
        Opaque = opaque;
    }

    internal void RaisePointerMove(PointerEvent theEvent) => PointerMove?.Invoke(theEvent);

    internal void RaisePointerDown(PointerEvent theEvent) => PointerDown?.Invoke(theEvent);

    internal void RaisePointerUp(PointerEvent theEvent) => PointerUp?.Invoke(theEvent);

    internal void RaisePointerTap(PointerEvent theEvent) => PointerTap?.Invoke(theEvent);

    internal void RaisePointerDoubleClick(PointerEvent theEvent) => PointerDoubleClick?.Invoke(theEvent);
    
    internal void RaiseHoverChanged(Widget? owner, bool hover)
    {
        if (Cursor != null && owner?.Window?.Cursors is { } cursors)
            cursors.SetCursor(hover ? Cursor() : cursors.Arrow);
        HoverChanged?.Invoke(hover);
    }

    internal void RestoreHoverCursor(Widget? owner)
    {
        if (Cursor != null && owner?.Window?.Cursors is { } cursors)
            cursors.SetCursor(Cursor());
    }
}