using System;
using System.Linq;
using NUnit.Framework;
using PixUI.Platform.Headless;
using PixUI.Markdown;

namespace PixUI.UnitTests.Markdown;

public sealed class MarkdownEditorQuoteTest
{
    [Test]
    public void QuoteParsesToQuoteBlockElement()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                > hello quote
                """),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            var quote = editor!.Blocks[0];
            Assert.That(quote, Is.InstanceOf<MarkdownQuoteBlockElement>());

            var paragraphs = quote.GetEditableParagraphs().ToArray();
            Assert.That(paragraphs, Has.Length.EqualTo(1));
            Assert.That(paragraphs[0].Text, Is.EqualTo("hello quote"));
            Assert.That(editor.Markdown, Does.Contain("> hello quote"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void QuoteParagraphTextEditSyncsToMarkdown()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                > hello quote
                """),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            var quote = editor!.Blocks[0];
            var paragraph = quote.GetEditableParagraphs().Single();

            var hit = editor.HitTestBlock(paragraph.Left + 5, paragraph.Top + 8);
            Assert.That(hit?.Block, Is.SameAs(quote));
            Assert.That(hit?.Target, Is.SameAs(paragraph));

            var caret = editor.LocalToWindow(paragraph.Left + 5, paragraph.Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            app.Window.KeyDown(Keys.Control | Keys.Home);
            app.Window.InputText("X");
            app.Pump();

            Assert.That(paragraph.Text, Is.EqualTo("Xhello quote"));
            Assert.That(editor.Markdown, Does.Contain("> Xhello quote"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void QuoteBarHitSelectsWholeBlock()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                > hello quote
                """),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            var quote = editor!.Blocks[0];
            var paragraph = quote.GetEditableParagraphs().Single();

            // 竖条区域（x 在 0..QuoteBarWidth 内）未命中段落，按整块命中
            var hit = editor.HitTestBlock(1, paragraph.Top + 8);
            Assert.That(hit?.Block, Is.SameAs(quote));
            Assert.That(hit?.Target, Is.Null);
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void ReturnSplitsQuoteParagraphWithinQuote()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                > alpha
                """),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            var quote = editor!.Blocks[0];
            var paragraph = quote.GetEditableParagraphs().Single();

            var caret = editor.LocalToWindow(paragraph.Left + 5, paragraph.Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            app.Window.KeyDown(Keys.Control | Keys.End);
            app.Window.KeyDown(Keys.Return);
            app.Pump();

            var paragraphs = quote.GetEditableParagraphs().ToArray();
            Assert.That(paragraphs, Has.Length.EqualTo(2));
            Assert.That(paragraphs[0].Text, Is.EqualTo("alpha"));
            Assert.That(paragraphs[1].Text, Is.Empty);
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(paragraphs[1]));
            // 拆出的段落仍在同一引用容器内（序列化两行都带 > 前缀）
            var quoteLines = editor.Markdown
                .Split(new[] { "\r\n", "\n" }, StringSplitOptions.None)
                .Count(line => line.StartsWith(">"));
            Assert.That(quoteLines, Is.EqualTo(2));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void ReturnThenUndoRestoresSingleQuoteParagraph()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                > alpha
                """),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            var quote = editor!.Blocks[0];
            var paragraph = quote.GetEditableParagraphs().Single();

            var caret = editor.LocalToWindow(paragraph.Left + 5, paragraph.Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            app.Window.KeyDown(Keys.Control | Keys.End);
            app.Window.KeyDown(Keys.Return);
            app.Pump();
            Assert.That(quote.GetEditableParagraphs().Count(), Is.EqualTo(2));

            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.Z);
            app.Pump();

            // 撤销经 RecreateBlockElementAt 重建引用元素，须重新获取
            var quoteAfterUndo = editor.Blocks[0];
            Assert.That(quoteAfterUndo, Is.InstanceOf<MarkdownQuoteBlockElement>());
            var paragraphs = quoteAfterUndo.GetEditableParagraphs().ToArray();
            Assert.That(paragraphs, Has.Length.EqualTo(1));
            Assert.That(paragraphs[0].Text, Is.EqualTo("alpha"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void BackspaceAtQuoteLineStartMergesWithPreviousParagraph()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                > alpha
                >
                > beta
                """),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            var quote = editor!.Blocks[0];
            var paragraphs = quote.GetEditableParagraphs().ToArray();
            Assert.That(paragraphs, Has.Length.EqualTo(2));

            var caret = editor.LocalToWindow(paragraphs[1].Left + 5, paragraphs[1].Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            app.Window.KeyDown(Keys.Home);
            app.Window.KeyDown(Keys.Back);
            app.Pump();

            var merged = quote.GetEditableParagraphs().ToArray();
            Assert.That(merged, Has.Length.EqualTo(1));
            Assert.That(merged[0].Text, Is.EqualTo("alphabeta"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void BackspaceAtFirstQuoteParagraphIsNoOp()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                > alpha
                """),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            var quote = editor!.Blocks[0];
            var paragraph = quote.GetEditableParagraphs().Single();

            var caret = editor.LocalToWindow(paragraph.Left + 5, paragraph.Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            app.Window.KeyDown(Keys.Home);
            app.Window.KeyDown(Keys.Back);
            app.Pump();

            Assert.That(editor.Blocks, Has.Count.EqualTo(1));
            Assert.That(editor.Blocks[0], Is.SameAs(quote));
            Assert.That(quote.GetEditableParagraphs().Single().Text, Is.EqualTo("alpha"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void NestedQuoteIsSupportedWithDeeperIndent()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                > alpha
                > > beta
                """),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            var quote = editor!.Blocks[0];
            Assert.That(quote, Is.InstanceOf<MarkdownQuoteBlockElement>());

            var paragraphs = quote.GetEditableParagraphs().ToArray();
            Assert.That(paragraphs, Has.Length.EqualTo(2));
            Assert.That(paragraphs[0].Text, Is.EqualTo("alpha"));
            Assert.That(paragraphs[1].Text, Is.EqualTo("beta"));
            Assert.That(paragraphs[1].Left, Is.GreaterThan(paragraphs[0].Left));
            Assert.That(editor.Markdown, Does.Contain("> > beta"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void QuoteWithListChildFallsBackToPlaceholder()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                > - item
                """),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            // 引用内含列表等不支持的子块时整块降级为占位，文档内容与序列化保留
            Assert.That(editor!.Blocks[0], Is.InstanceOf<MarkdownUnsupportedBlockElement>());
            Assert.That(editor.Markdown, Does.Contain("- item"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void ControlHomeMovesToFirstParagraphInQuoteContainer()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                > alpha
                >
                > beta
                """),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            var quote = editor!.Blocks[0];
            var paragraphs = quote.GetEditableParagraphs().ToArray();

            var caret = editor.LocalToWindow(paragraphs[1].Left + 5, paragraphs[1].Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(paragraphs[1]));

            app.Window.KeyDown(Keys.Control | Keys.Home);
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(paragraphs[0]));
        }
        finally
        {
            app.Dispose();
        }
    }
}
