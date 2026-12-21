using System.Collections.Generic;
using NUnit.Framework;
using PixUI.Drawing.Skia;
using PixUI.KanBan;
using PixUI.Platform.Headless;

namespace PixUI.UnitTests;

public class KanBanViewTest
{
    [SetUp]
    public void SetUp()
    {
        if (Render.Backend == null!)
            Render.Init(new SkiaRender());
    }

    private static KanBanController<string> BuildController()
    {
        var controller = new KanBanController<string>();
        controller.Columns.Add(new KanBanColumn<string>("列1", new List<string> { "a", "b" }));
        controller.Columns.Add(new KanBanColumn<string>("列2", new List<string> { "c" }));
        return controller;
    }

    [Test]
    public void LayoutTest()
    {
        var controller = BuildController();
        KanBanView<string>? view = null;
        var app = HeadlessApplication.Run(
            () =>
            {
                view = new KanBanView<string>(controller, _ => new Container { Height = 30 });
                return view;
            },
            width: 500,
            height: 400);
        app.Pump();

        //看板充满窗口
        Assert.That(view!.W, Is.EqualTo(500f));
        Assert.That(view.H, Is.EqualTo(400f));

        //两列水平排布: 宽280, 间距10, 内边距10
        var columns = view.ColumnWidgets;
        Assert.That(columns.Count, Is.EqualTo(2));
        Assert.That(columns[0].X, Is.EqualTo(10f));
        Assert.That(columns[0].Y, Is.EqualTo(10f));
        Assert.That(columns[0].W, Is.EqualTo(280f));
        Assert.That(columns[0].H, Is.EqualTo(380f));
        Assert.That(columns[1].X, Is.EqualTo(300f));
        Assert.That(columns[1].Y, Is.EqualTo(10f));

        //卡片在列内布局: 首张卡片自标题头下方开始, 卡片间距8
        var cards = columns[0].CardWidgets;
        Assert.That(cards.Count, Is.EqualTo(2));
        Assert.That(cards[0].W, Is.EqualTo(264f));
        Assert.That(cards[0].H, Is.EqualTo(50f));
        Assert.That(cards[0].Y, Is.EqualTo(KanBanColumnWidget<string>.HeaderHeight));
        Assert.That(cards[1].Y, Is.EqualTo(cards[0].Y + cards[0].H + KanBanColumnWidget<string>.CardSpacing));

        using var picture = app.Window.CapturePicture();
        Assert.That(picture.CullRect.Width, Is.EqualTo(500));
        Assert.That(picture.CullRect.Height, Is.EqualTo(400));

        app.Dispose();
    }

    [Test]
    public void HorizontalScrollTest()
    {
        var controller = BuildController();
        KanBanView<string>? view = null;
        var app = HeadlessApplication.Run(
            () =>
            {
                view = new KanBanView<string>(controller, _ => new Container { Height = 30 });
                return view;
            },
            width: 500,
            height: 400);
        app.Pump();

        //总宽 10*2 + 280*2 + 10 = 590, 最大滚动量 590 - 500 = 90
        var applied = view!.OnScroll(600, 0);
        Assert.That(applied.Dx, Is.EqualTo(90f));
        Assert.That(view.ScrollOffsetX, Is.EqualTo(90f));

        app.Pump();
        using var picture = app.Window.CapturePicture();
        Assert.That(picture.CullRect.Width, Is.EqualTo(500));

        app.Dispose();
    }

    [Test]
    public void ColumnScrollForwardsHorizontalToBoard()
    {
        var controller = BuildController();
        KanBanView<string>? view = null;
        var app = HeadlessApplication.Run(
            () =>
            {
                view = new KanBanView<string>(controller, _ => new Container { Height = 30 });
                return view;
            },
            width: 500,
            height: 400);
        app.Pump();

        //总宽590, 最大滚动量90; 在列上横向滚动应转发给看板整体
        var column = view!.ColumnWidgets[0];
        var applied = column.OnScroll(600, 0);
        Assert.That(applied.Dx, Is.EqualTo(90f));
        Assert.That(applied.Dy, Is.EqualTo(0f));
        Assert.That(view.ScrollOffsetX, Is.EqualTo(90f));

        app.Dispose();
    }
}