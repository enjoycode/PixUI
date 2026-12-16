namespace PixUI.Markdown;

internal enum MarkdownCommandId
{
    Bold,
    Italic,
    Strikethrough,
    InsertTable,
    InsertCodeBlock,
    InsertTaskList,
    InsertParagraph,
    SetHeading
}

internal abstract class MarkdownCommand
{
    protected MarkdownCommand(MarkdownEditor editor) => Editor = editor;

    public MarkdownEditor Editor { get; }

    public abstract MarkdownCommandId Id { get; }

    public virtual bool CanExecute() => true;

    public abstract void Execute();
}
