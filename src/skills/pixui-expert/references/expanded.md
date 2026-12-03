# Expanded

`Expanded` consumes remaining space in a `Row` or `Column`. Multiple expanded children divide space by `Flex`.

```csharp
new Row
{
    Children =
    [
        new Container { Width = 50, Height = 50, FillColor = Colors.Red },
        new Expanded(), // without child, just a placeholder
        new Expanded(new Container { FillColor = Colors.Blue }, flex: 2),
        new Expanded(new Container { FillColor = Colors.Green }, flex: 1)
    ]
};
```

Do not place `Expanded` under a widget that is not `Row` or `Column`.
