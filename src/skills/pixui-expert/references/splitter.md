# Splitter

`Splitter` displays two resizable panels. Set `Orientation`, `Distance`, `Fixed`, `Panel1`, and `Panel2`.

```csharp
new Splitter
{
    Orientation = Axis.Horizontal,
    Distance = 200,
    Fixed = Splitter.FixedPanel.Panel1,
    Panel1 = new Center { Child = new Text("Left") },
    Panel2 = new Center { Child = new Text("Right") }
};
```

Splitters can be nested to create grids or workbench layouts.
