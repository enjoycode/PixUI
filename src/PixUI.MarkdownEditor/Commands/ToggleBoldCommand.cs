namespace PixUI.Markdown;

internal sealed class ToggleBoldCommand : MarkdownCommand
{
    public ToggleBoldCommand(MarkdownEditor editor) : base(editor)
    {
    }

    public override MarkdownCommandId Id => MarkdownCommandId.Bold;

    public override void Execute() => Editor.ToggleBold();
}
