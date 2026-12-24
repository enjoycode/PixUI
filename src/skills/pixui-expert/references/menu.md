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

// Context menus pop up at the last mouse position of the window
Window.ShowContextMenu(items);
```

Item factories:

```csharp
static MenuItem Item(string label, IconData? icon = null, Action? action = null);
static MenuItem SubMenu(string label, IconData? icon, MenuItem[] children);
static MenuItem Divider();
```

Each `MenuItem` exposes a settable `Enabled` flag. `ShowContextMenu` is an extension method on `UIWindow?` and
throws `InvalidOperationException` when the window is null (a widget that is unmounted or has no host window).

Use `MainMenu` as an inline menu bar widget; it fills the available space and lays the items out horizontally:

```csharp
new MainMenu(items) { BackgroundColor = new Color(43, 49, 56), Color = Colors.White }
```

`BackgroundColor` and `Color` on `MainMenu` are set-only properties.
