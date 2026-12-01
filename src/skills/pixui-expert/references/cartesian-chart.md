# CartesianChart

`CartesianChart` hosts LiveCharts-style series.

```csharp
using LiveChartsCore;
using PixUI.LiveCharts;
using PixUI.LiveCharts.Drawing.Geometries;

new CartesianChart
{
    Series = new ISeries[]
    {
        new ColumnSeries<float> { Values = columnValues },
        new LineSeries<float, StarGeometry>
        {
            Values = lineValues,
            Fill = null
        }
    }
};
```

Place the chart in a fixed or sufficiently constrained `Card`, `Container`, or layout.
