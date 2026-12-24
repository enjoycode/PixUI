namespace PixUI.Platform.Mac;

public sealed class MacApplication : UIApplication
{
    private MacApplication() { }

    #region ====Platform Providers====

    public override IPlatformCursors CursorsProvider { get; } = new MacCursors();
    public override IPlatformClipboard ClipboardProvider { get; } = new MacClipboard();
    public override IPlatformFileDialog FileDialogProvider { get; } = new MacFileDialog();

    #endregion

    public override void PostInvalidateEvent()
        => NSRunLoop.Main.BeginInvokeOnMainThread(OnInvalidateRequest);

    public override void BeginInvoke(Action action)
        => NSRunLoop.Main.BeginInvokeOnMainThread(action);

    public static void Run(Func<Widget> child)
    {
        // create and run application
        var app = new MacApplication();
        UISynchronizationContext.Install(app); // 安装UI线程ambient上下文(绑定app实例)
        app.RunInternal(child());
    }

    private void RunInternal(Widget child)
    {
        NSApplication.Init();
        var nsApp = NSApplication.SharedApplication;
        nsApp.ActivationPolicy = NSApplicationActivationPolicy.Regular;

        // Set AppDelegate to catch certain global events
        var appDelegate = new AppDelegate();
        nsApp.Delegate = appDelegate;

        // Create root & native window
        var window = new MacWindow(child);
        // window.InitWindow();
        MainWindow = window; //先建立窗口App反向引用：Attach内OnFirstShow的失效通知经win.App直达本应用
        window.Attach(NativeWindow.BackendType.Metal);

        // Run EventLoop
        nsApp.Run();

        // process the events
        while (!appDelegate.IsDone)
        {
            var evt = nsApp.NextEvent(NSEventMask.AnyEvent, NSDate.DistantFuture,
                NSRunLoopMode.Default, true);
            nsApp.SendEvent(evt);
            evt.Dispose();
        }

        Console.WriteLine("Application exit.");
        // Never be here now.
        // app.Delegate = null;
        // app.Terminate(null);
        // app.Dispose();
    }
}