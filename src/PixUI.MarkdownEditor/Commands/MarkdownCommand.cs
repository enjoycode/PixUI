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

    /// <summary>只读模式下恒为 false（工具栏按钮点击无效）；派生类覆写 CanExecuteCore 表达自身前置条件</summary>
    public bool CanExecute() => !Editor.Readonly && CanExecuteCore();

    protected virtual bool CanExecuteCore() => true;

    public abstract void Execute();
}
