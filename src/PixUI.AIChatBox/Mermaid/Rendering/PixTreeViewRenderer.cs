using Mermaider;
using Mermaider.Models;
using Mermaider.Rendering;
using Mermaider.Text;

namespace PixUI.Mermaid;

internal static class PixTreeViewRenderer
{
    private const float Pad = 24;
    private const float RowHeight = 28;
    private const float IndentStep = 24;
    private const float IconSize = 16;
    private const float IconGap = 8;
    private const float DescriptionGap = 12;
    private const float HighlightPadX = 6;
    private const float HighlightHeight = 24;
    private const int MaxRecursionDepth = 64;
    private static readonly Color[] FamilyColors = CategoricalPalette.Colors.Select(Color.Parse).ToArray();

    public static IPicture Render(TreeViewDiagram diagram)
    {
        var rows = new List<FlatRow>();
        var singleRoot = diagram.Roots.Count == 1;
        var familyCounter = 0;
        foreach (var root in diagram.Roots)
            Flatten(root, 0, -1, -1, singleRoot, ref familyCounter, rows);

        var maxWidth = MeasureMaxWidth(rows);
        var width = rows.Count == 0 ? 200 : (float)(Pad + maxWidth + Pad + HighlightPadX);
        var height = rows.Count == 0 ? 60 : Pad + rows.Count * RowHeight + Pad;

        using var recorder = PictureRecorder.Create();
        using var canvas = recorder.BeginRecording(Rect.FromLTWH(0, 0, width, height));
        AppendConnectors(rows, canvas);
        for (var i = 0; i < rows.Count; i++)
        {
            var y = Pad + i * RowHeight;
            var x = Pad + rows[i].Depth * IndentStep;
            AppendRow(rows[i], x, y, canvas);
        }

        return recorder.EndRecording();
    }

    private static void Flatten(TreeViewNode node, int depth, int parentIndex, int inheritedFamily, bool singleRoot,
        ref int familyCounter, List<FlatRow> rows)
    {
        if (depth > MaxRecursionDepth)
            throw new MermaidResourceLimitException(nameof(MaxRecursionDepth), depth, MaxRecursionDepth);
        var startsBranch = node.IsDirectory && (depth == 0 || singleRoot && depth == 1);
        var family = startsBranch ? familyCounter++ : inheritedFamily;
        var index = rows.Count;
        rows.Add(new FlatRow(node, depth, parentIndex, family));
        foreach (var child in node.Children)
            Flatten(child, depth + 1, index, family, singleRoot, ref familyCounter, rows);
    }

    private static TypeRole RoleOf(FlatRow row) => row.Depth switch
    {
        0 when row.Node.IsDirectory => TypeRole.Heading,
        1 when row.Node.IsDirectory => TypeRole.Subheading,
        _ when row.Node.IsDirectory => TypeRole.Label,
        _ => TypeRole.Body,
    };

    private static int WeightOf(TypeRole role) => role switch
    {
        TypeRole.Heading => 700,
        TypeRole.Subheading or TypeRole.Label => 600,
        _ => 400,
    };

    private static double LabelWidth(FlatRow row)
    {
        var role = RoleOf(row);
        return TextMetrics.MeasureTextWidth(row.Node.Label, DesignSystem.Px(role), WeightOf(role));
    }

    private static double MeasureMaxWidth(List<FlatRow> rows)
    {
        var max = 0.0;
        foreach (var row in rows)
        {
            var width = row.Depth * IndentStep + IconSize + IconGap + LabelWidth(row);
            if (row.Node.Description is { Length: > 0 } description)
                width += DescriptionGap + DesignSystem.XsWidth(description, 400);
            max = Math.Max(max, width);
        }

        return max;
    }

    private static void AppendConnectors(List<FlatRow> rows, ICanvas canvas)
    {
        var paint = Paint.Shared(PixDesignSystem.EdgeColor, PaintStyle.Stroke, 1);
        paint.IsAntialias = true;
        paint.StrokeCap = StrokeCap.Round;
        paint.StrokeJoin = StrokeJoin.Round;

        for (var i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            if (row.ParentIndex < 0)
                continue;

            var rowY = Pad + i * RowHeight + RowHeight / 2;
            var parentY = Pad + row.ParentIndex * RowHeight + RowHeight / 2;
            var connectorX = Pad + (row.Depth - 1) * IndentStep + IconSize / 2;
            var nodeX = Pad + row.Depth * IndentStep - 3;
            var radius = Math.Min((float)PixDesignSystem.Spec.EdgeBendRadius, 6);

            using var pathBuilder = PathBuilder.Create();
            pathBuilder.MoveTo(connectorX, parentY + IconSize / 2 + 2);
            pathBuilder.LineTo(connectorX, rowY - radius);
            pathBuilder.QuadTo(connectorX, rowY, connectorX + radius, rowY);
            pathBuilder.LineTo(nodeX, rowY);
            using var path = pathBuilder.Detach();
            canvas.DrawPath(path, paint);
        }
    }

    private static void AppendRow(FlatRow row, float x, float y, ICanvas canvas)
    {
        var node = row.Node;
        var midY = y + RowHeight / 2;
        var family = FamilyColor(row.Family);
        var role = RoleOf(row);
        var labelWidth = (float)LabelWidth(row);
        var textX = x + IconSize + IconGap;
        var descriptionWidth = node.Description is { Length: > 0 } description
            ? (float)DesignSystem.XsWidth(description, 400)
            : 0;

        if (node.CssClass == "highlight")
        {
            var totalWidth = IconSize + IconGap + labelWidth;
            if (descriptionWidth > 0)
                totalWidth += DescriptionGap + descriptionWidth;
            var rect = Rect.FromLTWH(x - HighlightPadX, midY - HighlightHeight / 2,
                totalWidth + HighlightPadX * 2, HighlightHeight);
            var radius = Math.Min((float)PixDesignSystem.Spec.NodeRadius, 8);
            var rounded = RRect.FromRectAndRadius(rect, radius, radius);
            canvas.DrawRRect(rounded,
                Paint.Shared(Color.Lerp(PixDesignSystem.BgColor, PixDesignSystem.AccentColor, 0.08) ??
                             PixDesignSystem.BgColor));
            if (PixDesignSystem.Spec.OutlineWidth > 0)
            {
                var outline = Paint.Shared(PixDesignSystem.AccentColor, PaintStyle.Stroke, 1);
                outline.IsAntialias = true;
                canvas.DrawRRect(rounded, outline);
            }
        }

        if (node.Icon is not { Length: 0 })
            AppendIcon(node, family, x, midY - IconSize / 2, canvas);

        var color = role == TypeRole.Subheading ? Darken(family) : PixDesignSystem.FgColor;
        AppendText(node.Label, textX, midY, role, color, WeightOf(role), canvas);

        if (node.Description is { Length: > 0 } desc)
            AppendText(desc, textX + labelWidth + DescriptionGap, midY, TypeRole.Meta,
                Colors.Gray, 400, canvas);
    }

    private static Color FamilyColor(int index) =>
        index < 0 ? PixDesignSystem.FgColor : FamilyColors[index % FamilyColors.Length];

    private static Color Darken(Color color) => Color.FromHsl(color.GetHue(),
        color.GetSaturation(), Math.Max(0.1, color.GetBrightness() * 0.65));

    private static void AppendIcon(TreeViewNode node, Color family, float x, float y, ICanvas canvas)
    {
        using var pathBuilder = PathBuilder.Create();
        if (node.Icon is null && node.IsDirectory)
        {
            pathBuilder.MoveTo(x + 1, y + 3.5f);
            pathBuilder.LineTo(x + 6, y + 3.5f);
            pathBuilder.LineTo(x + 7.5f, y + 5);
            pathBuilder.LineTo(x + 15, y + 5);
            pathBuilder.LineTo(x + 15, y + 13.5f);
            pathBuilder.LineTo(x + 1, y + 13.5f);
            pathBuilder.Close();
        }
        else
        {
            pathBuilder.MoveTo(x + 3, y + 1.5f);
            pathBuilder.LineTo(x + 9.5f, y + 1.5f);
            pathBuilder.LineTo(x + 13, y + 5);
            pathBuilder.LineTo(x + 13, y + 14.5f);
            pathBuilder.LineTo(x + 3, y + 14.5f);
            pathBuilder.Close();
            pathBuilder.MoveTo(x + 9.5f, y + 1.5f);
            pathBuilder.LineTo(x + 9.5f, y + 5);
            pathBuilder.LineTo(x + 13, y + 5);
        }

        using var path = pathBuilder.Detach();
        var fillColor = node.IsDirectory && node.Icon is null
            ? Color.Lerp(PixDesignSystem.BgColor, family, 0.22) ?? family
            : PixDesignSystem.BgColor;
        var fill = Paint.Shared(fillColor);
        fill.IsAntialias = true;
        canvas.DrawPath(path, fill);
        var stroke = Paint.Shared(Darken(family), PaintStyle.Stroke, 1.1f);
        stroke.IsAntialias = true;
        stroke.StrokeJoin = StrokeJoin.Round;
        canvas.DrawPath(path, stroke);
    }

    private static void AppendText(string text, float x, float cy, TypeRole role, Color color,
        int weight, ICanvas canvas)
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
        canvas.DrawParagraph(paragraph, x, cy - paragraph.Height / 2);
    }

    private sealed record FlatRow(TreeViewNode Node, int Depth, int ParentIndex, int Family);
}