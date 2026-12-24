namespace PixUI;

/// <summary>
/// PixUI 统一 SynchronizationContext：构造绑定 UIApplication 实例，Post 经 BeginInvoke 路由至该应用的 UI 线程。
/// 各平台应用启动时经 Install 安装为当前(UI)线程的 ambient；Headless 应用不安装（宿主驱动）。
/// </summary>
public sealed class UISynchronizationContext : SynchronizationContext
{
    private readonly UIApplication _app;

    public UISynchronizationContext(UIApplication app)
    {
        _app = app ?? throw new ArgumentNullException(nameof(app));
    }

    /// <summary>构造绑定的应用实例（供需要经 ambient 上下文寻主的应用/服务路由场景使用）</summary>
    public UIApplication Application => _app;

    /// <summary>安装为当前线程的 ambient 上下文（各平台应用启动时调用；Headless 应用不调用）</summary>
    public static void Install(UIApplication app) => SetSynchronizationContext(new UISynchronizationContext(app));

    public override void Post(SendOrPostCallback d, object? state)
        => _app.BeginInvoke(() => d(state));

    public override void Send(SendOrPostCallback d, object? state)
    {
        // 同线程内联；跨线程不支持——无存量调用方，阻塞等待在 UI 线程同时阻塞时存在死锁风险
        if (Environment.CurrentManagedThreadId == _app.UIThread.ManagedThreadId)
        {
            d(state);
            return;
        }
        throw new NotSupportedException("Cross-thread Send is not supported, use Post/BeginInvoke instead (PixUI refactoring design 9.1).");
    }

    public override SynchronizationContext CreateCopy() => new UISynchronizationContext(_app);
}
