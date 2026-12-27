using System.Linq;
using NUnit.Framework;
using PixUI.Platform.Headless;
using PixUI.Markdown;
using Markdig.Extensions.Tables;

namespace PixUI.UnitTests.Markdown;

public sealed class MarkdownEditorTableTest
{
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
            var hit = editor.HitTestBlock(paragraph.Left + 4, paragraphY);
            Assert.That(hit?.Block, Is.SameAs(table));
            Assert.That(hit?.Target, Is.SameAs(paragraph));

            // 点击格内落光标后以 Ctrl+End 对齐文本末端（内容矩形右缘的边缘 glyph 定位受字体度量影响）
            app.Window.PointerDown(paragraph.Left + 4, paragraphY);
            app.Window.KeyDown(Keys.Control | Keys.End);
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
            // 拖拽端点锚定段落几何：硬编码像素会随平台字体度量漂移（macOS 下字符 n 更窄），
            // 导致选区起点落到第二个字符；Left+1 必为字符 0，Left+Width 超出文本末端且仍在同一单元格内
            app.Window.PointerDown(nextParagraph.Left + 1, nextY);
            // 拖拽终点内缩 1px：恰在 Width 边界时浮点取整可能落到段落外导致选区为空
            app.Window.MovePointer(nextParagraph.Left + nextParagraph.Width - 1, nextY, PointerButtons.Left);
            app.Window.PointerUp(nextParagraph.Left + nextParagraph.Width - 1, nextY);
            editor.ToggleBold();
            app.Pump();
            Assert.That(editor.Markdown, Does.Contain("**next**"));

            // 点击段落起点（Left+1 为字符 0），段首退格才会与上一段合并
            app.Window.PointerDown(nextParagraph.Left + 1, nextY);
            app.Window.PointerUp(nextParagraph.Left + 1, nextY);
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
            // 自然宽表格：垂直导航按光标 X 选列；先 Home 让光标回到行首，稳定落入最左列
            app.Window.KeyDown(Keys.Home);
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

            app.Window.PointerDown(firstCell.Left + 2, firstCell.Top + 8);
            app.Window.PointerUp(firstCell.Left + 2, firstCell.Top + 8);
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

            // 自然宽表格：点击末格内容矩形右缘（光标落文本末端）
            app.Window.PointerDown(lastCell.Left + lastCell.Width, lastCell.Top + 8);
            app.Window.PointerUp(lastCell.Left + lastCell.Width, lastCell.Top + 8);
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
            // 自然宽表格：点击末格内容矩形右缘（光标落文本末端）
            app.Window.PointerDown(lastCell.Left + lastCell.Width, lastCell.Top + 8);
            app.Window.PointerUp(lastCell.Left + lastCell.Width, lastCell.Top + 8);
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

            // 自然宽表格：拖拽终点锚定 note 段落内容矩形右缘
            var target = editor.LocalToWindow(second.Left + second.Width, second.Top + 8);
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
                | a much longer first cell | other |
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

            // content-fit 列宽=最长格文本；首列加富余行制造宽度富余：
            // 点击格内右缘（越过文本末端）glyph 钳制到末端 → 拖拽锚点=文本末端；向上拖拽路径不再经过段落空洞
            // （空洞保持选区的行为已由 DragSelectionThroughTableCellBlank 覆盖）
            app.Window.PointerDown(note.Left + note.Width - 1, note.Top + 8);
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

            // 自然宽表格：以末格内容矩形右缘为点击点（光标落文本末端）
            var caret = editor.LocalToWindow(lastCell.Left + lastCell.Width, lastCell.Top + 8);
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
    public void TableCellAlignmentPositionsContentByColumnDefinition()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                | A | B | C |
                |:---|:---:|---:|
                | x | a wider centered cell | a wider right cell |
                | y | y | y |
                """),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            var table = (MarkdownTableBlockElement)editor!.Blocks[0];
            var bodyCells = table.GetEditableParagraphs().Skip(3).ToArray();
            Assert.That(bodyCells, Has.Length.EqualTo(6));

            Assert.That(bodyCells[0].TextAlign, Is.EqualTo(TextAlign.Left));
            Assert.That(bodyCells[1].TextAlign, Is.EqualTo(TextAlign.Center));
            Assert.That(bodyCells[2].TextAlign, Is.EqualTo(TextAlign.Right));

            // 对齐发生在段落内部（排版后 glyph 位置）；内容自适应下列宽=该列最大固有宽，
            // 第二行短单元格在列内有富余，首字符光标矩形依次右移
            var leftEdge = bodyCells[3].GetCaretRect().Left;
            var centerEdge = bodyCells[4].GetCaretRect().Left;
            var rightEdge = bodyCells[5].GetCaretRect().Left;
            Assert.That(leftEdge, Is.LessThan(3f));
            Assert.That(centerEdge, Is.GreaterThan(leftEdge + 5f));
            Assert.That(rightEdge, Is.GreaterThan(centerEdge + 5f));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void TableColumnWidthsFollowContentFit()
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

            // 模拟 AST 显式相对列宽（Markdig grid 表格/手动构造场景）：
            // 内容自适应改造后声明的 Width 不再参与布局
            var tableBlock = (Table)editor.Blocks[0].Block;
            Assert.That(tableBlock.ColumnDefinitions, Has.Count.EqualTo(2));
            tableBlock.ColumnDefinitions[0].Width = 0.25f;
            tableBlock.ColumnDefinitions[1].Width = 0.75f;
            editor.Relayout();
            app.Pump();

            var bodyCells = table.GetEditableParagraphs().Skip(2).ToArray();
            var first = bodyCells[0];
            var second = bodyCells[1];
            // 内容自适应：列宽=该列最大固有宽（单字符格），自然宽不再拉伸至 320
            Assert.That(first.Left, Is.EqualTo(MarkdownTableRender.CellPadding).Within(0.01f));
            Assert.That(first.Width, Is.LessThan(20f));
            Assert.That(second.Width, Is.EqualTo(first.Width).Within(2f));
            Assert.That(second.Left,
                Is.EqualTo(first.Left + first.Width + MarkdownTableRender.CellPadding * 2)
                    .Within(0.5f));
            Assert.That(table.Width, Is.LessThan(320f));

            using var picture = app.Window.CapturePicture();
            Assert.That(picture.CullRect.Width, Is.EqualTo(320));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void TableContextMenuInsertsColumnAndRowWithUndoRedo()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                | Name | Value |
                | --- | --- |
                | First cell | Edit this cell |
                """),
            width: 360,
            height: 240);

        try
        {
            app.Pump();
            var table = (MarkdownTableBlockElement)editor!.Blocks[0];

            // 左键把光标放进第二行第一列单元格
            var bodyParagraph = table.GetEditableParagraphs().ElementAt(2);
            app.Window.PointerDown(10, bodyParagraph.Top + 8);
            app.Pump();
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(bodyParagraph));

            // 右键弹出菜单，点击「在右侧插入列」
            app.Window.MovePointer(10, bodyParagraph.Top + 8);
            app.Window.PointerDown(10, bodyParagraph.Top + 8, PointerButtons.Right);
            app.Pump();
            Assert.That(editor.IsTableContextMenuOpen, Is.True);
            ClickMenuItem(app, editor.ActiveTableContextMenu!, 1);
            app.Pump();

            Assert.That(editor.IsTableContextMenuOpen, Is.False);
            var astTable = (Table)editor.Blocks[0].Block;
            Assert.That(astTable.ColumnDefinitions, Has.Count.EqualTo(3));
            Assert.That(astTable.OfType<TableRow>().All(row => row.Count == 3), Is.True);
            Assert.That(editor.Markdown, Does.Contain("First cell"));
            // 光标留在原单元格（元素已重建，以 ParagraphBlock 引用定位）
            Assert.That(editor.SelectionManager.ActiveParagraph?.Block, Is.SameAs(bodyParagraph.Block));

            // 撤销：行单元格与列定义一并还原（列定义不还原会留下幽灵列）
            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.Z);
            app.Pump();
            Assert.That(astTable.ColumnDefinitions, Has.Count.EqualTo(2));
            Assert.That(astTable.OfType<TableRow>().All(row => row.Count == 2), Is.True);
            Assert.That(editor.Markdown, Does.StartWith("| Name | Value |"));
            Assert.That(editor.SelectionManager.ActiveParagraph?.Block, Is.SameAs(bodyParagraph.Block));

            // 重做恢复三列
            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.Y);
            app.Pump();
            Assert.That(astTable.ColumnDefinitions, Has.Count.EqualTo(3));

            // 右键在下方插入行
            // 插入列后表头行也多一个空单元格，按 ParagraphBlock 引用定位原正文单元格段落
            var newBodyParagraph = editor.Blocks[0].GetEditableParagraphs()
                .First(p => ReferenceEquals(p.Block, bodyParagraph.Block));
            // 先把鼠标移出旧菜单区域，避免窗口走增量命中复用已销毁菜单的旧命中结果
            app.Window.MovePointer(300, 220);
            app.Window.MovePointer(10, newBodyParagraph.Top + 8);
            app.Window.PointerDown(10, newBodyParagraph.Top + 8, PointerButtons.Right);
            app.Pump();
            Assert.That(editor.IsTableContextMenuOpen, Is.True);
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(newBodyParagraph));
            ClickMenuItem(app, editor.ActiveTableContextMenu!, 3);
            app.Pump();

            Assert.That(editor.IsTableContextMenuOpen, Is.False);
            Assert.That(astTable.OfType<TableRow>().Count(), Is.EqualTo(3));
            Assert.That(astTable.OfType<TableRow>().All(row => row.Count == 3), Is.True);
            Assert.That(editor.SelectionManager.ActiveParagraph?.Block, Is.SameAs(newBodyParagraph.Block));

            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.Z);
            app.Pump();
            Assert.That(astTable.OfType<TableRow>().Count(), Is.EqualTo(2));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void TableContextMenuInsertRowAboveDisabledInHeaderRow()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                | Name | Value |
                | --- | --- |
                | First cell | Edit this cell |
                """),
            width: 360,
            height: 240);

        try
        {
            app.Pump();
            var table = (MarkdownTableBlockElement)editor!.Blocks[0];

            // 右键表头单元格：「在上方插入行」按 GFM 语法置灰
            var headerParagraph = table.GetEditableParagraphs().ElementAt(0);
            app.Window.MovePointer(10, headerParagraph.Top + 8);
            app.Window.PointerDown(10, headerParagraph.Top + 8, PointerButtons.Right);
            app.Pump();
            Assert.That(editor.IsTableContextMenuOpen, Is.True);
            Assert.That(editor.CanInsertTableRowAboveAtCaret, Is.False);

            ClickMenuItem(app, editor.ActiveTableContextMenu!, 2);
            app.Pump();
            Assert.That(editor.IsTableContextMenuOpen, Is.False);
            var astTable = (Table)editor.Blocks[0].Block;
            Assert.That(astTable.OfType<TableRow>().Count(), Is.EqualTo(2));
            Assert.That(editor.Markdown, Does.StartWith("| Name | Value |"));
            Assert.That(editor.UndoStack.CanUndo, Is.False);

            // 数据行的「在上方插入行」可用
            var bodyParagraph = editor.Blocks[0].GetEditableParagraphs().ElementAt(2);
            // 先把鼠标移出旧菜单区域，避免窗口走增量命中复用已销毁菜单的旧命中结果
            app.Window.MovePointer(300, 220);
            app.Window.MovePointer(10, bodyParagraph.Top + 8);
            app.Window.PointerDown(10, bodyParagraph.Top + 8, PointerButtons.Right);
            app.Pump();
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(bodyParagraph));
            Assert.That(editor.CanInsertTableRowAboveAtCaret, Is.True);
            ClickMenuItem(app, editor.ActiveTableContextMenu!, 2);
            app.Pump();
            Assert.That(astTable.OfType<TableRow>().Count(), Is.EqualTo(3));
            Assert.That(((TableRow)astTable[1]).IsHeader, Is.False);
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void TableContextMenuNotShownOutsideTableCell()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                | Name | Value |
                | --- | --- |

                plain paragraph
                """),
            width: 360,
            height: 240);

        try
        {
            app.Pump();

            // 右键普通段落：不弹表格菜单
            var paragraph = (MarkdownParagraphElement)editor!.Blocks[1];
            app.Window.PointerDown(10, paragraph.Top + 8, PointerButtons.Right);
            app.Pump();
            Assert.That(editor.IsTableContextMenuOpen, Is.False);

            // 右键表格外的空白处：不弹菜单
            app.Window.PointerDown(10, 200, PointerButtons.Right);
            app.Pump();
            Assert.That(editor.IsTableContextMenuOpen, Is.False);
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void TableInsideQuoteSupportsContextMenuAndRowInsertion()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                > | Name | Value |
                > | --- | --- |
                > | a | b |
                """),
            width: 360,
            height: 240);

        try
        {
            app.Pump();
            var quote = (MarkdownQuoteBlockElement)editor!.Blocks[0];
            // 文档顺序：Name、Value、a、b
            var bodyParagraph = quote.GetEditableParagraphs().ElementAt(3);
            Assert.That(bodyParagraph.Text, Is.EqualTo("b"));

            // 左键把光标放进引用内表格的单元格
            app.Window.PointerDown(bodyParagraph.Left + 3, bodyParagraph.Top + 8);
            app.Pump();
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(bodyParagraph));

            // 右键弹出菜单（引用内表格经属主链解析同样生效）
            app.Window.MovePointer(bodyParagraph.Left + 3, bodyParagraph.Top + 8);
            app.Window.PointerDown(bodyParagraph.Left + 3, bodyParagraph.Top + 8, PointerButtons.Right);
            app.Pump();
            Assert.That(editor.IsTableContextMenuOpen, Is.True);

            // 点击「在下方插入行」：AST 手术后重建顶层属主（引用元素），光标按 ParagraphBlock 引用还原
            ClickMenuItem(app, editor.ActiveTableContextMenu!, 3);
            app.Pump();
            Assert.That(editor.IsTableContextMenuOpen, Is.False);

            var quoteAfter = (MarkdownQuoteBlockElement)editor.Blocks[0];
            var astTable = (Table)quoteAfter.ChildElements[0].Block;
            Assert.That(astTable.OfType<TableRow>().Count(), Is.EqualTo(3));
            Assert.That(editor.SelectionManager.ActiveParagraph?.Block, Is.SameAs(bodyParagraph.Block));
            Assert.That(editor.Markdown, Does.Contain("> | a | b |"));

            // 撤销还原为表头+一行正文
            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.Z);
            app.Pump();
            var quoteUndone = (MarkdownQuoteBlockElement)editor.Blocks[0];
            Assert.That(((Table)quoteUndone.ChildElements[0].Block).OfType<TableRow>().Count(), Is.EqualTo(2));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void TableInsideQuoteBoundaryCaretInsertsParagraphInsideQuote()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                > | Name | Value |
                > | --- | --- |
                > | a | b |
                """),
            width: 360,
            height: 240);

        try
        {
            app.Pump();
            var quote = (MarkdownQuoteBlockElement)editor!.Blocks[0];
            var table = (MarkdownTableBlockElement)quote.ChildElements[0];
            var paragraphs = quote.GetEditableParagraphs().ToArray();

            // 尾部边界：末单元格段落行尾按右键进入表格边界态
            var lastParagraph = paragraphs[^1];
            app.Window.PointerDown(lastParagraph.Left + 3, lastParagraph.Top + 8);
            app.Window.KeyDown(Keys.End);
            app.Pump();
            app.Window.KeyDown(Keys.Right);
            app.Pump();
            Assert.That(editor.SelectionManager.ActiveTableBoundary, Is.SameAs(table));

            // 回车在引用内表格之后创建落点段落（引用保持顶层）
            app.Window.KeyDown(Keys.Return);
            app.Pump();
            Assert.That(editor.Blocks, Has.Count.EqualTo(1));
            Assert.That(quote.ChildElements, Has.Count.EqualTo(2));
            Assert.That(quote.ChildElements[1], Is.InstanceOf<MarkdownParagraphElement>());
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(quote.ChildElements[1]));

            // 头部边界：首单元格段落 Home 后按左键，回车插在表格之前
            var firstParagraph = paragraphs[0];
            app.Window.PointerDown(firstParagraph.Left + 3, firstParagraph.Top + 8);
            app.Window.KeyDown(Keys.Home);
            app.Pump();
            app.Window.KeyDown(Keys.Left);
            app.Pump();
            Assert.That(editor.SelectionManager.ActiveTableBoundary, Is.SameAs(table));
            app.Window.KeyDown(Keys.Return);
            app.Pump();
            Assert.That(quote.ChildElements, Has.Count.EqualTo(3));
            Assert.That(quote.ChildElements[0], Is.InstanceOf<MarkdownParagraphElement>());
            Assert.That(quote.ChildElements[1], Is.SameAs(table));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void TableCellsDoNotSoftWrapWhenTableFitsAvailableWidth()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                | Name | Value |
                | --- | --- |
                | First cell | Edit this cell |
                """),
            width: 700,
            height: 240);

        try
        {
            app.Pump();
            var table = (MarkdownTableBlockElement)editor!.Blocks[0];
            var paragraphs = table.GetEditableParagraphs().ToArray();

            // 内容自适应且表格总宽小于可用宽：表头/正文单元格均应保持单行，不得临界软换行
            Assert.That(table.Width, Is.LessThan(editor.W));
            Assert.That(paragraphs[2].Height, Is.EqualTo(paragraphs[0].Height).Within(0.01f));
            Assert.That(paragraphs[3].Height, Is.EqualTo(paragraphs[1].Height).Within(0.01f));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void ResizeWider_DoesNotShrinkTableCellColumns()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                | A | B | NameColumnNameThatIsFairlyLong | D | E |
                | --- | --- | --- | --- | --- |
                | 1 | 2 | SingleLongCellValue | 4 | flexible column should absorb extra width when the viewport becomes wider. flexible column should absorb extra width when the viewport becomes wider. flexible column should absorb extra width when the viewport becomes wider. |
                """),
            width: 700,
            height: 400);

        try
        {
            app.Pump();
            var table = (MarkdownTableBlockElement)editor!.Blocks[0];
            var previous = GetColumnWidths(table);

            for (var width = 720; width <= 1400; width += 20)
            {
                app.Window.Resize(width, 400);
                app.Pump();
                var current = GetColumnWidths(table);
                for (var column = 0; column < current.Length; column++)
                    Assert.That(current[column], Is.GreaterThanOrEqualTo(previous[column]));
                previous = current;
            }
        }
        finally
        {
            app.Dispose();
        }
    }

    private static float[] GetColumnWidths(MarkdownTableBlockElement table)
    {
        var widths = new float[table.ColumnCount];
        var paragraphs = table.GetEditableParagraphs().ToArray();
        for (var column = 0; column < widths.Length; column++)
            widths[column] = paragraphs[column].Width;
        return widths;
    }

    private static void ClickMenuItem(HeadlessApplication app, MarkdownTableContextMenu menu, int itemIndex)
    {
        var origin = menu.LocalToWindow(0, 0);
        var x = origin.X + 10;
        var y = origin.Y + MarkdownTableContextMenu.PaddingVertical +
                itemIndex * MarkdownTableContextMenu.ItemHeight +
                MarkdownTableContextMenu.ItemHeight / 2f;
        app.Window.MovePointer(x, y);
        app.Window.PointerDown(x, y);
        app.Window.PointerUp(x, y);
    }
}