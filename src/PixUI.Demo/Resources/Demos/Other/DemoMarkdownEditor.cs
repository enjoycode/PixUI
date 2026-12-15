using PixUI.Markdown;

public sealed class DemoMarkdownEditor : View
{
    public DemoMarkdownEditor()
    {
        var controller = new MarkdownEditorController();
        var editor = new MarkdownEditor(
            controller,
            """
            This is a **bold** and *italic* paragraph. Place the caret inside formatted text and keep editing directly.

            Try editing a table cell below, selecting text, or pressing Enter at the end of a cell paragraph.

            | Name | Value |
            | --- | --- |
            | First cell | Edit this cell |
            """);
        var toolbar = new MarkdownEditorToolbar(controller);

        Child = new Column
        {
            Spacing = 8,
            Children =
            [
                new Text("Click a paragraph to edit. Use arrow keys to move between paragraphs and table cells; Enter splits and Backspace merges paragraphs.")
                {
                    TextColor = Colors.Gray
                },
                new Expanded
                {
                    Child = new Container
                    {
                        Padding = EdgeInsets.All(12),
                        FillColor = Colors.White,
                        Child = new Column
                        {
                            Children = [toolbar, editor]
                        }
                    }
                }
            ]
        };
    }
}
