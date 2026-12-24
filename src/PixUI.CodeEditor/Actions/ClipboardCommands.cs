namespace PixUI.CodeEditor;

internal sealed class CutCommand : IEditCommand
{
    public void Execute(TextEditor editor)
    {
        var selectedText = editor.SelectionManager.SelectedText;
        if (selectedText.Length > 0)
        {
            editor.Controller.Widget.Window.Clipboard.WriteText(selectedText);
            editor.Caret.Position =
                editor.SelectionManager.SelectionCollection[0].StartPosition;
            editor.SelectionManager.RemoveSelectedText();
        }
    }
}

internal sealed class CopyCommand : IEditCommand
{
    public void Execute(TextEditor editor)
    {
        var selectedText = editor.SelectionManager.SelectedText;
        if (selectedText.Length > 0)
            editor.Controller.Widget.Window.Clipboard.WriteText(selectedText);
    }
}

internal sealed class PasteCommand : IEditCommand
{
    public void Execute(TextEditor editor)
    {
        //TODO: return when readonly
        ExecInternal(editor);
    }

    private static async void ExecInternal(TextEditor editor)
    {
        var win = editor.Controller.Widget.Window; //await前捕获所属窗口
        var text = await win.Clipboard.ReadText();
        if (string.IsNullOrEmpty(text)) return;

        editor.Document.UndoStack.StartUndoGroup();
        if (editor.SelectionManager.HasSomethingSelected)
        {
            editor.Caret.Position = editor.SelectionManager.SelectionCollection[0].StartPosition;
            editor.SelectionManager.RemoveSelectedText();
        }

        editor.InsertOrReplaceString(text);
        editor.Document.UndoStack.EndUndoGroup();
    }
}