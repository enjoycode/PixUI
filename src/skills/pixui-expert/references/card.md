# Card

`Card` is an elevated themed surface with margin, padding, shape, and a single child.

```csharp
new Card
{
    Width = 300,
    Height = 200,
    Padding = EdgeInsets.All(8),
    Elevation = 2,
    Child = new Container { FillColor = Colors.Green }
};
```

Common properties include `Width`, `Height`, `Padding`, `Margin`, `Elevation`, `Color`, `ShadowColor`, and `Shape`.
