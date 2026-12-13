using System;
using System.Threading;
using NUnit.Framework;
using PixUI.Drawing.Skia;
using PixUI.Platform.Headless;

namespace PixUI.UnitTests;

public sealed class ToolTipServiceTest
{
    [SetUp]
    public void Setup() => Render.Init(new SkiaRender());

    [Test]
    public void ShowDelayIsCancelledWhenPointerLeavesCandidate()
    {
        var owner = new TestToolTipWidget(80, 80);
        var content = new TestMouseWidget(40, 24);
        owner.CandidateProvider = point =>
            point.X < 70 ? new ToolTipCandidate("symbol", content) : null;

        var app = HeadlessApplication.Run(() => owner, 240, 160);
        try
        {
            app.Window.ToolTipService.ShowDelay = TimeSpan.FromMilliseconds(50);
            app.Window.MovePointer(10, 10);
            Thread.Sleep(15);
            app.Window.MovePointer(100, 10);
            Thread.Sleep(70);
            app.Pump();
            Assert.That(app.Window.ToolTipService.IsOpen, Is.False);

            app.Window.MovePointer(10, 10);
            Thread.Sleep(80);
            app.Pump();
            Assert.That(app.Window.ToolTipService.IsOpen, Is.True);
        }
        finally
        {
            app.Window.ToolTipService.Dispose();
            app.Dispose();
        }
    }

    [Test]
    public void TooltipHitTestingKeepsInteractiveContentOpenDuringGracePeriod()
    {
        var button = new TestMouseWidget(40, 24);
        var pointerDownCount = 0;
        button.MouseRegion.PointerDown += _ => pointerDownCount++;
        var owner = new TestToolTipWidget(80, 80)
        {
            CandidateProvider = _ => new ToolTipCandidate("button", button)
        };

        var app = HeadlessApplication.Run(() => owner, 240, 160);
        try
        {
            app.Window.ToolTipService.ShowDelay = TimeSpan.Zero;
            app.Window.ToolTipService.CloseDelay = TimeSpan.FromMilliseconds(60);
            app.Window.MovePointer(10, 10);
            Assert.That(app.Window.ToolTipService.IsOpen, Is.True);

            app.Window.MovePointer(30, 35);
            app.Window.PointerDown(30, 35);
            app.Window.PointerUp(30, 35);
            Assert.That(pointerDownCount, Is.EqualTo(1));
            Assert.That(app.Window.ToolTipService.IsOpen, Is.True);

            app.Window.MovePointer(150, 100);
            Thread.Sleep(20);
            app.Window.MovePointer(30, 35);
            Thread.Sleep(70);
            app.Pump();
            Assert.That(app.Window.ToolTipService.IsOpen, Is.True);

            app.Window.MovePointer(150, 100);
            Thread.Sleep(90);
            app.Pump();
            Assert.That(app.Window.ToolTipService.IsOpen, Is.False);
        }
        finally
        {
            app.Window.ToolTipService.Dispose();
            app.Dispose();
        }
    }

    [Test]
    public void CandidateChangeWithinSameOwnerReplacesTooltipAfterDelay()
    {
        var owner = new TestToolTipWidget(200, 80);
        var first = new TestMouseWidget(40, 24);
        var second = new TestMouseWidget(40, 24);
        owner.CandidateProvider = point =>
            point.X < 70
                ? new ToolTipCandidate("first", first)
                : point.X < 140
                    ? new ToolTipCandidate("second", second)
                    : null;

        var app = HeadlessApplication.Run(() => owner, 240, 160);
        try
        {
            app.Window.ToolTipService.ShowDelay = TimeSpan.Zero;
            app.Window.ToolTipService.CloseDelay = TimeSpan.FromMilliseconds(120);
            app.Window.MovePointer(10, 10);
            Assert.That(first.Parent, Is.Not.Null);

            app.Window.ToolTipService.ShowDelay = TimeSpan.FromMilliseconds(40);
            app.Window.MovePointer(100, 10);
            Thread.Sleep(70);
            app.Pump();

            Assert.That(first.Parent, Is.Null);
            Assert.That(second.Parent, Is.Not.Null);
            Assert.That(app.Window.ToolTipService.IsOpen, Is.True);
        }
        finally
        {
            app.Window.ToolTipService.Dispose();
            app.Dispose();
        }
    }

    [Test]
    public void ReturningToActiveCandidateCancelsPendingReplacement()
    {
        var owner = new TestToolTipWidget(200, 80);
        var first = new TestMouseWidget(40, 24);
        var second = new TestMouseWidget(40, 24);
        owner.CandidateProvider = point =>
            point.X < 70
                ? new ToolTipCandidate("first", first)
                : point.X < 140
                    ? new ToolTipCandidate("second", second)
                    : null;

        var app = HeadlessApplication.Run(() => owner, 240, 160);
        try
        {
            app.Window.ToolTipService.ShowDelay = TimeSpan.Zero;
            app.Window.ToolTipService.CloseDelay = TimeSpan.FromMilliseconds(100);
            app.Window.MovePointer(10, 10);
            Assert.That(first.Parent, Is.Not.Null);

            app.Window.ToolTipService.ShowDelay = TimeSpan.FromMilliseconds(70);
            app.Window.MovePointer(100, 10);
            Thread.Sleep(20);
            app.Window.MovePointer(10, 10);
            Thread.Sleep(90);
            app.Pump();

            Assert.That(first.Parent, Is.Not.Null);
            Assert.That(second.Parent, Is.Null);
            Assert.That(app.Window.ToolTipService.IsOpen, Is.True);
        }
        finally
        {
            app.Window.ToolTipService.Dispose();
            app.Dispose();
        }
    }

    [Test]
    public void UnmountingOwnerClosesTooltip()
    {
        var owner = new TestToolTipWidget(80, 80);
        var content = new TestMouseWidget(40, 24);
        owner.CandidateProvider = _ => new ToolTipCandidate("static", content);

        var app = HeadlessApplication.Run(() => owner, 240, 160);
        try
        {
            app.Window.ToolTipService.ShowDelay = TimeSpan.Zero;
            app.Window.MovePointer(10, 10);
            Assert.That(content.Parent, Is.Not.Null);

            owner.Dispose();

            Assert.That(app.Window.ToolTipService.IsOpen, Is.False);
            Assert.That(content.Parent, Is.Null);
        }
        finally
        {
            app.Window.ToolTipService.Dispose();
            app.Dispose();
        }
    }

    [Test]
    public void UnmountingAncestorUnregistersNestedProvider()
    {
        var owner = new TestToolTipWidget(80, 80)
        {
            CandidateProvider = _ => new ToolTipCandidate("nested", new TestMouseWidget(40, 24))
        };
        var parent = new TestContainerWidget(owner);
        var app = HeadlessApplication.Run(() => parent, 240, 160);
        try
        {
            app.Window.ToolTipService.ShowDelay = TimeSpan.Zero;
            app.Window.MovePointer(10, 10);
            Assert.That(app.Window.ToolTipService.IsOpen, Is.True);

            parent.Dispose();

            Assert.That(app.Window.ToolTipService.IsOpen, Is.False);
        }
        finally
        {
            app.Window.ToolTipService.Dispose();
            app.Dispose();
        }
    }

    [Test]
    public void UnmountingManualTooltipOwnerClosesTooltip()
    {
        var owner = new TestMouseWidget(80, 80);
        var app = HeadlessApplication.Run(() => owner, 240, 160);
        try
        {
            app.Window.ToolTipService.ShowToolTip(owner,
                new ToolTipCandidate("manual", new TestMouseWidget(40, 24)));
            Assert.That(app.Window.ToolTipService.IsOpen, Is.True);

            owner.Dispose();

            Assert.That(app.Window.ToolTipService.IsOpen, Is.False);
        }
        finally
        {
            app.Window.ToolTipService.Dispose();
            app.Dispose();
        }
    }

    [Test]
    public void ProviderCanReturnNoCandidateAfterMount()
    {
        var owner = new TestToolTipWidget(80, 80);
        var content = new TestMouseWidget(40, 24);
        var app = HeadlessApplication.Run(() => owner, 240, 160);
        try
        {
            app.Window.ToolTipService.ShowDelay = TimeSpan.Zero;
            app.Window.ToolTipService.CloseDelay = TimeSpan.Zero;
            var hasCandidate = true;
            owner.CandidateProvider = _ =>
                hasCandidate ? new ToolTipCandidate("dynamic", content) : null;
            app.Window.MovePointer(10, 10);

            Assert.That(app.Window.ToolTipService.IsOpen, Is.True);

            hasCandidate = false;
            app.Window.MovePointer(10, 10);

            Assert.That(app.Window.ToolTipService.IsOpen, Is.False);
            Assert.That(content.Parent, Is.Null);
        }
        finally
        {
            app.Window.ToolTipService.Dispose();
            app.Dispose();
        }
    }

    private class TestMouseWidget : Widget, IMouseRegion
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

    private sealed class TestToolTipWidget : TestMouseWidget, ITooltipProvider
    {
        public TestToolTipWidget(float width, float height) : base(width, height) { }

        public Func<Point, ToolTipCandidate?>? CandidateProvider { get; set; }

        public ToolTipCandidate? GetToolTipCandidate(Point localPosition) =>
            CandidateProvider?.Invoke(localPosition);
    }

    private sealed class TestContainerWidget : Widget
    {
        private readonly Widget _child;

        public TestContainerWidget(Widget child)
        {
            _child = child;
            _child.Parent = this;
        }

        public override void VisitChildren<TVisitor>(ref TVisitor visitor) => visitor.Visit(_child);

        protected override void OnLayout(Size maxSize)
        {
            _child.PerformLayout(maxSize);
            _child.SetLayoutLocation(0, 0);
            SetLayoutSize(_child.W, _child.H);
        }
    }
}
