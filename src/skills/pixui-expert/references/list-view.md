# ListView

Use `ListView<T>` for data-driven scrolling lists, driven by a `ListViewController<T>`.

```csharp
var controller = new ListViewController<Person>(Axis.Vertical);

var list = new ListView<Person>(
    (person, index) => new Text(person.Name),
    people,   // pass an ObservableCollection<Person> to auto-refresh on changes
    controller);
```

The controller owns the data source and scrolling:

```csharp
controller.Add(person);      // append an item and refresh
controller.Remove(person);   // remove by item
controller.RemoveAt(2);      // remove by index
controller.Refresh();        // rebuild after mutating a plain list in place
controller.ScrollTo(12);     // scroll the item at index 12 into view
controller.ResetScroll();    // reset the scroll position
```

- The item builder converts each data item and its index into a widget.
- If the data source implements `INotifyCollectionChanged` (e.g. `ObservableCollection<T>`), the list refreshes automatically on changes; otherwise mutate through `Add`/`Remove`/`RemoveAt`, or call `Refresh()` after direct changes.
- Use the non-generic `ListView(Axis axis)` to host a list of `Widget` children.
