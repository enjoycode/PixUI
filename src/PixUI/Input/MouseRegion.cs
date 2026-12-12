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

    /// <summary>
    /// Tooltip content for this entire mouse region.
    /// </summary>
    public Widget? ToolTip { get; set; }

    /// <summary>
    /// Optional delay override for <see cref="ToolTip"/>.
    /// </summary>
    public TimeSpan? ToolTipShowDelay
    {
        get;
        set
        {
            if (value is { } delay && delay < TimeSpan.Zero)
                throw new ArgumentOutOfRangeException(nameof(value));
            field = value;
        }
    }

    /// <summary>
    /// Resolves a tooltip candidate from a point in this mouse region's local coordinates.
    /// When set, this takes precedence over <see cref="ToolTip"/>.
    /// </summary>
    public Func<Point, ToolTipCandidate?>? ToolTipProvider { get; set; }

    public event Action<PointerEvent>? PointerDown;
    public event Action<PointerEvent>? PointerUp;
    public event Action<PointerEvent>? PointerMove;
    public event Action<PointerEvent>? PointerTap;
    public event Action<bool>? HoverChanged;
    internal event Action? OwnerUnmounted;

    public MouseRegion(Func<Cursor>? cursor = null, bool opaque = true)
    {
        Cursor = cursor;
        Opaque = opaque;
    }

    internal void RaisePointerMove(PointerEvent theEvent) => PointerMove?.Invoke(theEvent);

    internal void RaisePointerDown(PointerEvent theEvent) => PointerDown?.Invoke(theEvent);

    internal void RaisePointerUp(PointerEvent theEvent) => PointerUp?.Invoke(theEvent);

    internal void RaisePointerTap(PointerEvent theEvent) => PointerTap?.Invoke(theEvent);

    internal void RaiseHoverChanged(bool hover)
    {
        if (Cursor != null)
            PixUI.Cursor.Current = hover ? Cursor() : Cursors.Arrow;
        HoverChanged?.Invoke(hover);
    }

    internal ToolTipCandidate? GetToolTipCandidate(Point localPosition)
    {
        if (ToolTipProvider != null)
            return ToolTipProvider(localPosition);

        return ToolTip == null ? null : new ToolTipCandidate(ToolTip, ToolTip, showDelay: ToolTipShowDelay);
    }

    internal void RaiseOwnerUnmounted() => OwnerUnmounted?.Invoke();

    internal void RestoreHoverCursor()
    {
        if (Cursor != null)
            PixUI.Cursor.Current = Cursor();
    }
}