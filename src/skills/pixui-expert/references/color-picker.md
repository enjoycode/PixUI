# ColorPicker and ColorPalette

Use `ColorPicker` for a picker control and `ColorPalette` for a fixed palette.

```csharp
new Column
{
    Spacing = 20,
    Children =
    [
        new ColorPicker(Colors.Red.WithAlpha(128)),
        new ColorPalette(Colors.Blue)
    ]
};
```
