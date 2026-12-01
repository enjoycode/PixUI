# Dialog

Derive a custom dialog from `Dialog` and implement `BuildBody`.

```csharp
public sealed class LoginDialog : Dialog
{
    private readonly State<string> _user = "";
    private readonly State<string> _password = "";

    public LoginDialog()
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
                    new TextInput(_password)
                    {
                        HintText = "Password",
                        IsObscure = true
                    }
                ]
            }
        };
    }
}
```

```csharp
var result = await dialog.ShowAsync();
```
