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

    public override IPlatformCursors CursorsProvider { get; } = new HeadlessCursors();
    public override IPlatformClipboard ClipboardProvider { get; } = new HeadlessClipboard();
    public override IPlatformFileDialog FileDialogProvider { get; } = new HeadlessFileDialog();

    public static HeadlessApplication Run(Func<Widget> rootBuilder, float width = 800, float height = 600,
        float scaleFactor = 1)
    {
        var app = new HeadlessApplication();
        Current = app;

        var window = new HeadlessWindow(rootBuilder(), width, height, scaleFactor);
        app.Window = window;
        app.MainWindow = window;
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
