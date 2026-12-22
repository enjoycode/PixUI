using System.Linq;
using NUnit.Framework;
using PixUI.Drawing.Skia;
using PixUI.Platform.Headless;
using PixUI.Markdown;
using Markdig.Syntax;

namespace PixUI.UnitTests.Markdown;

public sealed class MarkdownEditorCodeBlockTest
{
    [SetUp]
    public void SetUp()
    {
        if (Render.Backend == null!)
            Render.Init(new SkiaRender());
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
            // 浮点累积误差：光标右缘可能轻微越出编辑区宽度（macOS 字体度量下实测 ~1e-4），允许 0.01px 容差
            Assert.That(caret.Right, Is.LessThanOrEqualTo(codeBlock.Width + 0.01f));
            Assert.That(caret.Left, Is.GreaterThanOrEqualTo(0f));

            // 继续逐字输入，光标仍不越出右缘
            app.Window.InputText("b");
            app.Pump();
            caret = session.GetCaretRect(MarkdownCodeBlockElement.HeaderHeight, codeBlock.Width, editorHeight);
            Assert.That(caret.Right, Is.LessThanOrEqualTo(codeBlock.Width + 0.01f));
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
            app.Window.KeyDown(MarkdownTestKeys.Modify | Keys.A);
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
}
