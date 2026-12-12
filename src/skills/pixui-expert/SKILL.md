---
name: pixui-expert
description: Build PixUI C# applications with widgets, reactive state, layout, input, data views, charts, animation, dialogs, routing. Use when implementing or debugging PixUI UI.
---

# PixUI Expert

Use PixUI to compose declarative C# widget trees. PixUI is built on Skia and separates layout widgets from leaf widgets.
Start a screen from `View`, assign `Child`, and place one or more widgets below it.

## Component API Accuracy

Do not invent widget properties, constructor parameters, events, or generic arguments from memory or from conventions
used by Flutter, React, SwiftUI, or other frameworks. PixUI APIs must come from the component reference files for this
skill.

Before writing a widget initializer:

1. Find the component in the category tables below and open its linked `references/*.md` file.
2. Copy only constructors, properties, events, callback types, and collection shapes documented by that reference.
3. If a component or API is not present in the table/reference, inspect the corresponding PixUI C# source or stop and
   ask for clarification; do not emit a guessed substitute as PixUI API.
4. Keep layout and behavior in one answer, but verify each component against its own reference before generating the
   code.

Never add a plausible-sounding property such as `BorderColor`, `CornerRadius`, `IsEnabled`, or `Placeholder` unless that
exact property is established by the component reference or source. Generated code should prefer a minimal documented
API over a richer but unverified initializer.

## Core Concepts

### Widget Tree

A view is a widget tree. Layout widgets own and arrange children; leaf widgets draw or interact directly.

```csharp
public sealed class DemoView : View
{
    public DemoView()
    {
        Child = new Center
        {
            Child = new Column
            {
                Children =
                [
                    new Text("Hello World") { FontSize = 16 },
                    new Button("Click")
                ]
            }
        };
    }
}
```

Prefer collection initializers and object initializers. Use `Expanded` only as a child of `Row` or `Column` to
distribute remaining space. Keep fixed-size widgets and layout constraints explicit.

### Reactive State

`State<T>` drives stateful properties. `ToComputed` derives state and automatically updates consumers.

```csharp
public sealed class CounterView : View
{
    private readonly State<int> _counter = 0;
    private readonly State<string> _display;

    public CounterView()
    {
        _display = _counter.ToComputed(count => count.ToString());
        Child = new Column
        {
            Children =
            [
                new Text(_display),
                new Button("+")
                {
                    OnTap = _ => _counter.Value++
                }
            ]
        };
    }
}
```

If needless to change or share state, just set constant value for widget, eg: `new Text("constant")`

Create state implicitly from a value, for example `State<float> floatState = 12f;`. The value is converted to the
underlying reactive state type automatically; Bind `State<T>` to widgets instead of manually pushing repaint or relayout
state.

### Layout and Painting

- `Container` provides size, padding, and fill color. If `Width` is not explicitly set, it expands to take up all
  available width; likewise, if `Height` is not explicitly set, it expands to take up all available height. Specify
  `Width` and/or `Height` explicitly to prevent that expansion in a dimension.
- `View` is tight-layout by default (`IsLayoutTight = true`): with no child its layout size is 0×0; with a child it
  wraps the child. To make it expand to fill the available space like `Container`, set `IsLayoutTight = false` in the
  constructor, e.g. `public MyView() { IsLayoutTight = false; }`.
- `Card` adds a themed surface, shape, margin, padding, elevation, and shadow.
- `Row` lays out children horizontally; `Column` lays out children vertically.
- `Stack` is absolute-positioned; use `Positioned` children with `Left`, `Right`, `Top`, `Bottom`, `Width`, or `Height`.
- `Expanded` consumes remaining width or height according to `Flex`. It only works as a direct child of `Row` or
  `Column`; never place it under any other widget.
- `Spacing`, `Alignment`, `Padding`, `Width`, and `Height` are the most common layout properties.
- **Hard constraint: Never assign `float.NaN` (or any NaN value/expression) to `Width` or `Height`.** This is invalid
  generated code for PixUI. Do not emit it in object initializers, later assignments. Use a valid finite `float` value,
  or omit the property and let the layout determine the size. Before returning code, check every `Width` and `Height`
  assignment and remove any NaN value.
- `Padding` & `Margin` use `EdgeInsets` struct, `EdgeInsets.All(8)` for all,
  `EdgetInsets.Only(left, top, right, bottom)` for custom.
- `Color` In addition to the commonly used `Colors.XXX`, custom colors can be defined using the format of
  `new Color(0xAARRGGBB)`.

Call `Dispose()` on owners that hold animation controllers or long-lived subscriptions. Rebuild state-driven widgets
through their bound properties rather than replacing the whole view.

## Layout Components

| Component              | Purpose                                               | Reference                               |
|------------------------|-------------------------------------------------------|-----------------------------------------|
| `Row`                  | Horizontal layout with spacing and vertical alignment | [row.md](references/row.md)             |
| `Column`               | Vertical layout with spacing and horizontal alignment | [column.md](references/column.md)       |
| `Container`            | Size, padding, fill, and a single child               | [container.md](references/container.md) |
| `Center`               | Centers its child in available space                  | [center.md](references/center.md)       |
| `Expanded`             | Gives a `Row` or `Column` a share of remaining space  | [expanded.md](references/expanded.md)   |
| `Stack` / `Positioned` | Absolute or edge-anchored overlay layout              | [stack.md](references/stack.md)         |
| `Card`                 | Themed elevated surface                               | [card.md](references/card.md)           |
| `Splitter`             | Resizable horizontal or vertical panels               | [splitter.md](references/splitter.md)   |
| `ListView<T>`          | Scrollable vertical or horizontal item list           | [list-view.md](references/list-view.md) |
| `Collapse`             | Expandable title and body panel                       | [collapse.md](references/collapse.md)   |
| `TabView<T>`           | Tab controller, labels, and tab bodies                | [tab-view.md](references/tab-view.md)   |
| `Form` / `FormItem`    | Label/value form grid                                 | [form.md](references/form.md)           |

## Display Components

| Component  | Purpose                                         | Reference                               |
|------------|-------------------------------------------------|-----------------------------------------|
| `Text`     | Text bound to a string or reactive string state | [text.md](references/text.md)           |
| `Icon`     | Render a material icon or icon data             | [icon.md](references/icon.md)           |
| `ImageBox` | Render image source data                        | [image-box.md](references/image-box.md) |

## Input and Action Components

| Component                      | Purpose                                                      | Reference                                           |
|--------------------------------|--------------------------------------------------------------|-----------------------------------------------------|
| `Button`                       | Text/icon action with `OnTap`                                | [button.md](references/button.md)                   |
| `TextInput`                    | Text editing, hints, prefixes, suffixes, and commit handling | [text-input.md](references/text-input.md)           |
| `NumberInput<T>`               | Numeric state editor                                         | [number-input.md](references/number-input.md)       |
| `Checkbox`                     | Boolean or tristate checkbox                                 | [checkbox.md](references/checkbox.md)               |
| `Radio`                        | Radio toggle bound to boolean state                          | [radio.md](references/radio.md)                     |
| `Switch`                       | Boolean switch                                               | [switch.md](references/switch.md)                   |
| `Select<T>`                    | Popup selection bound to a state value                       | [select.md](references/select.md)                   |
| `Calendar`                     | Month calendar display                                       | [calendar.md](references/calendar.md)               |
| `DatePicker`                   | Date value control                                           | [date-picker.md](references/date-picker.md)         |
| `ColorPicker` / `ColorPalette` | Choose and preview colors                                    | [color-picker.md](references/color-picker.md)       |
| `DropFileInput`                | Drag-and-drop file target                                    | [drop-file-input.md](references/drop-file-input.md) |

## Data Components

| Component     | Purpose                                              | Reference                               |
|---------------|------------------------------------------------------|-----------------------------------------|
| `DataGrid<T>` | Columns, frozen cells, groups, footers, and row data | [data-grid.md](references/data-grid.md) |
| `TreeView<T>` | Hierarchical tree nodes, selection, and drag/drop    | [tree-view.md](references/tree-view.md) |

## Chart Components

| Component        | Purpose                               | Reference                                           |
|------------------|---------------------------------------|-----------------------------------------------------|
| `CartesianChart` | X/Y series such as columns and lines  | [cartesian-chart.md](references/cartesian-chart.md) |
| `PolarChart`     | Polar line charts and polar axes      | [polar-chart.md](references/polar-chart.md)         |
| `PieChart`       | Pie/doughnut-style categorized values | [pie-chart.md](references/pie-chart.md)             |
| `GeoMap`         | Render geographic map data            | [geo-map.md](references/geo-map.md)                 |

## Animation, Overlay, Platform, and Navigation

| Component/API                  | Purpose                                   | Reference                                     |
|--------------------------------|-------------------------------------------|-----------------------------------------------|
| `AnimationController` / tweens | Drive value, color, and offset animations | [animation.md](references/animation.md)       |
| `Dialog`                       | Modal dialog with title and body          | [dialog.md](references/dialog.md)             |
| `Notification`                 | Temporary success/error/info popup        | [notification.md](references/notification.md) |
| `ContextMenu` / `MainMenu`     | Menu items and nested actions             | [menu.md](references/menu.md)                 |
| `FileDialog`                   | Open or save native platform files        | [file-dialog.md](references/file-dialog.md)   |
| `Navigator` / `Route`          | Screen routes and navigation stack        | [routing.md](references/routing.md)           |

## Drawing API

| API                      | Purpose                                                                                                           | Reference                         |
|--------------------------|-------------------------------------------------------------------------------------------------------------------|-----------------------------------|
| `ICanvas`                | Backend-independent drawing surface for custom painting, clipping, transforms, layers, text, images, and pictures | [canvas.md](references/canvas.md) |
| `IPaint`                 | Fill/stroke style, color, stroke, antialiasing, blend mode, shader, filters, and path effects                     | [paint.md](references/paint.md)   |
| `IPath` / `IPathBuilder` | Build, inspect, transform, and combine vector geometry for drawing and clipping                                   | [path.md](references/path.md)     |

To custom-draw a widget, such as its background, or implement a custom widget, derive from `View` for the standard
single-child behavior or from `Widget` for a lower-level custom widget, then override `OnPaint`:

```csharp
public class CustomDrawView : View
{
    public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
    {
        // Use this.W and this.H get layouted size
        // Draw with ICanvas; see references/canvas.md.
        // If need call `base.OnPaint(canvas, area)` before or after custom drawing
    }
}
```

## Implementation Workflow

1. **Identify the screen state**: create `State<T>` fields and computed values before building the tree.
2. **Choose layout**: start with `Row`, `Column`, or `Stack`; add `Expanded` only where remaining space must be filled.
   Before each component initializer, consult its exact entry in the component tables and open the linked reference.
3. **Add constraints**: set `Width`, `Height`, `Padding`, `Spacing`, or `Alignment` at the owning widget.
4. **Bind events**: assign `OnTap`, `OnCommitChanges`, selection callbacks, or drop callbacks.
5. **Verify mount/dispose behavior**: dispose animation controllers and avoid captures that retain disposed widgets.
6. **Run the smallest relevant build/test target** and inspect the demo for matching construction patterns.

## Coding Rules

- Derive reusable screens from `View`.
- Use collection expressions for `Children`, `Series`, `Options`, and menu lists.
- Use `BindableProperty<T>` or `State<T>` for reactive UI values.
- Treat the component reference and PixUI source as the API authority; never infer or hallucinate APIs.
