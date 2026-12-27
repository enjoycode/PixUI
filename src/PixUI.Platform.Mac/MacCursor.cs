namespace PixUI.Platform.Mac;

internal sealed class MacCursor : Cursor
{
    internal readonly NSCursor NSCursor;

    public MacCursor(NSCursor nsCursor)
    {
        NSCursor = nsCursor;
    }
}

internal sealed class MacCursors : IPlatformCursors
{
    private Cursor? _arrow;
    private Cursor? _hand;
    private Cursor? _move;
    private Cursor? _ibeam;
    private Cursor? _resizeLR;
    private Cursor? _resizeUD;
    private Cursor? _resizeBottomRight;

    public Cursor Arrow
    {
        get
        {
            _arrow ??= new MacCursor(NSCursor.ArrowCursor);
            return _arrow;
        }
    }

    public Cursor Hand
    {
        get
        {
            _hand ??= new MacCursor(NSCursor.PointingHandCursor);
            return _hand;
        }
    }

    public Cursor Move
    {
        get
        {
            _move ??= new MacCursor(NSCursor.OpenHandCursor);
            return _move;
        }
    }

    public Cursor IBeam
    {
        get
        {
            _ibeam ??= new MacCursor(NSCursor.IBeamCursor);
            return _ibeam;
        }
    }

    public Cursor ResizeLR
    {
        get
        {
            _resizeLR ??= new MacCursor(NSCursor.ResizeLeftRightCursor);
            return _resizeLR;
        }
    }

    public Cursor ResizeUD
    {
        get
        {
            _resizeUD ??= new MacCursor(NSCursor.ResizeUpDownCursor);
            return _resizeUD;
        }
    }

    public Cursor ResizeBottomRight
    {
        get
        {
            _resizeBottomRight ??= OperatingSystem.IsMacOSVersionAtLeast(15)
                ? new MacCursor(NSCursor.GetFrameResizeCursor(
                    NSCursorFrameResizePosition.BottomRight,
                    NSCursorFrameResizeDirections.All))
                : ResizeLR;
            return _resizeBottomRight;
        }
    }

    public void SetCursor(Cursor cursor)
    {
        ((MacCursor)cursor).NSCursor.Set();
    }
}