using System;
using System.IO;
using NUnit.Framework;
using PixUI.Drawing.Skia;

namespace PixUI.UnitTests;

public class ImageTest
{
    [SetUp]
    public void Setup()
    {
        Render.Init(new SkiaRender());
        using var picRecorder = PictureRecorder.Create();
        using var canvas = picRecorder.BeginRecording(Rect.FromLTWH(0, 0, 300, 200));
        canvas.DrawRect(Rect.FromLTWH(10, 10, 100, 100), Paint.Shared(Colors.Red));
        using var picture = picRecorder.EndRecording();
        _image = Image.FromPicture(picture, new((int)picture.CullRect.Width, (int)picture.CullRect.Height));
    }

    private IImage _image = null!;

    [Test]
    public void EncodeToWebpTest()
    {
        using var fs = File.OpenWrite("WebP.webp");
        var ok = _image.Encode(fs, EncodedImageFormat.Webp, 90);
        Assert.IsTrue(ok);
    }
}