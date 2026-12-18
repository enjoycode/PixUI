namespace PixUI.Platform.Win;

internal class WinD3D12WindowContext : NativeWindowContext
{
    public WinD3D12WindowContext(NativeWindow nativeWindow, DisplayParams displayParams)
        : base(nativeWindow, displayParams)
    {
        InitContext();
    }

    private IDirect3DBackendContext _direct3DBackendContext;
    private IDirect3DSwapChain _swapChain;
    private IntPtr _fence;
    private IntPtr _fenceEvent;
    private ISurface? _onscreenSurface1;
    private ISurface? _onscreenSurface2;
    private ISurface? _offscreenSurface;
    private ICanvas? _onscreenCanvas1;
    private ICanvas? _onscreenCanvas2;
    private ICanvas? _offscreenCanvas;
    private int _bufferIndex = 0;
    private readonly ulong[] _fenceValues = [10000, 10000]; // use a high value to make it easier to track

    private const float GrowFactor = 1.1f; //放大系数:窗口放大超出当前Surface时,按此系数扩大Surface
    private const float ShrinkThreshold = 0.85f; //缩小阈值:跌破Surface的85%才收缩至精确值,否则保持
    private int _surfaceWidth; //当前实际Surface宽(物理像素),与swap chain缓冲保持一致
    private int _surfaceHeight; //当前实际Surface高(物理像素),与swap chain缓冲保持一致

    private void InitContext()
    {
        var win = (WinWindow)NativeWindow;

        //set size to window client rectangle
        WinApi.Win32GetClientRect(win.HWND, out var clientRect); //GetWindowRect ?
        Width = clientRect.right - clientRect.left;
        Height = clientRect.bottom - clientRect.top;

        //初始Surface尺寸与客户区一致,后续Resize按迟滞策略决定是否重建
        _surfaceWidth = Width;
        _surfaceHeight = Height;

        GrContext = Render.Backend.MakeGRContextDirect3D(out _direct3DBackendContext);

        // make the swap chain
        _swapChain = Render.Backend.MakeDirect3DSwapChain(win.HWND, _direct3DBackendContext, (uint)Width, (uint)Height);
        // create surfaces
        _onscreenSurface1 = CreateOnscreenSurface(0);
        _onscreenSurface2 = CreateOnscreenSurface(1);
        _onscreenCanvas1 = _onscreenSurface1!.Canvas;
        _onscreenCanvas2 = _onscreenSurface2!.Canvas;
        CreateOffscreenSurface();
        // create fence and event
        _bufferIndex = _swapChain.CurrentBufferIndex;
        _fence = Render.Backend.MakeDirect3DFence(_direct3DBackendContext, _fenceValues[_bufferIndex]);
        _fenceEvent = Render.Backend.MakeDirect3DFenceEvent();
    }

    private ISurface CreateOnscreenSurface(int index) => Render.Backend.MakeSurfaceForDirect3DWindow(GrContext!,
        _swapChain, index, _surfaceWidth, _surfaceHeight, DisplayParams.ColorSpace, DisplayParams.SurfaceProps)!;

    private void CreateOffscreenSurface()
    {
        var imageInfo = new ImageInfo
            { Width = _surfaceWidth, Height = _surfaceHeight, ColorType = ColorType.Rgba8888 };
        _offscreenSurface = Surface.Create(GrContext!, true, imageInfo);
        _offscreenCanvas = _offscreenSurface!.Canvas;
        //直接缩放一次OffscreenCanvas，后续就不用处理了
        _offscreenCanvas.Scale(NativeWindow.ScaleFactor, NativeWindow.ScaleFactor);
    }

    public override ICanvas GetOffScreenCanvas() => _offscreenCanvas!;

    public override ICanvas GetOnScreenCanvas()
    {
        // Update the frame index
        var currentFenceValue = _fenceValues[_bufferIndex];
        _bufferIndex = _swapChain.CurrentBufferIndex;

        // If the last frame for this buffer index is not done, wait until it is ready.
        Render.Backend.WaitDirect3DFenceEvent(_fence, _fenceEvent, _fenceValues[_bufferIndex]);

        // Set the fence value for the next frame.
        _fenceValues[_bufferIndex] = currentFenceValue + 1;
        return _bufferIndex == 0 ? _onscreenCanvas1! : _onscreenCanvas2!;
    }

    public override void Resize(int width, int height)
    {
        if (width <= 0 || height <= 0) return; //最小化等场景客户区尺寸为0,忽略

        //无论是否重建Surface,都记录窗口客户区尺寸(布局/命中测试依赖)
        Width = width;
        Height = height;

        //逐轴独立迟滞判定,两轴目标合成一次重建(ResizeBuffers须同时改两轴)
        var newSurfaceWidth = ResolveAxisSurfaceSize(width, _surfaceWidth);
        var newSurfaceHeight = ResolveAxisSurfaceSize(height, _surfaceHeight);
        if (newSurfaceWidth == _surfaceWidth && newSurfaceHeight == _surfaceHeight) return; //均在迟滞带内,忽略

        Log.Debug($"WindowContext.Resize: client=({width},{height}) surface=({_surfaceWidth},{_surfaceHeight}) " +
                  $"-> ({newSurfaceWidth},{newSurfaceHeight})");

        RebuildSurfaces(newSurfaceWidth, newSurfaceHeight);
    }

    /// <summary>
    /// 单轴迟滞判定:超出当前Surface值时按系数扩大;跌破阈值时收缩至精确值;否则保持当前值
    /// </summary>
    private static int ResolveAxisSurfaceSize(int windowSize, int surfaceSize) =>
        windowSize > surfaceSize ? (int)Math.Ceiling(windowSize * GrowFactor)
        : windowSize < surfaceSize * ShrinkThreshold ? windowSize
        : surfaceSize;

    private void RebuildSurfaces(int surfaceWidth, int surfaceHeight)
    {
        _surfaceWidth = surfaceWidth;
        _surfaceHeight = surfaceHeight;

        // Clean up any outstanding resources in command lists
        GrContext!.Flush(true, true);

        // release the previous surface and back buffer resources
        // let present complete
        Render.Backend.WaitDirect3DFenceEvent(_fence, _fenceEvent, _fenceValues[0]);
        _onscreenSurface1?.Dispose();
        _swapChain.ReleaseBuffer(0);
        Render.Backend.WaitDirect3DFenceEvent(_fence, _fenceEvent, _fenceValues[1]);
        _onscreenSurface2?.Dispose();
        _swapChain.ReleaseBuffer(1);

        _offscreenSurface?.Dispose();

        //GrContext.PurgeResources(); //TODO:?

        // resize swap chain buffers and recreate surfaces
        _swapChain.ResizeBuffers((uint)surfaceWidth, (uint)surfaceHeight);
        _onscreenSurface1 = CreateOnscreenSurface(0);
        _onscreenSurface2 = CreateOnscreenSurface(1);
        _onscreenCanvas1 = _onscreenSurface1!.Canvas;
        _onscreenCanvas2 = _onscreenSurface2!.Canvas;
        CreateOffscreenSurface();
    }

    public override void SwapBuffers()
    {
        //Console.WriteLine($"SwapBuffer to: {_backBufferIndex}");
        var surface = _bufferIndex == 1 ? _onscreenSurface2 : _onscreenSurface1;
        _swapChain.SwapBuffer(GrContext!, _direct3DBackendContext, surface!, _fence, _fenceValues[_bufferIndex]);
    }
}