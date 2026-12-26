using System.Linq;
using NUnit.Framework;
using PixUI.Platform.Headless;
using PixUI.Markdown;
using Markdig.Syntax;

namespace PixUI.UnitTests.Markdown;

public sealed class MarkdownEditorHeadingTest
{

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
            // content-fit 表宽=自然宽（窄于可用宽），硬编码 x 会脱靶表格；点击点锚定段落几何（Left+4=字符 0 内）
            app.Window.PointerDown(cellParagraph.Left + 4, cellParagraph.Top + 8);
            app.Window.PointerUp(cellParagraph.Left + 4, cellParagraph.Top + 8);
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

    [Test]
    public void SetHeadingConvertsHeadingInsideQuoteWithUndo()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                > # Title
                """),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            var quote = (MarkdownQuoteBlockElement)editor!.Blocks[0];
            var headingParagraph = quote.GetEditableParagraphs().Single();
            Assert.That(headingParagraph.Block, Is.TypeOf<HeadingBlock>());
            Assert.That(editor.CanSetHeadingForActiveParagraph(), Is.True);

            editor.SetHeading(2);
            app.Pump();
            Assert.That(editor.Markdown, Does.Contain("## Title"));

            // 引用元素经顶层属主重建，须重新获取；光标留在新标题段落
            var quoteAfter = (MarkdownQuoteBlockElement)editor.Blocks[0];
            var level2 = quoteAfter.GetEditableParagraphs().Single();
            Assert.That(level2.Block, Is.TypeOf<HeadingBlock>());
            Assert.That(((HeadingBlock)level2.Block).Level, Is.EqualTo(2));
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(level2));

            // 撤销还原一级标题（先点击段落让编辑器获焦，快捷键才会送达）
            app.Window.PointerDown(level2.Left + 5, level2.Top + 8);
            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.Z);
            app.Pump();
            var quoteUndone = (MarkdownQuoteBlockElement)editor.Blocks[0];
            var restored = quoteUndone.GetEditableParagraphs().Single();
            Assert.That(((HeadingBlock)restored.Block).Level, Is.EqualTo(1));
            Assert.That(editor.Markdown, Does.Not.Contain("## Title"), editor.Markdown);
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void ListParagraphInsideQuoteCannotConvertToHeading()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                > - alpha
                """),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            Assert.That(editor!.Blocks[0], Is.InstanceOf<MarkdownQuoteBlockElement>());
            Assert.That(editor.CanSetHeadingForActiveParagraph(), Is.False);

            editor.SetHeading(2);
            app.Pump();
            Assert.That(editor.Markdown, Does.Contain("- alpha"));
            Assert.That(editor.Markdown, Does.Not.Contain("##"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void SetHeadingConvertsHeadingInNestedQuote()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                > > # Deep
                """),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            var outerQuote = (MarkdownQuoteBlockElement)editor!.Blocks[0];
            var headingParagraph = outerQuote.GetEditableParagraphs().Single();
            Assert.That(headingParagraph.Block, Is.TypeOf<HeadingBlock>());
            Assert.That(editor.CanSetHeadingForActiveParagraph(), Is.True);

            editor.SetHeading(3);
            app.Pump();
            Assert.That(editor.Markdown, Does.Contain("### Deep"));

            var outerAfter = (MarkdownQuoteBlockElement)editor.Blocks[0];
            var converted = outerAfter.GetEditableParagraphs().Single();
            Assert.That(((HeadingBlock)converted.Block).Level, Is.EqualTo(3));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void HeadingLevelSixTypesetsWithoutCrash()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                ###### H6 标题
                """),
            width: 320,
            height: 200);

        try
        {
            app.Pump();
            Assert.That(editor!.Blocks[0].Block, Is.TypeOf<HeadingBlock>());
            Assert.That(((HeadingBlock)editor.Blocks[0].Block).Level, Is.EqualTo(6));

            // H6 倍率 = 1.0（正文字号 + 加粗）：布局/排版走 HeadingFontSize(6)，守护倍率数组越界回归
            using var picture = app.Window.CapturePicture();
            Assert.That(picture.CullRect.Width, Is.EqualTo(320));
        }
        finally
        {
            app.Dispose();
        }
    }
}
