using System.Linq;
using NUnit.Framework;
using PixUI.Platform.Headless;
using PixUI.Markdown;

namespace PixUI.UnitTests.Markdown;

public sealed class MarkdownEditorScrollTest
{
    // 30 个段落：内容高度明显超过 200px 的视口高度
    private static readonly string LongDocument =
        string.Join("\n\n", Enumerable.Range(1, 30).Select(i => $"Paragraph {i}"));

    [Test]
    public void OnScrollConsumesVerticalDeltaAndClamps()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(), LongDocument),
            width: 320,
            height: 200);

        try
        {
            app.Pump();
            var max = editor!.ContentHeight - editor.H;
            Assert.That(max, Is.GreaterThan(0));

            var consumed = editor.OnScroll(0, 50);
            Assert.That(consumed.Dy, Is.EqualTo(50));
            Assert.That(editor.ScrollOffsetY, Is.EqualTo(50));

            consumed = editor.OnScroll(0, max + 1000);
            Assert.That(editor.ScrollOffsetY, Is.EqualTo(max));
            Assert.That(consumed.Dy, Is.EqualTo(max - 50));

            consumed = editor.OnScroll(0, -(max + 1000));
            Assert.That(editor.ScrollOffsetY, Is.EqualTo(0));
            Assert.That(consumed.Dy, Is.EqualTo(-max));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void HitTestBlockUsesScrolledViewportCoordinates()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(), LongDocument),
            width: 320,
            height: 200);

        try
        {
            app.Pump();
            editor!.OnScroll(0, editor.ContentHeight); // 超过上限，夹紧到最大偏移
            app.Pump();
            Assert.That(editor.ScrollOffsetY, Is.GreaterThan(0));

            var last = editor.Blocks[^1];
            var hit = editor.HitTestBlock(last.Width / 2, last.Top + last.Height / 2 - editor.ScrollOffsetY);
            Assert.That(hit.HasValue, Is.True);
            Assert.That(hit.Value.Block, Is.SameAs(last));

            // 首块已滚出视口，顶部视口坐标的命中结果不应是它
            var topHit = editor.HitTestBlock(last.Width / 2, 1);
            Assert.That(topHit?.Block, Is.Not.SameAs(editor.Blocks[0]));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void CaretFollowScrollsEditorWhenMovingPastViewport()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(), LongDocument),
            width: 320,
            height: 200);

        try
        {
            app.Pump();
            var first = (MarkdownParagraphElement)editor.Blocks[0];
            app.Window.PointerDown(first.Left + 1, first.Top + first.Height / 2);
            app.Window.PointerUp(first.Left + 1, first.Top + first.Height / 2);
            app.Pump();
            Assert.That(editor.SelectionManager.HasFocus, Is.True);
            Assert.That(editor.ScrollOffsetY, Is.EqualTo(0));

            // 持续按下方向键把光标移出视口，编辑器应自动跟随滚动
            for (var i = 0; i < 40; i++)
            {
                app.Window.KeyDown(Keys.Down);
                app.Pump();
            }

            var last = (MarkdownParagraphElement)editor.Blocks[^1];
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(last));
            Assert.That(editor.ScrollOffsetY, Is.GreaterThan(0));
            Assert.That(editor.SelectionManager.TryGetCaretContentRect(out var caret), Is.True);
            Assert.That(caret.Top, Is.InRange(editor.ScrollOffsetY, editor.ScrollOffsetY + editor.H));
            Assert.That(caret.Bottom, Is.InRange(editor.ScrollOffsetY, editor.ScrollOffsetY + editor.H));

            using (var picture = app.Window.CapturePicture())
                Assert.That(picture.CullRect.Width, Is.EqualTo(320));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void SetMarkdownResetsScrollOffset()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(), LongDocument),
            width: 320,
            height: 200);

        try
        {
            app.Pump();
            editor!.OnScroll(0, 100);
            app.Pump();
            Assert.That(editor.ScrollOffsetY, Is.EqualTo(100));

            editor.Markdown = "short doc";
            app.Pump();
            Assert.That(editor.ScrollOffsetY, Is.EqualTo(0));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void UnconsumedDeltaChainsToOuterScrollable()
    {
        MarkdownEditor? editor = null;
        TestScrollHost? host = null;
        var app = HeadlessApplication.Run(
            () => host = new TestScrollHost
            {
                Child = editor = new MarkdownEditor(new MarkdownEditorController(), LongDocument)
            },
            width: 320,
            height: 200);

        try
        {
            app.Pump();
            var editorMax = editor!.ContentHeight - editor.H;
            Assert.That(editorMax, Is.GreaterThan(0));

            var consumed = editor.OnScroll(0, editorMax + 200);
            Assert.That(editor.ScrollOffsetY, Is.EqualTo(editorMax));
            Assert.That(host!.ScrollOffsetY, Is.EqualTo(200));
            Assert.That(consumed.Dy, Is.EqualTo(editorMax + 200));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void ScrollBarUsesHoverVisibilityAndVerticalDirection()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(), LongDocument),
            width: 320,
            height: 200);

        try
        {
            app.Pump();
            Assert.That(editor!.ShowScrollBar, Is.EqualTo(ScrollBarVisibility.Hover));
            Assert.That(editor.ScrollDirection, Is.EqualTo(ScrollDirection.Vertical));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void HoverShowsScrollBarAndLeavingHides()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => new PartialHeightEditorHost
            {
                Child = editor = new MarkdownEditor(new MarkdownEditorController(), LongDocument)
            },
            width: 320,
            height: 200);

        try
        {
            app.Pump();
            Assert.That(editor!.H, Is.EqualTo(100));
            Assert.That(editor.ContentHeight, Is.GreaterThan(editor.H));
            Assert.That(app.Window.Overlay.FindEntry(w => w is ScrollBarDecorator<MarkdownEditor>), Is.Null);

            app.Window.MovePointer(10, 10);
            app.Pump();
            Assert.That(app.Window.Overlay.FindEntry(w => w is ScrollBarDecorator<MarkdownEditor>), Is.Not.Null);

            app.Window.MovePointer(10, 150);
            app.Pump();
            Assert.That(app.Window.Overlay.FindEntry(w => w is ScrollBarDecorator<MarkdownEditor>), Is.Null);
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void ShortDocumentDoesNotShowScrollBar()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(), "short doc"),
            width: 320,
            height: 200);

        try
        {
            app.Pump();
            app.Window.MovePointer(10, 10);
            app.Pump();
            Assert.That(app.Window.Overlay.FindEntry(w => w is ScrollBarDecorator<MarkdownEditor>), Is.Null);
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void ScrollBarThumbDragScrollsEditorViewport()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(), LongDocument),
            width: 320,
            height: 200);

        try
        {
            app.Pump();
            app.Window.MovePointer(10, 10);
            app.Pump();

            var barX = editor!.W - 5;
            app.Window.MovePointer(barX, 10);
            app.Pump();
            app.Window.PointerDown(barX, 10);
            app.Window.MovePointer(barX, 80, PointerButtons.Left);
            app.Pump();

            Assert.That(editor.ScrollOffsetY, Is.GreaterThan(0));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void ScrollBarDragDoesNotScrollCodeBlockUnderStalePointer()
    {
        var controller = new MarkdownEditorController { CodeBlockMaxVisibleLines = 5 };
        var codeLines = string.Join("\n", Enumerable.Range(1, 20).Select(i => "line" + i));
        var trailingParagraphs = string.Join("\n\n", Enumerable.Range(1, 20).Select(i => "Paragraph " + i));
        var markdown = "```text\n" + codeLines + "\n```\n\n" + trailingParagraphs;
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(controller, markdown),
            width: 320,
            height: 200);

        try
        {
            app.Pump();
            var codeBlock = (MarkdownCodeBlockElement)editor!.Blocks[0];

            // 先悬停代码编辑区，留下旧的滚轮锚点
            app.Window.MovePointer(100, MarkdownCodeBlockElement.HeaderHeight + 10);
            app.Pump();

            // 移到外层滚动条后拖动：编辑器 hover 已离开，旧锚点必须失效
            var barX = editor.W - 5;
            app.Window.MovePointer(barX, 10);
            app.Pump();
            app.Window.PointerDown(barX, 10);
            app.Window.MovePointer(barX, 80, PointerButtons.Left);
            app.Pump();

            Assert.That(editor.ScrollOffsetY, Is.GreaterThan(0));
            Assert.That(codeBlock.Session!.ScrollY, Is.EqualTo(0));
        }
        finally
        {
            app.Dispose();
        }
    }

    /// <summary>测试用部分高度宿主：让编辑器视口小于窗口，便于验证鼠标移出编辑器后隐藏滚动条</summary>
    private sealed class PartialHeightEditorHost : SingleChildWidget
    {
        private const float EditorHeight = 100;

        protected override void OnLayout(Size maxSize)
        {
            if (Child is not { } child) return;
            child.PerformLayout(new Size(maxSize.Width, EditorHeight));
            child.SetLayoutLocation(0, 0);
            SetLayoutSize(maxSize);
        }
    }

    /// <summary>测试用外层滚动宿主：验证编辑器自身滚动耗尽后余量链式转发</summary>
    private sealed class TestScrollHost : SingleChildWidget, IScrollable
    {
        private const float MaxOffset = 500;
        private readonly ScrollController _controller = new(ScrollDirection.Vertical);

        public ScrollDirection ScrollDirection => ScrollDirection.Vertical;
        public ScrollBarVisibility ShowScrollBar => ScrollBarVisibility.Never;
        public float ScrollOffsetX => 0;
        public float ScrollOffsetY => _controller.OffsetY;

        public Offset OnScroll(float dx, float dy)
        {
            var consumed = _controller.OnScroll(0, dy, 0, MaxOffset);
            if (!consumed.IsEmpty)
                Repaint();
            return consumed;
        }
    }
}