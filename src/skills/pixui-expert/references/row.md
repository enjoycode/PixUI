# Row

`Row` lays out children horizontally. Use `VerticalAlignment` to align children vertically and `Spacing` for gaps.

```csharp
new Row()
{
    Alignment = VerticalAlignment.Middle,
    Spacing = 10f,
    Children =
    [
        new Container { Width = 30, Height = 30, FillColor = Colors.Red },
        new Expanded(new Container { Height = 40, FillColor = Colors.Blue }),
        new Container { Width = 30, Height = 30, FillColor = Colors.Green }
    ]
};
```

Key properties: `Alignment`, `Spacing`, `Width`, `Height`, and `Children`. An `Expanded` receives its share of remaining width.
`VerticalAlignment` enum with values: `Left`,`Center`,`Right`.
