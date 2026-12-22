using System.Linq;
using NUnit.Framework;
using PixUI.Drawing.Skia;
using PixUI.Platform.Headless;
using PixUI.Markdown;

namespace PixUI.UnitTests.Markdown;

public sealed class MarkdownEditorUndoRedoTest
{
    [SetUp]
    public void SetUp()
    {
        if (Render.Backend == null!)
            Render.Init(new SkiaRender());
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

            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.Z);
            app.Pump();
            Assert.That(((MarkdownParagraphElement)editor.Blocks[0]).Text, Is.EqualTo("Hello world"));
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(editor.Blocks[0]));
            Assert.That(editor.SelectionManager.CaretPosition, Is.EqualTo("Hello world".Length));

            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.Y);
            app.Pump();
            Assert.That(((MarkdownParagraphElement)editor.Blocks[0]).Text, Is.EqualTo("Hello world!"));

            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.Z);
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

            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.Z);
            app.Pump();
            Assert.That(editor.Blocks, Has.Count.EqualTo(1));
            Assert.That(((MarkdownParagraphElement)editor.Blocks[0]).Text, Is.EqualTo("Hello world again"));
            Assert.That(editor.Markdown, Does.Contain("**world**"));
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(editor.Blocks[0]));
            Assert.That(editor.SelectionManager.CaretPosition, Is.EqualTo("Hello ".Length));

            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.Y);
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

            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.Z);
            app.Pump();
            Assert.That(editor.Blocks, Has.Count.EqualTo(2));
            Assert.That(((MarkdownParagraphElement)editor.Blocks[0]).Text, Is.EqualTo("First"));
            Assert.That(((MarkdownParagraphElement)editor.Blocks[1]).Text, Is.EqualTo("Second"));
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.SameAs(editor.Blocks[1]));

            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.Y);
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

            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.Z);
            app.Pump();
            Assert.That(editor.Blocks, Has.Count.EqualTo(1));
            Assert.That(((MarkdownParagraphElement)editor.Blocks[0]).Text, Is.EqualTo("content"));

            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.Y);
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

            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.Z);
            app.Pump();
            Assert.That(editor.Blocks, Has.Count.EqualTo(1));
            Assert.That(editor.Blocks[0].GetEditableParagraphs().Select(p => p.Text),
                Is.EqualTo(new[] { "first item", "second item" }));
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.Not.Null);
            Assert.That(editor.SelectionManager.ActiveParagraph!.Text, Is.EqualTo("second item"));
            Assert.That(editor.SelectionManager.CaretPosition, Is.EqualTo(0));

            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.Y);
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

            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.Z);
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

            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.Z);
            app.Pump();
            Assert.That(editor.Blocks[0].GetEditableParagraphs().Select(p => p.Text),
                Is.EqualTo(new[] { "a", "b", "n1" }));
            Assert.That(editor.SelectionManager.ActiveParagraph, Is.Not.Null);
            Assert.That(editor.SelectionManager.ActiveParagraph!.Text, Is.EqualTo("b"));
            Assert.That(editor.SelectionManager.CaretPosition, Is.EqualTo(0));

            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.Y);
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
                app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.Z);
            app.Pump();

            Assert.That(editor.UndoStack.CanUndo, Is.False);
            Assert.That(paragraph.Text, Is.EqualTo("aaaaa"));
        }
        finally
        {
            app.Dispose();
        }
    }
}
