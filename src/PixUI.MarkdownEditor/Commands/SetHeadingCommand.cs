namespace PixUI.Markdown;

/// <summary>
/// 标题级别转换命令：通过 <see cref="Select"/> 指定目标级别（1-6），null 表示转回普通段落
/// </summary>
internal sealed class SetHeadingCommand : MarkdownCommand
{
    private int? _level;

    public SetHeadingCommand(MarkdownEditor editor) : base(editor)
    {
    }

    public override MarkdownCommandId Id => MarkdownCommandId.SetHeading;

    protected override bool CanExecuteCore() => Editor.CanSetHeadingForActiveParagraph();

    public override void Execute() => Editor.SetHeading(_level);

    internal void Select(int? level) => _level = level;
}
