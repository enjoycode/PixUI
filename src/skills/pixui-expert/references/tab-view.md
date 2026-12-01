# TabView

`TabView<T>` requires a controller, tab builder, body builder, and optional closable flag.

```csharp
var items = new List<TabItem>
{
    new() { Text = "Cloud" },
    new() { Text = "Sunny" }
};
var controller = new TabController<TabItem>(items);

new TabView<TabItem>(
    controller,
    (item, isSelected) => new Text(item.Text),
    item => new Text(item.Text),
    closable: true);
```

The tab builder receives `State<bool> isSelected`, so computed text color or style can follow selection.
