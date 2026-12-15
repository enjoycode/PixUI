namespace PixUI.Markdown;

internal sealed class ToggleItalicCommand : MarkdownCommand
{
    public ToggleItalicCommand(MarkdownEditor editor) : base(editor)
    {
    }

    public override MarkdownCommandId Id => MarkdownCommandId.Italic;

    public override void Execute() => Editor.ToggleItalic();
}
