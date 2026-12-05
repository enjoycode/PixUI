using Mermaider.Models;
using Mermaider.Rendering;
using Mermaider.Text;

namespace PixUI.Mermaid;

internal static class PixSequenceRenderer
{
    private const float DestroySize = 6;
    private const float LabelLift = 14;
    internal const float GlyphWidth = 22;
    private const float FrameTabHeight = 22;
    private const float StripHeight = 28;
    private const float SelfLoopWidth = 30;
    private const float SelfLoopHeight = 20;
    private const float SelfLabelPadding = 8;

    private static readonly Color[] FamilyColors = CategoricalPalette.Colors.Select(Color.Parse).ToArray();
    private static readonly Color NeutralColor = Mix(PixDesignSystem.FgColor, PixDesignSystem.BgColor, 0.5);
    private static readonly Color SoftLineColor = Mix(PixDesignSystem.FgColor, PixDesignSystem.BgColor, 0.14);
    private static readonly Color StrongLineColor = Mix(PixDesignSystem.FgColor, PixDesignSystem.BgColor, 0.68);
    private static readonly IPathEffect? LifelineDash = PathEffect.CreateDash([4f, 4f], 10);
    private static readonly SequenceFamily AccentFamily = new(PixDesignSystem.AccentColor);

    private static readonly Dictionary<string, Color> NamedColors = new(StringComparer.OrdinalIgnoreCase)
    {
        ["aliceblue"] = 0xFFF0F8FF,
        ["black"] = Colors.Black,
        ["blue"] = Colors.Blue,
        ["brown"] = Colors.Brown,
        ["aqua"] = Colors.Cyan,
        ["darkgray"] = Colors.DarkGray,
        ["gray"] = Colors.Gray,
        ["green"] = Colors.Green,
        ["lightblue"] = 0xFFADD8E6,
        ["lightgray"] = Colors.LightGray,
        ["lightgreen"] = 0xFF90EE90,
        ["magenta"] = Colors.Magenta,
        ["navy"] = 0xFF000080,
        ["orange"] = Colors.Orange,
        ["pink"] = 0xFFFFC0CB,
        ["purple"] = Colors.Purple,
        ["red"] = Colors.Red,
        ["silver"] = Colors.Silver,
        ["white"] = Colors.White,
        ["yellow"] = Colors.Yellow,
    };

    public static IPicture Render(PositionedSequenceDiagram diagram)
    {
        using var picRecorder = PictureRecorder.Create();
        using var canvas = picRecorder.BeginRecording(Rect.FromLTWH(0, 0, (float)diagram.Width, (float)diagram.Height));

        var (actorFamilies, boxFamilies, actorClusterCount) = BuildFamilies(diagram);

        for (var i = 0; i < diagram.Boxes.Count; i++)
            AppendBox(diagram.Boxes[i], boxFamilies[i], canvas);

        foreach (var i in Enumerable.Range(0, diagram.Blocks.Count)
                     .OrderByDescending(i => diagram.Blocks[i].Width * diagram.Blocks[i].Height))
            AppendBlock(diagram.Blocks[i], Family(actorClusterCount + i), canvas);

        foreach (var lifeline in diagram.Lifelines)
            AppendLifeline(lifeline, canvas);

        foreach (var activation in diagram.Activations)
            AppendActivation(activation, canvas);

        foreach (var message in diagram.Messages)
            AppendMessage(message, diagram.DestroyMarkers, canvas);

        foreach (var note in diagram.Notes)
            AppendNote(note, canvas);

        for (var i = 0; i < diagram.Actors.Count; i++)
            AppendActor(diagram.Actors[i], actorFamilies[i], canvas);

        if (diagram.Actors.Count > 0)
        {
            var actorHeight = diagram.Actors[0].Height;
            var bottomActorY = diagram.Height - actorHeight - 30;
            for (var i = 0; i < diagram.Actors.Count; i++)
            {
                var actor = diagram.Actors[i];
                // A destroyed participant ends at its cross; mermaid draws no closing box for it.
                if (diagram.DestroyMarkers.Any(dm => Math.Abs(dm.X - actor.X) < 0.5))
                    continue;
                AppendActor(actor with { Y = bottomActorY }, actorFamilies[i], canvas);
            }
        }

        foreach (var marker in diagram.DestroyMarkers)
            AppendDestroyMarker(marker, canvas);

        return picRecorder.EndRecording();
    }

    private static (List<SequenceFamily> Actors, List<SequenceFamily> Boxes, int ClusterCount) BuildFamilies(
        PositionedSequenceDiagram diagram)
    {
        var assigner = new ClusterAssigner(diagram.Actors.Select(actor => actor.Id));
        foreach (var message in diagram.Messages)
            assigner.Union(message.From, message.To);

        static bool Inside(PositionedSequenceActor actor, PositionedSequenceBox box) =>
            actor.X + (actor.Width / 2) >= box.X &&
            actor.X + (actor.Width / 2) <= box.X + box.Width &&
            actor.Y + (actor.Height / 2) >= box.Y &&
            actor.Y + (actor.Height / 2) <= box.Y + box.Height;

        foreach (var box in diagram.Boxes)
        {
            string? anchor = null;
            foreach (var actor in diagram.Actors)
            {
                if (!Inside(actor, box))
                    continue;
                if (anchor is null)
                    anchor = actor.Id;
                else
                    assigner.Union(anchor, actor.Id);
            }
        }

        var clusters = assigner.Number(diagram.Actors.Select(actor => actor.Id));
        var actors = new List<SequenceFamily>(diagram.Actors.Count);
        foreach (var actor in diagram.Actors)
            actors.Add(clusters.TryGetValue(actor.Id, out var cluster)
                ? Family(cluster)
                : new SequenceFamily(NeutralColor));

        var boxes = new List<SequenceFamily>(diagram.Boxes.Count);
        var ordinal = 0;
        var last = -1;
        foreach (var box in diagram.Boxes)
        {
            var held = diagram.Actors
                .Where(actor => Inside(actor, box))
                .Select(actor => clusters[actor.Id])
                .ToHashSet();
            var color = ordinal++;
            for (var guard = 0; (held.Contains(color) || color == last) && guard < 32; guard++)
                color++;

            boxes.Add(TryParseColor(box.Color, out var boxColor)
                ? new SequenceFamily(boxColor)
                : Family(color));
            last = color;
        }

        return (actors, boxes, clusters.Values.Distinct().Count());
    }

    private static SequenceFamily Family(int slot) =>
        new(FamilyColors[((slot % FamilyColors.Length) + FamilyColors.Length) % FamilyColors.Length]);

    private static Color Mix(Color target, Color source, double amount) =>
        Color.Lerp(target, source, amount) ?? target;

    private static bool TryParseColor(string? value, out Color color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(value))
            return false;

        var text = value.Trim();
        if (Color.TryParse(text, out color))
            return true;
        if (NamedColors.TryGetValue(text, out color))
            return true;
        return TryParseRgb(text, out color);
    }

    private static bool TryParseRgb(string text, out Color color)
    {
        color = default;
        if (!text.StartsWith("rgb", StringComparison.OrdinalIgnoreCase) ||
            !text.EndsWith(")", StringComparison.Ordinal))
            return false;

        var open = text.IndexOf('(', StringComparison.Ordinal);
        var close = text.LastIndexOf(')');
        if (open < 0 || close <= open)
            return false;

        var parts = text[(open + 1)..close]
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length is < 3 or > 4)
            return false;

        var values = new byte[3];
        for (var i = 0; i < values.Length; i++)
        {
            if (!byte.TryParse(parts[i], out values[i]))
                return false;
        }

        color = new Color(values[0], values[1], values[2]);
        return true;
    }

    private static void AppendBox(PositionedSequenceBox box, SequenceFamily family, ICanvas canvas)
    {
        var x = (float)box.X;
        var y = (float)box.Y;
        var width = (float)box.Width;
        var height = (float)box.Height;
        var radius = (float)PixDesignSystem.Spec.ContainerRadius;
        var rect = RRect.FromRectAndRadius(Rect.FromLTWH(x, y, width, height), radius, radius);

        var fill = Paint.Shared(family.Tint());
        fill.IsAntialias = true;
        canvas.DrawRRect(rect, fill);

        var stroke = Stroke(family.Edge(), (float)Math.Max(1, PixDesignSystem.Spec.OutlineWidth));
        canvas.DrawRRect(rect, stroke);

        if (box.Title.Length == 0)
            return;

        canvas.Save();
        canvas.ClipRect(Rect.FromLTWH(x, y, width, StripHeight));
        var strip = RRect.FromRectAndRadius(Rect.FromLTWH(x, y, width, StripHeight), radius, radius);
        var stripFill = Paint.Shared(family.Band());
        stripFill.IsAntialias = true;
        canvas.DrawRRect(strip, stripFill);
        canvas.Restore();

        canvas.DrawLine(x, y + StripHeight, x + width, y + StripHeight, Stroke(family.Edge()));
        AppendText(box.Title, x + 12, y + StripHeight / 2, TypeRole.Subheading, family.Ink(), canvas,
            TextAnchor.Start);
    }

    private static void AppendBlock(PositionedSequenceBlock block, SequenceFamily family, ICanvas canvas)
    {
        var x = (float)block.X;
        var y = (float)block.Y;
        var width = (float)block.Width;
        var height = (float)block.Height;
        var radius = (float)(PixDesignSystem.Spec.NodeRadius + 2);

        if (block.Type == SequenceBlockType.Rect)
        {
            var fillColor = family.Tint();
            if (TryParseColor(block.Label, out var color))
                fillColor = new SequenceFamily(color).Band();

            var rect = RRect.FromRectAndRadius(Rect.FromLTWH(x, y, width, height), radius, radius);
            var fill = Paint.Shared(fillColor);
            fill.IsAntialias = true;
            canvas.DrawRRect(rect, fill);
            return;
        }

        var body = RRect.FromRectAndRadius(Rect.FromLTWH(x, y, width, height), radius, radius);
        var bodyFill = Paint.Shared(family.Tint());
        bodyFill.IsAntialias = true;
        canvas.DrawRRect(body, bodyFill);
        canvas.DrawRRect(body, Stroke(family.Edge()));

        var keyword = block.Type.ToString().ToLowerInvariant();
        var tabWidth = (float)(TextMetrics.MeasureTextWidth(keyword, DesignSystem.Px(TypeRole.Tag), 600) + 20);
        var midY = y + FrameTabHeight / 2;
        var tabRadius = (float)Math.Min(PixDesignSystem.Spec.NodeRadius + 2, FrameTabHeight / 2);

        using (var pathBuilder = PathBuilder.Create())
        {
            pathBuilder.MoveTo(x, y + FrameTabHeight);
            pathBuilder.LineTo(x, y + tabRadius);
            pathBuilder.QuadTo(x, y, x + tabRadius, y);
            pathBuilder.LineTo(x + tabWidth, y);
            pathBuilder.LineTo(x + tabWidth, y + FrameTabHeight);
            pathBuilder.Close();
            using var path = pathBuilder.Detach();
            var tabFill = Paint.Shared(family.Band());
            tabFill.IsAntialias = true;
            canvas.DrawPath(path, tabFill);
            canvas.DrawPath(path, Stroke(family.Edge()));
        }

        AppendText(keyword, x + tabWidth / 2, midY, TypeRole.Tag, family.Ink(), canvas);
        if (block.Label.Length > 0)
        {
            var conditionWidth = TextMetrics.MeasureTextWidth(block.Label, DesignSystem.Px(TypeRole.Subheading), 600);
            var conditionX = Math.Max(x + width / 2, x + tabWidth + 10 + conditionWidth / 2);
            AppendText(block.Label, (float)conditionX, midY, TypeRole.Subheading, family.Ink(), canvas);
        }

        foreach (var divider in block.Dividers)
        {
            var dividerY = (float)divider.Y;
            var dividerStroke = Stroke(family.Edge());
            dividerStroke.PathEffect = PixDesignSystem.DashArray;
            canvas.DrawLine(x, dividerY, x + width, dividerY, dividerStroke);
            if (divider.Label.Length > 0)
                AppendText(divider.Label, x + width / 2, dividerY + 14, TypeRole.Subheading, family.Ink(), canvas);
        }
    }

    private static void AppendActivation(Activation activation, ICanvas canvas)
    {
        var radius = (float)Math.Min(3, PixDesignSystem.Spec.NodeRadius);
        var rect = RRect.FromRectAndRadius(
            Rect.FromLTWH((float)activation.X, (float)activation.TopY, (float)activation.Width,
                (float)(activation.BottomY - activation.TopY)), radius, radius);
        var fill = Paint.Shared(AccentFamily.Top());
        fill.IsAntialias = true;
        canvas.DrawRRect(rect, fill);
        canvas.DrawRRect(rect, Stroke(AccentFamily.Stroke()));
    }

    private static void AppendLifeline(Lifeline lifeline, ICanvas canvas)
    {
        var stroke = Stroke(SoftLineColor);
        stroke.PathEffect = LifelineDash;
        canvas.DrawLine((float)lifeline.X, (float)lifeline.TopY, (float)lifeline.X, (float)lifeline.BottomY, stroke);
    }

    private static void AppendMessage(PositionedSequenceMessage msg, IReadOnlyList<PositionedDestroyMarker> destroys,
        ICanvas canvas)
    {
        // A message that destroys its target stops short of the cross instead of piercing it.
        if (!msg.IsSelf && destroys.Any(d => Math.Abs(d.X - msg.X2) < 0.5 && Math.Abs(d.Y - msg.Y) < 0.5))
            msg = msg with { X2 = msg.X2 + (msg.X2 > msg.X1 ? -(DestroySize + 4) : DestroySize + 4) };

        var dashed = msg.LineStyle == SequenceLineStyle.Dashed;
        var shape = msg.ArrowHead == SequenceArrowHead.Filled ? MarkerShape.Arrow : MarkerShape.Open;
        var stroke = Stroke(PixDesignSystem.EdgeColor, (float)PixDesignSystem.Spec.EdgeWidth);
        if (dashed)
            stroke.PathEffect = PixDesignSystem.DashArray;

        var label = msg.Label;
        if (msg.IsSelf)
        {
            using var pathBuilder = PathBuilder.Create();
            pathBuilder.MoveTo((float)msg.X1, (float)msg.Y);
            pathBuilder.LineTo((float)(msg.X1 + SelfLoopWidth), (float)msg.Y);
            pathBuilder.LineTo((float)(msg.X1 + SelfLoopWidth), (float)(msg.Y + SelfLoopHeight));
            pathBuilder.LineTo((float)msg.X2, (float)(msg.Y + SelfLoopHeight));
            using var path = pathBuilder.Detach();
            stroke.StrokeJoin = StrokeJoin.Round;
            canvas.DrawPath(path, stroke);

            var marker = PixDesignSystem.Marker(shape);
            marker.PaintTo(canvas,
                new((float)(msg.X1 + SelfLoopWidth), (float)(msg.Y + SelfLoopHeight)),
                new((float)msg.X2, (float)(msg.Y + SelfLoopHeight)));

            AppendAutoNumberBadge(ref label, (float)msg.X1, (float)msg.Y, canvas);
            if (label.Length > 0)
            {
                var labelWidth = DesignSystem.LabelBoxWidth(TextMetrics
                    .MeasureMultiline(label.AsSpan(), DesignSystem.Px(TypeRole.Caption), 500).Width);
                PixDesignSystem.AppendEdgeLabel(
                    (float)(msg.X1 + SelfLoopWidth + SelfLabelPadding + labelWidth / 2),
                    (float)(msg.Y + SelfLoopHeight / 2), label, canvas);
            }

            return;
        }

        canvas.DrawLine((float)msg.X1, (float)msg.Y, (float)msg.X2, (float)msg.Y, stroke);

        var endMarker = PixDesignSystem.Marker(shape);
        endMarker.PaintTo(canvas, new((float)msg.X1, (float)msg.Y), new((float)msg.X2, (float)msg.Y));
        if (msg.Bidirectional)
            endMarker.PaintTo(canvas, new((float)msg.X2, (float)msg.Y), new((float)msg.X1, (float)msg.Y));

        AppendAutoNumberBadge(ref label, (float)msg.X1, (float)msg.Y, canvas);
        if (label.Length > 0)
            PixDesignSystem.AppendEdgeLabel((float)((msg.X1 + msg.X2) / 2), (float)(msg.Y - LabelLift), label, canvas);
    }

    private static void AppendNote(PositionedSequenceNote note, ICanvas canvas)
    {
        var x = (float)note.X;
        var y = (float)note.Y;
        var width = (float)note.Width;
        var height = (float)note.Height;
        var rect = RRect.FromRectAndRadius(Rect.FromLTWH(x, y, width, height), 4, 4);
        var fill = Paint.Shared(AccentFamily.Tint(1));
        fill.IsAntialias = true;
        canvas.DrawRRect(rect, fill);
        canvas.DrawRRect(rect, Stroke(AccentFamily.Edge(), 1));

        var rail = Paint.Shared(AccentFamily.Base);
        rail.IsAntialias = true;
        canvas.DrawRect(Rect.FromLTWH(x, y, 3, height), rail);
        AppendText(note.Text, x + width / 2 + 1.5f, y + height / 2, TypeRole.Caption, AccentFamily.Ink(), canvas);
    }

    private static void AppendActor(PositionedSequenceActor actor, SequenceFamily family, ICanvas canvas)
    {
        PixDesignSystem.AppendBox((float)(actor.X - actor.Width / 2), (float)actor.Y, (float)actor.Width,
            (float)actor.Height, canvas, family.Flat(), family.Stroke());

        var cy = (float)(actor.Y + actor.Height / 2);
        if (actor.Type != SequenceActorType.Actor)
        {
            AppendText(actor.Label, (float)actor.X, cy, TypeRole.Label, family.Ink(), canvas);
            return;
        }

        // An actor is the same chip with a person glyph in the family ink in front of its name.
        var textWidth = TextMetrics.MeasureMultiline(actor.Label.AsSpan(), DesignSystem.Px(TypeRole.Label),
            PixDesignSystem.Weight(TypeRole.Label)).Width;
        var left = (float)(actor.X - (GlyphWidth + textWidth) / 2);
        PixDesignSystem.AppendGlyph(DesignSystem.Glyph.Person, left + 8, cy, family.Ink(), canvas);
        AppendText(actor.Label, left + GlyphWidth, cy, TypeRole.Label, family.Ink(), canvas, TextAnchor.Start);
    }

    private static void AppendDestroyMarker(PositionedDestroyMarker marker, ICanvas canvas)
    {
        var stroke = Stroke(StrongLineColor, 2);
        stroke.StrokeCap = StrokeCap.Round;
        canvas.DrawLine((float)(marker.X - DestroySize), (float)(marker.Y - DestroySize),
            (float)(marker.X + DestroySize), (float)(marker.Y + DestroySize), stroke);
        canvas.DrawLine((float)(marker.X + DestroySize), (float)(marker.Y - DestroySize),
            (float)(marker.X - DestroySize), (float)(marker.Y + DestroySize), stroke);
    }

    private static void AppendAutoNumberBadge(ref string label, float x, float y, ICanvas canvas)
    {
        var dotIndex = label.IndexOf(". ", StringComparison.Ordinal);
        if (dotIndex is <= 0 or > 4)
            return;

        var number = label[..dotIndex];
        foreach (var character in number)
        {
            if (!char.IsDigit(character))
                return;
        }

        label = label[(dotIndex + 2)..];

        // A round accent marker on the message's start, number knocked out in the page colour.
        const float radius = 9;
        var fill = Paint.Shared(AccentFamily.Base);
        fill.IsAntialias = true;
        canvas.DrawCircle(x, y, radius, fill);
        canvas.DrawCircle(x, y, radius, Stroke(PixDesignSystem.BgColor, 1.5f));
        AppendText(number, x, y, TypeRole.Tag, PixDesignSystem.BgColor, canvas);
    }

    private static IPaint Stroke(Color color, float width = 1.25f)
    {
        var paint = Paint.Shared(color, PaintStyle.Stroke, width);
        paint.IsAntialias = true;
        return paint;
    }

    private static void AppendText(string text, float x, float centerY, TypeRole role, Color color, ICanvas canvas,
        TextAnchor anchor = TextAnchor.Middle)
    {
        using var paragraphStyle = ParagraphStyle.Create();
        using var textStyle = TextStyle.Create();
        textStyle.FontSize = (float)DesignSystem.Px(role);
        textStyle.FontStyle = new FontStyle((FontWeight)PixDesignSystem.Weight(role), FontSlant.Upright);
        textStyle.Color = color;
        using var builder = ParagraphBuilder.Create(paragraphStyle);
        builder.PushStyle(textStyle);
        builder.AddText(text);
        builder.Pop();
        using var paragraph = builder.Build();
        paragraph.Layout(float.MaxValue);

        var drawX = anchor switch
        {
            TextAnchor.Start => x,
            TextAnchor.End => x - paragraph.LongestLine,
            _ => x - paragraph.LongestLine / 2,
        };
        canvas.DrawParagraph(paragraph, drawX, centerY - paragraph.Height / 2);
    }

    private enum TextAnchor
    {
        Start,
        Middle,
        End,
    }

    private sealed record SequenceFamily(Color Base)
    {
        public Color Tint(int depth = 0) => Mix(PixDesignSystem.BgColor, (6 + (3 * depth)) / 100.0);

        public Color Flat() => Mix(PixDesignSystem.BgColor, 0.11);

        public Color Top() => Mix(PixDesignSystem.BgColor, 0.15);

        public Color Band() => Mix(PixDesignSystem.BgColor, 0.22);

        public Color Edge() => Mix(PixDesignSystem.BgColor, 0.42);

        public Color Stroke() => Mix(PixDesignSystem.FgColor, 0.74);

        public Color Ink() => Mix(PixDesignSystem.FgColor, 0.44);

        private Color Mix(Color target, double amount) => Color.Lerp(target, Base, amount) ?? target;
    }
}