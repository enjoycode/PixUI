using System;
using System.Threading;
using NUnit.Framework;
using PixUI.Drawing.Skia;
using PixUI.Platform.Headless;

namespace PixUI.UnitTests.Platform;

public sealed class SynchronizationContextTest
{
    [SetUp]
    public void SetUp()
    {
        if (Render.Backend == null!)
            Render.Init(new SkiaRender());
    }

    [TearDown]
    public void TearDown()
    {
        // 清理ambient上下文，避免污染复用线程的后续测试
        SynchronizationContext.SetSynchronizationContext(null);
    }

    private static HeadlessApplication RunApp() =>
        HeadlessApplication.Run(() => new Container(), width: 100, height: 80);

    [Test]
    public void PostFromOtherThreadRoutesToAppQueue()
    {
        var app = RunApp();
        try
        {
            var ctx = new UISynchronizationContext(app);
            var ran = false;
            var t = new Thread(() => ctx.Post(_ => { ran = true; }, null));
            t.Start();
            t.Join();
            Assert.That(ran, Is.False);       // 跨线程Post入应用队列，不即时执行
            Assert.That(app.Pump(), Is.True); // Pump后执行
            Assert.That(ran, Is.True);
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void PostOnUiThreadRunsInline()
    {
        var app = RunApp();
        try
        {
            var ctx = new UISynchronizationContext(app);
            var ran = false;
            ctx.Post(_ => { ran = true; }, null); // Headless同线程语义：BeginInvoke内联执行
            Assert.That(ran, Is.True);
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void SendExecutesInlineOnUiThread()
    {
        var app = RunApp();
        try
        {
            var ctx = new UISynchronizationContext(app);
            var ran = false;
            ctx.Send(_ => { ran = true; }, null); // 测试线程即应用的UI线程
            Assert.That(ran, Is.True);
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void SendFromOtherThreadThrows()
    {
        var app = RunApp();
        try
        {
            var ctx = new UISynchronizationContext(app);
            Exception? captured = null;
            var t = new Thread(() =>
            {
                try
                {
                    ctx.Send(_ => { }, null);
                }
                catch (Exception e)
                {
                    captured = e;
                }
            });
            t.Start();
            t.Join();
            Assert.That(captured, Is.InstanceOf<NotSupportedException>());
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void InstallSetsAmbientAndCopyKeepsBinding()
    {
        var app = RunApp();
        try
        {
            UISynchronizationContext.Install(app);
            var ctx = (UISynchronizationContext)SynchronizationContext.Current!;
            Assert.That(ctx.Application, Is.SameAs(app));

            var copy = (UISynchronizationContext)ctx.CreateCopy();
            Assert.That(copy.Application, Is.SameAs(app));

            var ran = false;
            SynchronizationContext.Current!.Post(_ => { ran = true; }, null); // 同线程内联
            Assert.That(ran, Is.True);
        }
        finally
        {
            app.Dispose();
        }
    }
}
