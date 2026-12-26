using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using PixUI.Platform.Headless;
using PixUI.Markdown;

namespace PixUI.UnitTests.Markdown;

public sealed class MarkdownEditorClipboardTest
{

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

            Assert.That(await app.Window.Clipboard.ReadText(), Is.EqualTo("console.log(\"copy me\");"));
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
            await app.Window.Clipboard.WriteText("SENTINEL");
            app.Pump();
            var paragraph = (MarkdownParagraphElement)editor!.Blocks[0];
            app.Window.PointerDown(0, paragraph.Top + 8);
            app.Window.MovePointer(20, paragraph.Top + 8, PointerButtons.Left);
            var selectedEnd = paragraph.SelectionEnd;
            app.Window.PointerUp(20, paragraph.Top + 8);
            app.Pump();

            Assert.That(selectedEnd, Is.GreaterThan(0));
            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.C);
            app.Pump();

            Assert.That(await app.Window.Clipboard.ReadText(), Is.EqualTo("Hello world"[..selectedEnd]));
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
            await app.Window.Clipboard.WriteText("SENTINEL");
            app.Pump();
            var paragraph = (MarkdownParagraphElement)editor!.Blocks[0];
            app.Window.PointerDown(0, paragraph.Top + 8);
            app.Window.MovePointer(40, paragraph.Top + 8, PointerButtons.Left);
            var selectedEnd = paragraph.SelectionEnd;
            app.Window.PointerUp(40, paragraph.Top + 8);
            app.Pump();

            Assert.That(selectedEnd, Is.GreaterThan(0));
            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.C);
            app.Pump();

            var text = paragraph.Text;
            var expected = selectedEnd <= 4
                ? "**" + text[..selectedEnd] + "**"
                : "**bold**" + text[4..selectedEnd];
            Assert.That(await app.Window.Clipboard.ReadText(), Is.EqualTo(expected));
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
            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.C);
            app.Pump();

            var expectedCopied = selectedEnd <= 2
                ? "**" + "ab"[..selectedEnd] + "**"
                : "**ab**c";
            Assert.That(await app.Window.Clipboard.ReadText(), Is.EqualTo(expectedCopied));

            var second = (MarkdownParagraphElement)editor.Blocks[1];
            app.Window.PointerDown(0, second.Top + 8);
            app.Window.PointerUp(0, second.Top + 8);
            app.Pump();

            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.V);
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
            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.C);
            app.Pump();

            Assert.That(await app.Window.Clipboard.ReadText(), Is.EqualTo("Hello **world**"));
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
            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.C);
            app.Pump();

            Assert.That(await app.Window.Clipboard.ReadText(),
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
            await app.Window.Clipboard.WriteText("SENTINEL");
            app.Pump();
            var paragraph = (MarkdownParagraphElement)editor!.Blocks[0];
            app.Window.PointerDown(0, paragraph.Top + 8);
            app.Window.PointerUp(0, paragraph.Top + 8);
            app.Pump();

            Assert.That(editor.SelectionManager.HasSelection, Is.False);
            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.C);
            app.Pump();

            Assert.That(await app.Window.Clipboard.ReadText(), Is.EqualTo("SENTINEL"));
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
            await app.Window.Clipboard.WriteText("SENTINEL");
            app.Pump();
            var paragraph = (MarkdownParagraphElement)editor!.Blocks[0];
            app.Window.PointerDown(0, paragraph.Top + 8);
            app.Window.MovePointer(20, paragraph.Top + 8, PointerButtons.Left);
            var selectedEnd = paragraph.SelectionEnd;
            app.Window.PointerUp(20, paragraph.Top + 8);
            app.Pump();

            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.X);
            app.Pump();

            Assert.That(await app.Window.Clipboard.ReadText(), Is.EqualTo("Hello world"[..selectedEnd]));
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
            await app.Window.Clipboard.WriteText("**bold**");
            app.Pump();
            var paragraph = (MarkdownParagraphElement)editor!.Blocks[0];
            app.Window.PointerDown(0, paragraph.Top + 8);
            app.Window.KeyDown(Keys.End);
            app.Pump();

            Assert.That(paragraph.CaretPosition, Is.EqualTo(paragraph.Text.Length));
            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.V);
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
            await app.Window.Clipboard.WriteText("## Title");
            app.Pump();
            var paragraph = (MarkdownParagraphElement)editor!.Blocks[0];
            app.Window.PointerDown(0, paragraph.Top + 8);
            app.Window.KeyDown(Keys.Control | Keys.Home);
            for (var i = 0; i < 3; i++)
                app.Window.KeyDown(Keys.Right);
            app.Pump();

            Assert.That(paragraph.CaretPosition, Is.EqualTo(3));
            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.V);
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
            await app.Window.Clipboard.WriteText("XY");
            app.Pump();
            var paragraph = (MarkdownParagraphElement)editor!.Blocks[0];
            app.Window.PointerDown(0, paragraph.Top + 8);
            app.Window.MovePointer(20, paragraph.Top + 8, PointerButtons.Left);
            var selectedEnd = paragraph.SelectionEnd;
            app.Window.PointerUp(20, paragraph.Top + 8);
            app.Pump();

            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.V);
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
            await app.Window.Clipboard.WriteText("para one\n\npara two");
            app.Pump();
            var table = editor!.Blocks[0];
            var cellParagraph = table.GetEditableParagraphs().ElementAt(2);
            // content-fit 表宽=自然宽（窄于可用宽），硬编码 x 会脱靶表格；点击点锚定段落几何（Left+4=字符 0 内）
            app.Window.PointerDown(cellParagraph.Left + 4, cellParagraph.Top + 8);
            app.Window.PointerUp(cellParagraph.Left + 4, cellParagraph.Top + 8);
            app.Pump();

            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(cellParagraph));
            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.V);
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
            await app.Window.Clipboard.WriteText("!");
            app.Pump();
            var paragraph = (MarkdownParagraphElement)editor!.Blocks[0];
            app.Window.PointerDown(0, paragraph.Top + 8);
            app.Window.KeyDown(Keys.End);
            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.V);
            app.Pump();
            Assert.That(paragraph.Text, Is.EqualTo("Hello world!"));

            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.Z);
            app.Pump();
            Assert.That(paragraph.Text, Is.EqualTo("Hello world"));

            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.Y);
            app.Pump();
            Assert.That(paragraph.Text, Is.EqualTo("Hello world!"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public async Task PasteUnsupportedBlockStaysNoOp()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(), "Hello world"),
            width: 320,
            height: 160);

        try
        {
            await app.Window.Clipboard.WriteText("<div>html</div>");
            app.Pump();
            var paragraph = (MarkdownParagraphElement)editor!.Blocks[0];
            app.Window.PointerDown(0, paragraph.Top + 8);
            app.Window.KeyDown(Keys.End);
            app.Pump();

            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.V);
            app.Pump();

            // 粘贴未支持块（如 HTML 块）仍为空操作，文档不被修改
            Assert.That(editor.Blocks, Has.Count.EqualTo(1));
            Assert.That(editor.Markdown, Is.EqualTo("Hello world"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public async Task PasteQuoteBlockInsertsQuoteElement()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(), "Hello world"),
            width: 320,
            height: 160);

        try
        {
            await app.Window.Clipboard.WriteText("> quoted");
            app.Pump();
            var paragraph = (MarkdownParagraphElement)editor!.Blocks[0];
            app.Window.PointerDown(0, paragraph.Top + 8);
            app.Window.KeyDown(Keys.End);
            app.Pump();

            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.V);
            app.Pump();

            // 引用块现已支持：粘贴在光标后插入引用元素，原文档内容保留
            Assert.That(editor.Blocks, Has.Count.EqualTo(2));
            Assert.That(editor.Blocks[1], Is.InstanceOf<MarkdownQuoteBlockElement>());
            Assert.That(editor.Markdown, Does.Contain("> quoted"));
        }
        finally
        {
            app.Dispose();
        }
    }
}