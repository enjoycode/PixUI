namespace PixUI.Markdown;

internal sealed class InsertCodeBlockCommand : MarkdownCommand
{
    public InsertCodeBlockCommand(MarkdownEditor editor) : base(editor)
    {
    }

    public override MarkdownCommandId Id => MarkdownCommandId.InsertCodeBlock;

    public override void Execute() => Editor.InsertCodeBlock();
}
