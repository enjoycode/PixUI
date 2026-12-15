namespace PixUI.Markdown;

internal sealed class InsertTaskListCommand : MarkdownCommand
{
    public InsertTaskListCommand(MarkdownEditor editor) : base(editor)
    {
    }

    public override MarkdownCommandId Id => MarkdownCommandId.InsertTaskList;

    public override void Execute() => Editor.InsertTaskList();
}
