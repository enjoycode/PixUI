# Menu

Build menu item arrays from `MenuItem.Item`, `MenuItem.Divider`, and `MenuItem.SubMenu`.

```csharp
MenuItem[] items =
[
    MenuItem.Item("Copy"),
    MenuItem.Item("Paste"),
    MenuItem.Divider(),
    MenuItem.SubMenu("Actions", null,
    [
        MenuItem.Item("Action1"),
        MenuItem.Item("Action2")
    ])
];

ContextMenu.Show(items);
```

Use `MainMenu` for a menu widget and `ContextMenu` for a popup context menu.
