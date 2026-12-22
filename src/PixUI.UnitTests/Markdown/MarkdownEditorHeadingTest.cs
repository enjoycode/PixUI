using System.Linq;
using NUnit.Framework;
using PixUI.Drawing.Skia;
using PixUI.Platform.Headless;
using PixUI.Markdown;
using Markdig.Syntax;

namespace PixUI.UnitTests.Markdown;

public sealed class MarkdownEditorHeadingTest
{
    [SetUp]
    public void SetUp()
    {
        if (Render.Backend == null!)
            Render.Init(new SkiaRender());
    }

    [Test]
    public void HeadingDocumentParsesToHeadingBlockElements()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(), "# Title\n\nbody text"),
            width: 320,
            height: 200);

        try
        {
            app.Pump();
            Assert.That(editor!.Blocks, Has.Count.EqualTo(2));
            var heading = (MarkdownParagraphElement)editor.Blocks[0];
            Assert.That(heading.Block, Is.TypeOf<HeadingBlock>());
            Assert.That(((HeadingBlock)heading.Block).Level, Is.EqualTo(1));
            Assert.That(heading.Text, Is.EqualTo("Title"));
            Assert.That(((MarkdownParagraphElement)editor.Blocks[1]).Text, Is.EqualTo("body text"));
            Assert.That(editor.Markdown, Does.StartWith("# Title"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void SetHeadingConvertsActiveBlockAndSupportsUndoRedo()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(), "format me"),
            width: 320,
            height: 200);

        try
        {
            app.Pump();
            var paragraph = (MarkdownParagraphElement)editor!.Blocks[0];
            var caret = editor.LocalToWindow(0, paragraph.Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            app.Window.PointerUp(caret.X, caret.Y);
            app.Window.KeyDown(Keys.Control | Keys.End);
            app.Pump();

            editor.SetHeading(2);
            app.Pump();
            Assert.That(editor.Blocks, Has.Count.EqualTo(1));
            Assert.That(editor.Blocks[0].Block, Is.TypeOf<HeadingBlock>());
            Assert.That(((HeadingBlock)editor.Blocks[0].Block).Level, Is.EqualTo(2));
            Assert.That(editor.Markdown, Does.StartWith("## format me"));
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.Not.SameAs(paragraph));
            Assert.That(editor.SelectionManager.CaretPosition, Is.EqualTo(9));

            editor.SetHeading(2);
            app.Pump();
            Assert.That(editor.Markdown, Does.StartWith("## format me"));

            editor.SetHeading(null);
            app.Pump();
            Assert.That(editor.Blocks[0].Block, Is.TypeOf<ParagraphBlock>());
            Assert.That(editor.Markdown, Does.StartWith("format me"));

            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.Z);
            app.Pump();
            Assert.That(editor.Blocks[0].Block, Is.TypeOf<HeadingBlock>());
            Assert.That(((HeadingBlock)editor.Blocks[0].Block).Level, Is.EqualTo(2));
            Assert.That(editor.SelectionManager.CaretPosition, Is.EqualTo(9));

            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.Y);
            app.Pump();
            Assert.That(editor.Blocks[0].Block, Is.TypeOf<ParagraphBlock>());
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void SetHeadingRejectedForTableCellAndListItemParagraphs()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                | Name | Value |
                | --- | --- |
                | cell text | other |
                """),
            width: 360,
            height: 240);

        try
        {
            app.Pump();
            var table = editor!.Blocks[0];
            var cellParagraph = table.GetEditableParagraphs().ElementAt(2);
            app.Window.PointerDown(150, cellParagraph.Top + 8);
            app.Window.PointerUp(150, cellParagraph.Top + 8);
            app.Pump();
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(cellParagraph));

            editor.SetHeading(1);
            app.Pump();
            Assert.That(editor.Blocks, Has.Count.EqualTo(1));
            Assert.That(editor.Blocks[0], Is.SameAs(table));
            Assert.That(editor.Markdown, Does.Contain("| cell text | other |"));

            editor.Markdown = "- item";
            app.Pump();
            Assert.That(editor.Blocks[0].Block, Is.TypeOf<ListBlock>());

            editor.SetHeading(1);
            app.Pump();
            Assert.That(editor.Blocks[0].Block, Is.TypeOf<ListBlock>());
            Assert.That(editor.Markdown, Does.StartWith("- item"));
        }
        finally
        {
            app.Dispose();
        }
    }
}
