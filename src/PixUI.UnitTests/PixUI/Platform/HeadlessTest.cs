using System.Threading.Tasks;
using NUnit.Framework;
using PixUI.Drawing.Skia;
using PixUI.Platform.Headless;

namespace PixUI.UnitTests.Platform;

public sealed class HeadlessTest
{
    [SetUp]
    public void SetUp()
    {
        if (Render.Backend == null!)
            Render.Init(new SkiaRender());
    }

    [Test]
    public void FirstFrameAndWebpCapture()
    {
        var app = HeadlessApplication.Run(
            () => new Container { FillColor = Colors.Blue },
            width: 320,
            height: 240);

        Assert.That(app.Pump(), Is.True);

        using var picture = app.Window.CapturePicture();
        Assert.That(picture.CullRect.Width, Is.EqualTo(320));
        Assert.That(picture.CullRect.Height, Is.EqualTo(240));

        var webp = app.Window.CaptureWebp();
        Assert.That(webp.Length, Is.GreaterThan(0));
        Assert.That(webp[0], Is.EqualTo((byte)'R'));
        Assert.That(webp[1], Is.EqualTo((byte)'I'));
        Assert.That(webp[2], Is.EqualTo((byte)'F'));
        Assert.That(webp[3], Is.EqualTo((byte)'F'));

        app.Dispose();
    }

    [Test]
    public void ResizeUpdatesLayoutAndPictureSize()
    {
        var app = HeadlessApplication.Run(
            () => new Container { FillColor = Colors.White },
            width: 100,
            height: 80,
            scaleFactor: 2);

        app.Pump();
        app.Window.Resize(200, 150);
        Assert.That(app.Pump(), Is.True);

        using var picture = app.Window.CapturePicture();
        Assert.That(picture.CullRect.Width, Is.EqualTo(400));
        Assert.That(picture.CullRect.Height, Is.EqualTo(300));

        app.Dispose();
    }

    [Test]
    public void BeginInvokeRunsOnPump()
    {
        var app = HeadlessApplication.Run(() => new Container(), 100, 100);
        app.Pump();

        var ran = false;
        Task.Run(() => app.BeginInvoke(() => ran = true)).GetAwaiter().GetResult();
        Assert.That(ran, Is.False);

        app.Pump();
        Assert.That(ran, Is.True);
        app.Dispose();
    }

    [Test]
    public void ParallelRunsNeverPolluteActiveWindowGlobal()
    {
        //进程级活动窗口全局已不存在，两个无头应用并存并行渲染互不干扰

        var app1 = HeadlessApplication.Run(() => new Container { FillColor = Colors.Blue }, width: 320, height: 240);
        var app2 = HeadlessApplication.Run(() => new Container { FillColor = Colors.Red }, width: 200, height: 100);
        try
        {
            //各窗口的 App 反向引用指向各自应用（失效/服务直达，不经全局）
            Assert.That(app1.Window.App, Is.SameAs(app1));
            Assert.That(app2.Window.App, Is.SameAs(app2));

            Assert.That(app1.Pump(), Is.True);
            Assert.That(app2.Pump(), Is.True);

            using var pic1 = app1.Window.CapturePicture();
            Assert.That(pic1.CullRect.Width, Is.EqualTo(320));
            using var pic2 = app2.Window.CapturePicture();
            Assert.That(pic2.CullRect.Width, Is.EqualTo(200));

        }
        finally
        {
            app1.Dispose();
            app2.Dispose();
        }
    }
}
