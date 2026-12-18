namespace PixUI.Markdown;

/// <summary>
/// Markdown 编辑器撤销栈：双栈（undo/redo）结构，机制参考 PixUI.CodeEditor 的 UndoStack；
/// AcceptChanges 为 false 时不记录（应用 undo/redo 期间内部临时禁用，防止重入记录）；
/// 栈深上限 MaxUndoDepth（与 CodeEditSession 对齐），超限丢弃最旧操作。
/// 栈不感知编辑器：出栈后经调用方传入的 apply 回调应用操作
/// </summary>
internal sealed class MarkdownUndoStack
{
    /// <summary>撤销历史保留的最大操作数</summary>
    internal const int MaxUndoDepth = 200;

    private readonly List<MarkdownEditOperation> _undoStack = [];
    private readonly List<MarkdownEditOperation> _redoStack = [];

    /// <summary>
    /// 是否记录编辑到撤销栈；应用 undo/redo 时内部临时禁用
    /// </summary>
    internal bool AcceptChanges { get; set; } = true;

    internal bool CanUndo => _undoStack.Count > 0;

    internal bool CanRedo => _redoStack.Count > 0;

    internal int UndoCount => _undoStack.Count;

    internal void Push(MarkdownEditOperation operation)
    {
        if (!AcceptChanges) return;
        _undoStack.Add(operation);
        if (_undoStack.Count > MaxUndoDepth)
            _undoStack.RemoveAt(0);
        _redoStack.Clear();
    }

    internal void Undo(Action<MarkdownEditOperation> apply)
    {
        if (_undoStack.Count == 0) return;
        var operation = _undoStack[^1];
        _undoStack.RemoveAt(_undoStack.Count - 1);
        _redoStack.Add(operation);
        if (_redoStack.Count > MaxUndoDepth)
            _redoStack.RemoveAt(0);
        apply(operation);
    }

    internal void Redo(Action<MarkdownEditOperation> apply)
    {
        if (_redoStack.Count == 0) return;
        var operation = _redoStack[^1];
        _redoStack.RemoveAt(_redoStack.Count - 1);
        _undoStack.Add(operation);
        apply(operation);
    }

    internal void ClearAll()
    {
        _undoStack.Clear();
        _redoStack.Clear();
    }
}
