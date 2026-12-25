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
    public void QuoteWithListChildRendersListElementAndSyncsEdits()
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
            // 引用内列表现已组合复用为列表元素，不再整块降级为占位
            var quote = (MarkdownQuoteBlockElement)editor!.Blocks[0];
            Assert.That(quote.ChildElements[0], Is.InstanceOf<MarkdownListBlockElement>());

            var paragraphs = quote.GetEditableParagraphs().ToArray();
            Assert.That(paragraphs, Has.Length.EqualTo(1));
            Assert.That(paragraphs[0].Text, Is.EqualTo("item"));

            var caret = editor.LocalToWindow(paragraphs[0].Left + 5, paragraphs[0].Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            app.Window.KeyDown(Keys.Control | Keys.Home);
            app.Window.InputText("X");
            app.Pump();

            Assert.That(editor.Markdown, Does.Contain("- Xitem"));
            using (var picture = app.Window.CapturePicture())
                Assert.That(picture.CullRect.Width, Is.EqualTo(320));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void QuoteListChildReturnSplitsItemWithinQuote()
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
            var quote = (MarkdownQuoteBlockElement)editor!.Blocks[0];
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
            // 拆出的新项仍在引用内同一列表中（列表子元素仍为一个）
            Assert.That(quote.ChildElements, Has.Count.EqualTo(1));
            // AST 结构断言：列表已含两项、引用子块未变
            // （空的非任务列表项不被 NormalizeRenderer 序列化，属顶层与引用内一致的既有行为，不断言序列化文本）
            var listBlock = (Markdig.Syntax.ListBlock)quote.ChildElements[0].Block;
            Assert.That(listBlock.Count, Is.EqualTo(2));
            Assert.That(((Markdig.Syntax.QuoteBlock)quote.Block).Count, Is.EqualTo(1));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void QuoteTrailingEmptyItemReturnStaysInsideQuote()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                > -
                """),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            // 尾部空列表项退出：落点段落在引用内列表之后新建，引用保持顶层不被摘除（退出保持在引用内）
            app.Window.KeyDown(Keys.Return);
            app.Pump();

            Assert.That(editor!.Blocks, Has.Count.EqualTo(1));
            var quote = (MarkdownQuoteBlockElement)editor.Blocks[0];
            var paragraphs = quote.GetEditableParagraphs().ToArray();
            Assert.That(paragraphs, Has.Length.EqualTo(1));
            Assert.That(paragraphs[0].Text, Is.Empty);
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(paragraphs[0]));
            Assert.That(editor.Markdown, Does.Not.Contain("-"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void QuoteCodeBlockChildRendersAndEditsWithRelayout()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                > ```text
                > var x = 1;
                > ```
                """),
            width: 320,
            height: 240);

        try
        {
            app.Pump();
            var quote = (MarkdownQuoteBlockElement)editor!.Blocks[0];
            var code = (MarkdownCodeBlockElement)quote.ChildElements[0];

            // 点击代码编辑区进入编辑态，行首输入后回车增行
            var point = editor.LocalToWindow(code.Left + 2, code.Top + MarkdownCodeBlockElement.HeaderHeight + 4);
            app.Window.PointerDown(point.X, point.Y);
            app.Window.InputText("X");
            app.Pump();
            Assert.That(editor.Markdown, Does.Contain("Xvar x = 1;"));

            var heightBefore = quote.Height;
            app.Window.KeyDown(Keys.Return);
            app.Pump();

            // 代码编辑后经回调触发整体重布局：引用高度随代码行数增长（验证代码块回调递归初始化）
            Assert.That(quote.Height, Is.GreaterThan(heightBefore));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void QuoteTableChildRendersAndEditsCell()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                > | H1 | H2 |
                > | --- | --- |
                > | a | b |
                """),
            width: 320,
            height: 200);

        try
        {
            app.Pump();
            var quote = (MarkdownQuoteBlockElement)editor!.Blocks[0];
            Assert.That(quote.ChildElements[0], Is.InstanceOf<MarkdownTableBlockElement>());

            var paragraphs = quote.GetEditableParagraphs().ToArray();
            Assert.That(paragraphs, Has.Length.EqualTo(4));

            // 「a」单元格段落（文档顺序第3个）：点击定位后输入
            var cellParagraph = paragraphs[2];
            Assert.That(cellParagraph.Text, Is.EqualTo("a"));
            var caret = editor.LocalToWindow(cellParagraph.Left + 3, cellParagraph.Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            app.Window.KeyDown(Keys.Control | Keys.Home);
            app.Window.InputText("X");
            app.Pump();

            Assert.That(editor.Markdown, Does.Contain("Xa"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void QuoteThematicBreakChildHitsWithQuoteAsOwner()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                > text
                >
                > ---
                """),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            var quote = (MarkdownQuoteBlockElement)editor!.Blocks[0];
            Assert.That(quote.ChildElements, Has.Count.EqualTo(2));
            Assert.That(quote.ChildElements[1], Is.InstanceOf<MarkdownThematicBreakElement>());

            var thematicBreak = (MarkdownThematicBreakElement)quote.ChildElements[1];
            var hit = editor.HitTestBlock(thematicBreak.Left + 5, thematicBreak.Top + 8);
            Assert.That(hit, Is.Not.Null);
            Assert.That(hit!.Value.Block, Is.SameAs(thematicBreak));
            // 嵌套命中结果盖顶层属主：整块选择/插入锚点均落在引用上
            Assert.That(hit.Value.Owner, Is.SameAs(quote));
            Assert.That(hit.Value.Target, Is.Null);
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void QuoteListReturnThenUndoRedoRoundTrips()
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
            var quote = (MarkdownQuoteBlockElement)editor!.Blocks[0];
            var paragraph = quote.GetEditableParagraphs().Single();

            var caret = editor.LocalToWindow(paragraph.Left + 5, paragraph.Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            app.Window.KeyDown(Keys.Control | Keys.End);
            app.Window.KeyDown(Keys.Return);
            app.Pump();
            Assert.That(quote.GetEditableParagraphs().Count(), Is.EqualTo(2));

            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.Z);
            app.Pump();

            // 撤销经顶层属主重建引用元素，须重新获取
            var quoteAfterUndo = editor.Blocks[0];
            Assert.That(quoteAfterUndo, Is.InstanceOf<MarkdownQuoteBlockElement>());
            var paragraphsAfterUndo = ((MarkdownQuoteBlockElement)quoteAfterUndo).GetEditableParagraphs().ToArray();
            Assert.That(paragraphsAfterUndo, Has.Length.EqualTo(1));
            Assert.That(paragraphsAfterUndo[0].Text, Is.EqualTo("alpha"));

            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.Y);
            app.Pump();
            Assert.That(editor.Blocks[0], Is.InstanceOf<MarkdownQuoteBlockElement>());
            Assert.That(((MarkdownQuoteBlockElement)editor.Blocks[0]).GetEditableParagraphs().Count(),
                Is.EqualTo(2));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void QuoteWithMixedChildrenRendersTaskLogShape()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                **AI思考**

                > Bool works. Next, add fields.
                >
                > InventoryBatch:
                > - Id: Int32
                > - BatchNo: String
                >
                > Execute all in parallel.
                """),
            width: 320,
            height: 320);

        try
        {
            app.Pump();
            Assert.That(editor!.Blocks[0], Is.InstanceOf<MarkdownParagraphElement>());
            var quote = (MarkdownQuoteBlockElement)editor.Blocks[1];

            // 任务日志形态：段落与列表在引用内共存，全程无占位降级
            Assert.That(quote.ChildElements.All(child => child is not MarkdownUnsupportedBlockElement), Is.True);
            var paragraphs = quote.GetEditableParagraphs().ToArray();
            Assert.That(paragraphs, Has.Length.EqualTo(5));
            Assert.That(editor.Markdown, Does.Contain("- Id: Int32"));

            using (var picture = app.Window.CapturePicture())
                Assert.That(picture.CullRect.Width, Is.EqualTo(320));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void NestedThematicBreakSelectionDeletesOnlyThatBlock()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                > text
                >
                > ---
                >
                > tail
                """),
            width: 320,
            height: 200);

        try
        {
            app.Pump();
            var quote = (MarkdownQuoteBlockElement)editor!.Blocks[0];
            Assert.That(quote.ChildElements, Has.Count.EqualTo(3));
            var paragraphs = quote.GetEditableParagraphs().ToArray();
            Assert.That(paragraphs, Has.Length.EqualTo(2));
            var thematicBreak = (MarkdownThematicBreakElement)quote.ChildElements[1];

            // 段落锚点 + 嵌套分隔线焦点：跨块选区可单独覆盖引用内原子块
            var anchor = editor.LocalToWindow(paragraphs[0].Left + 5, paragraphs[0].Top + 8);
            app.Window.PointerDown(anchor.X, anchor.Y);
            var focus = editor.LocalToWindow(thematicBreak.Left + 5, thematicBreak.Top + 8);
            app.Window.MovePointer(focus.X, focus.Y, PointerButtons.Left);
            Assert.That(editor.SelectionManager.HasSelection, Is.True);
            app.Window.PointerUp(focus.X, focus.Y);
            app.Window.KeyDown(Keys.Delete);
            app.Pump();

            // 仅分隔线子块被移除：引用仍在顶层，其余子块均为段落且尾段保留
            Assert.That(editor.Blocks, Has.Count.EqualTo(1));
            var quoteAfterDelete = (MarkdownQuoteBlockElement)editor.Blocks[0];
            Assert.That(quoteAfterDelete.ChildElements.All(child => child is MarkdownParagraphElement), Is.True);
            Assert.That(quoteAfterDelete.ChildElements, Has.Count.EqualTo(2));
            var paragraphsAfterDelete = quoteAfterDelete.GetEditableParagraphs().ToArray();
            Assert.That(paragraphsAfterDelete[^1].Text, Is.EqualTo("tail"));

            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.Z);
            app.Pump();
            var quoteAfterUndo = (MarkdownQuoteBlockElement)editor.Blocks[0];
            Assert.That(quoteAfterUndo.ChildElements, Has.Count.EqualTo(3));
            Assert.That(quoteAfterUndo.ChildElements[1], Is.InstanceOf<MarkdownThematicBreakElement>());
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void NestedCodeBlockSelectionDeletesOnlyThatBlock()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                > note
                >
                > ```text
                > c
                > ```
                """),
            width: 320,
            height: 240);

        try
        {
            app.Pump();
            var quote = (MarkdownQuoteBlockElement)editor!.Blocks[0];
            Assert.That(quote.ChildElements, Has.Count.EqualTo(2));
            var paragraph = quote.GetEditableParagraphs().Single();
            var code = (MarkdownCodeBlockElement)quote.ChildElements[1];

            var anchor = editor.LocalToWindow(paragraph.Left + 5, paragraph.Top + 8);
            app.Window.PointerDown(anchor.X, anchor.Y);
            // 落在代码块标题区中部（HeaderHeight 之上）按原子块命中，不进入代码编辑
            var focus = editor.LocalToWindow(code.Left + code.Width / 2,
                code.Top + MarkdownCodeBlockElement.HeaderHeight / 2);
            app.Window.MovePointer(focus.X, focus.Y, PointerButtons.Left);
            Assert.That(editor.SelectionManager.HasSelection, Is.True);
            app.Window.PointerUp(focus.X, focus.Y);
            app.Window.KeyDown(Keys.Delete);
            app.Pump();

            var quoteAfterDelete = (MarkdownQuoteBlockElement)editor.Blocks[0];
            Assert.That(quoteAfterDelete.ChildElements, Has.Count.EqualTo(1));
            Assert.That(quoteAfterDelete.ChildElements[0], Is.InstanceOf<MarkdownParagraphElement>());
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void QuoteCrossContainerSelectionDeleteMergesAll()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                > alpha
                >
                > - one
                > - two
                >
                > beta
                """),
            width: 320,
            height: 240);

        try
        {
            app.Pump();
            var quote = (MarkdownQuoteBlockElement)editor!.Blocks[0];
            Assert.That(quote.ChildElements, Has.Count.EqualTo(3));
            var paragraphs = quote.GetEditableParagraphs().ToArray();
            Assert.That(paragraphs, Has.Length.EqualTo(4));
            var beta = paragraphs[3];
            Assert.That(beta.Text, Is.EqualTo("beta"));

            // 点击段落左缘使锚点光标落在 0：选区覆盖 alpha 全文并途经列表与 beta
            var anchor = editor.LocalToWindow(paragraphs[0].Left + 2, paragraphs[0].Top + 8);
            app.Window.PointerDown(anchor.X, anchor.Y);
            var focus = editor.LocalToWindow(beta.Left + 2, beta.Top + 8);
            app.Window.MovePointer(focus.X, focus.Y, PointerButtons.Left);
            Assert.That(editor.SelectionManager.HasSelection, Is.True);
            app.Window.PointerUp(focus.X, focus.Y);
            app.Window.KeyDown(Keys.Delete);
            app.Pump();

            // 同一引用内跨容器合并：列表项按序抽出并入锚点段落，清空的列表级联移除
            Assert.That(editor.Blocks, Has.Count.EqualTo(1));
            var quoteAfterDelete = (MarkdownQuoteBlockElement)editor.Blocks[0];
            Assert.That(quoteAfterDelete.ChildElements, Has.Count.EqualTo(1));
            var merged = quoteAfterDelete.GetEditableParagraphs().ToArray();
            Assert.That(merged, Has.Length.EqualTo(1));
            Assert.That(merged[0].Text, Is.EqualTo("onetwobeta"));

            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.Z);
            app.Pump();
            var quoteAfterUndo = (MarkdownQuoteBlockElement)editor.Blocks[0];
            Assert.That(quoteAfterUndo.ChildElements, Has.Count.EqualTo(3));
            Assert.That(quoteAfterUndo.GetEditableParagraphs().Count(), Is.EqualTo(4));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void QuoteDirectParagraphBackspaceMergesIntoListLastItem()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                > - one
                >
                > beta
                """),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            var quote = (MarkdownQuoteBlockElement)editor!.Blocks[0];
            Assert.That(quote.ChildElements, Has.Count.EqualTo(2));
            var paragraphs = quote.GetEditableParagraphs().ToArray();
            Assert.That(paragraphs, Has.Length.EqualTo(2));
            var beta = paragraphs[1];
            Assert.That(beta.Text, Is.EqualTo("beta"));

            var caret = editor.LocalToWindow(beta.Left + 5, beta.Top + 8);
            app.Window.PointerDown(caret.X, caret.Y);
            app.Window.KeyDown(Keys.Home);
            app.Window.KeyDown(Keys.Back);
            app.Pump();

            // 直接段落段首回退：并入前一容器子级（列表）的末段，列表项文本变为 onebeta
            var merged = quote.GetEditableParagraphs().ToArray();
            Assert.That(merged, Has.Length.EqualTo(1));
            Assert.That(merged[0].Text, Is.EqualTo("onebeta"));
            Assert.That(editor.Markdown, Does.Contain("- onebeta"));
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
