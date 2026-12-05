using System.Globalization;
using Mermaider.Models;
using Mermaider.Rendering;
using Mermaider.Text;
using Mermaider.Theming;

namespace PixUI.Mermaid;

internal static class PixPieRenderer
{
    private const float Radius = 128;
    private const float DonutHole = 0.58f;
    private const float LabelRoom = 64;
    private const float LeaderFrom = Radius + 3;
    private const float LeaderTo = Radius + 14;
    private const float LabelAt = Radius + 26;
    private const float LegendGap = 48;
    private const float LegendRow = 24;
    private const float LabelLineHeight = 16;
    private const float MinLabelPercent = 1;
    private static readonly Color[] SeriesColors = CategoricalPalette.Colors.Select(Color.Parse).ToArray();

    public static IPicture Render(PieChart chart)
    {
        var total = chart.Slices.Sum(slice => slice.Value);
        var hasTitle = chart.Title is { Length: > 0 };
        var top = (float)DesignSystem.ChartTop(hasTitle);
        var cx = (float)DesignSystem.ChartPad + LabelRoom + Radius;
        var cy = top + LabelLineHeight + 8 + Radius;

        var legend = new List<(string Label, string Value)>(chart.Slices.Count);
        var legendWidth = 0f;
        foreach (var slice in chart.Slices)
        {
            var value = total > 0 ? FormatPercent(slice.Value / total * 100) : "";
            if (chart.ShowData)
                value = FormatValue(slice.Value) + " · " + value;
            legend.Add((slice.Label, value));
            legendWidth = Math.Max(legendWidth, MeasureLegendItem(slice.Label, value));
        }

        var legendX = cx + Radius + LabelRoom + LegendGap;
        var legendHeight = chart.Slices.Count * LegendRow;
        var legendTop = Math.Max(top, cy - legendHeight / 2);
        var width = legendX + legendWidth + (float)DesignSystem.ChartPad;
        var height = Math.Max(cy + Radius + LabelLineHeight + 8 + (float)DesignSystem.ChartPad,
            legendTop + legendHeight + (float)DesignSystem.ChartPad);

        using var recorder = PictureRecorder.Create();
        using var canvas = recorder.BeginRecording(Rect.FromLTWH(0, 0, width, height));
        if (hasTitle)
            DrawText(chart.Title!, (float)DesignSystem.ChartPad, (float)DesignSystem.ChartTitleCy,
                TypeRole.Title, PixDesignSystem.FgColor, 700, canvas);

        if (total <= 0 || chart.Slices.Count == 0)
            return recorder.EndRecording();

        var donut = PixDesignSystem.Spec.ChartMarks == ChartMarkKind.Fat;
        var labels = new List<OutsideLabel>();
        var startAngle = -MathF.PI / 2;
        var largest = 0;
        for (var i = 0; i < chart.Slices.Count; i++)
        {
            var slice = chart.Slices[i];
            var fraction = (float)(slice.Value / total);
            if (slice.Value > chart.Slices[largest].Value)
                largest = i;
            var sweep = fraction * 2 * MathF.PI;
            DrawSlice(canvas, SeriesColors[i % SeriesColors.Length], cx, cy, startAngle, sweep, donut);

            if (fraction * 100 >= MinLabelPercent && chart.Slices.Count > 1)
            {
                var middle = startAngle + sweep / 2;
                labels.Add(new OutsideLabel(middle, FormatPercent(fraction * 100), MathF.Cos(middle) >= 0));
            }

            startAngle += sweep;
        }

        DrawOutsideLabels(canvas, labels, cx, cy);
        if (donut)
        {
            var share = chart.Slices[largest].Value / total * 100;
            DrawText(Math.Round(share).ToString("0", CultureInfo.InvariantCulture) + "%",
                cx, cy - 8, TypeRole.Title, PixDesignSystem.FgColor, 700, canvas, centered: true);
            DrawText(chart.Slices[largest].Label, cx, cy + 14, TypeRole.Meta, PixDesignSystem.TextMutedColor, 400,
                canvas,
                centered: true);
        }

        for (var i = 0; i < legend.Count; i++)
            DrawLegendItem(canvas, legendX, legendTop + i * LegendRow + LegendRow / 2,
                legend[i].Label, SeriesColors[i % SeriesColors.Length], legend[i].Value);

        return recorder.EndRecording();
    }

    private static void DrawSlice(ICanvas canvas, Color color, float cx, float cy, float start, float sweep,
        bool donut)
    {
        var fullCircle = sweep >= 2 * MathF.PI - 0.0001f;
        var innerRadius = donut ? Radius * DonutHole : 0;
        if (fullCircle)
        {
            if (!donut)
            {
                DrawCircle(canvas, cx, cy, Radius, color);
                return;
            }

            DrawCircle(canvas, cx, cy, (Radius + innerRadius) / 2, color, PaintStyle.Stroke, Radius - innerRadius);
            DrawCircle(canvas, cx, cy, innerRadius, PixDesignSystem.BgColor);
            return;
        }

        var oval = Rect.FromLTWH(cx - Radius, cy - Radius, Radius * 2, Radius * 2);
        using var pathBuilder = PathBuilder.Create();
        var startDegrees = start * 180 / MathF.PI;
        var sweepDegrees = sweep * 180 / MathF.PI;
        if (donut)
        {
            var end = start + sweep;
            var outerEnd = Polar(cx, cy, Radius, end);
            var innerEnd = Polar(cx, cy, innerRadius, end);
            var innerStart = Polar(cx, cy, innerRadius, start);
            pathBuilder.MoveTo(Polar(cx, cy, Radius, start).X, Polar(cx, cy, Radius, start).Y);
            pathBuilder.ArcTo(oval, startDegrees, sweepDegrees, false);
            pathBuilder.LineTo(innerEnd.X, innerEnd.Y);
            pathBuilder.ArcTo(Rect.FromLTWH(cx - innerRadius, cy - innerRadius,
                innerRadius * 2, innerRadius * 2), (start + sweep) * 180 / MathF.PI, -sweepDegrees, false);
            pathBuilder.LineTo(innerStart.X, innerStart.Y);
            pathBuilder.Close();
        }
        else
        {
            var outerStart = Polar(cx, cy, Radius, start);
            pathBuilder.MoveTo(cx, cy);
            pathBuilder.LineTo(outerStart.X, outerStart.Y);
            pathBuilder.ArcTo(oval, startDegrees, sweepDegrees, false);
            pathBuilder.Close();
        }

        using var path = pathBuilder.Detach();
        var outline = PixDesignSystem.Spec.ChartMarks == ChartMarkKind.Outline;
        var paint = Paint.Shared(color, outline ? PaintStyle.Stroke : PaintStyle.Fill,
            outline ? 1.25f : 1f);
        paint.IsAntialias = true;
        paint.StrokeJoin = StrokeJoin.Round;
        canvas.DrawPath(path, paint);

        if (!outline && PixDesignSystem.Spec.OutlineWidth <= 0)
        {
            var separator = Paint.Shared(PixDesignSystem.BgColor, PaintStyle.Stroke, donut ? 3f : 2.5f);
            separator.IsAntialias = true;
            separator.StrokeJoin = StrokeJoin.Round;
            canvas.DrawPath(path, separator);
        }
    }

    private static void DrawCircle(ICanvas canvas, float cx, float cy, float radius, Color color,
        PaintStyle style = PaintStyle.Fill, float strokeWidth = 1)
    {
        var paint = Paint.Shared(color, style, strokeWidth);
        paint.IsAntialias = true;
        canvas.DrawCircle(cx, cy, radius, paint);
    }

    private static void DrawOutsideLabels(ICanvas canvas, List<OutsideLabel> labels, float cx, float cy)
    {
        foreach (var label in labels)
            label.Y = cy + LabelAt * MathF.Sin(label.Angle);

        foreach (var side in new[] { true, false })
        {
            var group = labels.Where(label => label.Right == side).OrderBy(label => label.Y).ToList();
            for (var i = 1; i < group.Count; i++)
            {
                if (group[i].Y - group[i - 1].Y < LabelLineHeight)
                    group[i].Y = group[i - 1].Y + LabelLineHeight;
            }

            var maxY = cy + LabelAt;
            if (group.Count > 0 && group[^1].Y > maxY)
            {
                group[^1].Y = maxY;
                for (var i = group.Count - 2; i >= 0; i--)
                {
                    if (group[i + 1].Y - group[i].Y < LabelLineHeight)
                        group[i].Y = group[i + 1].Y - LabelLineHeight;
                }
            }
        }

        foreach (var label in labels)
        {
            var (x1, y1) = Polar(cx, cy, LeaderFrom, label.Angle);
            var (x2, y2) = Polar(cx, cy, LeaderTo, label.Angle);
            var naturalY = cy + LabelAt * MathF.Sin(label.Angle);
            var nudged = MathF.Abs(label.Y - naturalY) > 0.5f;
            var direction = label.Right ? 1 : -1;
            var textX = cx + LabelAt * MathF.Cos(label.Angle);
            if (nudged)
                textX = label.Right ? Math.Max(textX, x2 + 10) : Math.Min(textX, x2 - 10);

            using var pathBuilder = PathBuilder.Create();
            pathBuilder.MoveTo(x1, y1);
            pathBuilder.LineTo(x2, nudged ? label.Y : y2);
            if (nudged)
                pathBuilder.LineTo(textX - direction * 4, label.Y);
            using var path = pathBuilder.Detach();
            var line = Paint.Shared(PixDesignSystem.EdgeColor, PaintStyle.Stroke, 1.25f);
            line.IsAntialias = true;
            line.StrokeCap = StrokeCap.Round;
            line.StrokeJoin = StrokeJoin.Round;
            canvas.DrawPath(path, line);

            DrawText(label.Text, textX, label.Y, TypeRole.Label, PixDesignSystem.FgColor, 600, canvas,
                centered: false, rightAligned: !label.Right);
        }
    }

    private static void DrawLegendItem(ICanvas canvas, float x, float cy, string label, Color color, string value)
    {
        const float swatchSize = 10;
        var radius = PixDesignSystem.Spec.Terminal switch
        {
            TerminalKind.Square => 0,
            TerminalKind.Disc => swatchSize / 2,
            _ => 3,
        };
        var swatch = RRect.FromRectAndRadius(Rect.FromLTWH(x, cy - swatchSize / 2, swatchSize, swatchSize),
            radius, radius);
        var paint = Paint.Shared(color);
        paint.IsAntialias = true;
        canvas.DrawRRect(swatch, paint);
        if (PixDesignSystem.Spec.ChartMarks == ChartMarkKind.Outline)
        {
            var outline = Paint.Shared(color, PaintStyle.Stroke, 1.25f);
            outline.IsAntialias = true;
            canvas.DrawRRect(swatch, outline);
        }

        var labelX = x + swatchSize + 8;
        DrawText(label, labelX, cy, TypeRole.Label, PixDesignSystem.FgColor,
            PixDesignSystem.Weight(TypeRole.Label), canvas, centered: false);
        var labelWidth = TextMetrics.MeasureTextWidth(label, DesignSystem.Px(TypeRole.Label),
            PixDesignSystem.Weight(TypeRole.Label));
        DrawText(value, (float)(labelX + labelWidth + 8), cy, TypeRole.Meta, PixDesignSystem.TextMutedColor, 400,
            canvas,
            centered: false);
    }

    private static float MeasureLegendItem(string label, string value) =>
        10 + 8 + (float)TextMetrics.MeasureTextWidth(label, DesignSystem.Px(TypeRole.Label),
            PixDesignSystem.Weight(TypeRole.Label)) + 8 +
        (float)TextMetrics.MeasureTextWidth(value, DesignSystem.Px(TypeRole.Meta), 400);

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

    private static (float X, float Y) Polar(float cx, float cy, float radius, float angle) =>
        (cx + radius * MathF.Cos(angle), cy + radius * MathF.Sin(angle));

    private static string FormatPercent(double percent) =>
        percent.ToString("0.##", CultureInfo.InvariantCulture) + "%";

    private static string FormatValue(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    private sealed class OutsideLabel(float angle, string text, bool right)
    {
        internal float Angle { get; } = angle;
        internal string Text { get; } = text;
        internal bool Right { get; } = right;
        internal float Y { get; set; }
    }
}