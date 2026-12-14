using PixUI.Markdown;

public sealed class DemoMarkdownEditor : View
{
    public DemoMarkdownEditor()
    {
        Child = new Column
        {
            Spacing = 8,
            Children =
            [
                new Text("Click a paragraph to edit. Enter at its end creates a block; Backspace at its start merges with the previous paragraph in the same container.")
                {
                    TextColor = Colors.Gray
                },
                new Expanded
                {
                    Child = new Container
                    {
                        Padding = EdgeInsets.All(12),
                        FillColor = Colors.White,
                        Child =                         new MarkdownEditor(
                            """
                            This is a **bold** and *italic* paragraph. Place the caret inside formatted text and keep editing directly.

                            Try editing a table cell below, selecting text, or pressing Enter at the end of a cell paragraph.

                            | Name | Value |
                            | --- | --- |
                            | First cell | Edit this cell |
                            """,
                            showToolbar: true
                        )
                    }
                }
            ]
        };
    }
}
