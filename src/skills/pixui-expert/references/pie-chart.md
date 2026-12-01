# PieChart

`PieChart` renders a collection of pie series.

```csharp
using LiveChartsCore;
using PixUI.LiveCharts;
using PixUI.LiveCharts.Painting;

var series = values.AsPieSeries((value, s) =>
{
    s.Name = $"S{value}";
    s.DataLabelsPaint = new SolidColorPaint
    {
        Color = new Color(30, 30, 30)
    };
});

new PieChart
{
    Series = series,
    LegendPosition = LiveChartsCore.Measure.LegendPosition.Right
};
```
