# Container

`Container` is a single-child widget with fill, padding, and optional fixed size. **If `Width` is not set, it expands to take up all remaining available width; likewise, if `Height` is not set, it expands to take up all remaining available height**.

```csharp
new Container
{
    Width = 300,
    Height = 200,
    Padding = EdgeInsets.All(12),
    FillColor = Colors.Gray,
    Child = new Text("Content")
};
```

Bind `FillColor`, `Width`, `Height`, or `Padding` to reactive state when their values may change.
