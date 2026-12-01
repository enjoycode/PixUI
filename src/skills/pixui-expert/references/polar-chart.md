# PolarChart

`PolarChart` renders polar series and axes.

```csharp
using LiveChartsCore;
using PixUI.LiveCharts;

new PolarChart
{
    InitialRotation = -45,
    Series =
    [
        new PolarLineSeries<int>
        {
            Values = [7, 5, 7, 5, 6],
            LineSmoothness = 0
        }
    ]
};
```

Use `PolarAxis` for labeled angle axes and paint objects for fills and strokes.
