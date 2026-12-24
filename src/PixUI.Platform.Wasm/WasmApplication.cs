namespace PixUI.Platform.Wasm;

public sealed class WasmApplication : UIApplication
{
    private WasmApplication() { }

    #region ====Platform Providers====

    public override IPlatformCursors CursorsProvider { get; } = new WasmCursors();
    public override IPlatformClipboard ClipboardProvider => throw new NotImplementedException("ClipboardProvider");
    public override IPlatformFileDialog FileDialogProvider => throw new NotImplementedException("FileDialogProvider");

    #endregion

    internal static WasmWindow Window { get; private set; } = null!;

    /// <summary>
    /// 平台引导直持引用（单实例平台——浏览器进程级）：供 JS 导出回调（OnInvalidate）直取
    /// </summary>
    internal static WasmApplication? CurrentApp { get; private set; }

    private static AppArgs _initArgs;

    internal static void InitArgs(int glHandle, int width, int height, float pixelRatio)
    {
        _initArgs = new AppArgs() { GLHandle = glHandle, Width = width, Height = height, PixelRatio = pixelRatio };
    }

    public static void Run(Func<Widget> rootBuilder)
    {
        var app = new WasmApplication();
        CurrentApp = app;
        UISynchronizationContext.Install(app); // 安装UI线程ambient上下文(绑定app实例；单线程平台，BeginInvoke内联执行)

        //创建WebWindow
        Window = new WasmWindow(rootBuilder(), _initArgs.GLHandle,
            _initArgs.Width, _initArgs.Height, _initArgs.PixelRatio);
        app.MainWindow = Window;
        //开始构建WidgetTree并首秀
        Window.FirstShow();
    }

    public override void PostInvalidateEvent() => JSImports.PostInvalidateEvent();

    public override void BeginInvoke(Action action)
    {
        //TODO: fix if thread supported
        action();
    }

    internal void RunInvalidateRequest() => OnInvalidateRequest();

    private readonly struct AppArgs
    {
        public int GLHandle { get; init; }
        public int Width { get; init; }
        public int Height { get; init; }
        public float PixelRatio { get; init; }
    }
}