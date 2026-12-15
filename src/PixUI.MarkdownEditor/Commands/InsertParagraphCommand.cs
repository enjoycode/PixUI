namespace PixUI.Markdown;

internal sealed class InsertParagraphCommand : MarkdownCommand
{
    public InsertParagraphCommand(MarkdownEditor editor) : base(editor)
    {
    }

    public override MarkdownCommandId Id => MarkdownCommandId.InsertParagraph;

    public override void Execute() => Editor.InsertParagraph();
}
