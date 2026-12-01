# GeoMap

`GeoMap` renders geographic map series over JSON or built-in map data.

```csharp
using var reader = new StreamReader(geoJson);

new GeoMap
{
    Series =
    [
        new GeoSeries
        {
            Name = "Layer",
            ActiveMap = Maps.GetMapFromStreamReader(reader),
            Fill = new SolidColorPaint { Color = Colors.Green.WithAlpha(90) },
            Stroke = new SolidColorPaint { Color = Colors.Green }
        }
    ]
};
```

Place the map in a fixed-size container/card and keep the stream reader valid while the map loads.
