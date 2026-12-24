using System.Diagnostics;
using PixUI.Platform;

namespace PixUI;

public abstract class UIApplication
{
    public readonly Thread UIThread = Thread.CurrentThread;

    private UIWindow _mainWindow = null!;

    /// <summary>
    /// 主窗口(目前仅支持单一Window)：赋值时建立窗口→应用反向引用(UIWindow.App)
    /// </summary>
    protected UIWindow MainWindow
    {
        get => _mainWindow;
        set
        {
            _mainWindow = value;
            if (value is not null) value.App = this;
        }
    }

    /// <summary>
    /// 帧渲染上下文(每应用实例一份)：OnInvalidateRequest改写Window/Canvas后随帧经失效队列传递；
    /// 多应用同进程并存(主屏+无头截图各一应用)时按实例隔离，杜绝静态单例跨应用/跨线程串写
    /// </summary>
    internal PaintContext PaintContext { get; } = new();

    #region ====Platform Providers====

    public abstract IPlatformCursors CursorsProvider { get; }
    public abstract IPlatformClipboard ClipboardProvider { get; }
    public abstract IPlatformFileDialog FileDialogProvider { get; }

    #endregion

    public virtual bool IsMacOS() => OperatingSystem.IsMacOS();

    /// <summary>
    /// 仅Blazor应用
    /// </summary>
    protected internal virtual void PushWebHistory(string fullPath, int index) { }

    /// <summary>
    /// 仅Blazor应用
    /// </summary>
    protected internal virtual void ReplaceWebHistory(string fullPath, int index) { }

    /// <summary>
    /// Post invalidate event to main loop, maybe called by none UI thread
    /// </summary>
    public abstract void PostInvalidateEvent();

    /// <summary>
    /// Post action on UI thread
    /// </summary>
    public abstract void BeginInvoke(Action action);

    /// <summary>
    /// 处理main loop内收到的InvalidateEvent
    /// </summary>
    protected void OnInvalidateRequest()
    {
        var window = MainWindow; //TODO:根据事件判断哪个UIWindow
        var widgetsCanvas = window.GetOffscreenCanvas();
        var overlayCanvas = window.GetOnscreenCanvas();

        var ctx = PaintContext;
        ctx.Window = window;

#if DEBUG
        var ts = Stopwatch.GetTimestamp();
#endif

        var hasRelayout = false;
        //先绘制WidgetsCanvas
        if (!window.WidgetsInvalidQueue.IsEmpty)
        {
            ctx.Canvas = widgetsCanvas;
            hasRelayout = window.WidgetsInvalidQueue.RenderFrame(ctx);
            //window.FlushOffScreen();
        }

        //重新布局OverlayCanvas
        if (!window.OverlayInvalidQueue.IsEmpty)
        {
            ctx.Canvas = overlayCanvas;
            window.OverlayInvalidQueue.RelayoutAll();
        }

        widgetsCanvas.Surface!.Draw(overlayCanvas, 0, 0, null); //TODO: use DrawOffScreenToOnScreen
        if (!window.ScaleFactor.NearlyEqual(1))
            overlayCanvas.Scale(window.ScaleFactor, window.ScaleFactor);
        window.Overlay.OnPaint(overlayCanvas); //always repaint
        if (!window.ScaleFactor.NearlyEqual(1))
            overlayCanvas.ResetMatrix();

        window.HasPostInvalidateEvent = false;
        // 通知重新进行HitTest, must after reset HasPostInvalidateEvent
        // TODO:确认布局影响，eg:Input重布局没有改变大小，则不需要重新HitTest
        if (hasRelayout)
            ctx.Window.NewHitTestForLayoutChanged();

#if DEBUG
        Log.Debug($"DrawFrame: {Stopwatch.GetElapsedTime(ts).TotalMilliseconds}ms");
#endif

        window.Present();
    }
}

public sealed class PaintContext //TODO: remove this
{
    internal PaintContext() { }

    public UIWindow Window { get; internal set; } = null!;

    public ICanvas Canvas { get; internal set; } = null!;
}