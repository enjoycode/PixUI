using System;
using NUnit.Framework;
using PixUI.Platform.Headless;

namespace PixUI.UnitTests.Overlay;

/// <summary>
/// ScrollBarDecorator 命中与拖拽回归测试：使用专用测试滚动组件（不依赖 MarkdownEditor 等业务控件），
/// 覆盖根节点显示并拖拽滚动条、以及对话框（Overlay 树）内滚动条命中与拖拽两个场景。
/// </summary>
public sealed class ScrollBarDecoratorTest
{
    [Test]
    public void ScrollBarShownOnHoverAndThumbDragScrolls()
    {
        // 根节点基线：悬停内容区显示 ScrollBarDecorator，拖拽滑块滚动内容
        var widget = new TestScrollWidget();
        var app = HeadlessApplication.Run(() => widget, width: 400, height: 300);

        try
        {
            app.Pump();
            Assert.That(widget.ContentHeight, Is.GreaterThan(widget.H));

            // 悬停内容区显示滚动条（ScrollBarDecorator 挂到 Overlay 上）
            app.Window.MovePointer(widget.W / 2f, widget.H / 2f);
            app.Pump();
            app.Pump();
            Assert.That(app.Window.Overlay.FindEntry(w => w is ScrollBarDecorator<TestScrollWidget>),
                Is.Not.Null);

            // 移到垂直滚动条：位于内容区右缘、宽 10；偏移为 0 时滑块在顶部（最小长度 20），y=12 落在滑块上
            var barX = widget.W - 5f;
            var thumbY = 12f;
            app.Window.MovePointer(barX, thumbY);
            app.Pump();
            Assert.That(app.Window.LastHitWidget, Is.InstanceOf<ScrollBar>());

            // 拖拽滑块：内容应随之前滚
            app.Window.PointerDown(barX, thumbY);
            app.Window.MovePointer(barX, thumbY + 80f, PointerButtons.Left);
            app.Pump();
            Assert.That(widget.ScrollOffsetY, Is.GreaterThan(0));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void ScrollBarThumbHitAndDragInsideDialog()
    {
        // 对话框内的组件挂在 Overlay 树上（Root 为 Overlay 而非主窗口 Root），
        // 回归 OldHitTest 对 Overlay 条目的分发：鼠标从内容区移入滚动条必须命中 ScrollBar 并能拖拽。
        var widget = new TestScrollWidget();
        var app = HeadlessApplication.Run(
            () => new Container(),
            width: 800,
            height: 600,
            scaleFactor: 2);

        try
        {
            var dlg = app.Window.ShowDialog(
                "scroll",
                _ => new Container { Padding = EdgeInsets.All(10), Child = widget },
                null,
                new Size(660, 520));

            // 无头环境没有 UI SynchronizationContext，对话框动画 Ticker 会在线程池回调里触发
            // "Only allow invalidate on ui thread" 断言；立即停止动画，让对话框停在初始布局状态。
            // 命中/拖拽不依赖动画完成。
            dlg.AnimationController?.Stop();
            app.Pump();
            app.Pump();

            var bounds = widget.LayoutBounds;
            var origin = widget.LocalToWindow(0, 0);
            Assert.That(widget.ContentHeight, Is.GreaterThan(bounds.Height));

            // 悬停内容区，显示滚动条
            app.Window.MovePointer(origin.X + bounds.Width / 2f, origin.Y + bounds.Height / 2f);
            app.Pump();
            app.Pump();
            Assert.That(app.Window.Overlay.FindEntry(w => w is ScrollBarDecorator<TestScrollWidget>),
                Is.Not.Null);

            // 移到滚动条：旧实现因 Root 不是主窗口 Root 而跳过 Overlay，导致命不中
            var barX = origin.X + bounds.Width - 5f;
            var thumbY = origin.Y + 12f;
            app.Window.MovePointer(barX, thumbY);
            app.Pump();
            Assert.That(app.Window.LastHitWidget, Is.InstanceOf<ScrollBar>());

            // 拖拽滚动条
            app.Window.PointerDown(barX, thumbY);
            app.Window.MovePointer(barX, thumbY + 80f, PointerButtons.Left);
            app.Pump();
            Assert.That(widget.ScrollOffsetY, Is.GreaterThan(0));
        }
        finally
        {
            app.Dispose();
        }
    }

    /// <summary>
    /// 测试用滚动组件：实现 IScrollable，悬停时在 Overlay 上显示 ScrollBarDecorator；
    /// 内容高度为视口高度的固定倍数，保证滚动条始终存在且可拖拽。
    /// </summary>
    private sealed class TestScrollWidget : Widget, IScrollable, IMouseRegion
    {
        private const float ContentViewportRatio = 3f;
        private const float BlockHeight = 40f;

        private readonly ScrollController _controller = new(ScrollDirection.Vertical);
        private readonly ScrollBarDecorator<TestScrollWidget> _scrollBars;
        private float _contentHeight;

        public TestScrollWidget()
        {
            MouseRegion = new MouseRegion();
            MouseRegion.HoverChanged += OnHoverChanged;
            _scrollBars = new ScrollBarDecorator<TestScrollWidget>(this, this, () => new Offset(0, MaxScrollOffsetY));
        }

        public MouseRegion MouseRegion { get; }

        public ScrollDirection ScrollDirection => ScrollDirection.Vertical;
        public ScrollBarVisibility ShowScrollBar => ScrollBarVisibility.Hover;
        public float ScrollOffsetX => 0;
        public float ScrollOffsetY => _controller.OffsetY;

        /// <summary>内容总高度（供测试断言）</summary>
        public float ContentHeight => _contentHeight;

        private float MaxScrollOffsetY => Math.Max(0, _contentHeight - H);

        public Offset OnScroll(float dx, float dy)
        {
            var consumed = _controller.OnScroll(0, dy, 0, MaxScrollOffsetY);
            if (!consumed.IsEmpty)
                Repaint();
            return consumed;
        }

        protected override void OnLayout(Size maxSize)
        {
            _contentHeight = maxSize.Height * ContentViewportRatio;
            SetLayoutSize(maxSize.Width, maxSize.Height);
            if (_controller.Clamp(0, MaxScrollOffsetY))
                Repaint();
        }

        public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
        {
            if (W <= 0 || H <= 0 || canvas.IsClipEmpty) return;

            canvas.Save();
            canvas.ClipRect(Rect.FromLTWH(0, 0, W, H));
            var offsetY = ScrollOffsetY;
            var blockCount = (int)(_contentHeight / BlockHeight);
            for (var i = 0; i < blockCount; i++)
            {
                var top = i * BlockHeight - offsetY;
                if (top >= H || top + BlockHeight <= 0) continue;
                Color color = i % 2 == 0 ? 0xFFE8EAED : 0xFFF1F3F4;
                canvas.DrawRect(0, top, W, BlockHeight - 4, PixUI.Paint.Shared(color));
            }

            canvas.Restore();
        }

        private void OnHoverChanged(bool hover)
        {
            if (hover)
            {
                if (MaxScrollOffsetY > 0)
                    _scrollBars.Show();
            }
            else
            {
                _scrollBars.Hide(false);
            }
        }

        protected override void OnUnmounted()
        {
            _scrollBars.Hide(true);
            base.OnUnmounted();
        }
    }
}