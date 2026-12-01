# TreeView

`TreeView<T>` uses a controller, node builder, and child getter.

```csharp
var controller = new TreeController<TreeData>
{
    DataSource = roots,
    AllowDrag = true,
    AllowDrop = true
};

new TreeView<TreeData>(
    controller,
    node =>
    {
        node.Icon = new Icon(node.Data.Icon);
        node.Label = new Text(node.Data.Text);
        node.IsLeaf = node.Data.Children == null;
    },
    data => data.Children);
```

Configure `OnAllowDrag`, `OnAllowDrop`, and `OnDrop` for drag-and-drop behavior.
