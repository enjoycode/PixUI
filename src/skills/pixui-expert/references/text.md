# Text

`Text` renders a static or bound string.

```csharp
State<string> title = "Hello";

new Text(title)
{
    FontSize = 20,
    TextColor = Colors.Red
};
```

Pass a `BindableProperty<string>` or use `new Text("literal")`. Bind states to update text without rebuilding the view.
