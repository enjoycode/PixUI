# Button

`Button` is a text/icon action widget.

```csharp
new Button("Save", MaterialIcons.Save)
{
    Width = 120,
    Enabled = true,
    OnTap = _ => Save()
};
```

Use `OnTap` for pointer activation. `Text`, `Icon`, `Enabled`, `Fill`, `FillColor`, `FontSize`, `Width`, and `Height` are common properties.
