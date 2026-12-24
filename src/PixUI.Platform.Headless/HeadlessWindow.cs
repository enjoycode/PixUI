using PixUI.Platform;

namespace PixUI.Platform.Headless;

public sealed class HeadlessWindow : UIWindow
{
    private ISurface _offscreenSurface;
    private ISurface _onscreenSurface;
    private IPicture? _picture;
    private float _width;
    private float _height;
    private readonly float _scaleFactor;
    private bool _disposed;

    internal HeadlessWindow(Widget child, float width, float height, float scaleFactor) : base(child)
    {
        if (width <= 0 || height <= 0)
            throw new ArgumentOutOfRangeException(null, "Window width and height must be positive.");
        if (scaleFactor <= 0)
            throw new ArgumentOutOfRangeException(nameof(scaleFactor), "Scale factor must be positive.");

        _width = width;
        _height = height;
        _scaleFactor = scaleFactor;
        _offscreenSurface = CreateSurface();
        _onscreenSurface = CreateSurface();
    }

    /// <summary>
    /// 窗体首次呈现：由HeadlessApplication在MainWindow赋值(窗口App反向引用建立)之后调用，
    /// 使OnFirstShow内的失效通知经win.App直达所属应用
    /// </summary>
    internal void FirstShow() => OnFirstShow();

    public override float Width => _width;
    public override float Height => _height;
    public override float ScaleFactor => _scaleFactor;

    public Rect? LastTextInputRect { get; private set; }

    public override void SetTextInputRect(Rect rect)
    {
        LastTextInputRect = rect;
        base.SetTextInputRect(rect);
    }

    private ISurface CreateSurface()
    {
        var imageInfo = new ImageInfo
        {
            Width = (int)MathF.Ceiling(_width * _scaleFactor),
            Height = (int)MathF.Ceiling(_height * _scaleFactor),
            ColorType = ColorType.Bgra8888,
            AlphaType = AlphaType.Premul
        };
        return Surface.Create(imageInfo);
    }

    private SizeI PhysicalSize => new(
        (int)MathF.Ceiling(_width * _scaleFactor),
        (int)MathF.Ceiling(_height * _scaleFactor));

    protected override ICanvas GetOnscreenCanvas() => _onscreenSurface.Canvas;

    protected override ICanvas GetOffscreenCanvas() => _offscreenSurface.Canvas;

    protected override void FlushOffScreen() { }

    protected override void Present()
    {
        if (_disposed)
            return;

        var recorder = PictureRecorder.Create();
        try
        {
            var physicalSize = PhysicalSize;
            var canvas = recorder.BeginRecording(
                Rect.FromLTWH(0, 0, physicalSize.Width, physicalSize.Height));
            _onscreenSurface.Draw(canvas, 0, 0, null);
            var picture = recorder.EndRecording();

            _picture?.Dispose();
            _picture = picture;
        }
        finally
        {
            recorder.Dispose();
        }
    }

    public void Resize(float width, float height)
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(HeadlessWindow));
        if (width <= 0 || height <= 0)
            throw new ArgumentOutOfRangeException(null, "Window width and height must be positive.");

        _width = width;
        _height = height;

        var oldOffscreen = _offscreenSurface;
        var oldOnscreen = _onscreenSurface;
        _offscreenSurface = CreateSurface();
        _onscreenSurface = CreateSurface();
        oldOffscreen.Dispose();
        oldOnscreen.Dispose();

        _picture?.Dispose();
        _picture = null;
        ResizeRoot(new Size(width, height));
    }

    public IPicture CapturePicture()
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(HeadlessWindow));

        var recorder = PictureRecorder.Create();
        try
        {
            var physicalSize = PhysicalSize;
            var canvas = recorder.BeginRecording(
                Rect.FromLTWH(0, 0, physicalSize.Width, physicalSize.Height));
            _onscreenSurface.Draw(canvas, 0, 0, null);
            return recorder.EndRecording();
        }
        finally
        {
            recorder.Dispose();
        }
    }

    public byte[] CaptureWebp(int quality = 90)
    {
        using var picture = CapturePicture();
        using var image = Image.FromPicture(picture, PhysicalSize);
        using var stream = new MemoryStream();
        if (!image.Encode(stream, EncodedImageFormat.Webp, quality))
            throw new InvalidOperationException("Failed to encode the headless screenshot as WebP.");
        return stream.ToArray();
    }

    public void CaptureWebp(Stream stream, int quality = 90)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var picture = CapturePicture();
        using var image = Image.FromPicture(picture, PhysicalSize);
        if (!image.Encode(stream, EncodedImageFormat.Webp, quality))
            throw new InvalidOperationException("Failed to encode the headless screenshot as WebP.");
    }

    public void MovePointer(float x, float y, PointerButtons buttons = PointerButtons.None)
    {
        var dx = LastMouseX < 0 ? 0 : x - LastMouseX;
        var dy = LastMouseY < 0 ? 0 : y - LastMouseY;
        OnPointerMove(PointerEvent.UseDefault(buttons, x, y, dx, dy));
    }

    public void PointerDown(float x, float y, PointerButtons buttons = PointerButtons.Left, int clickCount = 1)
    {
        OnPointerDown(PointerEvent.UseDefault(buttons, x, y, 0, 0, clickCount));
    }

    public void PointerUp(float x, float y, PointerButtons buttons = PointerButtons.Left)
    {
        OnPointerUp(PointerEvent.UseDefault(buttons, x, y, 0, 0));
    }

    public void Scroll(float x, float y, float dx, float dy) { OnScroll(ScrollEvent.Make(x, y, dx, dy)); }

    public void KeyDown(Keys keys) => OnKeyDown(KeyEvent.UseDefault(keys));

    public void KeyUp(Keys keys) => OnKeyUp(KeyEvent.UseDefault(keys));

    public void InputText(string text) => OnTextInput(text);

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _picture?.Dispose();
        _picture = null;
        _offscreenSurface.Dispose();
        _onscreenSurface.Dispose();
        RootWidget.Dispose();
    }
}