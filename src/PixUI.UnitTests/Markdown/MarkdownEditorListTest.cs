using System.Linq;
using NUnit.Framework;
using PixUI.Platform.Headless;
using PixUI.Markdown;

namespace PixUI.UnitTests.Markdown;

public sealed class MarkdownEditorListTest
{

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

            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.Z);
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

            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.Z);
            app.Pump();
            Assert.That(editor.Markdown, Does.Contain("[ ] task item"));

            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.Y);
            app.Pump();
            Assert.That(editor.Markdown, Does.Match(@"\[[xX]\] task item"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void ListWithQuoteItemChildDegradesToPlaceholder()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                - alpha

                  > quoted inside item
                """),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            // 列表项内含引用等不支持子块时整列表降级为占位，不再构造期抛异常
            Assert.That(editor!.Blocks, Has.Count.EqualTo(1));
            Assert.That(editor.Blocks[0], Is.InstanceOf<MarkdownUnsupportedBlockElement>());
            using (var picture = app.Window.CapturePicture())
                Assert.That(picture.CullRect.Width, Is.EqualTo(320));

            // 占位仅影响渲染，文档内容与序列化保留
            Assert.That(editor.Markdown, Does.Contain("quoted inside item"));
        }
        finally
        {
            app.Dispose();
        }
    }

    [Test]
    public void ListItemWithFencedCodeChildDegradesToPlaceholder()
    {
        MarkdownEditor? editor = null;
        var app = HeadlessApplication.Run(
            () => editor = new MarkdownEditor(new MarkdownEditorController(),
                """
                - alpha

                  ```text
                  var x = 1;
                  ```
                """),
            width: 320,
            height: 160);

        try
        {
            app.Pump();
            Assert.That(editor!.Blocks[0], Is.InstanceOf<MarkdownUnsupportedBlockElement>());
            Assert.That(editor.Markdown, Does.Contain("var x = 1;"));
        }
        finally
        {
            app.Dispose();
        }
    }
}
