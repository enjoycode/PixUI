namespace PixUI.Platform.Headless;

public sealed class HeadlessApplication : UIApplication
{
    private readonly object _sync = new();
    private readonly Queue<Action> _pendingActions = new();
    private bool _invalidateRequested;

    private HeadlessApplication()
    {
    }

    public HeadlessWindow Window { get; private set; } = null!;

    private IPlatformCursors _cursorsProvider = new HeadlessCursors();
    private IPlatformClipboard _clipboardProvider = new HeadlessClipboard();
    private IPlatformFileDialog _fileDialogProvider = new HeadlessFileDialog();

    public override IPlatformCursors CursorsProvider => _cursorsProvider;
    public override IPlatformClipboard ClipboardProvider => _clipboardProvider;
    public override IPlatformFileDialog FileDialogProvider => _fileDialogProvider;

    /// <summary>
    /// 宿主注入真实 provider（剪贴板/文件对话框/光标），未注入的保持内存桩
    /// </summary>
    public void SetProviders(IPlatformCursors? cursors = null, IPlatformClipboard? clipboard = null,
        IPlatformFileDialog? fileDialog = null)
    {
        if (cursors is not null) _cursorsProvider = cursors;
        if (clipboard is not null) _clipboardProvider = clipboard;
        if (fileDialog is not null) _fileDialogProvider = fileDialog;
    }

    public static HeadlessApplication Run(Func<Widget> rootBuilder, float width = 800, float height = 600,
        float scaleFactor = 1)
    {
        var app = new HeadlessApplication();
        //无头应用由宿主驱动：不写全局状态、不安装 ambient 上下文；
        //与宿主应用同进程并存，失效/服务经窗口反向引用直达所属应用

        var window = new HeadlessWindow(rootBuilder(), width, height, scaleFactor);
        app.Window = window;
        app.MainWindow = window;
        window.FirstShow(); //首秀在窗口App反向引用建立后进行：OnFirstShow的失效通知经win.App直达本应用
        return app;
    }

    public override void PostInvalidateEvent()
    {
        lock (_sync)
            _invalidateRequested = true;
    }

    public override void BeginInvoke(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (Environment.CurrentManagedThreadId == UIThread.ManagedThreadId)
        {
            action();
            return;
        }

        lock (_sync)
            _pendingActions.Enqueue(action);
    }

    public bool Pump()
    {
        var actionCount = 0;
        while (true)
        {
            Action? action;
            lock (_sync)
            {
                if (_pendingActions.Count == 0)
                    break;
                action = _pendingActions.Dequeue();
            }

            action();
            actionCount++;
            if (actionCount > 10000)
                throw new InvalidOperationException("Headless BeginInvoke queue exceeded 10000 actions.");
        }

        lock (_sync)
        {
            if (!_invalidateRequested)
                return false;
            _invalidateRequested = false;
        }

        OnInvalidateRequest();
        return true;
    }

    public bool PumpOnce()
    {
        return Pump();
    }

    public void Dispose()
    {
        Window.Dispose();
    }
}
