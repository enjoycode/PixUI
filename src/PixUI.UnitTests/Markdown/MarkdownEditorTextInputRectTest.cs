using System.Linq;
using NUnit.Framework;
using PixUI.Drawing.Skia;
using PixUI.Platform.Headless;
using PixUI.Markdown;

namespace PixUI.UnitTests.Markdown;

public sealed class MarkdownEditorTextInputRectTest
{
    [SetUp]
    public void SetUp()
    {
        if (Render.Backend == null!)
            Render.Init(new SkiaRender());
    }

    [Test]
    public void TextInputRectFollowsCaretInTableCellParagraph()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                | A | B |
                | --- | --- |
                | cc | dd |
                """),
            width: 320,
            height: 200);

        try
        {
            app.Pump();
            var table = (MarkdownTableBlockElement)editor!.Blocks[^1];
            var paragraph = table.GetEditableParagraphs().Single(p => p.Text == "cc");

            app.Window.PointerDown(paragraph.Left + 1, paragraph.Top + paragraph.Height / 2);
            app.Pump();

            Assert.That(editor.SelectionManager.HasFocus, Is.True);
            Assert.That(app.Window.LastTextInputRect, Is.Not.Null);

            var paragraphTop = editor.LocalToWindow(0, paragraph.Top).Y;
            var paragraphBottom = editor.LocalToWindow(0, paragraph.Top + paragraph.Height).Y;
            Assert.That(app.Window.LastTextInputRect!.Value.Top, Is.InRange(paragraphTop, paragraphBottom));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void TextInputRectFollowsCaretAfterSplittingCellParagraph()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                | A | B |
                | --- | --- |
                | Edit this cell | x |
                """),
            width: 320,
            height: 200);

        try
        {
            app.Pump();
            var table = (MarkdownTableBlockElement)editor!.Blocks[^1];
            var paragraph = table.GetEditableParagraphs().Single(p => p.Text == "Edit this cell");

            app.Window.PointerDown(paragraph.Left + 1, paragraph.Top + paragraph.Height / 2);
            app.Pump();
            app.Window.KeyDown(Keys.End);
            app.Pump();
            app.Window.KeyDown(Keys.Return);
            app.Pump();

            var splitParagraph = editor.SelectionManager.ActiveParagraph;
            Assert.That(splitParagraph, Is.Not.Null);
            Assert.That(app.Window.LastTextInputRect, Is.Not.Null);

            var paragraphTop = editor.LocalToWindow(0, splitParagraph!.Top).Y;
            var paragraphBottom = editor.LocalToWindow(0, splitParagraph.Top + splitParagraph.Height).Y;
            Assert.That(app.Window.LastTextInputRect!.Value.Top, Is.InRange(paragraphTop, paragraphBottom));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void TextInputRectFollowsCaretInsideCodeBlock()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                p1

                p2

                p3

                p4

                p5

                ```text
                aa
                bb
                cc
                ```
                """),
            width: 320,
            height: 320);

        try
        {
            app.Pump();
            var codeBlock = (MarkdownCodeBlockElement)editor!.Blocks[^1];
            // 点击代码块第二行：上方 5 个段落保证 block.Top 足够大，缺失块偏移时 IME 矩形会跑出代码块范围
            var clickY = codeBlock.Top + MarkdownCodeBlockElement.HeaderHeight + 24;
            app.Window.PointerDown(100, clickY);
            app.Window.PointerUp(100, clickY);
            app.Pump();

            Assert.That(codeBlock.Session, Is.Not.Null);
            Assert.That(codeBlock.Session!.CaretLine, Is.EqualTo(1));
            Assert.That(app.Window.LastTextInputRect, Is.Not.Null);

            var codeTop = editor.LocalToWindow(0, codeBlock.Top).Y;
            var codeBottom = editor.LocalToWindow(0, codeBlock.Top + codeBlock.Height).Y;
            Assert.That(app.Window.LastTextInputRect!.Value.Top, Is.InRange(codeTop, codeBottom));

            var before = app.Window.LastTextInputRect!.Value.Top;
            app.Window.KeyDown(Keys.Down);
            app.Pump();

            Assert.That(codeBlock.Session!.CaretLine, Is.EqualTo(2));
            Assert.That(app.Window.LastTextInputRect!.Value.Top, Is.GreaterThan(before));
        }
        finally
        {
            app.Dispose();
        }
    }
}
