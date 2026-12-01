# Collapse

`Collapse` renders an expandable title and body.

```csharp
new Collapse
{
    Title = new Text("Details"),
    Body = new Container
    {
        Height = 180,
        FillColor = Colors.Red
    }
};
```

Set `Title` and `Body` to widgets; both can contain layout or reactive components.
