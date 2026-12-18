using System.Linq;
using NUnit.Framework;
using PixUI.Drawing.Skia;
using PixUI.Platform.Headless;
using PixUI.Markdown;
using Markdig.Extensions.Tables;
using Markdig.Syntax;

namespace PixUI.UnitTests.Markdown;

public sealed class MarkdownEditorToolbarTest
{
    [SetUp]
    public void SetUp()
    {
        if (Render.Backend == null!)
            Render.Init(new SkiaRender());
    }

    [Test]
    public void OptionalToolbarFormatsSelectionAndInsertsMarkdownBlocks()
    {
        MarkdownEditor? editor = null;
        MarkdownEditorToolbar? toolbar = null;
        var app = HeadlessApplication.Run(
            () =>
            {
                var controller = new MarkdownEditorController();
                editor = new MarkdownEditor(controller, "format me");
                toolbar = new MarkdownEditorToolbar(controller);
                return new Column { Children = [toolbar, editor] };
            },
            width: 400,
            height: 320);

        try
        {
            app.Pump();

            var paragraph = (MarkdownParagraphElement)editor.Blocks[0];
            var caret = editor.LocalToWindow(0, paragraph.Top + 8);
            Assert.That(editor.HitTestBlock(0, paragraph.Top + 8)?.Block, Is.SameAs(paragraph));
            app.Window.PointerDown(caret.X, caret.Y);
            app.Window.MovePointer(caret.X + 100, caret.Y, PointerButtons.Left);
            app.Window.PointerUp(caret.X + 100, caret.Y);
            var boldButton = toolbar!.Children.OfType<ToolbarButton>().First();
            var boldPoint = toolbar.LocalToWindow(
                boldButton.X + ToolbarButton.ButtonSize / 2f, boldButton.Y + ToolbarButton.ButtonSize / 2f);
            app.Window.MovePointer(boldPoint.X, boldPoint.Y);
            app.Window.PointerDown(boldPoint.X, boldPoint.Y);
            app.Pump();

            Assert.That(editor.Markdown, Does.Contain("**format me**"));
            editor.ToggleItalic();
            editor.ToggleStrikethrough();
            Assert.That(editor.Markdown, Does.Contain("***format me***"));
            Assert.That(editor.Markdown, Does.Contain("~~"));

            editor.InsertTable();
            editor.InsertCodeBlock();
            editor.InsertTaskList();
            editor.InsertParagraph();
            app.Pump();

            Assert.That(editor.Blocks.Any(block => block.Block is Table), Is.True);
            Assert.That(editor.Blocks.Any(block => block.Block is FencedCodeBlock), Is.True);
            Assert.That(editor.Blocks.Any(block => block.Block is ListBlock), Is.True);
            Assert.That(editor.Blocks.Last(), Is.TypeOf<MarkdownParagraphElement>());
            Assert.That(editor.Markdown, Does.Contain("| Header 1 | Header 2 |"));
            Assert.That(editor.Markdown, Does.Contain("```text"));
            Assert.That(editor.Markdown, Does.Contain("- [ ] Task item"));

            using var picture = app.Window.CapturePicture();
            Assert.That(picture.CullRect.Width, Is.EqualTo(400));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void ToolbarFormatAtCaretAppliesToSubsequentInput()
    {
        MarkdownEditor? editor = null;
        MarkdownEditorToolbar? toolbar = null;
        var app = HeadlessApplication.Run(
            () =>
            {
                var controller = new MarkdownEditorController();
                editor = new MarkdownEditor(controller, "plain");
                toolbar = new MarkdownEditorToolbar(controller);
                return new Column { Children = [toolbar, editor] };
            },
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            var paragraph = (MarkdownParagraphElement)editor!.Blocks[0];
            var caret = editor!.LocalToWindow(0, paragraph.Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            app.Window.PointerUp(caret.X, caret.Y);
            var boldButton = toolbar!.Children.OfType<ToolbarButton>().First();
            var boldPoint = toolbar.LocalToWindow(
                boldButton.X + ToolbarButton.ButtonSize / 2f, boldButton.Y + ToolbarButton.ButtonSize / 2f);
            app.Window.MovePointer(boldPoint.X, boldPoint.Y);
            app.Window.PointerDown(boldPoint.X, boldPoint.Y);
            app.Window.InputText("Bold");
            app.Pump();

            Assert.That(paragraph.Text, Is.EqualTo("Boldplain"));
            Assert.That(editor.Markdown, Does.Contain("**Bold**plain"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void ToolbarHeadingDropDownConvertsBlockViaMenu()
    {
        MarkdownEditor? editor = null;
        MarkdownEditorToolbar? toolbar = null;
        var app = HeadlessApplication.Run(
            () =>
            {
                var controller = new MarkdownEditorController();
                editor = new MarkdownEditor(controller, "format me");
                toolbar = new MarkdownEditorToolbar(controller);
                return new Column { Children = [toolbar, editor] };
            },
            width: 400,
            height: 320);

        try
        {
            app.Pump();
            var paragraph = (MarkdownParagraphElement)editor!.Blocks[0];
            var caret = editor.LocalToWindow(0, paragraph.Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            app.Window.PointerUp(caret.X, caret.Y);
            app.Pump();

            var dropDown = (ToolbarHeadingDropDown)toolbar!.Children[0];
            var buttonPoint = toolbar.LocalToWindow(
                dropDown.X + dropDown.W / 2f, dropDown.Y + dropDown.H / 2f);
            app.Window.MovePointer(buttonPoint.X, buttonPoint.Y);
            app.Window.PointerDown(buttonPoint.X, buttonPoint.Y);
            app.Pump();
            Assert.That(dropDown.IsMenuOpen, Is.True);

            var buttonOrigin = dropDown.LocalToWindow(0, 0);
            var itemX = buttonOrigin.X + 10;
            var itemY = buttonOrigin.Y + dropDown.H + ToolbarHeadingMenu.PaddingVertical +
                        2 * ToolbarHeadingMenu.ItemHeight + ToolbarHeadingMenu.ItemHeight / 2f;
            app.Window.MovePointer(itemX, itemY);
            app.Window.PointerDown(itemX, itemY);
            app.Window.PointerUp(itemX, itemY);
            app.Pump();

            Assert.That(dropDown.IsMenuOpen, Is.False);
            Assert.That(editor.Blocks[0].Block, Is.TypeOf<HeadingBlock>());
            Assert.That(((HeadingBlock)editor.Blocks[0].Block).Level, Is.EqualTo(2));
            Assert.That(editor.Markdown, Does.StartWith("## format me"));
            Assert.That(dropDown.CurrentLevel, Is.EqualTo(2));

            using var picture = app.Window.CapturePicture();
            Assert.That(picture.CullRect.Width, Is.EqualTo(400));
        }
        finally
        {
            app.Dispose();
        }
    }
}
