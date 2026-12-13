using System;
using NUnit.Framework;
using PixUI.Drawing.Skia;
using PixUI.Platform.Headless;

namespace PixUI.UnitTests;

public sealed class PointerDoubleClickTest
{
    [SetUp]
    public void Setup()
    {
        if (Render.Backend == null!)
            Render.Init(new SkiaRender());
    }

    [Test]
    public void SecondPressWithClickCountTwoRaisesDoubleClick()
    {
        var widget = new TestMouseWidget(60, 60);
        var downCount = 0;
        var doubleClickCount = 0;
        widget.MouseRegion.PointerDown += _ => downCount++;
        widget.MouseRegion.PointerDoubleClick += _ => doubleClickCount++;

        var app = HeadlessApplication.Run(() => widget, 240, 160);
        try
        {
            app.Window.MovePointer(30, 35);
            app.Window.PointerDown(30, 35, PointerButtons.Left, 2);
            app.Window.PointerUp(30, 35);
        }
        finally
        {
            app.Dispose();
        }

        Assert.That(downCount, Is.EqualTo(1));
        Assert.That(doubleClickCount, Is.EqualTo(1));
    }

    [Test]
    public void FirstPressDoesNotRaiseDoubleClick()
    {
        var widget = new TestMouseWidget(60, 60);
        var downCount = 0;
        var doubleClickCount = 0;
        widget.MouseRegion.PointerDown += _ => downCount++;
        widget.MouseRegion.PointerDoubleClick += _ => doubleClickCount++;

        var app = HeadlessApplication.Run(() => widget, 240, 160);
        try
        {
            app.Window.MovePointer(30, 35);
            app.Window.PointerDown(30, 35);
            app.Window.PointerUp(30, 35);
        }
        finally
        {
            app.Dispose();
        }

        Assert.That(downCount, Is.EqualTo(1));
        Assert.That(doubleClickCount, Is.EqualTo(0));
    }

    [Test]
    public void RightButtonDoubleClickDoesNotRaise()
    {
        var widget = new TestMouseWidget(60, 60);
        var downCount = 0;
        var doubleClickCount = 0;
        widget.MouseRegion.PointerDown += _ => downCount++;
        widget.MouseRegion.PointerDoubleClick += _ => doubleClickCount++;

        var app = HeadlessApplication.Run(() => widget, 240, 160);
        try
        {
            app.Window.MovePointer(30, 35);
            app.Window.PointerDown(30, 35, PointerButtons.Right, 2);
            app.Window.PointerUp(30, 35, PointerButtons.Right);
        }
        finally
        {
            app.Dispose();
        }

        Assert.That(downCount, Is.EqualTo(1));
        Assert.That(doubleClickCount, Is.EqualTo(0));
    }

    [Test]
    public void PressWithClickCountAboveTwoRaisesDoubleClick()
    {
        var widget = new TestMouseWidget(60, 60);
        var doubleClickCount = 0;
        widget.MouseRegion.PointerDoubleClick += _ => doubleClickCount++;

        var app = HeadlessApplication.Run(() => widget, 240, 160);
        try
        {
            app.Window.MovePointer(30, 35);
            app.Window.PointerDown(30, 35, PointerButtons.Left, 3);
            app.Window.PointerUp(30, 35);
        }
        finally
        {
            app.Dispose();
        }

        Assert.That(doubleClickCount, Is.EqualTo(1));
    }

    [Test]
    public void DoubleClickBubblesToAncestorMouseRegions()
    {
        var inner = new TestMouseWidget(40, 24);
        var outer = new TestMouseRegionContainerWidget(inner);
        var innerDown = 0;
        var innerDoubleClick = 0;
        var outerDown = 0;
        var outerDoubleClick = 0;
        inner.MouseRegion.PointerDown += _ => innerDown++;
        inner.MouseRegion.PointerDoubleClick += _ => innerDoubleClick++;
        outer.MouseRegion.PointerDown += _ => outerDown++;
        outer.MouseRegion.PointerDoubleClick += _ => outerDoubleClick++;

        var app = HeadlessApplication.Run(() => outer, 240, 160);
        try
        {
            app.Window.MovePointer(10, 10);
            app.Window.PointerDown(10, 10, PointerButtons.Left, 2);
            app.Window.PointerUp(10, 10);
        }
        finally
        {
            app.Dispose();
        }

        Assert.That(innerDown, Is.EqualTo(1));
        Assert.That(outerDown, Is.EqualTo(1));
        Assert.That(innerDoubleClick, Is.EqualTo(1));
        Assert.That(outerDoubleClick, Is.EqualTo(1));
    }

    [Test]
    public void DoubleClickStopsBubblingWhenPointerDownIsHandled()
    {
        var inner = new TestMouseWidget(40, 24);
        var outer = new TestMouseRegionContainerWidget(inner);
        var innerDoubleClick = 0;
        var outerDown = 0;
        var outerDoubleClick = 0;
        inner.MouseRegion.PointerDown += e => e.StopPropagate();
        inner.MouseRegion.PointerDoubleClick += _ => innerDoubleClick++;
        outer.MouseRegion.PointerDown += _ => outerDown++;
        outer.MouseRegion.PointerDoubleClick += _ => outerDoubleClick++;

        var app = HeadlessApplication.Run(() => outer, 240, 160);
        try
        {
            app.Window.MovePointer(10, 10);
            app.Window.PointerDown(10, 10, PointerButtons.Left, 2);
        }
        finally
        {
            app.Dispose();
        }

        Assert.That(innerDoubleClick, Is.EqualTo(1));
        Assert.That(outerDown, Is.EqualTo(0));
        Assert.That(outerDoubleClick, Is.EqualTo(0));
    }

    private sealed class TestMouseWidget : Widget, IMouseRegion
    {
        private readonly float _width;
        private readonly float _height;

        public TestMouseWidget(float width, float height)
        {
            _width = width;
            _height = height;
            MouseRegion = new MouseRegion();
        }

        public MouseRegion MouseRegion { get; }

        protected override void OnLayout(Size maxSize) =>
            SetLayoutSize(Math.Min(maxSize.Width, _width), Math.Min(maxSize.Height, _height));
    }

    private sealed class TestMouseRegionContainerWidget : Widget, IMouseRegion
    {
        private readonly Widget _child;

        public TestMouseRegionContainerWidget(Widget child)
        {
            MouseRegion = new MouseRegion(opaque: false);
            _child = child;
            _child.Parent = this;
        }

        public MouseRegion MouseRegion { get; }

        public override void VisitChildren<TVisitor>(ref TVisitor visitor) => visitor.Visit(_child);
    }
}