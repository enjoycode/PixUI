using System.Globalization;
using Mermaider.Models;
using Mermaider.Rendering;
using Mermaider.Text;
using Mermaider.Theming;

namespace PixUI.Mermaid;

internal static class PixXyChartRenderer
{
    private const float DefaultWidth = 760;
    private const float DefaultHeight = 500;
    private const float TickGap = 12;
    private const float CategoryLabelGap = 20;
    private const float AxisTitleBand = 24;
    private const float LegendBand = 32;
    private const int TickCount = 5;
    private static readonly Color[] SeriesColors = CategoricalPalette.Colors.Select(Color.Parse).ToArray();

    public static IPicture Render(XyChart chart)
    {
        var hasTitle = chart.Title is { Length: > 0 };
        var hasLegend = chart.Series.Any(series => series.Name is { Length: > 0 });
        var horizontal = chart.Horizontal;
        var categoryCount = chart.XCategories?.Count ?? 0;
        var maxPoints = chart.Series.Count == 0 ? 0 : chart.Series.Max(series => series.Values.Count);
        if (categoryCount == 0)
            categoryCount = Math.Max(1, maxPoints);

        var (valueMin, valueMax) = ResolveValueRange(chart);
        if (Math.Abs(valueMax - valueMin) < 1e-12)
        {
            valueMin -= 1;
            valueMax += 1;
        }

        var leftLabelWidth = 0f;
        if (horizontal)
        {
            for (var i = 0; i < categoryCount; i++)
                leftLabelWidth = Math.Max(leftLabelWidth,
                    (float)DesignSystem.MeasureRole(CategoryLabel(chart, i), TypeRole.Meta, 400));
        }
        else
        {
            for (var tick = 0; tick <= TickCount; tick++)
                leftLabelWidth = Math.Max(leftLabelWidth, MeasureText(FormatTick(
                    valueMin + (valueMax - valueMin) * tick / TickCount), TypeRole.Meta, 400));
        }

        var leftTitle = horizontal ? chart.XAxisTitle : chart.YAxisTitle;
        var bottomTitle = horizontal ? chart.YAxisTitle : chart.XAxisTitle;
        var plotX = Math.Max((float)Math.Ceiling(DesignSystem.ChartPad +
                                                 (leftTitle is { Length: > 0 } ? AxisTitleBand : 0) + leftLabelWidth +
                                                 TickGap), 100f);
        var plotY = (float)DesignSystem.ChartTop(hasTitle) + 4;
        var plotWidth = Math.Max(40, DefaultWidth - (float)DesignSystem.ChartPad - plotX);
        var plotBottom = DefaultHeight - (float)DesignSystem.ChartPad - CategoryLabelGap
                         - (bottomTitle is { Length: > 0 } ? AxisTitleBand : 0)
                         - (hasLegend ? LegendBand : 0);
        var plotHeight = Math.Max(40, plotBottom - plotY);
        plotBottom = plotY + plotHeight;

        using var recorder = PictureRecorder.Create();
        using var canvas = recorder.BeginRecording(Rect.FromLTWH(0, 0, DefaultWidth, DefaultHeight));
        if (hasTitle)
            DrawText(chart.Title!, (float)DesignSystem.ChartPad, (float)DesignSystem.ChartTitleCy,
                TypeRole.Title, PixDesignSystem.FgColor, 700, canvas);
        if (chart.Series.Count == 0)
            return recorder.EndRecording();

        DrawGridAndLabels(canvas, chart, categoryCount, horizontal, valueMin, valueMax,
            plotX, plotY, plotWidth, plotHeight, plotBottom);
        if (leftTitle is { Length: > 0 })
            DrawRotatedText(canvas, leftTitle, (float)DesignSystem.ChartPad + 6,
                plotY + plotHeight / 2, TypeRole.Caption);
        if (bottomTitle is { Length: > 0 })
            DrawText(bottomTitle, plotX + plotWidth / 2,
                plotBottom + CategoryLabelGap + AxisTitleBand, TypeRole.Caption, PixDesignSystem.TextSecColor, 500,
                canvas,
                centered: true);

        var barSeries = chart.Series.Select((series, index) => (series, index))
            .Where(item => item.series.Type == XySeriesType.Bar).Select(item => item.index).ToList();
        var barGroupCount = Math.Max(1, barSeries.Count);
        var groupSize = (horizontal ? plotHeight : plotWidth) / categoryCount;
        const float barGap = 2;
        var barBand = groupSize * (float)BarSlotRatio;
        var barThickness = Math.Max(2, (barBand - barGap * (barGroupCount - 1)) / barGroupCount);

        for (var barIndex = 0; barIndex < barSeries.Count; barIndex++)
        {
            var seriesIndex = barSeries[barIndex];
            var series = chart.Series[seriesIndex];
            var color = SeriesColors[seriesIndex % SeriesColors.Length];
            for (var i = 0; i < series.Values.Count && i < categoryCount; i++)
            {
                var value = (float)series.Values[i];
                var offset = (barIndex - (barGroupCount - 1) * 0.5f) * (barThickness + barGap);
                if (horizontal)
                {
                    var centerY = CategoryPos(i, categoryCount, plotY, plotHeight) + offset;
                    DrawBar(canvas, color, true, centerY - barThickness / 2, barThickness,
                        ValueToX(Baseline(valueMin, valueMax), valueMin, valueMax, plotX, plotWidth),
                        ValueToX(value, valueMin, valueMax, plotX, plotWidth));
                }
                else
                {
                    var centerX = CategoryPos(i, categoryCount, plotX, plotWidth) + offset;
                    DrawBar(canvas, color, false, centerX - barThickness / 2, barThickness,
                        ValueToY(Baseline(valueMin, valueMax), valueMin, valueMax, plotY, plotHeight),
                        ValueToY(value, valueMin, valueMax, plotY, plotHeight));
                }
            }
        }

        var baselineColor = PixDesignSystem.EdgeColor;
        if (horizontal)
        {
            var baselineX = ValueToX(Baseline(valueMin, valueMax), valueMin, valueMax, plotX, plotWidth);
            DrawLine(canvas, baselineX, plotY, baselineX, plotBottom, baselineColor, 1.25f);
        }
        else
        {
            var baselineY = ValueToY(Baseline(valueMin, valueMax), valueMin, valueMax, plotY, plotHeight);
            DrawLine(canvas, plotX, baselineY, plotX + plotWidth, baselineY, baselineColor, 1.25f);
        }

        DrawBoxSeries(canvas, chart, categoryCount, horizontal, valueMin, valueMax,
            plotX, plotY, plotWidth, plotHeight, groupSize);
        DrawLineSeries(canvas, chart, categoryCount, horizontal, valueMin, valueMax,
            plotX, plotY, plotWidth, plotHeight);
        if (hasLegend)
            DrawLegend(canvas, chart, plotX);

        return recorder.EndRecording();
    }

    private static void DrawGridAndLabels(ICanvas canvas, XyChart chart, int categoryCount, bool horizontal,
        double valueMin, double valueMax, float plotX, float plotY, float plotWidth, float plotHeight, float plotBottom)
    {
        for (var tick = 0; tick <= TickCount; tick++)
        {
            var fraction = tick / (float)TickCount;
            var value = valueMin + (valueMax - valueMin) * fraction;
            if (horizontal)
            {
                var x = plotX + plotWidth * fraction;
                DrawLine(canvas, x, plotY, x, plotBottom, PixDesignSystem.LineSoftColor, 1);
                DrawText(FormatTick(value), x, plotBottom + CategoryLabelGap,
                    TypeRole.Meta, PixDesignSystem.TextMutedColor, 400, canvas, centered: true);
            }
            else
            {
                var y = plotBottom - plotHeight * fraction;
                DrawLine(canvas, plotX, y, plotX + plotWidth, y, PixDesignSystem.LineSoftColor, 1);
                DrawText(FormatTick(value), plotX - TickGap, y, TypeRole.Meta,
                    PixDesignSystem.TextMutedColor, 400, canvas, rightAligned: true);
            }
        }

        for (var i = 0; i < categoryCount; i++)
        {
            var label = CategoryLabel(chart, i);
            if (horizontal)
                DrawText(label, plotX - TickGap, CategoryPos(i, categoryCount, plotY, plotHeight),
                    TypeRole.Meta, PixDesignSystem.TextMutedColor, 400, canvas, rightAligned: true);
            else
                DrawText(label, CategoryPos(i, categoryCount, plotX, plotWidth),
                    plotBottom + CategoryLabelGap, TypeRole.Meta, PixDesignSystem.TextMutedColor, 400, canvas,
                    centered: true);
        }
    }

    private static void DrawBar(ICanvas canvas, Color color, bool horizontal, float cross, float thickness,
        float from, float to)
    {
        var length = MathF.Abs(to - from);
        if (length < 0.5f)
        {
            length = 0.5f;
            to = from + (to >= from ? 0.5f : -0.5f);
        }

        var radius = Math.Min(BarRadius, Math.Min(thickness / 2, length));
        var fill = BarFill(color);
        if (radius <= 0)
        {
            var rect = horizontal
                ? Rect.FromLTWH(Math.Min(from, to), cross, length, thickness)
                : Rect.FromLTWH(cross, Math.Min(from, to), thickness, length);
            DrawMarkRect(canvas, rect, color, fill);
            return;
        }

        var sign = Math.Sign(to - from);
        var a = cross;
        var b = cross + thickness;

        static (float X, float Y) At(bool horizontal, float along, float across) =>
            horizontal ? (along, across) : (across, along);

        using var builder = PathBuilder.Create();
        var p = At(horizontal, from, a);
        builder.MoveTo(p.X, p.Y);
        p = At(horizontal, to - sign * radius, a);
        builder.LineTo(p.X, p.Y);
        var control = At(horizontal, to, a);
        p = At(horizontal, to, a + radius);
        builder.QuadTo(control.X, control.Y, p.X, p.Y);
        p = At(horizontal, to, b - radius);
        builder.LineTo(p.X, p.Y);
        control = At(horizontal, to, b);
        p = At(horizontal, to - sign * radius, b);
        builder.QuadTo(control.X, control.Y, p.X, p.Y);
        p = At(horizontal, from, b);
        builder.LineTo(p.X, p.Y);
        builder.Close();
        using var path = builder.Detach();
        DrawMarkPath(canvas, path, color, fill);
    }

    private static void DrawMarkRect(ICanvas canvas, Rect rect, Color color, Color fill)
    {
        var paint = Paint.Shared(fill);
        paint.IsAntialias = true;
        canvas.DrawRect(rect, paint);
        if (PixDesignSystem.Spec.ChartMarks == ChartMarkKind.Outline)
        {
            var stroke = Paint.Shared(color, PaintStyle.Stroke, 1.25f);
            stroke.IsAntialias = true;
            canvas.DrawRect(rect, stroke);
        }
    }

    private static void DrawMarkPath(ICanvas canvas, IPath path, Color color, Color fill)
    {
        var fillPaint = Paint.Shared(fill);
        fillPaint.IsAntialias = true;
        canvas.DrawPath(path, fillPaint);
        if (PixDesignSystem.Spec.ChartMarks == ChartMarkKind.Outline)
        {
            var stroke = Paint.Shared(color, PaintStyle.Stroke, 1.25f);
            stroke.IsAntialias = true;
            canvas.DrawPath(path, stroke);
        }
    }

    private static Color BarFill(Color color) =>
        PixDesignSystem.Spec.ChartMarks == ChartMarkKind.Outline
            ? Color.Lerp(color, PixDesignSystem.BgColor, 0.8) ?? color
            : color;

    private static float BarSlotRatio => PixDesignSystem.Spec.ChartMarks switch
    {
        ChartMarkKind.Outline => 0.5f,
        ChartMarkKind.Fat => 0.74f,
        _ => 0.58f,
    };

    private static float BarRadius => PixDesignSystem.Spec.ChartMarks switch
    {
        ChartMarkKind.Outline => 0,
        ChartMarkKind.Fat => 12,
        _ => 5,
    };

    private static void DrawBoxSeries(ICanvas canvas, XyChart chart, int categoryCount, bool horizontal,
        double valueMin, double valueMax, float plotX, float plotY, float plotWidth, float plotHeight, float groupSize)
    {
        var boxIndex = 0;
        for (var seriesIndex = 0; seriesIndex < chart.Series.Count; seriesIndex++)
        {
            var series = chart.Series[seriesIndex];
            if (series.Type != XySeriesType.Box)
                continue;
            var category = boxIndex++;
            if (series.Values.Count < 5 || category >= categoryCount)
                continue;

            var five = series.Values.Take(5).OrderBy(value => value).ToArray();
            var color = SeriesColors[seriesIndex % SeriesColors.Length];
            var thickness = Math.Max(4, groupSize * 0.45f);
            var center = CategoryPos(category, categoryCount, horizontal ? plotY : plotX,
                horizontal ? plotHeight : plotWidth);
            var values = new float[5];
            for (var i = 0; i < values.Length; i++)
                values[i] = horizontal
                    ? ValueToX(five[i], valueMin, valueMax, plotX, plotWidth)
                    : ValueToY(five[i], valueMin, valueMax, plotY, plotHeight);

            DrawWhisker(canvas, color, horizontal, center, values[0], values[1]);
            DrawWhisker(canvas, color, horizontal, center, values[3], values[4]);
            DrawCap(canvas, color, horizontal, center, values[0], thickness * 0.5f);
            DrawCap(canvas, color, horizontal, center, values[4], thickness * 0.5f);

            var low = Math.Min(values[1], values[3]);
            var span = Math.Max(1, MathF.Abs(values[3] - values[1]));
            var box = horizontal
                ? Rect.FromLTWH(low, center - thickness / 2, span, thickness)
                : Rect.FromLTWH(center - thickness / 2, low, thickness, span);
            DrawBoxMark(canvas, box, color);
            DrawCap(canvas, color, horizontal, center, values[2], thickness);
        }
    }

    private static void DrawBoxMark(ICanvas canvas, Rect rect, Color color)
    {
        var fill = Paint.Shared(PixDesignSystem.Spec.ChartMarks == ChartMarkKind.Outline
            ? Color.Lerp(color, PixDesignSystem.BgColor, 0.8) ?? color
            : Color.Lerp(color, PixDesignSystem.BgColor, 0.2) ?? color);
        fill.IsAntialias = true;
        canvas.DrawRect(rect, fill);
        var stroke = Paint.Shared(color, PaintStyle.Stroke,
            PixDesignSystem.Spec.ChartMarks == ChartMarkKind.Outline ? 1.25f : 2);
        stroke.IsAntialias = true;
        canvas.DrawRect(rect, stroke);
    }

    private static void DrawWhisker(ICanvas canvas, Color color, bool horizontal, float center, float from, float to)
    {
        if (horizontal)
            DrawLine(canvas, from, center, to, center, color, 1.5f);
        else
            DrawLine(canvas, center, from, center, to, color, 1.5f);
    }

    private static void DrawCap(ICanvas canvas, Color color, bool horizontal, float center, float at, float width)
    {
        var half = width / 2;
        if (horizontal)
            DrawLine(canvas, at, center - half, at, center + half, color, 2, StrokeCap.Round);
        else
            DrawLine(canvas, center - half, at, center + half, at, color, 2, StrokeCap.Round);
    }

    private static void DrawLineSeries(ICanvas canvas, XyChart chart, int categoryCount, bool horizontal,
        double valueMin, double valueMax, float plotX, float plotY, float plotWidth, float plotHeight)
    {
        for (var seriesIndex = 0; seriesIndex < chart.Series.Count; seriesIndex++)
        {
            var series = chart.Series[seriesIndex];
            if (series.Type != XySeriesType.Line || series.Values.Count == 0)
                continue;

            var points = new List<Point>();
            for (var i = 0; i < series.Values.Count && i < categoryCount; i++)
            {
                var point = horizontal
                    ? new Point(ValueToX(series.Values[i], valueMin, valueMax, plotX, plotWidth),
                        CategoryPos(i, categoryCount, plotY, plotHeight))
                    : new Point(CategoryPos(i, categoryCount, plotX, plotWidth),
                        ValueToY(series.Values[i], valueMin, valueMax, plotY, plotHeight));
                points.Add(point);
            }

            if (points.Count == 0)
                continue;

            var color = SeriesColors[seriesIndex % SeriesColors.Length];
            DrawSeriesPath(canvas, points, color);
            foreach (var point in points)
                DrawPoint(canvas, (float)point.X, (float)point.Y, color, PointRadius);
        }
    }

    private static void DrawSeriesPath(ICanvas canvas, IReadOnlyList<Point> points, Color color)
    {
        using var builder = PathBuilder.Create();
        builder.MoveTo((float)points[0].X, (float)points[0].Y);
        if (PixDesignSystem.Spec.ChartMarks != ChartMarkKind.Fat || points.Count < 3)
        {
            for (var i = 1; i < points.Count; i++)
                builder.LineTo((float)points[i].X, (float)points[i].Y);
        }
        else
        {
            for (var i = 0; i < points.Count - 1; i++)
            {
                var p0 = points[Math.Max(0, i - 1)];
                var p1 = points[i];
                var p2 = points[i + 1];
                var p3 = points[Math.Min(points.Count - 1, i + 2)];
                var c1x = p1.X + (p2.X - p0.X) / 6;
                var c1y = p1.Y + (p2.Y - p0.Y) / 6;
                var c2x = p2.X - (p3.X - p1.X) / 6;
                var c2y = p2.Y - (p3.Y - p1.Y) / 6;
                builder.CubicTo((float)c1x, (float)c1y, (float)c2x, (float)c2y,
                    (float)p2.X, (float)p2.Y);
            }
        }

        using var path = builder.Detach();
        var stroke = Paint.Shared(color, PaintStyle.Stroke, SeriesLineWidth);
        stroke.IsAntialias = true;
        stroke.StrokeCap = StrokeCap.Round;
        stroke.StrokeJoin = StrokeJoin.Round;
        canvas.DrawPath(path, stroke);
    }

    private static float SeriesLineWidth => PixDesignSystem.Spec.ChartMarks switch
    {
        ChartMarkKind.Fat => 3,
        ChartMarkKind.Outline => 1.5f,
        _ => 2,
    };

    private static float PointRadius => PixDesignSystem.Spec.ChartMarks == ChartMarkKind.Fat ? 4.5f : 3.5f;

    private static void DrawPoint(ICanvas canvas, float x, float y, Color color, float radius)
    {
        if (PixDesignSystem.Spec.Terminal == TerminalKind.Square)
        {
            var rect = Rect.FromLTWH(x - radius, y - radius, radius * 2, radius * 2);
            var fill = Paint.Shared(PixDesignSystem.BgColor);
            canvas.DrawRect(rect, fill);
            var stroke = Paint.Shared(color, PaintStyle.Stroke, 1.5f);
            canvas.DrawRect(rect, stroke);
            return;
        }

        var pointFill = Paint.Shared(color);
        pointFill.IsAntialias = true;
        canvas.DrawCircle(x, y, radius, pointFill);
        var ring = Paint.Shared(PixDesignSystem.BgColor, PaintStyle.Stroke, 1.5f);
        ring.IsAntialias = true;
        canvas.DrawCircle(x, y, radius, ring);
    }

    private static void DrawLegend(ICanvas canvas, XyChart chart, float plotX)
    {
        var x = plotX;
        var y = DefaultHeight - (float)DesignSystem.ChartPad - LegendBand / 2 + 8;
        foreach (var (series, index) in chart.Series.Select((series, index) => (series, index)))
        {
            if (series.Name is not { Length: > 0 } name)
                continue;
            var color = SeriesColors[index % SeriesColors.Length];
            var swatchSize = 10f;
            var radius = PixDesignSystem.Spec.Terminal switch
            {
                TerminalKind.Square => 0,
                TerminalKind.Disc => swatchSize / 2,
                _ => 3,
            };
            var swatch = RRect.FromRectAndRadius(Rect.FromLTWH(x, y - swatchSize / 2, swatchSize, swatchSize),
                radius, radius);
            var fill = Paint.Shared(color);
            canvas.DrawRRect(swatch, fill);
            if (PixDesignSystem.Spec.ChartMarks == ChartMarkKind.Outline)
            {
                var stroke = Paint.Shared(color, PaintStyle.Stroke, 1.25f);
                canvas.DrawRRect(swatch, stroke);
            }

            var labelWidth = MeasureText(name, TypeRole.Label, PixDesignSystem.Weight(TypeRole.Label));
            DrawText(name, x + swatchSize + 8, y, TypeRole.Label, PixDesignSystem.FgColor,
                PixDesignSystem.Weight(TypeRole.Label), canvas);
            x += swatchSize + 8 + labelWidth + 24;
        }
    }

    private static void DrawRotatedText(ICanvas canvas, string text, float x, float cy, TypeRole role)
    {
        canvas.Save();
        canvas.Translate(x, cy);
        canvas.RotateDegrees(-90);
        DrawText(text, 0, 0, role, PixDesignSystem.TextSecColor, 500, canvas, centered: true);
        canvas.Restore();
    }

    private static void DrawText(string text, float x, float cy, TypeRole role, Color color, int weight,
        ICanvas canvas, bool centered = false, bool rightAligned = false)
    {
        using var paragraphStyle = ParagraphStyle.Create();
        using var textStyle = TextStyle.Create();
        textStyle.FontSize = (float)DesignSystem.Px(role);
        textStyle.FontStyle = new FontStyle((FontWeight)weight, FontSlant.Upright);
        textStyle.Color = color;
        using var builder = ParagraphBuilder.Create(paragraphStyle);
        builder.PushStyle(textStyle);
        builder.AddText(text);
        builder.Pop();
        using var paragraph = builder.Build();
        paragraph.Layout(float.MaxValue);
        var drawX = centered ? x - paragraph.LongestLine / 2 :
            rightAligned ? x - paragraph.LongestLine : x;
        canvas.DrawParagraph(paragraph, drawX, cy - paragraph.Height / 2);
    }

    private static float MeasureText(string text, TypeRole role, int weight) =>
        (float)TextMetrics.MeasureTextWidth(text, DesignSystem.Px(role), weight);

    private static void DrawLine(ICanvas canvas, float x1, float y1, float x2, float y2, Color color,
        float width, StrokeCap cap = StrokeCap.Butt)
    {
        var paint = Paint.Shared(color, PaintStyle.Stroke, width);
        paint.IsAntialias = true;
        paint.StrokeCap = cap;
        canvas.DrawLine(x1, y1, x2, y2, paint);
    }

    private static string CategoryLabel(XyChart chart, int index) =>
        chart.XCategories is { Count: > 0 } categories && index < categories.Count
            ? categories[index]
            : (index + 1).ToString(CultureInfo.InvariantCulture);

    private static double Baseline(double min, double max) =>
        Math.Max(Math.Min(min, max), Math.Min(Math.Max(min, max), 0));

    private static string FormatTick(double value) =>
        Math.Round(value, 2).ToString("0.##", CultureInfo.InvariantCulture);

    private static float CategoryPos(int index, int count, float origin, float size) =>
        count <= 1 ? origin + size * 0.5f : origin + size * ((index + 0.5f) / count);

    private static float ValueToY(double value, double min, double max, float y, float height)
    {
        var t = Math.Clamp((value - min) / (max - min), 0, 1);
        return y + height * (1 - (float)t);
    }

    private static float ValueToX(double value, double min, double max, float x, float width)
    {
        var t = Math.Clamp((value - min) / (max - min), 0, 1);
        return x + width * (float)t;
    }

    private static (double Min, double Max) ResolveValueRange(XyChart chart)
    {
        var min = double.PositiveInfinity;
        var max = double.NegativeInfinity;
        foreach (var series in chart.Series)
        foreach (var value in series.Values)
        {
            min = Math.Min(min, value);
            max = Math.Max(max, value);
        }

        if (double.IsInfinity(min))
        {
            min = 0;
            max = 1;
        }

        if (chart.Series.Any(series => series.Type == XySeriesType.Bar))
        {
            if (min > 0)
                min = 0;
            if (max < 0)
                max = 0;
        }

        if (chart.YMin is not null)
            min = chart.YMin.Value;
        if (chart.YMax is not null)
            max = chart.YMax.Value;
        return (min, max);
    }
}