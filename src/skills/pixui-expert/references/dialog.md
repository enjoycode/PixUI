# Dialog

A dialog is a modal popup hosted by the Overlay of a window. The base constructor is
`protected Dialog(UIWindow? window)` and requires the anchor window; a null or unmounted window throws
`InvalidOperationException`.

## Quick show: `UIWindow` extension methods

Call from inside a widget through `Window` (null when the widget is unmounted):

```csharp
// Show without waiting for the result
Window.ShowDialog("Title", dlg => new Text("Body content"));

// Show and await the close result
var result = await Window.ShowDialogAsync("Title", dlg => new Text("Body content"));

// Built-in Yes/No confirmation with an icon and a message body
var confirmed = await Window.ShowConfirmDialogAsync("Delete", "Are you sure?");

// Built-in text input bound to a State<string>
State<string> name = "";
var r = await Window.ShowTextInputDialogAsync("Rename", "New name:", name);
```

Exact signatures:

```csharp
Dialog ShowDialog(this UIWindow? window, string title,
    Func<Dialog, Widget> bodyBuilder, Func<Dialog, Widget>? footerBuilder = null, Size? size = null,
    bool resizable = true);

Task<DialogResult> ShowDialogAsync(this UIWindow? window, string title,
    Func<Dialog, Widget> bodyBuilder, Func<Dialog, Widget>? footerBuilder = null, Size? size = null,
    bool resizable = true);

Task<DialogResult> ShowConfirmDialogAsync(this UIWindow? window, string title, string message, Size? size = null);

Task<DialogResult> ShowTextInputDialogAsync(this UIWindow? window, string title, string label,
    State<string> value, Size? size = null);
```

- `DialogResult` enum: `None`, `OK`, `Cancel`, `Yes`, `No`.
- Default size is 400×300 for `ShowDialog`/`ShowDialogAsync` and 280×180 for the confirm and text-input dialogs
  when `size` is null.
- The title bar is built in: drag it to move the dialog, and its close button closes with `DialogResult.None`.
- Dialogs are resizable by default. Drag the bottom-right handle to resize; set `Resizable` to `false` or pass
  `resizable: false` to disable it.
- `MinSize` defaults to `200×120` and limits dragging only; an explicitly smaller initial size is not enlarged.
- Resizing updates the bound `Width`/`Height` state when those properties are bound.
- The body and footer builders receive the `Dialog` instance, so a custom footer can call `dlg.Close(result)`.

## Custom dialog

Derive from `Dialog`, forward the window to the base constructor, set `Width`/`Height`/`Title`, and override
`BuildBody`. Optionally override `BuildFooter`; the returned widget must have an explicit height. The default
footer is a Cancel/OK button pair that closes with `DialogResult.Cancel`/`DialogResult.OK`.

```csharp
public sealed class LoginDialog : Dialog
{
    private readonly State<string> _user = "";
    private readonly State<string> _password = "";

    public LoginDialog(UIWindow? window)
        : base(window)
    {
        Width = 400;
        Height = 300;
        Title.Value = "Login";
    }

    protected override Widget BuildBody()
    {
        return new Container
        {
            Padding = EdgeInsets.All(20),
            Child = new Column
            {
                Children =
                [
                    new TextInput(_user) { HintText = "User" },
                    new TextInput(_password) { HintText = "Password", IsObscure = true }
                ]
            }
        };
    }
}
```

```csharp
var dlg = new LoginDialog(Window);
dlg.Show();                          // show without waiting
var result = await dlg.ShowAsync();  // show and await Close(result)
```

Close flow: `Close(DialogResult result)` first runs `OnClosing(result)` (override it and return `true` to abort
the close), then hides the dialog and completes the `ShowAsync` task with the result. While shown, the dialog is
centered in the window and focus moves to the first focusable widget inside the body.
