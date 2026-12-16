using Markdig.Syntax;

namespace PixUI.Markdown;

/// <summary>
/// 单次编辑事务的撤销操作：结构（顶层块与容器子块）、段落 runs、任务列表勾选状态与光标的复合快照；
/// Undo 还原到编辑前状态，Redo 还原到编辑后状态
/// </summary>
internal sealed class MarkdownEditOperation
{
    internal MarkdownEditOperation(
        MarkdownEditor editor,
        List<Block>? topLevelBefore,
        List<Block>? topLevelAfter,
        IReadOnlyList<MarkdownContainerChange> containerChanges,
        IReadOnlyList<MarkdownRunsChange> runsChanges,
        IReadOnlyList<MarkdownTaskChange> taskChanges,
        MarkdownCaretSnapshot? caretBefore,
        MarkdownCaretSnapshot? caretAfter)
    {
        Editor = editor;
        TopLevelBefore = topLevelBefore;
        TopLevelAfter = topLevelAfter;
        ContainerChanges = containerChanges;
        RunsChanges = runsChanges;
        TaskChanges = taskChanges;
        CaretBefore = caretBefore;
        CaretAfter = caretAfter;
    }

    internal MarkdownEditor Editor { get; }

    /// <summary>编辑前顶层块序列；null 表示顶层结构未变化</summary>
    internal List<Block>? TopLevelBefore { get; }

    /// <summary>编辑后顶层块序列；null 表示顶层结构未变化</summary>
    internal List<Block>? TopLevelAfter { get; }

    internal IReadOnlyList<MarkdownContainerChange> ContainerChanges { get; }

    internal IReadOnlyList<MarkdownRunsChange> RunsChanges { get; }

    internal IReadOnlyList<MarkdownTaskChange> TaskChanges { get; }

    internal MarkdownCaretSnapshot? CaretBefore { get; }

    internal MarkdownCaretSnapshot? CaretAfter { get; }

    public void Undo() => Editor.ApplyMarkdownEdit(this, toBefore: true);

    public void Redo() => Editor.ApplyMarkdownEdit(this, toBefore: false);
}

/// <summary>
/// 容器块（列表项、嵌套列表、表格行/单元格等）的子块变化；
/// 一侧为 null 表示该容器在对应状态中不存在，其成员资格随父容器子块对齐一并处理
/// </summary>
internal sealed record MarkdownContainerChange(
    ContainerBlock Container,
    List<Block>? BeforeChildren,
    List<Block>? AfterChildren);

/// <summary>
/// 段落的文本 run 变化；以段落 Block 引用定位（undo/redo 期间元素可能被重建，不能持有元素引用）
/// </summary>
internal sealed record MarkdownRunsChange(
    Block ParagraphBlock,
    List<MarkdownParagraphElement.TextRun> OldRuns,
    List<MarkdownParagraphElement.TextRun> NewRuns);

/// <summary>任务列表勾选框选中状态变化</summary>
internal sealed record MarkdownTaskChange(
    Block ParagraphBlock,
    bool OldChecked,
    bool NewChecked);

/// <summary>
/// 光标/选区快照：以「顶层块 + 块内段落序号」定位段落，还原时夹紧到文本长度
/// </summary>
internal readonly record struct MarkdownCaretSnapshot(
    Block TopLevelBlock,
    int ParagraphOrdinal,
    int CaretPosition,
    int SelectionStart,
    int SelectionEnd);
