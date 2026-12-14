using Mermaider;
using Mermaider.Models;
using Mermaider.Rendering;
using Mermaider.Text;

namespace PixUI.Mermaid;

internal static class PixMindmapRenderer
{
    private const double WideAspect = 3.6;
    private const double TargetAspect = 1.3;
    private const double HorizontalGap = 56;
    private const double MaxLabelWidth = 190;
    private const double VerticalGap = 50;
    private const double NodePadX = 20;
    private const double NodePadY = 10;
    private const double Margin = DesignSystem.BoardMargin;
    private const int MaxRecursionDepth = 64;

    private static readonly Color[] FamilyColors = CategoricalPalette.Colors.Select(Color.Parse).ToArray();

    public static IPicture Render(MindmapDiagram diagram)
    {
        var positioned = new List<PositionedMindmapNode>();
        var isVertical = false;
        LayoutBalanced(diagram.Root, positioned, transposed: false);

        var (flatWidth, flatHeight) = Extent(positioned);
        if (flatWidth > flatHeight * WideAspect)
        {
            var vertical = new List<PositionedMindmapNode>();
            LayoutBalanced(diagram.Root, vertical, transposed: true);
            var (verticalWidth, verticalHeight) = Extent(vertical);
            if (Math.Abs(Math.Log(verticalWidth / verticalHeight / TargetAspect)) <
                Math.Abs(Math.Log(flatWidth / flatHeight / TargetAspect)))
            {
                positioned = vertical;
                isVertical = true;
            }
        }

        var maxX = 0.0;
        var maxY = 0.0;
        foreach (var node in positioned)
        {
            maxX = Math.Max(maxX, node.X + node.W);
            maxY = Math.Max(maxY, node.Y + node.H);
        }

        var width = (float)(maxX + Margin);
        var height = (float)(maxY + Margin);
        using var recorder = PictureRecorder.Create();
        using var canvas = recorder.BeginRecording(Rect.FromLTWH(0, 0, width, height));

        var edgeRadius = (float)PixDesignSystem.Spec.EdgeBendRadius;
        foreach (var node in positioned)
        {
            if (node.ParentCx is not null)
                AppendLink(node, Family(node.Branch), isVertical, edgeRadius, canvas);
        }

        foreach (var node in positioned)
            AppendNode(node, Family(node.Branch), canvas);

        return recorder.EndRecording();
    }

    private sealed record PositionedMindmapNode(
        double X,
        double Y,
        double W,
        double H,
        string Label,
        MindmapShape Shape,
        int Branch,
        int Depth,
        double? ParentCx,
        double? ParentCy,
        double ParentHalfW = 0,
        double ParentHalfH = 0);

    private sealed record MindmapFamily(Color Base);

    private static MindmapFamily Family(int branch) =>
        branch < 0
            ? new MindmapFamily(PixDesignSystem.AccentColor)
            : new MindmapFamily(FamilyColors[branch % FamilyColors.Length]);

    private static Color Fill(MindmapFamily family) =>
        Color.Lerp(PixDesignSystem.BgColor, family.Base, 0.11) ?? PixDesignSystem.BgColor;

    private static Color Stroke(MindmapFamily family) =>
        Color.Lerp(PixDesignSystem.FgColor, family.Base, 0.74) ?? PixDesignSystem.FgColor;

    private static (double W, double H) Extent(List<PositionedMindmapNode> nodes) =>
        (nodes.Max(node => node.X + node.W) - nodes.Min(node => node.X),
            nodes.Max(node => node.Y + node.H) - nodes.Min(node => node.Y));

    private static void LayoutBalanced(MindmapNode root, List<PositionedMindmapNode> result, bool transposed)
    {
        var (rootLabel, rootW, rootH) = Measure(root, 0, transposed);
        var rootNode = new PositionedMindmapNode(-rootW / 2, -rootH / 2, rootW, rootH,
            rootLabel, root.Shape, -1, 0, null, null);

        var branches = new List<(List<PositionedMindmapNode> Nodes, double Height)>();
        for (var i = 0; i < root.Children.Count; i++)
        {
            var nodes = new List<PositionedMindmapNode>();
            var height = LayoutTree(root.Children[i], 0, 0, 1, nodes, i + 1, transposed);
            branches.Add((nodes, height));
        }

        var split = 0;
        var best = double.MaxValue;
        for (var k = 0; k <= branches.Count; k++)
        {
            var right = branches.Take(k).Sum(branch => branch.Height) + VerticalGap * Math.Max(0, k - 1);
            var left = branches.Skip(k).Sum(branch => branch.Height) +
                       VerticalGap * Math.Max(0, branches.Count - k - 1);
            var diff = Math.Abs(right - left);
            if (k > 0 && k < branches.Count && diff < best)
            {
                best = diff;
                split = k;
            }
        }

        if (branches.Count == 1)
            split = 1;

        result.Add(rootNode);
        PlaceSide(branches.Take(split).ToList(), 1, rootW, rootH, result);
        PlaceSide(branches.Skip(split).ToList(), -1, rootW, rootH, result);

        if (transposed)
        {
            for (var i = 0; i < result.Count; i++)
            {
                var node = result[i];
                result[i] = node with
                {
                    X = node.Y,
                    Y = node.X,
                    W = node.H,
                    H = node.W,
                    ParentCx = node.ParentCy,
                    ParentCy = node.ParentCx,
                    ParentHalfW = node.ParentHalfH,
                    ParentHalfH = node.ParentHalfW
                };
            }
        }

        var minX = result.Min(node => node.X);
        var minY = result.Min(node => node.Y);
        for (var i = 0; i < result.Count; i++)
        {
            var node = result[i];
            result[i] = node with
            {
                X = node.X - minX + Margin,
                Y = node.Y - minY + Margin,
                ParentCx = node.ParentCx - minX + Margin,
                ParentCy = node.ParentCy - minY + Margin
            };
        }
    }

    private static void PlaceSide(List<(List<PositionedMindmapNode> Nodes, double Height)> side, int dir,
        double rootW, double rootH, List<PositionedMindmapNode> result)
    {
        if (side.Count == 0)
            return;

        var sideHeight = side.Sum(branch => branch.Height) + VerticalGap * (side.Count - 1);
        var y = -sideHeight / 2;
        var startX = rootW / 2 + HorizontalGap;
        foreach (var (nodes, height) in side)
        {
            for (var i = 0; i < nodes.Count; i++)
            {
                var node = nodes[i];
                var x = dir > 0 ? startX + node.X : -startX - node.X - node.W;
                var parentCx = node.ParentCx is { } sourceCx
                    ? dir > 0 ? startX + sourceCx : -startX - sourceCx
                    : (double?)null;
                var parentCy = node.ParentCy is { } sourceCy ? sourceCy + y : (double?)null;
                var (parentHalfW, parentHalfH) = (node.ParentHalfW, node.ParentHalfH);
                if (i == nodes.Count - 1)
                {
                    parentCx = 0;
                    parentCy = 0;
                    (parentHalfW, parentHalfH) = (rootW / 2, rootH / 2);
                }

                result.Add(node with
                {
                    X = x,
                    Y = node.Y + y,
                    ParentCx = parentCx,
                    ParentCy = parentCy,
                    ParentHalfW = parentHalfW,
                    ParentHalfH = parentHalfH
                });
            }

            y += height + VerticalGap;
        }
    }

    private static double LayoutTree(MindmapNode node, double x, double y, int depth,
        List<PositionedMindmapNode> result, int branch, bool transposed)
    {
        if (depth > MaxRecursionDepth)
            throw new MermaidResourceLimitException(nameof(MaxRecursionDepth), depth, MaxRecursionDepth);

        var (label, w, h) = Measure(node, depth, transposed);
        if (node.Children.Count == 0)
        {
            result.Add(new PositionedMindmapNode(x, y, w, h, label, node.Shape, branch, depth, null, null));
            return h;
        }

        var childX = x + w + HorizontalGap;
        var childY = y;
        var totalChildHeight = 0.0;
        var childPositions = new List<int>();
        foreach (var child in node.Children)
        {
            var childHeight = LayoutTree(child, childX, childY, depth + 1, result, branch, transposed);
            childPositions.Add(result.Count - 1);
            childY += childHeight + VerticalGap;
            totalChildHeight += childHeight + VerticalGap;
        }

        totalChildHeight -= VerticalGap;
        var nodeY = y + totalChildHeight / 2 - h / 2;
        var nodeCx = x + w / 2;
        var nodeCy = nodeY + h / 2;
        result.Add(new PositionedMindmapNode(x, nodeY, w, h, label, node.Shape, branch, depth, null, null));

        foreach (var index in childPositions)
        {
            var child = result[index];
            result[index] = child with
            {
                ParentCx = nodeCx,
                ParentCy = nodeCy,
                ParentHalfW = w / 2,
                ParentHalfH = h / 2
            };
        }

        return Math.Max(totalChildHeight, h);
    }

    private static (string Label, double W, double H) Measure(MindmapNode node, int depth, bool transposed)
    {
        var (label, w, h) = Measure(node, depth);
        return transposed ? (label, h, w) : (label, w, h);
    }

    private static (string Label, double W, double H) Measure(MindmapNode node, int depth)
    {
        var fontSize = DesignSystem.Px(Role(depth));
        var weight = MeasureWeight(depth);
        var label = Wrap(node.Label, fontSize, weight);
        var metrics = TextMetrics.MeasureMultiline(label.AsSpan(), fontSize, weight);
        var w = metrics.Width + NodePadX * 2;
        var h = metrics.Height + NodePadY * 2;
        if (node.Shape == MindmapShape.Circle)
            w = h = Math.Sqrt(w * w + h * h);
        else if (node.Shape == MindmapShape.Bang)
            (w, h) = (w * 1.35, h * 1.6);
        else if (node.Shape == MindmapShape.Cloud)
            (w, h) = (w * 1.2, h * 1.45);

        return (label, w, h);
    }

    private static string Wrap(string text, double fontPx, int weight)
    {
        if (TextMetrics.MeasureTextWidth(text, fontPx, weight) <= MaxLabelWidth)
            return text;

        var lines = new List<string>();
        var current = string.Empty;
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = current.Length == 0 ? word : current + " " + word;
            if (current.Length > 0 && TextMetrics.MeasureTextWidth(candidate, fontPx, weight) > MaxLabelWidth)
            {
                lines.Add(current);
                current = word;
            }
            else
            {
                current = candidate;
            }
        }

        if (current.Length > 0)
            lines.Add(current);
        return string.Join('\n', lines);
    }

    private static TypeRole Role(int depth) => depth == 0 ? TypeRole.Heading : TypeRole.Label;

    private static int MeasureWeight(int depth) =>
        depth <= 1 ? 700 : PixDesignSystem.Weight(TypeRole.Label);

    private static int Weight(int depth) => depth switch
    {
        0 => 700,
        1 => PixDesignSystem.Spec.HeadingWeight,
        _ => PixDesignSystem.Weight(TypeRole.Label)
    };

    private static void AppendLink(PositionedMindmapNode node, MindmapFamily family, bool vertical, float radius,
        ICanvas canvas)
    {
        var parentCx = node.ParentCx!.Value;
        var parentCy = node.ParentCy!.Value;
        var cx = node.X + node.W / 2;
        var cy = node.Y + node.H / 2;
        List<(float X, float Y)> points;
        if (vertical)
        {
            var dir = Math.Sign(cy - parentCy);
            var startY = parentCy + dir * node.ParentHalfH;
            var endY = dir > 0 ? node.Y : node.Y + node.H;
            var midY = (startY + endY) / 2;
            points =
            [
                ((float)parentCx, (float)startY),
                ((float)parentCx, (float)midY),
                ((float)cx, (float)midY),
                ((float)cx, (float)endY)
            ];
        }
        else
        {
            var dir = Math.Sign(cx - parentCx);
            var startX = parentCx + dir * node.ParentHalfW;
            var endX = dir > 0 ? node.X : node.X + node.W;
            var midX = (startX + endX) / 2;
            points =
            [
                ((float)startX, (float)parentCy),
                ((float)midX, (float)parentCy),
                ((float)midX, (float)cy),
                ((float)endX, (float)cy)
            ];
        }

        points = points.Select(point => (Round(point.X), Round(point.Y))).ToList();
        if (Math.Abs(points[1].X - points[2].X) < 0.01f && Math.Abs(points[1].Y - points[2].Y) < 0.01f)
            points = [points[0], points[3]];

        using var pathBuilder = PathBuilder.Create();
        AppendRoundedOrthogonalPath(pathBuilder, points, radius);
        using var path = pathBuilder.Detach();
        var paint = Paint.Shared(Stroke(family), PaintStyle.Stroke,
            (float)(PixDesignSystem.Spec.EdgeWidth + 0.25));
        paint.IsAntialias = true;
        paint.StrokeCap = StrokeCap.Round;
        paint.StrokeJoin = StrokeJoin.Round;
        canvas.DrawPath(path, paint);
    }

    private static float Round(float value) => (float)Math.Round(value, 2);

    private static void AppendRoundedOrthogonalPath(IPathBuilder path, List<(float X, float Y)> points, float radius)
    {
        path.MoveTo(points[0].X, points[0].Y);
        for (var i = 1; i < points.Count - 1; i++)
        {
            var previous = points[i - 1];
            var current = points[i];
            var next = points[i + 1];
            var inDx = Math.Sign(current.X - previous.X);
            var inDy = Math.Sign(current.Y - previous.Y);
            var outDx = Math.Sign(next.X - current.X);
            var outDy = Math.Sign(next.Y - current.Y);
            if (inDx == outDx && inDy == outDy)
                continue;

            var inLength = Math.Abs(current.X - previous.X) + Math.Abs(current.Y - previous.Y);
            var outLength = Math.Abs(next.X - current.X) + Math.Abs(next.Y - current.Y);
            var cornerRadius = Math.Min(radius, Math.Min(inLength, outLength) * 0.5f);
            if (cornerRadius < 0.5f)
            {
                path.LineTo(current.X, current.Y);
                continue;
            }

            path.LineTo(current.X - inDx * cornerRadius, current.Y - inDy * cornerRadius);
            path.QuadTo(current.X, current.Y, current.X + outDx * cornerRadius, current.Y + outDy * cornerRadius);
        }

        var last = points[^1];
        path.LineTo(last.X, last.Y);
    }

    private static void AppendNode(PositionedMindmapNode node, MindmapFamily family, ICanvas canvas)
    {
        var cx = (float)(node.X + node.W / 2);
        var cy = (float)(node.Y + node.H / 2);
        var strokeWidth = (float)(node.Depth == 0
            ? PixDesignSystem.Spec.OutlineWidth + 0.5
            : PixDesignSystem.Spec.OutlineWidth);
        var fill = Paint.Shared(Fill(family));
        fill.IsAntialias = true;
        var stroke = PixDesignSystem.Spec.OutlineWidth > 0
            ? Paint.Shared(Stroke(family), PaintStyle.Stroke, strokeWidth)
            : null;
        if (stroke is not null)
        {
            stroke.IsAntialias = true;
            stroke.StrokeJoin = StrokeJoin.Round;
        }

        switch (node.Shape)
        {
            case MindmapShape.Circle:
                var radius = (float)(Math.Max(node.W, node.H) / 2);
                canvas.DrawCircle(cx, cy, radius, fill);
                if (stroke is not null)
                    canvas.DrawCircle(cx, cy, radius, stroke);
                break;
            case MindmapShape.Hexagon:
                AppendHexagon(node, fill, stroke, canvas);
                break;
            case MindmapShape.Bang:
                AppendBang(node, fill, stroke, canvas);
                break;
            case MindmapShape.Cloud:
                AppendCloud(node, fill, stroke, canvas);
                break;
            case MindmapShape.Square:
                AppendBox(node, (float)PixDesignSystem.Spec.NodeRadius, fill, stroke, canvas);
                break;
            default:
                AppendBox(node, (float)Math.Min(PixDesignSystem.Spec.NodeRadius + 6, node.H / 2), fill, stroke,
                    canvas);
                break;
        }

        AppendText(node.Label, cx, cy, Role(node.Depth), Weight(node.Depth), PixDesignSystem.FgColor, canvas);
    }

    private static void AppendHexagon(PositionedMindmapNode node, IPaint fill, IPaint? stroke, ICanvas canvas)
    {
        var x = (float)node.X;
        var y = (float)node.Y;
        var w = (float)node.W;
        var h = (float)node.H;
        var inset = h * 0.3f;
        using var pathBuilder = PathBuilder.Create();
        pathBuilder.MoveTo(x + inset, y);
        pathBuilder.LineTo(x + w - inset, y);
        pathBuilder.LineTo(x + w, y + h / 2);
        pathBuilder.LineTo(x + w - inset, y + h);
        pathBuilder.LineTo(x + inset, y + h);
        pathBuilder.LineTo(x, y + h / 2);
        pathBuilder.Close();
        using var path = pathBuilder.Detach();
        canvas.DrawPath(path, fill);
        if (stroke is not null)
            canvas.DrawPath(path, stroke);
    }

    private static void AppendBang(PositionedMindmapNode node, IPaint fill, IPaint? stroke, ICanvas canvas)
    {
        var cx = (float)(node.X + node.W / 2);
        var cy = (float)(node.Y + node.H / 2);
        const int spikes = 14;
        using var pathBuilder = PathBuilder.Create();
        for (var i = 0; i < spikes * 2; i++)
        {
            var angle = Math.PI * i / spikes;
            var scale = i % 2 == 0 ? 1.0 : 0.78;
            var x = cx + (float)(Math.Cos(angle) * node.W / 2 * scale);
            var y = cy + (float)(Math.Sin(angle) * node.H / 2 * scale);
            if (i == 0)
                pathBuilder.MoveTo(x, y);
            else
                pathBuilder.LineTo(x, y);
        }

        pathBuilder.Close();
        using var path = pathBuilder.Detach();
        canvas.DrawPath(path, fill);
        if (stroke is not null)
            canvas.DrawPath(path, stroke);
    }

    private static void AppendCloud(PositionedMindmapNode node, IPaint fill, IPaint? stroke, ICanvas canvas)
    {
        var cx = (float)(node.X + node.W / 2);
        var cy = (float)(node.Y + node.H / 2);
        var rx = (float)(node.W / 2);
        var ry = (float)(node.H / 2);
        const int bumps = 10;
        const double bulge = 1.28;
        using var pathBuilder = PathBuilder.Create();
        for (var i = 0; i < bumps; i++)
        {
            var angle0 = 2 * Math.PI * i / bumps;
            var angle1 = 2 * Math.PI * (i + 1) / bumps;
            var angleMid = (angle0 + angle1) / 2;
            var x0 = cx + (float)(Math.Cos(angle0) * rx * 0.9);
            var y0 = cy + (float)(Math.Sin(angle0) * ry * 0.9);
            var x1 = cx + (float)(Math.Cos(angle1) * rx * 0.9);
            var y1 = cy + (float)(Math.Sin(angle1) * ry * 0.9);
            var qx = cx + (float)(Math.Cos(angleMid) * rx * bulge);
            var qy = cy + (float)(Math.Sin(angleMid) * ry * bulge);
            if (i == 0)
                pathBuilder.MoveTo(x0, y0);
            pathBuilder.QuadTo(qx, qy, x1, y1);
        }

        pathBuilder.Close();
        using var path = pathBuilder.Detach();
        canvas.DrawPath(path, fill);
        if (stroke is not null)
            canvas.DrawPath(path, stroke);
    }

    private static void AppendBox(PositionedMindmapNode node, float radius, IPaint fill, IPaint? stroke,
        ICanvas canvas)
    {
        var rect = Rect.FromLTWH((float)node.X, (float)node.Y, (float)node.W, (float)node.H);
        var rounded = RRect.FromRectAndRadius(rect, radius, radius);
        canvas.DrawRRect(rounded, fill);
        if (stroke is not null)
            canvas.DrawRRect(rounded, stroke);
    }

    private static void AppendText(string text, float x, float y, TypeRole role, int weight, Color color,
        ICanvas canvas)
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
        canvas.DrawParagraph(paragraph, x - paragraph.LongestLine / 2, y - paragraph.Height / 2);
    }
}