using CoreAnimation;
using Metal;

namespace PixUI.Platform.Mac;

public abstract class MetalWindowContext : NativeWindowContext
{
    private bool _valid;
    protected IMTLDevice? Device;
    private IMTLCommandQueue? _queue;
    protected CAMetalLayer? MetalLayer;
    private ICAMetalDrawable? _drawableHandler;
    private ICanvas? _onscreenCanvas;
    protected ICanvas? OffscreenCanvas;

    private const float GrowFactor = 1.1f; //放大系数:窗口放大超出当前Surface时,按此系数扩大Surface
    private const float ShrinkThreshold = 0.85f; //缩小阈值:跌破Surface的85%才收缩至精确值,否则保持
    private int _surfaceWidth; //当前实际Offscreen Surface宽(物理像素)
    private int _surfaceHeight; //当前实际Offscreen Surface高(物理像素)

    //TODO: Metal sdk >= 230, MTLBinaryArchive

    protected MetalWindowContext(NativeWindow nativeWindow, DisplayParams displayParams)
        : base(nativeWindow, displayParams) { }

    /// <summary>
    /// This should be called by subclass constructor. It is also called when window/display
    /// parameters change. This will in turn call onInitializeContext().
    /// </summary>
    protected void InitializeContext()
    {
        Device = MTLDevice.SystemDefault;
        _queue = Device!.CreateCommandQueue();
        if (DisplayParams.MSAASampleCount > 1)
        {
            //TODO:
        }

        SampleCount = DisplayParams.MSAASampleCount;
        StencilBits = 8;
        _valid = OnInitializeContext();

        GrContext = Render.Backend.MakeGRContextMetal(Device.Handle, _queue!.Handle);
    }

    protected abstract bool OnInitializeContext();

    /// <summary>
    /// This should be called by subclass destructor. It is also called when window/display
    /// parameters change prior to initializing a new Metal context. This will in turn call
    /// onDestroyContext().
    /// </summary>
    protected abstract void OnDestroyContext();

    public override ICanvas GetOnScreenCanvas()
    {
        var currentDrawable = MetalLayer!.NextDrawable();
        var texture = currentDrawable!.Texture;
        var surface = Render.Backend.MakeSurfaceForMetalWindow(GrContext!, texture.Handle,
            Width, Height, SampleCount,
            DisplayParams.ColorSpace, DisplayParams.SurfaceProps);
        //Texture包装器持有原生MTLTexture引用,须立即释放:
        //否则它会钉住drawable的IOSurface,窗口每次改变尺寸都累积一份全尺寸显存且永不释放
        texture.Dispose();

        _drawableHandler = currentDrawable;
        _onscreenCanvas = surface!.Canvas;
        return _onscreenCanvas;
    }

    public override ICanvas GetOffScreenCanvas()
    {
        if (OffscreenCanvas != null) return OffscreenCanvas;

        var imageInfo = new ImageInfo
            { Width = _surfaceWidth, Height = _surfaceHeight, ColorType = ColorType.Bgra8888 };
        var surface = Surface.Create(GrContext!, true, imageInfo);
        OffscreenCanvas = surface!.Canvas;
        //直接缩放一次OffscreenCanvas，后续就不用处理了
        OffscreenCanvas.Scale(NativeWindow.ScaleFactor, NativeWindow.ScaleFactor);
        return OffscreenCanvas;
    }

    /// <summary>
    /// 迟滞判定是否需要重建Offscreen Surface:超出当前值按GrowFactor扩大,跌破ShrinkThreshold才收缩,否则保持
    /// </summary>
    protected void MaybeBuildOffscreenSurface()
    {
        if (Width <= 0 || Height <= 0) return; //最小化等场景客户区尺寸为0,忽略

        if (_surfaceWidth <= 0 || _surfaceHeight <= 0)
        {
            //初始化:Surface与客户区精确一致
            _surfaceWidth = Width;
            _surfaceHeight = Height;
            return;
        }

        var newWidth = ResolveAxisSurfaceSize(Width, _surfaceWidth);
        var newHeight = ResolveAxisSurfaceSize(Height, _surfaceHeight);
        if (newWidth == _surfaceWidth && newHeight == _surfaceHeight) return; //均在迟滞带内,忽略

        Log.Debug($"MetalWindowContext.ReevaluateOffscreenSurface: client=({Width},{Height}) " +
                  $"surface=({_surfaceWidth},{_surfaceHeight}) -> ({newWidth},{newHeight})");

        _surfaceWidth = newWidth;
        _surfaceHeight = newHeight;

        //丢弃旧Offscreen,下次GetOffScreenCanvas按新尺寸懒重建
        OffscreenCanvas?.Dispose();
        OffscreenCanvas?.Surface?.Dispose();
        OffscreenCanvas = null;
    }

    /// <summary>
    /// 单轴迟滞判定:超出当前Surface值时按系数扩大;跌破阈值时收缩至精确值;否则保持当前值
    /// </summary>
    private static int ResolveAxisSurfaceSize(int windowSize, int surfaceSize) =>
        windowSize > surfaceSize ? (int)Math.Ceiling(windowSize * GrowFactor)
        : windowSize < surfaceSize * ShrinkThreshold ? windowSize
        : surfaceSize;

    public override void SwapBuffers()
    {
        //flush and submit
        GrContext!.Flush(true);

        var commandBuffer = _queue!.CommandBufferWithUnretainedReferences(); //Queue!.CommandBuffer();
        commandBuffer!.AddCompletedHandler(buf => buf.Dispose());
        commandBuffer.Label = "Present";
        commandBuffer.PresentDrawable(_drawableHandler!);
        commandBuffer.Commit();
        // DrawableHandler!.Present();

        //clear back buffer resources
        _onscreenCanvas?.Dispose();
        _onscreenCanvas?.Surface?.Dispose();
        _onscreenCanvas = null;
        _drawableHandler!.Dispose();
        _drawableHandler = null;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            OffscreenCanvas?.Dispose();
            OffscreenCanvas?.Surface?.Dispose();
            OffscreenCanvas = null;

            GrContext?.AbandonContext(true);
            GrContext?.Dispose();
            GrContext = null;
            OnDestroyContext();

            MetalLayer?.Dispose();
            _queue?.Dispose();
            Device?.Dispose();
        }
    }
}