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

    [Test]
    public void VerticalScrollHoverRepaintStaysInScrolledViewport()
    {
        //回归: 竖向滚动后卡片hover移入/移出触发card.Repaint(), 走RepaintWidget的
        //BeforePaint(onlyTransform)变换链; 列的BeforePaint若不带-ScrollOffsetY,
        //卡片会被按未滚动内容坐标重画, 叠在下方卡片上(旧位置像素不清除)
        var controller = new KanBanController<string>();
        controller.Columns.Add(new KanBanColumn<string>("待办", new List<string> { "c0", "c1", "c2" }));

        KanBanView<string>? view = null;
        var app = HeadlessApplication.Run(
            () =>
            {
                view = new KanBanView<string>(controller,
                    card => new Container
                    {
                        Height = 200,
                        FillColor = card switch
                        {
                            "c0" => new Color(0xFFFF0000),
                            "c1" => new Color(0xFF00FF00),
                            _ => new Color(0xFF0000FF),
                        },
                    });
                return view;
            },
            width: 320,
            height: 480);
        app.Pump();

        var column = view!.ColumnWidgets[0];
        var consumed = column.OnScroll(0, 100);
        Assert.That(consumed.Dy, Is.EqualTo(100f));
        app.Pump();
        
        //窗口320x480, 列(10,10,280,460): 滚动100后c0/c1/c2视觉顶为-58/150/358,
        //采样点(150,100)/(150,200)/(150,400)分别落在c0/c1/c2卡片内容内
        var p0 = SamplePixel(app, 150, 100);
        var p1 = SamplePixel(app, 150, 200);
        var p2 = SamplePixel(app, 150, 400);
        Assert.That(p0, Is.Not.EqualTo(p1));
        Assert.That(p1, Is.Not.EqualTo(p2)); //采样点分属不同卡片, 证明采样几何有效

        //模拟hover移入/移出: 两次卡片重绘后, 像素仍须落在滚动后的视口,
        //不得出现错位置副本(旧缺陷下(150,400)会被按c1重画)
        var card = column.CardWidgets[1];
        card.Repaint();
        app.Pump();
        card.Repaint();
        app.Pump();

        Assert.That(SamplePixel(app, 150, 100), Is.EqualTo(p0));
        Assert.That(SamplePixel(app, 150, 200), Is.EqualTo(p1)); //c1视觉区按原内容重画
        Assert.That(SamplePixel(app, 150, 400), Is.EqualTo(p2)); //c1视觉区之外: 不得被错位置副本触及

        app.Dispose();
    }

    [Test]
    public void CardTapForwardsToOnCardTap()
    {
        //整卡点击: 卡片订阅 MouseRegion.PointerTap 并转发 controller.OnCardTap(携带被点卡片)，hover 显示手型光标
        var controller = BuildController();
        string? tapped = null;
        controller.OnCardTap = c => tapped = c;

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

        var card = view!.ColumnWidgets[0].CardWidgets[0];
        //Cursor 为委托类型，NUnit 会把委托 actual 当惰性代码执行(为 null 时直接抛ArgNull)，故断言其布尔形态
        Assert.That(card.MouseRegion.Cursor is not null, Is.True);
        card.MouseRegion.RaisePointerTap(new PointerEvent(PointerButtons.Left, 0, 0, 0, 0));
        Assert.That(tapped, Is.EqualTo("a"));

        app.Dispose();
    }

    [Test]
    public void NoOnCardTapHook_KeepsDefaultCursorAndIgnoresTap()
    {
        //未设置点击钩子: 不显示手型光标，激发 PointerTap 也不应抛异常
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

        var card = view!.ColumnWidgets[0].CardWidgets[0];
        Assert.That(card.MouseRegion.Cursor is null, Is.True);
        //无钩子未订阅PointerTap: 直接激发不应抛异常(抛出即测试失败)
        card.MouseRegion.RaisePointerTap(new PointerEvent(PointerButtons.Left, 0, 0, 0, 0));

        app.Dispose();
    }

    //光栅化当前帧读取单像素(Bgra8888 premul uint32; 只跨帧比较相等, 不依赖颜色通道序)
    private static uint SamplePixel(HeadlessApplication app, int x, int y)
    {
        using var picture = app.Window.CapturePicture();
        using var image = (SKImage)Image.FromPicture(picture,
            new SizeI((int)picture.CullRect.Width, (int)picture.CullRect.Height));
        using var raster = image.ToRasterImage(true); //同SKImage.Encode路径: 非raster图peek不到像素
        using var pixmap = raster.PeekPixels();
        Assert.That(pixmap, Is.Not.Null);
        return SkiaApi.sk_pixmap_get_pixel_color(pixmap!.Handle, x, y);
    }
}