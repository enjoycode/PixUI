# Column

`Column` lays out children vertically. Use `HorizontalAlignment` and `Spacing`.

```csharp
new Column(HorizontalAlignment.Left, 5)
{
    Children =
    [
        new Text("Title"),
        new Expanded { Child = BuildBody() },
        new Text("Footer")
    ]
};
```

Key properties: `Alignment`, `Spacing`, `Width`, `Height`, and `Children`. `Expanded` receives remaining height.
