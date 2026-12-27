using System.Runtime.Versioning;
using Microsoft.JSInterop;

namespace PixUI.Platform.Blazor;

public sealed class BlazorCursor : Cursor
{
    internal BlazorCursor(string name)
    {
        Name = name;
    }

    internal readonly string Name;
}

[SupportedOSPlatform("browser")]
public sealed class WebCursors : IPlatformCursors
{
    private static readonly BlazorCursor WArrow = new("auto");
    private static readonly BlazorCursor WHand = new("pointer");
    private static readonly BlazorCursor WMove = new("move");
    private static readonly BlazorCursor WIbeam = new("text");
    private static readonly BlazorCursor WResizeLR = new("ew-resize");
    private static readonly BlazorCursor WResizeUD = new("ns-resize");
    private static readonly BlazorCursor WResizeBottomRight = new("nwse-resize");

    public Cursor Arrow => WArrow;
    public Cursor Hand => WHand;
    public Cursor Move => WMove;
    public Cursor IBeam => WIbeam;
    public Cursor ResizeLR => WResizeLR;
    public Cursor ResizeUD => WResizeUD;

    public Cursor ResizeBottomRight => WResizeBottomRight;

    public void SetCursor(Cursor cursor) => WebBrowser.SetCursor(((BlazorCursor)cursor).Name);
}