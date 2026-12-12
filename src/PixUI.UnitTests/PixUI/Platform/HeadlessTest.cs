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
}
