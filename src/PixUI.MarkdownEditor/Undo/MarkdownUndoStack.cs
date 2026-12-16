namespace PixUI.Markdown;

/// <summary>
/// Markdown 编辑器撤销栈：双栈（undo/redo）结构，机制参考 PixUI.CodeEditor 的 UndoStack；
/// AcceptChanges 为 false 时不记录（应用 undo/redo 期间内部临时禁用，防止重入记录）
/// </summary>
internal sealed class MarkdownUndoStack
{
    private readonly Stack<MarkdownEditOperation> _undoStack = new();
    private readonly Stack<MarkdownEditOperation> _redoStack = new();

    /// <summary>
    /// 是否记录编辑到撤销栈；应用 undo/redo 时内部临时禁用
    /// </summary>
    internal bool AcceptChanges { get; set; } = true;

    internal bool CanUndo => _undoStack.Count > 0;

    internal bool CanRedo => _redoStack.Count > 0;

    internal void Push(MarkdownEditOperation operation)
    {
        if (!AcceptChanges) return;
        _undoStack.Push(operation);
        _redoStack.Clear();
    }

    internal void Undo()
    {
        if (_undoStack.Count == 0) return;
        var operation = _undoStack.Pop();
        _redoStack.Push(operation);
        operation.Undo();
    }

    internal void Redo()
    {
        if (_redoStack.Count == 0) return;
        var operation = _redoStack.Pop();
        _undoStack.Push(operation);
        operation.Redo();
    }

    internal void ClearAll()
    {
        _undoStack.Clear();
        _redoStack.Clear();
    }
}