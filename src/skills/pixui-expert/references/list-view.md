# ListView

Use `ListView<T>` for data-driven item lists and `ListViewController<T>` for scrolling.

```csharp
var controller = new ListViewController<Widget>(Axis.Horizontal);

new ListView<Widget>(
    (item, index) => item,
    items,
    controller);
```

```csharp
controller.ScrollTo(12);
```

Set the item builder to convert data plus its index into a widget. Use the controller for vertical/horizontal programmatic scrolling.
