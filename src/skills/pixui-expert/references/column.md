# Column

`Column` lays out children vertically. Use `HorizontalAlignment` and `Spacing`.

```csharp
new Column()
{
    Alignment = HorizontalAlignment.Middle,
    Spacing = 5f,
    Children =
    [
        new Text("Title"),
        new Expanded { Child = new Container() { Width = 50f } },
        new Text("Footer")
    ]
};
```

Key properties: `Alignment`, `Spacing`, `Width`, `Height`, and `Children`. `Expanded` receives remaining height.
`HorizontalAlignment` enum with values `Left`,`Center`,`Right`.
