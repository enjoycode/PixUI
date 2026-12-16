namespace PixUI.Markdown;

internal sealed class MarkdownCommandSet
{
    public MarkdownCommandSet(MarkdownEditor editor)
    {
        Editor = editor;
        ToggleBold = new ToggleBoldCommand(editor);
        ToggleItalic = new ToggleItalicCommand(editor);
        ToggleStrikethrough = new ToggleStrikethroughCommand(editor);
        InsertTable = new InsertTableCommand(editor);
        InsertCodeBlock = new InsertCodeBlockCommand(editor);
        InsertTaskList = new InsertTaskListCommand(editor);
        InsertParagraph = new InsertParagraphCommand(editor);
        SetHeading = new SetHeadingCommand(editor);
        All =
        [
            ToggleBold,
            ToggleItalic,
            ToggleStrikethrough,
            InsertTable,
            InsertCodeBlock,
            InsertTaskList,
            InsertParagraph,
            SetHeading
        ];
    }

    public MarkdownEditor Editor { get; }
    public ToggleBoldCommand ToggleBold { get; }
    public ToggleItalicCommand ToggleItalic { get; }
    public ToggleStrikethroughCommand ToggleStrikethrough { get; }
    public InsertTableCommand InsertTable { get; }
    public InsertCodeBlockCommand InsertCodeBlock { get; }
    public InsertTaskListCommand InsertTaskList { get; }
    public InsertParagraphCommand InsertParagraph { get; }
    public SetHeadingCommand SetHeading { get; }
    public IReadOnlyList<MarkdownCommand> All { get; }

    public MarkdownCommand? Find(MarkdownCommandId id)
    {
        foreach (var command in All)
        {
            if (command.Id == id)
                return command;
        }

        return null;
    }
}
