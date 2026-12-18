using System.Linq;
using NUnit.Framework;
using PixUI.Drawing.Skia;
using PixUI.Platform.Headless;
using PixUI.Markdown;

namespace PixUI.UnitTests.Markdown;

public sealed class MarkdownEditorScrollTest
{
    // 30 个段落：内容高度明显超过 200px 的视口高度
    private static readonly string LongDocument =
        string.Join("\n\n", Enumerable.Range(1, 30).Select(i => $"Paragraph {i}"));

    [SetUp]
    public void SetUp()
    {
        if (Render.Backend == null!)
            Render.Init(new SkiaRender());
    }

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