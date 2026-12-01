# Stack and Positioned

`Stack` is a multi-child overlay layout. Put `Positioned` children in it and anchor them with edges or fixed dimensions.

```csharp
new Stack
{
    Children =
    [
        new Positioned
        {
            Left = 0, Top = 0, Right = 0, Bottom = 0,
            Child = new Container { FillColor = Colors.Gray }
        },
        new Positioned
        {
            Right = 5, Bottom = 5, Width = 50, Height = 50,
            Child = new Container { FillColor = Colors.Blue }
        }
    ]
};
```

Use `Left`/`Right` or `Width`, and `Top`/`Bottom` or `Height`, rather than combining incompatible size constraints ambiguously.
