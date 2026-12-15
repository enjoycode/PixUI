namespace PixUI.Markdown;

internal sealed class ToggleStrikethroughCommand : MarkdownCommand
{
    public ToggleStrikethroughCommand(MarkdownEditor editor) : base(editor)
    {
    }

    public override MarkdownCommandId Id => MarkdownCommandId.Strikethrough;

    public override void Execute() => Editor.ToggleStrikethrough();
}
