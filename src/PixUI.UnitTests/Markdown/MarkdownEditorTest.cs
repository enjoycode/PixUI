using NUnit.Framework;
using PixUI.Drawing.Skia;
using PixUI.Platform.Headless;
using PixUI.Markdown;

namespace PixUI.UnitTests.Markdown;

public sealed class MarkdownEditorTest
{
    [SetUp]
    public void SetUp()
    {
        if (Render.Backend == null!)
            Render.Init(new SkiaRender());
    }

    [Test]
    public void ReturnSplitsFormattedTopLevelParagraphAtCaret()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(), "Hello **world** again"),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            var paragraph = (MarkdownParagraphElement)editor!.Blocks[0];
            app.Window.PointerDown(0, paragraph.Top + 8);
            app.Window.PointerUp(0, paragraph.Top + 8);
            app.Window.KeyDown(Keys.Control | Keys.Home);
            for (var i = 0; i < "Hello ".Length; i++)
                app.Window.KeyDown(Keys.Right);

            app.Window.KeyDown(Keys.Return);
            app.Pump();

            Assert.That(editor.Blocks, Has.Count.EqualTo(2));
            Assert.That(((MarkdownParagraphElement)editor.Blocks[0]).Text, Is.EqualTo("Hello "));
            var suffix = (MarkdownParagraphElement)editor.Blocks[1];
            Assert.That(suffix.Text, Is.EqualTo("world again"));
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(suffix));
            Assert.That(editor.SelectionManager.CaretPosition, Is.EqualTo(0));
            Assert.That(editor.Markdown, Does.Contain("**world**"));

            app.Window.InputText("!");
            app.Pump();
            Assert.That(suffix.Text, Is.EqualTo("!world again"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void DragSelectionUsesParagraphHitTesting()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                "Select this text across several wrapped lines"),
            width: 90,
            height: 200);

        try
        {
            app.Pump();
            app.Window.PointerDown(0, 8);
            app.Window.MovePointer(80, 35, PointerButtons.Left);

            var paragraph = (MarkdownParagraphElement)editor!.Blocks[0];
            Assert.That(paragraph.Height, Is.GreaterThan(Theme.FontSize + 6));
            Assert.That(paragraph.SelectionEnd, Is.GreaterThan(paragraph.SelectionStart));

            app.Pump();
            using (var picture = app.Window.CapturePicture())
                Assert.That(picture.CullRect.Width, Is.EqualTo(90));

            app.Window.KeyDown(Keys.Back);
            app.Pump();
            Assert.That(paragraph.Text, Does.Not.StartWith("Select"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void EditsFormattedParagraphAndCreatesParagraphOnReturnAtEnd()
    {
        MarkdownEditor? editor = null;

        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(), "Hello **world**"),
            width: 320,
            height: 200);
        try
        {
            app.Pump();
            Assert.That(app.Window.Overlay.FindEntry(w => w is FlowDecorator<MarkdownEditor>), Is.Not.Null);
            Assert.That(editor!.Blocks, Has.Count.EqualTo(1));
            Assert.That(((MarkdownParagraphElement)editor.Blocks[0]).Text, Is.EqualTo("Hello world"));
            Assert.That(editor.HitTestBlock(20, 8)?.Block, Is.SameAs(editor.Blocks[0]));

            app.Window.PointerDown(319, 8);
            app.Window.InputText("!");
            app.Pump();

            var firstParagraph = (MarkdownParagraphElement)editor.Blocks[0];
            Assert.That(firstParagraph.Text, Is.EqualTo("Hello world!"));
            Assert.That(editor.Markdown, Does.Contain("**world!**"));

            app.Window.KeyDown(Keys.Return);
            app.Pump();
            Assert.That(editor.Blocks, Has.Count.EqualTo(2));
            Assert.That(((MarkdownParagraphElement)editor.Blocks[1]).Text, Is.Empty);

            app.Window.InputText("next");
            app.Pump();
            Assert.That(((MarkdownParagraphElement)editor.Blocks[1]).Text, Is.EqualTo("next"));

            using var picture = app.Window.CapturePicture();
            Assert.That(picture.CullRect.Width, Is.EqualTo(320));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void BackspaceAtParagraphStartMergesTopLevelParagraphBlocks()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(), "first\n\nsecond"),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            var previous = (MarkdownParagraphElement)editor!.Blocks[0];
            var current = (MarkdownParagraphElement)editor.Blocks[1];
            var paragraphY = current.Top + 8;

            app.Window.PointerDown(0, paragraphY);
            app.Window.PointerUp(0, paragraphY);
            app.Window.KeyDown(Keys.Back);
            app.Pump();

            Assert.That(editor.Blocks, Has.Count.EqualTo(1));
            Assert.That(previous.Text, Is.EqualTo("firstsecond"));
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(previous));
            Assert.That(editor.SelectionManager.CaretPosition, Is.EqualTo("first".Length));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void ArrowKeysNavigateBetweenTopLevelParagraphBlocks()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(), "First paragraph\n\nSecond paragraph"),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            var previous = (MarkdownParagraphElement)editor!.Blocks[0];
            var next = (MarkdownParagraphElement)editor.Blocks[1];
            var nextY = next.Top + 8;

            app.Window.PointerDown(0, nextY);
            app.Window.PointerUp(0, nextY);
            app.Window.KeyDown(Keys.Control | Keys.Home);
            app.Window.KeyDown(Keys.Left);
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(previous));
            Assert.That(editor.SelectionManager.CaretPosition, Is.EqualTo(previous.Text.Length));

            app.Window.PointerDown(0, nextY);
            app.Window.PointerUp(0, nextY);
            app.Window.KeyDown(Keys.Control | Keys.Home);
            app.Window.KeyDown(Keys.Up);
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(previous));
            Assert.That(editor.SelectionManager.CaretPosition, Is.InRange(0, previous.Text.Length));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void CrossParagraphSelectionDeletesAndMergesParagraphs()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(), "first paragraph\n\nsecond paragraph"),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            var first = (MarkdownParagraphElement)editor!.Blocks[0];
            var second = (MarkdownParagraphElement)editor.Blocks[1];
            app.Window.PointerDown(0, first.Top + 8);
            app.Window.MovePointer(0, second.Top + 8, PointerButtons.Left);

            Assert.That(editor.SelectionManager.HasSelection, Is.True);
            app.Window.PointerUp(0, second.Top + 8);
            app.Window.KeyDown(Keys.Back);
            app.Pump();

            Assert.That(editor.Blocks, Has.Count.EqualTo(1));
            Assert.That(editor.Blocks[0], Is.SameAs(first));
            Assert.That(first.Text, Is.EqualTo("second paragraph"));
            Assert.That(editor.Markdown, Is.EqualTo("second paragraph"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void CrossParagraphAndCodeBlockSelectionDeletesWholeBlockAndMerges()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                before

                ```text
                code
                ```

                after
                """),
            width: 320,
            height: 220);

        try
        {
            app.Pump();
            var first = (MarkdownParagraphElement)editor!.Blocks[0];
            var codeBlock = editor.Blocks[1];
            app.Window.PointerDown(0, first.Top + 8);
            var codeY = codeBlock.Top + codeBlock.Height / 2;
            app.Window.MovePointer(10, codeY, PointerButtons.Left);

            Assert.That(editor.SelectionManager.HasSelection, Is.True);
            app.Window.PointerUp(10, codeY);
            app.Window.KeyDown(Keys.Delete);
            app.Pump();

            Assert.That(editor.Blocks, Has.Count.EqualTo(1));
            Assert.That(editor.Blocks[0], Is.SameAs(first));
            Assert.That(first.Text, Is.EqualTo("after"));
            Assert.That(editor.Markdown, Is.EqualTo("after"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void HtmlEntitiesLoadWithoutThrowingAndPreserveTranscodedText()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(), "A &amp; B &#169; C"),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            var paragraph = (MarkdownParagraphElement)editor!.Blocks[0];
            Assert.That(paragraph.Text, Is.EqualTo("A & B © C"));

            app.Window.PointerDown(0, paragraph.Top + 8);
            app.Window.KeyDown(Keys.Control | Keys.End);
            app.Window.InputText("!");
            app.Pump();

            Assert.That(paragraph.Text, Is.EqualTo("A & B © C!"));
            Assert.That(editor.Markdown, Does.Contain("A"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void EmphasisExtrasLimitedToStrikethroughKeepsOtherMarkersLiteral()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                "a ^sup^ {{mark}} ++ins++ ~~del~~ b"),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            var paragraph = (MarkdownParagraphElement)editor!.Blocks[0];

            // 未启用的强调标记解析为字面文本；~~删除线~~ 仍按格式读取
            Assert.That(paragraph.Text, Is.EqualTo("a ^sup^ {{mark}} ++ins++ del b"));

            app.Window.PointerDown(0, paragraph.Top + 8);
            app.Window.KeyDown(Keys.Control | Keys.End);
            app.Window.InputText("!");
            app.Pump();

            Assert.That(editor.Markdown, Does.Contain("^sup^"));
            Assert.That(editor.Markdown, Does.Contain("~~del~~"));
        }
        finally
        {
            app.Dispose();
        }
    }
}
