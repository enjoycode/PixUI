using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using PixUI.Drawing.Skia;
using PixUI.Platform.Headless;
using PixUI.Markdown;
using Markdig.Extensions.Tables;
using Markdig.Syntax;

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
    public void TableCellParagraphsRouteEditingAndReturnWithinCell()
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
            var paragraph = table.GetEditableParagraphs().ElementAt(2);
            var paragraphY = paragraph.Top + 8;
            var hit = editor.HitTestBlock(10, paragraphY);
            Assert.That(hit?.Block, Is.SameAs(table));
            Assert.That(hit?.Target, Is.SameAs(paragraph));

            app.Window.PointerDown(150, paragraphY);
            app.Window.InputText("!");
            app.Pump();
            Assert.That(editor.Markdown, Does.Contain("cell text!"));

            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(paragraph));
            Assert.That(editor.SelectionManager.HasFocus, Is.True);
            app.Window.KeyDown(Keys.Control | Keys.Home);
            Assert.That(editor.SelectionManager.CaretPosition, Is.EqualTo(0));
            app.Window.KeyDown(Keys.Control | Keys.End);
            Assert.That(editor.SelectionManager.CaretPosition, Is.EqualTo(paragraph.Text.Length));

            app.Window.KeyDown(Keys.Return);
            app.Pump();
            Assert.That(editor.Blocks, Has.Count.EqualTo(1));
            Assert.That(table.GetEditableParagraphs().Count(), Is.EqualTo(5));

            app.Window.KeyDown(Keys.Back);
            app.Pump();
            Assert.That(table.GetEditableParagraphs().Count(), Is.EqualTo(4));
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(paragraph));
            Assert.That(editor.SelectionManager.CaretPosition, Is.EqualTo(paragraph.Text.Length));

            app.Window.KeyDown(Keys.Return);
            app.Pump();
            app.Window.InputText("next");
            app.Pump();
            var nextParagraph = table.GetEditableParagraphs().ElementAt(3);
            Assert.That(nextParagraph.Text, Is.EqualTo("next"));

            app.Window.KeyDown(Keys.Control | Keys.Home);
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(paragraph));
            Assert.That(editor.SelectionManager.CaretPosition, Is.EqualTo(0));
            app.Window.KeyDown(Keys.Control | Keys.End);
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(nextParagraph));
            Assert.That(editor.SelectionManager.CaretPosition, Is.EqualTo(nextParagraph.Text.Length));

            var nextY = nextParagraph.Top + 8;
            app.Window.PointerDown(10, nextY);
            app.Window.MovePointer(90, nextY, PointerButtons.Left);
            app.Window.PointerUp(90, nextY);
            editor.ToggleBold();
            app.Pump();
            Assert.That(editor.Markdown, Does.Contain("**next**"));

            app.Window.PointerDown(10, nextY);
            app.Window.PointerUp(10, nextY);
            app.Window.KeyDown(Keys.Back);
            app.Pump();
            Assert.That(table.GetEditableParagraphs().Count(), Is.EqualTo(4));
            Assert.That(paragraph.Text, Is.EqualTo("cell text!next"));
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(paragraph));
            Assert.That(editor.SelectionManager.CaretPosition, Is.EqualTo("cell text!".Length));
            Assert.That(editor.Markdown, Does.Contain("**next**"));

            using var picture = app.Window.CapturePicture();
            Assert.That(picture.CullRect.Width, Is.EqualTo(360));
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
    public void ReturnSplitsParagraphInsideTableCell()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                | Name | Value |
                | --- | --- |
                | Try editing | Other |
                """),
            width: 360,
            height: 200);

        try
        {
            app.Pump();
            var table = editor!.Blocks[0];
            var paragraph = table.GetEditableParagraphs().ElementAt(2);
            app.Window.PointerDown(10, paragraph.Top + 8);
            app.Window.PointerUp(10, paragraph.Top + 8);
            app.Window.KeyDown(Keys.Control | Keys.Home);
            for (var i = 0; i < "Try ".Length; i++)
                app.Window.KeyDown(Keys.Right);

            app.Window.KeyDown(Keys.Return);
            app.Pump();

            var paragraphs = table.GetEditableParagraphs().ToArray();
            Assert.That(paragraphs, Has.Length.EqualTo(5));
            Assert.That(paragraphs[2], Is.SameAs(paragraph));
            Assert.That(paragraphs[2].Text, Is.EqualTo("Try "));
            Assert.That(paragraphs[3].Text, Is.EqualTo("editing"));
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(paragraphs[3]));
            Assert.That(editor.SelectionManager.CaretPosition, Is.EqualTo(0));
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
    public void ArrowKeysNavigateFromParagraphIntoTableCell()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                Above the table

                | A | B |
                | --- | --- |
                | Cell A | Cell B |
                """),
            width: 360,
            height: 200);

        try
        {
            app.Pump();
            var paragraph = (MarkdownParagraphElement)editor!.Blocks[0];
            var firstTableCell = editor.Blocks[1].GetEditableParagraphs().First();
            var tableBodyCell = editor.Blocks[1].GetEditableParagraphs().ElementAt(2);
            var paragraphY = paragraph.Top + 8;

            app.Window.PointerDown(20, paragraphY);
            app.Window.PointerUp(20, paragraphY);
            app.Window.KeyDown(Keys.End);
            app.Window.KeyDown(Keys.Right);
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(firstTableCell));

            app.Window.PointerDown(20, paragraphY);
            app.Window.PointerUp(20, paragraphY);
            app.Window.KeyDown(Keys.End);
            app.Window.KeyDown(Keys.Down);
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(firstTableCell));

            app.Window.KeyDown(Keys.Down);
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(tableBodyCell));
            app.Window.KeyDown(Keys.Up);
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(firstTableCell));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void HorizontalArrowKeysStopAtTableHeadAndTail()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                Before table

                | A | B |
                | --- | --- |
                | Cell A | Cell B |

                After table
                """),
            width: 360,
            height: 240);

        try
        {
            app.Pump();
            var beforeTable = (MarkdownParagraphElement)editor!.Blocks[0];
            var table = editor.Blocks[1];
            var firstCell = table.GetEditableParagraphs().First();
            var lastCell = table.GetEditableParagraphs().Last();
            var afterTable = (MarkdownParagraphElement)editor.Blocks[2];

            app.Window.PointerDown(10, firstCell.Top + 8);
            app.Window.PointerUp(10, firstCell.Top + 8);
            app.Window.KeyDown(Keys.Control | Keys.Home);
            app.Window.KeyDown(Keys.Left);
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(firstCell));
            Assert.That(editor.SelectionManager.CaretPosition, Is.EqualTo(0));
            app.Pump();
            using (var picture = app.Window.CapturePicture())
                Assert.That(picture.CullRect.Height, Is.GreaterThan(0));

            app.Window.KeyDown(Keys.Left);
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(beforeTable));
            Assert.That(editor.SelectionManager.CaretPosition, Is.EqualTo(beforeTable.Text.Length));

            app.Window.PointerDown(300, lastCell.Top + 8);
            app.Window.PointerUp(300, lastCell.Top + 8);
            app.Window.KeyDown(Keys.Control | Keys.End);
            app.Window.KeyDown(Keys.Right);
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(lastCell));
            Assert.That(editor.SelectionManager.CaretPosition, Is.EqualTo(lastCell.Text.Length));
            app.Pump();
            using (var picture = app.Window.CapturePicture())
                Assert.That(picture.CullRect.Height, Is.GreaterThan(0));

            app.Window.KeyDown(Keys.Right);
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(afterTable));
            Assert.That(editor.SelectionManager.CaretPosition, Is.EqualTo(0));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void ReturnAtTableTailCreatesParagraphAfterTable()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                | A | B |
                | --- | --- |
                | Cell A | Cell B |
                """),
            width: 360,
            height: 200);

        try
        {
            app.Pump();
            var table = editor!.Blocks[0];
            var lastCell = table.GetEditableParagraphs().Last();
            var cellParagraphCount = table.GetEditableParagraphs().Count();
            app.Window.PointerDown(300, lastCell.Top + 8);
            app.Window.PointerUp(300, lastCell.Top + 8);
            app.Window.KeyDown(Keys.Control | Keys.End);
            app.Window.KeyDown(Keys.Right);
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(lastCell));

            app.Window.KeyDown(Keys.Return);
            app.Pump();

            Assert.That(editor.Blocks, Has.Count.EqualTo(2));
            Assert.That(editor.Blocks[0], Is.SameAs(table));
            Assert.That(table.GetEditableParagraphs().Count(), Is.EqualTo(cellParagraphCount));
            var paragraph = (MarkdownParagraphElement)editor.Blocks[1];
            Assert.That(paragraph.Text, Is.Empty);
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(paragraph));
            Assert.That(editor.Markdown, Does.Contain("Cell B"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void ReturnAtTableHeadCreatesParagraphBeforeTable()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                | A | B |
                | --- | --- |
                | Cell A | Cell B |
                """),
            width: 360,
            height: 200);

        try
        {
            app.Pump();
            var table = editor!.Blocks[0];
            var firstCell = table.GetEditableParagraphs().First();
            app.Window.PointerDown(10, firstCell.Top + 8);
            app.Window.PointerUp(10, firstCell.Top + 8);
            app.Window.KeyDown(Keys.Control | Keys.Home);
            app.Window.KeyDown(Keys.Left);

            app.Window.KeyDown(Keys.Return);
            app.Pump();

            Assert.That(editor.Blocks, Has.Count.EqualTo(2));
            var paragraph = (MarkdownParagraphElement)editor.Blocks[0];
            Assert.That(paragraph.Text, Is.Empty);
            Assert.That(editor.Blocks[1], Is.SameAs(table));
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(paragraph));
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
    public void CodeBlockEditsSynchronizeBackToMarkdown()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                ```csharp
                public class Example {}
                ```
                """),
            width: 360,
            height: 220);

        try
        {
            app.Pump();
            var codeBlock = editor!.Blocks[0];
            app.Window.PointerDown(100, codeBlock.Top + 48);
            app.Window.PointerUp(100, codeBlock.Top + 48);
            app.Window.InputText("X");
            app.Pump();

            Assert.That(((FencedCodeBlock)codeBlock.Block).Lines.ToString(), Does.Contain("X"));
            Assert.That(editor.Markdown, Does.Contain("X"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public async Task CodeBlockCopyButtonCopiesRawCode()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                ```javascript
                console.log("copy me");
                ```
                """),
            width: 360,
            height: 200);

        try
        {
            app.Pump();
            var codeBlock = editor!.Blocks[0];
            app.Window.PointerDown(330, codeBlock.Top + 15);
            app.Window.PointerUp(330, codeBlock.Top + 15);

            Assert.That(await Clipboard.ReadText(), Is.EqualTo("console.log(\"copy me\");"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public async Task CopyPartialParagraphSelectionWritesPlainText()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(), "Hello world"),
            width: 320,
            height: 160);

        try
        {
            await Clipboard.WriteText("SENTINEL");
            app.Pump();
            var paragraph = (MarkdownParagraphElement)editor!.Blocks[0];
            app.Window.PointerDown(0, paragraph.Top + 8);
            app.Window.MovePointer(20, paragraph.Top + 8, PointerButtons.Left);
            var selectedEnd = paragraph.SelectionEnd;
            app.Window.PointerUp(20, paragraph.Top + 8);
            app.Pump();

            Assert.That(selectedEnd, Is.GreaterThan(0));
            app.Window.KeyDown(Keys.Control | Keys.C);
            app.Pump();

            Assert.That(await Clipboard.ReadText(), Is.EqualTo("Hello world"[..selectedEnd]));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public async Task CopyPartialBoldSelectionWritesMarkdown()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(), "**bold**tail"),
            width: 320,
            height: 160);

        try
        {
            await Clipboard.WriteText("SENTINEL");
            app.Pump();
            var paragraph = (MarkdownParagraphElement)editor!.Blocks[0];
            app.Window.PointerDown(0, paragraph.Top + 8);
            app.Window.MovePointer(40, paragraph.Top + 8, PointerButtons.Left);
            var selectedEnd = paragraph.SelectionEnd;
            app.Window.PointerUp(40, paragraph.Top + 8);
            app.Pump();

            Assert.That(selectedEnd, Is.GreaterThan(0));
            app.Window.KeyDown(Keys.Control | Keys.C);
            app.Pump();

            var text = paragraph.Text;
            var expected = selectedEnd <= 4
                ? "**" + text[..selectedEnd] + "**"
                : "**bold**" + text[4..selectedEnd];
            Assert.That(await Clipboard.ReadText(), Is.EqualTo(expected));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public async Task CopyThenPasteBoldSelectionKeepsFormatting()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                **ab**c

                d
                """),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            var first = (MarkdownParagraphElement)editor!.Blocks[0];
            app.Window.PointerDown(0, first.Top + 8);
            app.Window.MovePointer(30, first.Top + 8, PointerButtons.Left);
            var selectedEnd = first.SelectionEnd;
            app.Window.PointerUp(30, first.Top + 8);
            app.Pump();

            Assert.That(selectedEnd, Is.GreaterThan(0));
            app.Window.KeyDown(Keys.Control | Keys.C);
            app.Pump();

            var expectedCopied = selectedEnd <= 2
                ? "**" + "ab"[..selectedEnd] + "**"
                : "**ab**c";
            Assert.That(await Clipboard.ReadText(), Is.EqualTo(expectedCopied));

            var second = (MarkdownParagraphElement)editor.Blocks[1];
            app.Window.PointerDown(0, second.Top + 8);
            app.Window.PointerUp(0, second.Top + 8);
            app.Pump();

            app.Window.KeyDown(Keys.Control | Keys.V);
            app.Pump();

            var expectedPasted = selectedEnd <= 2
                ? "**" + "ab"[..selectedEnd] + "**d"
                : "**ab**cd";
            Assert.That(editor.Markdown, Does.Contain(expectedPasted));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public async Task CopyFullParagraphSelectionKeepsMarkdownFormatting()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(), "Hello **world**"),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            var paragraph = (MarkdownParagraphElement)editor!.Blocks[0];
            app.Window.PointerDown(0, paragraph.Top + 8);
            app.Window.MovePointer(319, paragraph.Top + 8, PointerButtons.Left);
            app.Window.PointerUp(319, paragraph.Top + 8);
            app.Pump();

            Assert.That(paragraph.SelectionStart, Is.EqualTo(0));
            Assert.That(paragraph.SelectionEnd, Is.EqualTo(paragraph.Text.Length));
            app.Window.KeyDown(Keys.Control | Keys.C);
            app.Pump();

            Assert.That(await Clipboard.ReadText(), Is.EqualTo("Hello **world**"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public async Task CopyCrossBlockSelectionWritesSerializedBlocks()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                first para

                second para

                third para
                """),
            width: 320,
            height: 240);

        try
        {
            app.Pump();
            var first = (MarkdownParagraphElement)editor!.Blocks[0];
            var third = (MarkdownParagraphElement)editor.Blocks[2];
            app.Window.PointerDown(0, first.Top + 8);
            app.Window.MovePointer(25, third.Top + 8, PointerButtons.Left);
            var thirdEnd = third.SelectionEnd;
            app.Window.PointerUp(25, third.Top + 8);
            app.Pump();

            Assert.That(editor.SelectionManager.HasSelection, Is.True);
            Assert.That(thirdEnd, Is.GreaterThan(0));
            app.Window.KeyDown(Keys.Control | Keys.C);
            app.Pump();

            Assert.That(await Clipboard.ReadText(),
                Is.EqualTo("first para\n\nsecond para\n\n" + third.Text[..thirdEnd]));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public async Task CopyWithoutSelectionLeavesClipboardUnchanged()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(), "Hello world"),
            width: 320,
            height: 160);

        try
        {
            await Clipboard.WriteText("SENTINEL");
            app.Pump();
            var paragraph = (MarkdownParagraphElement)editor!.Blocks[0];
            app.Window.PointerDown(0, paragraph.Top + 8);
            app.Window.PointerUp(0, paragraph.Top + 8);
            app.Pump();

            Assert.That(editor.SelectionManager.HasSelection, Is.False);
            app.Window.KeyDown(Keys.Control | Keys.C);
            app.Pump();

            Assert.That(await Clipboard.ReadText(), Is.EqualTo("SENTINEL"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public async Task CutSelectionWritesClipboardAndDeletesText()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(), "Hello world"),
            width: 320,
            height: 160);

        try
        {
            await Clipboard.WriteText("SENTINEL");
            app.Pump();
            var paragraph = (MarkdownParagraphElement)editor!.Blocks[0];
            app.Window.PointerDown(0, paragraph.Top + 8);
            app.Window.MovePointer(20, paragraph.Top + 8, PointerButtons.Left);
            var selectedEnd = paragraph.SelectionEnd;
            app.Window.PointerUp(20, paragraph.Top + 8);
            app.Pump();

            app.Window.KeyDown(Keys.Control | Keys.X);
            app.Pump();

            Assert.That(await Clipboard.ReadText(), Is.EqualTo("Hello world"[..selectedEnd]));
            Assert.That(paragraph.Text, Is.EqualTo("Hello world"[selectedEnd..]));
            Assert.That(editor.SelectionManager.HasSelection, Is.False);
            Assert.That(editor.SelectionManager.CaretPosition, Is.EqualTo(0));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public async Task PasteInlineContentMergesAtCaretKeepingFormatting()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(), "Hello world"),
            width: 320,
            height: 160);

        try
        {
            await Clipboard.WriteText("**bold**");
            app.Pump();
            var paragraph = (MarkdownParagraphElement)editor!.Blocks[0];
            app.Window.PointerDown(0, paragraph.Top + 8);
            app.Window.KeyDown(Keys.End);
            app.Pump();

            Assert.That(paragraph.CaretPosition, Is.EqualTo(paragraph.Text.Length));
            app.Window.KeyDown(Keys.Control | Keys.V);
            app.Pump();

            Assert.That(paragraph.Text, Is.EqualTo("Hello worldbold"));
            Assert.That(editor.Markdown, Does.Contain("**bold**"));
            Assert.That(editor.SelectionManager.CaretPosition, Is.EqualTo("Hello worldbold".Length));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public async Task PasteMarkdownBlockSplitsParagraphAtCaret()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(), "Hello world"),
            width: 320,
            height: 160);

        try
        {
            await Clipboard.WriteText("## Title");
            app.Pump();
            var paragraph = (MarkdownParagraphElement)editor!.Blocks[0];
            app.Window.PointerDown(0, paragraph.Top + 8);
            app.Window.KeyDown(Keys.Control | Keys.Home);
            for (var i = 0; i < 3; i++)
                app.Window.KeyDown(Keys.Right);
            app.Pump();

            Assert.That(paragraph.CaretPosition, Is.EqualTo(3));
            app.Window.KeyDown(Keys.Control | Keys.V);
            app.Pump();

            Assert.That(editor.Blocks, Has.Count.EqualTo(3));
            Assert.That(((MarkdownParagraphElement)editor.Blocks[0]).Text, Is.EqualTo("Hel"));
            Assert.That(((MarkdownParagraphElement)editor.Blocks[1]).Text, Is.EqualTo("Title"));
            Assert.That(((MarkdownParagraphElement)editor.Blocks[2]).Text, Is.EqualTo("lo world"));
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(editor.Blocks[1]));
            Assert.That(editor.Markdown, Does.Contain("## Title"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public async Task PasteReplacesParagraphSelection()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(), "Hello world"),
            width: 320,
            height: 160);

        try
        {
            await Clipboard.WriteText("XY");
            app.Pump();
            var paragraph = (MarkdownParagraphElement)editor!.Blocks[0];
            app.Window.PointerDown(0, paragraph.Top + 8);
            app.Window.MovePointer(20, paragraph.Top + 8, PointerButtons.Left);
            var selectedEnd = paragraph.SelectionEnd;
            app.Window.PointerUp(20, paragraph.Top + 8);
            app.Pump();

            app.Window.KeyDown(Keys.Control | Keys.V);
            app.Pump();

            Assert.That(paragraph.Text, Is.EqualTo("XY" + "Hello world"[selectedEnd..]));
            Assert.That(editor.SelectionManager.CaretPosition, Is.EqualTo(2));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public async Task PasteMarkdownBlocksInsertAfterTableWhenCaretInCell()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                | Name | Value |
                | --- | --- |
                | cell | other |
                """),
            width: 360,
            height: 240);

        try
        {
            await Clipboard.WriteText("para one\n\npara two");
            app.Pump();
            var table = editor!.Blocks[0];
            var cellParagraph = table.GetEditableParagraphs().ElementAt(2);
            app.Window.PointerDown(150, cellParagraph.Top + 8);
            app.Window.PointerUp(150, cellParagraph.Top + 8);
            app.Pump();

            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(cellParagraph));
            app.Window.KeyDown(Keys.Control | Keys.V);
            app.Pump();

            Assert.That(editor.Blocks, Has.Count.EqualTo(3));
            Assert.That(editor.Blocks[0], Is.SameAs(table));
            Assert.That(((MarkdownParagraphElement)editor.Blocks[1]).Text, Is.EqualTo("para one"));
            Assert.That(((MarkdownParagraphElement)editor.Blocks[2]).Text, Is.EqualTo("para two"));
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(editor.Blocks[2]));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public async Task UndoRedoRoundTripsPaste()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(), "Hello world"),
            width: 320,
            height: 160);

        try
        {
            await Clipboard.WriteText("!");
            app.Pump();
            var paragraph = (MarkdownParagraphElement)editor!.Blocks[0];
            app.Window.PointerDown(0, paragraph.Top + 8);
            app.Window.KeyDown(Keys.End);
            app.Window.KeyDown(Keys.Control | Keys.V);
            app.Pump();
            Assert.That(paragraph.Text, Is.EqualTo("Hello world!"));

            app.Window.KeyDown(Keys.Control | Keys.Z);
            app.Pump();
            Assert.That(paragraph.Text, Is.EqualTo("Hello world"));

            app.Window.KeyDown(Keys.Control | Keys.Y);
            app.Pump();
            Assert.That(paragraph.Text, Is.EqualTo("Hello world!"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void MermaidBlockCanToggleBetweenCodeAndPreview()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                ```mermaid
                flowchart TD
                    A --> B
                    B --> C
                    C --> D
                    D --> E
                    E --> F
                    F --> G
                    G --> H
                    H --> I
                    I --> J
                    J --> K
                    K --> L
                ```
                """),
            width: 360,
            height: 340);

        try
        {
            app.Pump();
            var codeBlock = editor!.Blocks[0];
            var editorHeight = codeBlock.Height;
            var buttonX = 270;
            var buttonY = codeBlock.Top + 15;

            app.Window.PointerDown(buttonX, buttonY);
            app.Window.PointerUp(buttonX, buttonY);
            app.Pump();
            var previewHeight = codeBlock.Height;

            Assert.That(previewHeight, Is.LessThan(editorHeight));

            app.Window.PointerDown(buttonX, buttonY);
            app.Window.PointerUp(buttonX, buttonY);
            app.Pump();

            Assert.That(codeBlock.Height, Is.EqualTo(editorHeight));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void ListItemTextEditSyncsToMarkdown()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                - alpha
                - beta
                """),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            var list = editor!.Blocks[0];
            var paragraphs = list.GetEditableParagraphs().ToArray();
            Assert.That(paragraphs, Has.Length.EqualTo(2));

            var hit = editor.HitTestBlock(25, paragraphs[0].Top + 8);
            Assert.That(hit?.Block, Is.SameAs(list));
            Assert.That(hit?.Target, Is.SameAs(paragraphs[0]));

            var caret = editor.LocalToWindow(25, paragraphs[0].Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            app.Window.KeyDown(Keys.Control | Keys.Home);
            app.Window.InputText("X");
            app.Pump();

            Assert.That(paragraphs[0].Text, Is.EqualTo("Xalpha"));
            Assert.That(editor.Markdown, Does.Contain("Xalpha"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void TaskListItemEditPreservesCheckbox()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                - [ ] task item
                """),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            var list = editor!.Blocks[0];
            var paragraph = list.GetEditableParagraphs().Single();

            var caret = editor.LocalToWindow(25, paragraph.Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            app.Window.KeyDown(Keys.Control | Keys.Home);
            app.Window.InputText("X");
            app.Pump();

            Assert.That(paragraph.Text, Is.EqualTo("Xtask item"));
            Assert.That(editor.Markdown, Does.Contain("[ ] Xtask item"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void ReturnSplitsListItemIntoNewItem()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                - [ ] alpha
                """),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            var list = editor!.Blocks[0];
            var paragraph = list.GetEditableParagraphs().Single();

            var caret = editor.LocalToWindow(25, paragraph.Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            app.Window.KeyDown(Keys.Control | Keys.End);
            app.Window.KeyDown(Keys.Return);
            app.Pump();

            var paragraphs = list.GetEditableParagraphs().ToArray();
            Assert.That(paragraphs, Has.Length.EqualTo(2));
            Assert.That(paragraphs[0].Text, Is.EqualTo("alpha"));
            Assert.That(paragraphs[1].Text, Is.Empty);
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(paragraphs[1]));
            Assert.That(editor.Markdown.Split("[ ]").Length - 1, Is.EqualTo(2));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void ShiftReturnAddsParagraphWithinListItem()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                - alpha
                """),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            var list = editor!.Blocks[0];
            var paragraph = list.GetEditableParagraphs().Single();

            var caret = editor.LocalToWindow(25, paragraph.Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            app.Window.KeyDown(Keys.Control | Keys.End);
            app.Window.KeyDown(Keys.Return | Keys.Shift);
            app.Pump();

            var active = editor.SelectionManager.ActiveParagraph!;
            Assert.That(active, Is.Not.SameAs(paragraph));
            Assert.That(active.Text, Is.Empty);
            Assert.That(list.GetParagraphsInContainer(active)!.Count, Is.EqualTo(2));

            app.Window.InputText("beta");
            app.Pump();

            Assert.That(active.Text, Is.EqualTo("beta"));
            Assert.That(list.GetEditableParagraphs().Count(), Is.EqualTo(2));
            Assert.That(editor.Markdown, Does.Contain("beta"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void BackspaceOnEmptySplitItemRemovesIt()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                - alpha
                - beta
                """),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            var list = editor!.Blocks[0];
            var paragraphs = list.GetEditableParagraphs().ToArray();

            var caret = editor.LocalToWindow(25, paragraphs[1].Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            app.Window.KeyDown(Keys.Control | Keys.Home);
            app.Window.KeyDown(Keys.Back);
            app.Pump();

            var remaining = list.GetEditableParagraphs().ToArray();
            Assert.That(remaining, Has.Length.EqualTo(1));
            Assert.That(remaining[0].Text, Is.EqualTo("alphabeta"));
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(remaining[0]));
            Assert.That(editor.SelectionManager.CaretPosition, Is.EqualTo(5));
            Assert.That(editor.Markdown, Does.Contain("- alphabeta"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void NestedListItemEditing()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                - parent
                  - child one
                  - child two
                """),
            width: 320,
            height: 200);

        try
        {
            app.Pump();
            var list = editor!.Blocks[0];
            var paragraphs = list.GetEditableParagraphs().ToArray();
            Assert.That(paragraphs, Has.Length.EqualTo(3));

            var caret = editor.LocalToWindow(25, paragraphs[0].Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(paragraphs[0]));

            app.Window.KeyDown(Keys.Down);
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(paragraphs[1]));

            app.Window.InputText("X");
            app.Pump();

            Assert.That(paragraphs[1].Text, Is.EqualTo("Xchild one"));
            Assert.That(editor.Markdown, Does.Contain("Xchild one"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void BackspaceOnFirstNestedItemMergesIntoParent()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                - parent
                  - child one
                  - child two
                """),
            width: 320,
            height: 200);

        try
        {
            app.Pump();
            var list = editor!.Blocks[0];
            var paragraphs = list.GetEditableParagraphs().ToArray();
            Assert.That(paragraphs, Has.Length.EqualTo(3));

            var caret = editor.LocalToWindow(45, paragraphs[1].Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(paragraphs[1]));

            app.Window.KeyDown(Keys.Control | Keys.Home);
            app.Window.KeyDown(Keys.Back);
            app.Pump();

            var remaining = list.GetEditableParagraphs().ToArray();
            Assert.That(remaining, Has.Length.EqualTo(2));
            Assert.That(remaining[0].Text, Is.EqualTo("parentchild one"));
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(remaining[0]));
            Assert.That(editor.SelectionManager.CaretPosition, Is.EqualTo("parent".Length));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void OrderedListItemEditSyncsToMarkdown()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                1. first
                2. second
                """),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            var list = editor!.Blocks[0];
            var paragraphs = list.GetEditableParagraphs().ToArray();
            Assert.That(paragraphs, Has.Length.EqualTo(2));

            var caret = editor.LocalToWindow(25, paragraphs[0].Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            app.Window.KeyDown(Keys.Control | Keys.Home);
            app.Window.InputText("X");
            app.Pump();

            Assert.That(paragraphs[0].Text, Is.EqualTo("Xfirst"));
            Assert.That(editor.Markdown, Does.Contain("Xfirst"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void ReturnWithinTaskItemExtraParagraphCreatesTaskItem()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                - [ ] Task item2
                """),
            width: 320,
            height: 200);

        try
        {
            app.Pump();
            var list = editor!.Blocks[0];
            var paragraph = list.GetEditableParagraphs().Single();

            var caret = editor.LocalToWindow(25, paragraph.Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            app.Window.KeyDown(Keys.Control | Keys.End);
            app.Window.KeyDown(Keys.Return | Keys.Shift);
            app.Pump();

            app.Window.InputText("aaa");
            app.Pump();

            app.Window.KeyDown(Keys.Return);
            app.Pump();

            var paragraphs = list.GetEditableParagraphs().ToArray();
            Assert.That(paragraphs, Has.Length.EqualTo(3));
            Assert.That(paragraphs[1].Text, Is.EqualTo("aaa"));
            Assert.That(paragraphs[2].Text, Is.Empty);
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(paragraphs[2]));
            Assert.That(editor.Markdown.Split("[ ]").Length - 1, Is.EqualTo(2));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void TaskCheckboxClickTogglesCheckedState()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                - [ ] task item
                """),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            var list = editor!.Blocks[0];
            var paragraph = list.GetEditableParagraphs().Single();

            var checkbox = editor.LocalToWindow(8, paragraph.Top + 8);
            app.Window.PointerDown(checkbox.X, checkbox.Y);
            app.Window.PointerUp(checkbox.X, checkbox.Y);
            app.Pump();

            Assert.That(editor.SelectionManager.HasSelection, Is.False);
            Assert.That(editor.Markdown, Does.Match(@"\[[xX]\] task item"));

            app.Window.PointerDown(checkbox.X, checkbox.Y);
            app.Window.PointerUp(checkbox.X, checkbox.Y);
            app.Pump();

            Assert.That(editor.Markdown, Does.Contain("[ ] task item"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void TaskCheckboxToggleAfterEditStaysInSync()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                - [ ] task item
                """),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            var list = editor!.Blocks[0];
            var paragraph = list.GetEditableParagraphs().Single();

            var caret = editor.LocalToWindow(25, paragraph.Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            app.Window.KeyDown(Keys.Control | Keys.Home);
            app.Window.InputText("X");
            app.Pump();

            Assert.That(editor.Markdown, Does.Contain("Xtask item"));

            var checkbox = editor.LocalToWindow(8, paragraph.Top + 8);
            app.Window.PointerDown(checkbox.X, checkbox.Y);
            app.Window.PointerUp(checkbox.X, checkbox.Y);
            app.Pump();

            Assert.That(editor.Markdown, Does.Match(@"\[[xX]\] Xtask item"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void TaskCheckboxToggleSurvivesSplit()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                - [x] task item
                """),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            var list = editor!.Blocks[0];
            var paragraph = list.GetEditableParagraphs().Single();

            var checkbox = editor.LocalToWindow(8, paragraph.Top + 8);
            app.Window.PointerDown(checkbox.X, checkbox.Y);
            app.Window.PointerUp(checkbox.X, checkbox.Y);
            app.Pump();

            Assert.That(editor.Markdown, Does.Contain("[ ] task item"));

            var caret = editor.LocalToWindow(25, paragraph.Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            app.Window.KeyDown(Keys.Control | Keys.End);
            app.Window.KeyDown(Keys.Return);
            app.Pump();

            Assert.That(list.GetEditableParagraphs().Count(), Is.EqualTo(2));
            Assert.That(editor.Markdown.Split("[ ]").Length - 1, Is.EqualTo(2));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void DragSelectionWithinListItemSpansParagraphs()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                - Task Item 2
                """),
            width: 320,
            height: 200);

        try
        {
            app.Pump();
            var list = editor!.Blocks[0];
            var first = list.GetEditableParagraphs().Single();

            var caret = editor.LocalToWindow(20, first.Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            app.Window.KeyDown(Keys.Control | Keys.End);
            app.Window.KeyDown(Keys.Return | Keys.Shift);
            app.Pump();
            app.Window.InputText("note");
            app.Pump();

            var paragraphs = list.GetEditableParagraphs().ToArray();
            Assert.That(paragraphs, Has.Length.EqualTo(2));
            var second = paragraphs[1];

            app.Window.PointerDown(caret.X, caret.Y);
            app.Window.MovePointer(caret.X + 40, second.Top + 8, PointerButtons.Left);
            app.Pump();

            Assert.That(first.SelectionStart, Is.EqualTo(0));
            Assert.That(first.SelectionEnd, Is.EqualTo(first.Text.Length));
            Assert.That(second.SelectionStart, Is.EqualTo(0));
            Assert.That(second.SelectionEnd, Is.GreaterThan(0));

            app.Window.KeyDown(Keys.Back);
            app.Pump();

            var remaining = list.GetEditableParagraphs().ToArray();
            Assert.That(remaining, Has.Length.EqualTo(1));
            Assert.That(remaining[0].Text, Is.Empty);
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(remaining[0]));
            Assert.That(editor.Blocks, Has.Count.EqualTo(1));
            Assert.That(editor.Blocks[0], Is.SameAs(list));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void DragSelectionAcrossListItemsSelectsText()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                - alpha
                - beta
                """),
            width: 320,
            height: 200);

        try
        {
            app.Pump();
            var list = editor!.Blocks[0];
            var paragraphs = list.GetEditableParagraphs().ToArray();
            Assert.That(paragraphs, Has.Length.EqualTo(2));
            var first = paragraphs[0];
            var second = paragraphs[1];

            var caret = editor.LocalToWindow(20, first.Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            app.Window.MovePointer(caret.X + 40, second.Top + 8, PointerButtons.Left);
            app.Pump();

            Assert.That(first.SelectionStart, Is.EqualTo(0));
            Assert.That(first.SelectionEnd, Is.EqualTo(first.Text.Length));
            Assert.That(second.SelectionStart, Is.EqualTo(0));
            Assert.That(second.SelectionEnd, Is.GreaterThan(0));

            app.Window.KeyDown(Keys.Back);
            app.Pump();

            var remaining = list.GetEditableParagraphs().ToArray();
            Assert.That(remaining, Has.Length.EqualTo(1));
            Assert.That(remaining[0].Text, Is.Empty);
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(remaining[0]));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void DragSelectionThroughListItemGapsKeepsSelection()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                - Task Item
                """),
            width: 320,
            height: 200);

        try
        {
            app.Pump();
            var list = editor!.Blocks[0];
            var first = list.GetEditableParagraphs().Single();

            var caret = editor.LocalToWindow(20, first.Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            app.Window.KeyDown(Keys.Control | Keys.End);
            app.Window.KeyDown(Keys.Return | Keys.Shift);
            app.Pump();
            app.Window.InputText("note");
            app.Pump();

            var paragraphs = list.GetEditableParagraphs().ToArray();
            var second = paragraphs[1];

            app.Window.PointerDown(caret.X, caret.Y);
            var gap = editor.LocalToWindow(60, first.Top + first.Height + 1);
            app.Window.MovePointer(gap.X, gap.Y, PointerButtons.Left);
            app.Pump();
            app.Window.MovePointer(caret.X + 40, second.Top + 8, PointerButtons.Left);
            app.Pump();

            Assert.That(first.SelectionEnd, Is.EqualTo(first.Text.Length));
            Assert.That(second.SelectionStart, Is.EqualTo(0));
            Assert.That(second.SelectionEnd, Is.GreaterThan(0));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void DragSelectionOverTaskCheckboxKeepsSelection()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                - [ ] Task Item
                """),
            width: 320,
            height: 200);

        try
        {
            app.Pump();
            var list = editor!.Blocks[0];
            var first = list.GetEditableParagraphs().Single();

            var caret = editor.LocalToWindow(60, first.Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            var checkbox = editor.LocalToWindow(8, first.Top + 4);
            app.Window.MovePointer(checkbox.X, checkbox.Y, PointerButtons.Left);
            app.Pump();

            Assert.That(first.SelectionStart, Is.EqualTo(first.SelectionEnd));
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(first));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void DragSelectionThroughTableCellBlankKeepsTextSelection()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                | A | B |
                | --- | --- |
                | first | second |
                """),
            width: 320,
            height: 200);

        try
        {
            app.Pump();
            var table = editor!.Blocks[0];
            var first = table.GetEditableParagraphs().Single(p => p.Text == "first");

            app.Window.PointerDown(10, first.Top + 8);
            app.Window.KeyDown(Keys.Control | Keys.End);
            app.Window.KeyDown(Keys.Return | Keys.Shift);
            app.Pump();
            app.Window.InputText("note");
            app.Pump();

            var second = table.GetEditableParagraphs().Single(p => p.Text == "note");

            app.Window.PointerDown(10, first.Top + 8);
            var anchor = first.CaretPosition;

            var gap = editor.LocalToWindow(10, first.Top + first.Height + 1);
            app.Window.MovePointer(gap.X, gap.Y, PointerButtons.Left);
            app.Pump();

            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(first));
            Assert.That(editor.SelectionManager.HasSelection, Is.False);

            var target = editor.LocalToWindow(100, second.Top + 8);
            app.Window.MovePointer(target.X, target.Y, PointerButtons.Left);
            app.Pump();

            Assert.That(first.SelectionStart, Is.EqualTo(anchor));
            Assert.That(first.SelectionEnd, Is.EqualTo(first.Text.Length));
            Assert.That(second.SelectionStart, Is.EqualTo(0));
            Assert.That(second.SelectionEnd, Is.GreaterThan(0));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void DragSelectionUpwardWithinTableCellParagraphs()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                | A | B |
                | --- | --- |
                | first | second |
                """),
            width: 320,
            height: 200);

        try
        {
            app.Pump();
            var table = editor!.Blocks[0];
            var first = table.GetEditableParagraphs().Single(p => p.Text == "first");

            app.Window.PointerDown(10, first.Top + 8);
            app.Window.KeyDown(Keys.Control | Keys.End);
            app.Window.KeyDown(Keys.Return | Keys.Shift);
            app.Pump();
            app.Window.InputText("note");
            app.Pump();

            var note = table.GetEditableParagraphs().Single(p => p.Text == "note");

            app.Window.PointerDown(100, note.Top + 8);
            var gap = editor.LocalToWindow(10, first.Top + first.Height + 1);
            app.Window.MovePointer(gap.X, gap.Y, PointerButtons.Left);
            app.Pump();
            var target = editor.LocalToWindow(6, first.Top + 8);
            app.Window.MovePointer(target.X, target.Y, PointerButtons.Left);
            app.Pump();

            Assert.That(first.SelectionStart, Is.EqualTo(0));
            Assert.That(first.SelectionEnd, Is.EqualTo(first.Text.Length));
            Assert.That(note.SelectionStart, Is.EqualTo(0));
            Assert.That(note.SelectionEnd, Is.EqualTo(note.Text.Length));
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(first));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void DragSelectionUpwardWithinTaskItemParagraphs()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                - [ ] Task item
                """),
            width: 320,
            height: 200);

        try
        {
            app.Pump();
            var list = editor!.Blocks[0];
            var taskItem = list.GetEditableParagraphs().Single();

            app.Window.PointerDown(25, taskItem.Top + 8);
            app.Window.KeyDown(Keys.Control | Keys.End);
            app.Window.KeyDown(Keys.Return | Keys.Shift);
            app.Pump();
            app.Window.InputText("aaa");
            app.Pump();

            var second = list.GetEditableParagraphs().Single(p => p.Text == "aaa");

            app.Window.PointerDown(100, second.Top + 8);
            var target = editor.LocalToWindow(21, taskItem.Top + 8);
            app.Window.MovePointer(target.X, target.Y, PointerButtons.Left);
            app.Pump();

            Assert.That(taskItem.SelectionStart, Is.EqualTo(0));
            Assert.That(taskItem.SelectionEnd, Is.EqualTo(taskItem.Text.Length));
            Assert.That(second.SelectionStart, Is.EqualTo(0));
            Assert.That(second.SelectionEnd, Is.EqualTo(second.Text.Length));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void BackspaceOnEmptyParagraphAfterTableDeletesIt()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                | A | B |
                | --- | --- |
                | first | second |
                """),
            width: 320,
            height: 200);

        try
        {
            app.Pump();
            var table = editor!.Blocks[0];
            var lastCell = table.GetEditableParagraphs().Last();

            var caret = editor.LocalToWindow(200, lastCell.Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            app.Window.KeyDown(Keys.Control | Keys.End);
            app.Window.KeyDown(Keys.Right);
            app.Pump();
            app.Window.KeyDown(Keys.Return);
            app.Pump();

            Assert.That(editor.Blocks, Has.Count.EqualTo(2));
            var empty = (MarkdownParagraphElement)editor.Blocks[1];
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(empty));

            app.Window.KeyDown(Keys.Back);
            app.Pump();

            Assert.That(editor.Blocks, Has.Count.EqualTo(1));
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(lastCell));
            Assert.That(editor.SelectionManager.CaretPosition, Is.EqualTo(lastCell.Text.Length));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void ReturnOnTrailingEmptyTopLevelListItemReplacesListWithParagraph()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                - [ ] Task item 1
                - [ ] Task item 2
                - [ ]
                """),
            width: 320,
            height: 200);

        try
        {
            app.Pump();
            var list = editor!.Blocks[0];
            var emptyItem = list.GetEditableParagraphs().Single(p => p.Text.Length == 0);

            var caret = editor.LocalToWindow(25, emptyItem.Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            app.Window.KeyDown(Keys.Return);
            app.Pump();

            Assert.That(editor.Blocks, Has.Count.EqualTo(2));
            Assert.That(editor.Blocks[0], Is.SameAs(list));
            Assert.That(list.GetEditableParagraphs().ToArray(), Has.Length.EqualTo(2));
            var paragraph = (MarkdownParagraphElement)editor.Blocks[1];
            Assert.That(paragraph.Text, Is.Empty);
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(paragraph));
            Assert.That(editor.Markdown.Split("[ ]").Length - 1, Is.EqualTo(2));

            app.Window.InputText("done");
            app.Pump();
            Assert.That(paragraph.Text, Is.EqualTo("done"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void ReturnOnOnlyEmptyListItemRemovesListAndCreatesParagraph()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(), "- [ ]"),
            width: 320,
            height: 120);

        try
        {
            app.Pump();
            var list = editor!.Blocks[0];
            var emptyItem = list.GetEditableParagraphs().Single();

            var caret = editor.LocalToWindow(25, emptyItem.Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            app.Window.KeyDown(Keys.Return);
            app.Pump();

            Assert.That(editor.Blocks, Has.Count.EqualTo(1));
            var paragraph = (MarkdownParagraphElement)editor.Blocks[0];
            Assert.That(paragraph.Text, Is.Empty);
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(paragraph));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void ReturnOnTrailingEmptyNestedItemPromotesToParentListItem()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                - parent
                  - child one
                  - child two
                  -
                """),
            width: 320,
            height: 240);

        try
        {
            app.Pump();
            var list = editor!.Blocks[0];
            var emptyItem = list.GetEditableParagraphs().Single(p => p.Text.Length == 0);

            var caret = editor.LocalToWindow(45, emptyItem.Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            app.Window.KeyDown(Keys.Return);
            app.Pump();

            Assert.That(editor.Blocks, Has.Count.EqualTo(1));
            var paragraphs = list.GetEditableParagraphs().ToArray();
            Assert.That(paragraphs, Has.Length.EqualTo(4));
            var promoted = paragraphs.Single(p => p.Text.Length == 0);
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(promoted));

            app.Window.InputText("new item");
            app.Pump();
            Assert.That(promoted.Text, Is.EqualTo("new item"));
            Assert.That(editor.Markdown, Does.Contain("new item"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void UndoRedoTypingAtEnd()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(), "Hello world"),
            width: 320,
            height: 200);

        try
        {
            app.Pump();
            var paragraph = (MarkdownParagraphElement)editor!.Blocks[0];
            app.Window.PointerDown(0, paragraph.Top + 8);
            app.Window.KeyDown(Keys.Control | Keys.End);
            app.Window.InputText("!");
            app.Pump();
            Assert.That(((MarkdownParagraphElement)editor.Blocks[0]).Text, Is.EqualTo("Hello world!"));

            app.Window.KeyDown(Keys.Control | Keys.Z);
            app.Pump();
            Assert.That(((MarkdownParagraphElement)editor.Blocks[0]).Text, Is.EqualTo("Hello world"));
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(editor.Blocks[0]));
            Assert.That(editor.SelectionManager.CaretPosition, Is.EqualTo("Hello world".Length));

            app.Window.KeyDown(Keys.Control | Keys.Y);
            app.Pump();
            Assert.That(((MarkdownParagraphElement)editor.Blocks[0]).Text, Is.EqualTo("Hello world!"));

            app.Window.KeyDown(Keys.Control | Keys.Z);
            app.Pump();
            Assert.That(((MarkdownParagraphElement)editor.Blocks[0]).Text, Is.EqualTo("Hello world"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void UndoRedoParagraphSplit()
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
            app.Window.KeyDown(Keys.Control | Keys.Home);
            for (var i = 0; i < "Hello ".Length; i++)
                app.Window.KeyDown(Keys.Right);

            app.Window.KeyDown(Keys.Return);
            app.Pump();
            Assert.That(editor.Blocks, Has.Count.EqualTo(2));
            Assert.That(((MarkdownParagraphElement)editor.Blocks[0]).Text, Is.EqualTo("Hello "));
            Assert.That(((MarkdownParagraphElement)editor.Blocks[1]).Text, Is.EqualTo("world again"));

            app.Window.KeyDown(Keys.Control | Keys.Z);
            app.Pump();
            Assert.That(editor.Blocks, Has.Count.EqualTo(1));
            Assert.That(((MarkdownParagraphElement)editor.Blocks[0]).Text, Is.EqualTo("Hello world again"));
            Assert.That(editor.Markdown, Does.Contain("**world**"));
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(editor.Blocks[0]));
            Assert.That(editor.SelectionManager.CaretPosition, Is.EqualTo("Hello ".Length));

            app.Window.KeyDown(Keys.Control | Keys.Y);
            app.Pump();
            Assert.That(editor.Blocks, Has.Count.EqualTo(2));
            Assert.That(((MarkdownParagraphElement)editor.Blocks[0]).Text, Is.EqualTo("Hello "));
            Assert.That(((MarkdownParagraphElement)editor.Blocks[1]).Text, Is.EqualTo("world again"));
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(editor.Blocks[1]));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void UndoRedoMergeParagraphs()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(), "First\n\nSecond"),
            width: 320,
            height: 200);

        try
        {
            app.Pump();
            Assert.That(editor!.Blocks, Has.Count.EqualTo(2));
            var second = (MarkdownParagraphElement)editor.Blocks[1];
            app.Window.PointerDown(0, second.Top + 8);
            app.Window.KeyDown(Keys.Back);
            app.Pump();
            Assert.That(editor.Blocks, Has.Count.EqualTo(1));
            Assert.That(((MarkdownParagraphElement)editor.Blocks[0]).Text, Is.EqualTo("FirstSecond"));

            app.Window.KeyDown(Keys.Control | Keys.Z);
            app.Pump();
            Assert.That(editor.Blocks, Has.Count.EqualTo(2));
            Assert.That(((MarkdownParagraphElement)editor.Blocks[0]).Text, Is.EqualTo("First"));
            Assert.That(((MarkdownParagraphElement)editor.Blocks[1]).Text, Is.EqualTo("Second"));
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(editor.Blocks[1]));

            app.Window.KeyDown(Keys.Control | Keys.Y);
            app.Pump();
            Assert.That(editor.Blocks, Has.Count.EqualTo(1));
            Assert.That(((MarkdownParagraphElement)editor.Blocks[0]).Text, Is.EqualTo("FirstSecond"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void UndoRedoInsertParagraphCommand()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(), "content"),
            width: 320,
            height: 200);

        try
        {
            app.Pump();
            var paragraph = (MarkdownParagraphElement)editor!.Blocks[0];
            app.Window.PointerDown(0, paragraph.Top + 8);
            app.Pump();

            editor.InsertParagraph();
            app.Pump();
            Assert.That(editor.Blocks, Has.Count.EqualTo(2));
            Assert.That(((MarkdownParagraphElement)editor.Blocks[1]).Text, Is.Empty);

            app.Window.KeyDown(Keys.Control | Keys.Z);
            app.Pump();
            Assert.That(editor.Blocks, Has.Count.EqualTo(1));
            Assert.That(((MarkdownParagraphElement)editor.Blocks[0]).Text, Is.EqualTo("content"));

            app.Window.KeyDown(Keys.Control | Keys.Y);
            app.Pump();
            Assert.That(editor.Blocks, Has.Count.EqualTo(2));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void UndoRedoListSplitAndItemMerge()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(), "- first item\n- second item"),
            width: 320,
            height: 200);

        try
        {
            app.Pump();
            var list = editor!.Blocks[0];
            var secondItem = list.GetEditableParagraphs().Last();
            var caret = editor.LocalToWindow(25, secondItem.Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            app.Window.KeyDown(Keys.Control | Keys.Home);

            app.Window.KeyDown(Keys.Return);
            app.Pump();
            Assert.That(editor.Blocks[0].GetEditableParagraphs().Select(p => p.Text),
                Is.EqualTo(new[] { "first item", "", "second item" }));

            app.Window.KeyDown(Keys.Control | Keys.Z);
            app.Pump();
            Assert.That(editor.Blocks, Has.Count.EqualTo(1));
            Assert.That(editor.Blocks[0].GetEditableParagraphs().Select(p => p.Text),
                Is.EqualTo(new[] { "first item", "second item" }));
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.Not.Null);
            Assert.That(editor.SelectionManager.ActiveParagraph!.Text, Is.EqualTo("second item"));
            Assert.That(editor.SelectionManager.CaretPosition, Is.EqualTo(0));

            app.Window.KeyDown(Keys.Control | Keys.Y);
            app.Pump();
            Assert.That(editor.Blocks[0].GetEditableParagraphs().Select(p => p.Text),
                Is.EqualTo(new[] { "first item", "", "second item" }));

            var lastItem = editor.Blocks[0].GetEditableParagraphs().Last();
            caret = editor.LocalToWindow(25, lastItem.Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            app.Window.KeyDown(Keys.Control | Keys.Home);
            app.Window.KeyDown(Keys.Back);
            app.Pump();
            Assert.That(editor.Blocks[0].GetEditableParagraphs().Select(p => p.Text),
                Is.EqualTo(new[] { "first item", "second item" }));

            app.Window.KeyDown(Keys.Control | Keys.Z);
            app.Pump();
            Assert.That(editor.Blocks[0].GetEditableParagraphs().Select(p => p.Text),
                Is.EqualTo(new[] { "first item", "", "second item" }));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void UndoRedoMergeListItemWithNestedList()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(), "- a\n- b\n  - n1"),
            width: 320,
            height: 240);

        try
        {
            app.Pump();
            var list = editor!.Blocks[0];
            var bItem = list.GetEditableParagraphs().Single(p => p.Text == "b");
            var caret = editor.LocalToWindow(25, bItem.Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            app.Window.KeyDown(Keys.Control | Keys.Home);
            app.Window.KeyDown(Keys.Back);
            app.Pump();

            Assert.That(editor.Blocks[0].GetEditableParagraphs().Select(p => p.Text),
                Is.EqualTo(new[] { "ab", "n1" }));

            app.Window.KeyDown(Keys.Control | Keys.Z);
            app.Pump();
            Assert.That(editor.Blocks[0].GetEditableParagraphs().Select(p => p.Text),
                Is.EqualTo(new[] { "a", "b", "n1" }));
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.Not.Null);
            Assert.That(editor.SelectionManager.ActiveParagraph!.Text, Is.EqualTo("b"));
            Assert.That(editor.SelectionManager.CaretPosition, Is.EqualTo(0));

            app.Window.KeyDown(Keys.Control | Keys.Y);
            app.Pump();
            Assert.That(editor.Blocks[0].GetEditableParagraphs().Select(p => p.Text),
                Is.EqualTo(new[] { "ab", "n1" }));
        }
        finally
        {
            app.Dispose();
        }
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

            app.Window.KeyDown(Keys.Control | Keys.Z);
            app.Pump();
            Assert.That(editor.Blocks[0].Block, Is.TypeOf<HeadingBlock>());
            Assert.That(((HeadingBlock)editor.Blocks[0].Block).Level, Is.EqualTo(2));
            Assert.That(editor.SelectionManager.CaretPosition, Is.EqualTo(9));

            app.Window.KeyDown(Keys.Control | Keys.Y);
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

    [Test]
    public void CodeBlockLanguageMenuUpdatesLanguageAndHighlight()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                ```text
                public class Hello {}
                ```
                """),
            width: 360,
            height: 480);

        try
        {
            app.Pump();
            var codeBlock = (MarkdownCodeBlockElement)editor!.Blocks[0];
            Assert.That(codeBlock.CurrentLanguage, Is.EqualTo("text"));
            Assert.That(codeBlock.LanguageButtonRect.Width, Is.GreaterThan(0));

            var labelRect = codeBlock.LanguageButtonRect;
            var labelPoint = editor.LocalToWindow(
                labelRect.Left + labelRect.Width / 2f,
                codeBlock.Top + labelRect.Top + labelRect.Height / 2f);
            app.Window.MovePointer(labelPoint.X, labelPoint.Y);
            app.Window.PointerDown(labelPoint.X, labelPoint.Y);
            app.Pump();
            Assert.That(editor.IsCodeLanguageMenuOpen, Is.True);

            var menu = editor.ActiveCodeLanguageMenu!;
            var menuOrigin = menu.LocalToWindow(0, 0);
            var itemX = menuOrigin.X + 10;
            var itemY = menuOrigin.Y + CodeLanguageMenu.PaddingVertical +
                        CodeLanguageMenu.ItemHeight + CodeLanguageMenu.ItemHeight / 2f;
            app.Window.MovePointer(itemX, itemY);
            app.Window.PointerDown(itemX, itemY);
            app.Window.PointerUp(itemX, itemY);
            app.Pump();

            Assert.That(editor.IsCodeLanguageMenuOpen, Is.False);
            Assert.That(codeBlock.CurrentLanguage, Is.EqualTo("csharp"));
            Assert.That(editor.Markdown, Does.StartWith("```csharp"));
            Assert.That(codeBlock.CodeSource, Does.Contain("public class Hello {}"));

            using var picture = app.Window.CapturePicture();
            Assert.That(picture.CullRect.Width, Is.EqualTo(360));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void CodeBlockLanguageMenuFallsBackToTextPlaceholderAndClosesOnOutsideClick()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                ```
                plain
                ```
                """),
            width: 360,
            height: 480);

        try
        {
            app.Pump();
            var codeBlock = (MarkdownCodeBlockElement)editor!.Blocks[0];
            Assert.That(codeBlock.CurrentLanguage, Is.Null);
            Assert.That(codeBlock.DisplayLanguage, Is.EqualTo("text"));
            Assert.That(codeBlock.LanguageButtonRect.Width, Is.GreaterThan(0));

            var labelRect = codeBlock.LanguageButtonRect;
            var labelPoint = editor.LocalToWindow(
                labelRect.Left + labelRect.Width / 2f,
                codeBlock.Top + labelRect.Top + labelRect.Height / 2f);
            app.Window.PointerDown(labelPoint.X, labelPoint.Y);
            app.Pump();
            Assert.That(editor.IsCodeLanguageMenuOpen, Is.True);

            // 再次点击语言标签关闭（不重弹）
            app.Window.PointerDown(labelPoint.X, labelPoint.Y);
            app.Pump();
            Assert.That(editor.IsCodeLanguageMenuOpen, Is.False);

            // 重新打开后点击空白处关闭
            app.Window.PointerDown(labelPoint.X, labelPoint.Y);
            app.Pump();
            Assert.That(editor.IsCodeLanguageMenuOpen, Is.True);
            app.Window.PointerDown(300, 400);
            app.Pump();
            Assert.That(editor.IsCodeLanguageMenuOpen, Is.False);
            Assert.That(codeBlock.CurrentLanguage, Is.Null);
        }
        finally
        {
            app.Dispose();
        }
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
    public void BackspaceOnSoleEmptyTaskItemRemovesWholeList()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                | Name | Value |
                | --- | --- |
                | First cell | Edit this cell |

                - [ ]
                """),
            width: 320,
            height: 240);

        try
        {
            app.Pump();
            Assert.That(editor!.Blocks, Has.Count.EqualTo(2));
            var list = editor.Blocks[1];
            var paragraph = list.GetEditableParagraphs().Single();
            Assert.That(paragraph.Text, Is.Empty);

            var caret = editor.LocalToWindow(25, paragraph.Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(paragraph));

            app.Window.KeyDown(Keys.Back);
            app.Pump();

            Assert.That(editor.Blocks, Has.Count.EqualTo(1));
            Assert.That(editor.Markdown, Does.Not.Contain("[ ]"));
            var table = editor.Blocks[0];
            var landing = table.GetEditableParagraphs().Last();
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(landing));
            Assert.That(editor.SelectionManager.CaretPosition, Is.EqualTo(landing.Text.Length));

            app.Window.KeyDown(Keys.Control | Keys.Z);
            app.Pump();

            Assert.That(editor.Blocks, Has.Count.EqualTo(2));
            Assert.That(editor.Markdown, Does.Contain("[ ]"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void BackspaceOnSoleEmptyOrderedItemRemovesWholeList()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                intro paragraph

                1.
                """),
            width: 320,
            height: 200);

        try
        {
            app.Pump();
            Assert.That(editor!.Blocks, Has.Count.EqualTo(2));
            var list = editor.Blocks[1];
            var paragraph = list.GetEditableParagraphs().Single();
            Assert.That(paragraph.Text, Is.Empty);

            var caret = editor.LocalToWindow(25, paragraph.Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(paragraph));

            app.Window.KeyDown(Keys.Back);
            app.Pump();

            Assert.That(editor.Blocks, Has.Count.EqualTo(1));
            var landing = (MarkdownParagraphElement)editor.Blocks[0];
            Assert.That(landing.Text, Is.EqualTo("intro paragraph"));
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(landing));
            Assert.That(editor.SelectionManager.CaretPosition, Is.EqualTo(landing.Text.Length));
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

    [Test]
    public void CodeCaretVerticalMoveClampsColumnAndKeepsInsertValid()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                ```text
                aaaaaaaaaaaaaaaaaaaa
                b
                ```
                """),
            width: 360,
            height: 220);

        try
        {
            app.Pump();
            var codeBlock = (MarkdownCodeBlockElement)editor!.Blocks[0];
            app.Window.PointerDown(100, codeBlock.Top + 48);
            app.Window.PointerUp(100, codeBlock.Top + 48);
            app.Pump();
            var session = codeBlock.Session;
            Assert.That(session, Is.Not.Null);
            Assert.That(session!.CaretLine, Is.EqualTo(0));

            for (var i = 0; i < 20; i++)
                app.Window.KeyDown(Keys.Right);
            app.Window.KeyDown(Keys.Down);
            app.Pump();

            Assert.That(session.CaretLine, Is.EqualTo(1));
            Assert.That(session.CaretColumn, Is.LessThanOrEqualTo(1));

            app.Window.InputText("x");
            app.Pump();
            Assert.That(codeBlock.CodeSource, Does.Contain("bx"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void UndoStackDropsOldestOperationsBeyondLimit()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(), ""),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            var paragraph = (MarkdownParagraphElement)editor!.Blocks[0];
            app.Window.PointerDown(0, paragraph.Top + 8);
            app.Pump();

            for (var i = 0; i < MarkdownUndoStack.MaxUndoDepth + 5; i++)
                app.Window.InputText("a");
            app.Pump();

            Assert.That(editor.UndoStack.UndoCount, Is.EqualTo(MarkdownUndoStack.MaxUndoDepth));

            for (var i = 0; i < MarkdownUndoStack.MaxUndoDepth; i++)
                app.Window.KeyDown(Keys.Control | Keys.Z);
            app.Pump();

            Assert.That(editor.UndoStack.CanUndo, Is.False);
            Assert.That(paragraph.Text, Is.EqualTo("aaaaa"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void TableCellAlignmentPositionsContentByColumnDefinition()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                | A | B | C |
                |:---|:---:|---:|
                | x | x | x |
                """),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            var table = (MarkdownTableBlockElement)editor!.Blocks[0];
            var bodyCells = table.GetEditableParagraphs().Skip(3).ToArray();
            Assert.That(bodyCells, Has.Length.EqualTo(3));

            Assert.That(bodyCells[0].TextAlign, Is.EqualTo(TextAlign.Left));
            Assert.That(bodyCells[1].TextAlign, Is.EqualTo(TextAlign.Center));
            Assert.That(bodyCells[2].TextAlign, Is.EqualTo(TextAlign.Right));

            // 对齐发生在段落内部（排版后 glyph 位置），首字符光标矩形依次右移
            var leftEdge = bodyCells[0].GetCaretRect().Left;
            var centerEdge = bodyCells[1].GetCaretRect().Left;
            var rightEdge = bodyCells[2].GetCaretRect().Left;
            Assert.That(leftEdge, Is.EqualTo(0f).Within(0.5f));
            Assert.That(centerEdge, Is.GreaterThan(leftEdge + 5f));
            Assert.That(rightEdge, Is.GreaterThan(centerEdge + 5f));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void TableColumnDefinitionWidthsSplitColumnsProportionally()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                | A | B |
                | --- | --- |
                | 1 | 2 |
                """),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            var table = (MarkdownTableBlockElement)editor!.Blocks[0];

            // 模拟 AST 显式相对列宽（Markdig grid 表格/手动构造场景）
            var tableBlock = (Table)editor.Blocks[0].Block;
            Assert.That(tableBlock.ColumnDefinitions, Has.Count.EqualTo(2));
            tableBlock.ColumnDefinitions[0].Width = 0.25f;
            tableBlock.ColumnDefinitions[1].Width = 0.75f;
            editor.Relayout();
            app.Pump();

            var bodyCells = table.GetEditableParagraphs().Skip(2).ToArray();
            var first = bodyCells[0];
            var second = bodyCells[1];
            Assert.That(first.Left, Is.EqualTo(6f).Within(0.01f));
            Assert.That(second.Left, Is.EqualTo(86f).Within(0.1f));
            Assert.That(first.Width, Is.EqualTo(68f).Within(0.1f)); // 80 - 2*CellPadding
            Assert.That(second.Width, Is.EqualTo(228f).Within(0.1f)); // 240 - 2*CellPadding

            using var picture = app.Window.CapturePicture();
            Assert.That(picture.CullRect.Width, Is.EqualTo(320));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void CodeBlockLongLineAutoScrollsHorizontallyToKeepCaretVisible()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                ```csharp
                x
                ```
                """),
            width: 360,
            height: 220);

        try
        {
            app.Pump();
            var codeBlock = (MarkdownCodeBlockElement)editor!.Blocks[0];
            app.Window.PointerDown(100, codeBlock.Top + 40);
            app.Window.PointerUp(100, codeBlock.Top + 40);
            app.Window.KeyDown(Keys.Control | Keys.End);
            app.Pump();

            // 超长输入：行宽远超编辑区，应自动横向滚动且光标保持在可视区内
            app.Window.InputText(string.Concat(Enumerable.Repeat("a", 80)));
            app.Pump();
            var session = codeBlock.Session!;
            Assert.That(session.ScrollX, Is.GreaterThan(0f));
            Assert.That(session.ScrollX, Is.LessThanOrEqualTo(session.MaxScrollX));

            var editorHeight = codeBlock.Height - MarkdownCodeBlockElement.HeaderHeight;
            var caret = session.GetCaretRect(MarkdownCodeBlockElement.HeaderHeight, codeBlock.Width, editorHeight);
            Assert.That(caret.Right, Is.LessThanOrEqualTo(codeBlock.Width));
            Assert.That(caret.Left, Is.GreaterThanOrEqualTo(0f));

            // 继续逐字输入，光标仍不越出右缘
            app.Window.InputText("b");
            app.Pump();
            caret = session.GetCaretRect(MarkdownCodeBlockElement.HeaderHeight, codeBlock.Width, editorHeight);
            Assert.That(caret.Right, Is.LessThanOrEqualTo(codeBlock.Width));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void CodeBlockEnterGrowsHeightWithoutClippingFirstLine()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                ```text
                hello
                ```
                """),
            width: 360,
            height: 220);

        try
        {
            app.Pump();
            var codeBlock = (MarkdownCodeBlockElement)editor!.Blocks[0];
            const float header = MarkdownCodeBlockElement.HeaderHeight;
            Assert.That(codeBlock.Height,
                Is.EqualTo(header + CodeEditSession.ContentHeight(1)).Within(0.01f));

            // 激活编辑并在行尾回车：行数 1 → 2，高度应随之增长
            app.Window.PointerDown(100, codeBlock.Top + 40);
            app.Window.PointerUp(100, codeBlock.Top + 40);
            app.Window.KeyDown(Keys.Control | Keys.End);
            app.Window.KeyDown(Keys.Return);
            app.Pump();

            Assert.That(codeBlock.Height,
                Is.EqualTo(header + CodeEditSession.ContentHeight(2)).Within(0.01f));
            var session = codeBlock.Session!;
            Assert.That(session.CaretLine, Is.EqualTo(1));
            Assert.That(session.ScrollY, Is.EqualTo(0f));

            app.Window.InputText("x");
            app.Pump();
            Assert.That(codeBlock.CodeSource, Is.EqualTo("hello\nx"));
            Assert.That(editor.Markdown, Does.Contain("hello\nx"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void CodeBlockHeightGrowsWithLinesUpToConfiguredMax()
    {
        var controller = new MarkdownEditorController();
        var content20 = "```text\n" + string.Join("\n",
            Enumerable.Range(1, 20).Select(i => "line" + i)) + "\n```";
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(controller, content20),
            width: 360,
            height: 520);

        try
        {
            app.Pump();
            Assert.That(editor!.Blocks, Has.Count.EqualTo(1));
            var codeBlock = (MarkdownCodeBlockElement)editor.Blocks[0];
            const float header = MarkdownCodeBlockElement.HeaderHeight;

            // 20 行内容：默认上限 15 行封顶
            Assert.That(codeBlock.Height,
                Is.EqualTo(header + CodeEditSession.ContentHeight(15)).Within(0.01f));

            // 上限调 6：6 行封顶
            controller.CodeBlockMaxVisibleLines = 6;
            app.Pump();
            Assert.That(codeBlock.Height,
                Is.EqualTo(header + CodeEditSession.ContentHeight(6)).Within(0.01f));

            // 非法值 0 夹紧为 1 行
            controller.CodeBlockMaxVisibleLines = 0;
            app.Pump();
            Assert.That(controller.CodeBlockMaxVisibleLines, Is.EqualTo(1));
            Assert.That(codeBlock.Height,
                Is.EqualTo(header + CodeEditSession.ContentHeight(1)).Within(0.01f));

            // 上限 25：高度随实际行数（20 行）增长
            controller.CodeBlockMaxVisibleLines = 25;
            app.Pump();
            Assert.That(codeBlock.Height,
                Is.EqualTo(header + CodeEditSession.ContentHeight(20)).Within(0.01f));

            // 3 行块按 3 行高
            editor.Markdown = "```text\na\nb\nc\n```";
            app.Pump();
            var three = (MarkdownCodeBlockElement)editor.Blocks[0];
            Assert.That(three.Height,
                Is.EqualTo(header + CodeEditSession.ContentHeight(3)).Within(0.01f));

            // 空代码块最少 1 行
            editor.Markdown = "```text\n```";
            app.Pump();
            var empty = (MarkdownCodeBlockElement)editor.Blocks[0];
            Assert.That(empty.Height,
                Is.EqualTo(header + CodeEditSession.ContentHeight(1)).Within(0.01f));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void CodeBlockDeleteWithHighlightLanguageDoesNotThrow()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                ```csharp
                ```
                """),
            width: 360,
            height: 220);

        try
        {
            app.Pump();
            var codeBlock = (MarkdownCodeBlockElement)editor!.Blocks[0];

            // 激活代码块编辑并输入关键字：csharp 有语法高亮，token 走行级缓存
            app.Window.PointerDown(100, codeBlock.Top + 40);
            app.Window.PointerUp(100, codeBlock.Top + 40);
            var session = codeBlock.Session!;
            app.Window.InputText("public");
            app.Pump();
            Assert.That(codeBlock.CodeSource, Is.EqualTo("public"));

            // 行内退格：回归测试，SetCaret 必须在 InvalidateFrom/InvalidateCacheFrom 之后，
            // 否则 EnsureCaretVisible 以旧 token 的 span 截取新文本会抛 ArgumentOutOfRange
            app.Window.KeyDown(Keys.Back);
            app.Pump();
            Assert.That(codeBlock.CodeSource, Is.EqualTo("publi"));

            // Home 到行首 + 前向删除（覆盖 DeleteForward 的同一顺序约束）
            app.Window.KeyDown(Keys.Home);
            app.Window.KeyDown(Keys.Delete);
            app.Pump();
            Assert.That(codeBlock.CodeSource, Is.EqualTo("ubli"));

            // 全选后删除（覆盖 DeleteSelectionCore 的同一顺序约束）
            app.Window.KeyDown(Keys.Control | Keys.A);
            app.Window.KeyDown(Keys.Back);
            app.Pump();
            Assert.That(codeBlock.CodeSource, Is.EqualTo(string.Empty));
            Assert.That(session.CaretLine, Is.EqualTo(0));
            Assert.That(session.CaretColumn, Is.EqualTo(0));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void TaskCheckboxUndoRestoresWhenActiveParagraphElsewhere()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                Intro

                - [ ] task item

                p1

                p2

                p3

                p4
                """),
            width: 320,
            height: 240);

        try
        {
            app.Pump();
            // 活动段落远离列表：撤销捕获依赖勾选入口显式传入的顶层块作用域
            var far = (MarkdownParagraphElement)editor!.Blocks[^1];
            app.Window.PointerDown(10, far.Top + 8);
            app.Pump();
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(far));

            var list = editor.Blocks[1];
            var taskParagraph = list.GetEditableParagraphs().Single();
            var checkbox = editor.LocalToWindow(8, taskParagraph.Top + 8);
            app.Window.PointerDown(checkbox.X, checkbox.Y);
            app.Window.PointerUp(checkbox.X, checkbox.Y);
            app.Pump();
            Assert.That(editor.Markdown, Does.Match(@"\[[xX]\] task item"));

            app.Window.KeyDown(Keys.Control | Keys.Z);
            app.Pump();
            Assert.That(editor.Markdown, Does.Contain("[ ] task item"));

            app.Window.KeyDown(Keys.Control | Keys.Y);
            app.Pump();
            Assert.That(editor.Markdown, Does.Match(@"\[[xX]\] task item"));
        }
        finally
        {
            app.Dispose();
        }
    }
}