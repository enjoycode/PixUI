# Form

`Form` arranges `FormItem` label/value rows in columns.

```csharp
new Form
{
    LabelWidth = 50,
    Columns = 2,
    Children =
    {
        new("Name:", new TextInput("")),
        new("Phone:", new TextInput("")),
        new("Address:", new TextInput(""), columnSpan: 2)
    }
};
```

Key properties include `Columns`, `LabelWidth`, `Padding`, `TextColor`, and `FontSize`.
