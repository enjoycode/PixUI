# DataGrid

Use `DataGridController<T>` plus `DataGrid<T>` and a fluent column builder.

```csharp
var controller = new DataGridController<Person>
{
    DataSource = people
};

var grid = new DataGrid<Person>(controller)
{
    FooterCells =
    [
        new(1, 4) { Text = "Average:" },
        new(5, () => controller.DataView!.Average(p => p.Score).ToString())
    ]
};

grid
    .AddRowNumColumn("Row", 60, frozen: true)
    .AddTextColumn("Name", p => p.Name, 400)
    .AddTextColumn("Score", p => p.Score.ToString(), 100)
    .AddButtonColumn("Action",
        (person, _) => new Button("Open")
        {
            OnTap = _ => Notification.Info(person.Name)
        }, width: 80);
```

Available column helpers include text, row number, icon, checkbox, group, button, and host columns. Use `Frozen`, `CellStyle`, and `AutoMergeCells` for presentation.
