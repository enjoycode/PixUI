namespace PixUI.Markdown;

internal sealed class InsertTableCommand : MarkdownCommand
{
    public InsertTableCommand(MarkdownEditor editor) : base(editor)
    {
    }

    public override MarkdownCommandId Id => MarkdownCommandId.InsertTable;

    public override void Execute() => Editor.InsertTable();
}
