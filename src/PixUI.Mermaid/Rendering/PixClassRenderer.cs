using Mermaider.Models;
using Mermaider.Rendering;
using Mermaider.Text;

namespace PixUI.Mermaid;

internal static class PixClassRenderer
{
    private const float LollipopRadius = 8;
    private const float NamespaceHeaderHeight = 28;
    private static readonly IPathEffect? NoteDotArray = PathEffect.CreateDash([1.5f, 4.5f], 0);

    public static IPicture Render(PositionedClassDiagram diagram)
    {
        using var picRecorder = PictureRecorder.Create();
        using var canvas = picRecorder.BeginRecording(Rect.FromLTWH(0, 0, (float)diagram.Width, (float)diagram.Height));

        foreach (var ns in diagram.Namespaces)
            AppendNamespaceBody(ns, canvas);

        foreach (var relationship in diagram.Relationships)
            AppendRelationship(relationship, canvas);

        foreach (var ns in diagram.Namespaces)
            AppendNamespaceHeader(ns, canvas);

        foreach (var cls in diagram.Classes)
            AppendClass(cls, canvas);

        foreach (var relationship in diagram.Relationships)
            AppendRelationshipLabels(relationship, canvas);

        foreach (var note in diagram.Notes)
            AppendNote(note, canvas);

        return picRecorder.EndRecording();
    }

    private static void AppendNamespaceBody(PositionedClassNamespace ns, ICanvas canvas)
    {
        var rect = Rect.FromLTWH((float)ns.X, (float)ns.Y, (float)ns.Width, (float)ns.Height);
        var fill = Paint.Shared(PixDesignSystem.NeutralTint());
        fill.IsAntialias = true;
        canvas.DrawRect(rect, fill);
        var stroke = Paint.Shared(PixDesignSystem.NeutralEdge(), PaintStyle.Stroke, 1);
        stroke.IsAntialias = true;
        canvas.DrawRect(rect, stroke);
    }

    private static void AppendNamespaceHeader(PositionedClassNamespace ns, ICanvas canvas)
    {
        var header = Rect.FromLTWH((float)ns.X, (float)ns.Y, (float)ns.Width, NamespaceHeaderHeight);
        canvas.DrawRect(header, Paint.Shared(PixDesignSystem.NeutralBand()));
        canvas.DrawLine((float)ns.X, (float)(ns.Y + NamespaceHeaderHeight),
            (float)(ns.X + ns.Width), (float)(ns.Y + NamespaceHeaderHeight),
            Paint.Shared(PixDesignSystem.NeutralEdge(), PaintStyle.Stroke, 1));
        PixDesignSystem.AppendText(ns.Name, (float)(ns.X + ns.Width / 2),
            (float)(ns.Y + NamespaceHeaderHeight / 2), TypeRole.Subheading, canvas,
            PixDesignSystem.NeutralInk());
    }

    private static void AppendRelationship(PositionedClassRelationship relationship, ICanvas canvas)
    {
        if (relationship.Points.Count < 2)
            return;

        using var pathBuilder = PathBuilder.Create();
        pathBuilder.MoveTo((float)relationship.Points[0].X, (float)relationship.Points[0].Y);
        for (var i = 1; i < relationship.Points.Count; i++)
            pathBuilder.LineTo((float)relationship.Points[i].X, (float)relationship.Points[i].Y);
        using var path = pathBuilder.Detach();

        var dashed = relationship.Type is ClassRelationType.Dependency or ClassRelationType.Realization;
        var stroke = Paint.Shared(PixDesignSystem.EdgeColor, PaintStyle.Stroke, (float)PixDesignSystem.Spec.EdgeWidth);
        stroke.IsAntialias = true;
        stroke.StrokeJoin = StrokeJoin.Round;
        stroke.PathEffect = dashed ? PixDesignSystem.DashArray : null;
        canvas.DrawPath(path, stroke);

        if (ClassSvgRenderer.MarkerShapeOf(relationship.Type) is not { } markerShape)
            return;

        var marker = PixDesignSystem.Marker(markerShape);
        if (relationship.MarkerAt == ClassMarkerAt.From)
            marker.PaintTo(canvas, ToPoint(relationship.Points[1]), ToPoint(relationship.Points[0]));
        else
            marker.PaintTo(canvas, ToPoint(relationship.Points[^2]), ToPoint(relationship.Points[^1]));
    }

    private static Point ToPoint(Mermaider.Models.Point point) => new((float)point.X, (float)point.Y);

    private static void AppendClass(PositionedClassNode cls, ICanvas canvas)
    {
        if (cls.IsLollipopTarget)
        {
            AppendLollipop(cls, canvas);
            return;
        }

        var x = (float)cls.X;
        var y = (float)cls.Y;
        var width = (float)cls.Width;
        var height = (float)cls.Height;
        var headerHeight = (float)cls.HeaderHeight;
        var rect = Rect.FromLTWH(x, y, width, height);
        var radius = (float)PixDesignSystem.Spec.NodeRadius;
        var frame = RRect.FromRectAndRadius(rect, radius, radius);
        var fill = Paint.Shared(PixDesignSystem.BgColor);
        fill.IsAntialias = true;
        canvas.DrawRRect(frame, fill);

        if (cls.Attributes.Count == 0 && cls.Methods.Count == 0 && headerHeight >= height - 0.5f)
        {
            DrawFrame(rect, radius, canvas);
            AppendClassName(cls, x, y, width, height, canvas);
            return;
        }

        AppendHeaderFill(x, y, width, headerHeight, radius, canvas);
        DrawFrame(rect, radius, canvas);
        var edgePaint = Paint.Shared(PixDesignSystem.NeutralStroke(), PaintStyle.Stroke,
            (float)PixDesignSystem.Spec.OutlineWidth);
        edgePaint.IsAntialias = true;
        canvas.DrawLine(x, y + headerHeight, x + width, y + headerHeight, edgePaint);

        var attrTop = y + headerHeight;
        var methodTop = attrTop + (float)cls.AttrHeight;
        var attrRowHeight = MemberRowHeight(cls.AttrHeight, cls.Attributes.Count);
        var methodRowHeight = MemberRowHeight(cls.MethodHeight, cls.Methods.Count);
        for (var i = 1; i < cls.Attributes.Count; i++)
            AppendRowDivider(x, width, attrTop + i * attrRowHeight, canvas);
        for (var i = 1; i < cls.Methods.Count; i++)
            AppendRowDivider(x, width, methodTop + i * methodRowHeight, canvas);
        if (cls.Attributes.Count > 0 && cls.Methods.Count > 0)
            canvas.DrawLine(x, methodTop, x + width, methodTop, edgePaint);

        AppendClassName(cls, x, y, width, headerHeight, canvas);
        var members = cls.Attributes.Concat(cls.Methods).ToList();
        var (typeWidth, _) = ClassMemberColumns.Measure(members);
        var nameX = x + (float)EntityGrid.NameOffset(typeWidth);
        for (var i = 0; i < cls.Attributes.Count; i++)
            AppendMember(cls.Attributes[i], x + (float)EntityGrid.Pad, nameX,
                x + width - (float)EntityGrid.SignInset, attrTop + (i + 0.5f) * attrRowHeight, canvas);
        for (var i = 0; i < cls.Methods.Count; i++)
            AppendMember(cls.Methods[i], x + (float)EntityGrid.Pad, nameX,
                x + width - (float)EntityGrid.SignInset, methodTop + (i + 0.5f) * methodRowHeight, canvas);
    }

    private static void AppendHeaderFill(float x, float y, float width, float height, float radius, ICanvas canvas)
    {
        using var pathBuilder = PathBuilder.Create();
        pathBuilder.MoveTo(x, y + height);
        pathBuilder.LineTo(x, y + radius);
        pathBuilder.QuadTo(x, y, x + radius, y);
        pathBuilder.LineTo(x + width - radius, y);
        pathBuilder.QuadTo(x + width, y, x + width, y + radius);
        pathBuilder.LineTo(x + width, y + height);
        pathBuilder.Close();
        using var path = pathBuilder.Detach();
        var paint = Paint.Shared(PixDesignSystem.NeutralBand());
        paint.IsAntialias = true;
        canvas.DrawPath(path, paint);
    }

    private static void DrawFrame(Rect rect, float radius, ICanvas canvas)
    {
        var frame = RRect.FromRectAndRadius(rect, radius, radius);
        var stroke = Paint.Shared(PixDesignSystem.NeutralStroke(), PaintStyle.Stroke,
            (float)PixDesignSystem.Spec.OutlineWidth);
        stroke.IsAntialias = true;
        canvas.DrawRRect(frame, stroke);
    }

    private static void AppendClassName(PositionedClassNode cls, float x, float y, float width, float headerHeight,
        ICanvas canvas)
    {
        if (cls.Annotation is { Length: > 0 } annotation)
        {
            PixDesignSystem.AppendText("«" + annotation + "»", x + width / 2, y + headerHeight * 0.32f,
                TypeRole.Tag, canvas, PixDesignSystem.NeutralInk());
            PixDesignSystem.AppendText(cls.Label, x + width / 2, y + headerHeight * 0.66f,
                TypeRole.Heading, canvas);
        }
        else
        {
            PixDesignSystem.AppendText(cls.Label, x + width / 2, y + headerHeight / 2,
                TypeRole.Heading, canvas);
        }
    }

    private static float MemberRowHeight(double sectionHeight, int count) =>
        count == 0 ? 0 : (float)Math.Min(DesignSystem.RowHeight, sectionHeight / count);

    private static void AppendRowDivider(float x, float width, float y, ICanvas canvas)
    {
        var paint = Paint.Shared(PixDesignSystem.LineSoftColor, PaintStyle.Stroke, 0.75f);
        paint.IsAntialias = true;
        canvas.DrawLine(x + 12, y, x + width - 12, y, paint);
    }

    private static void AppendMember(ClassMember member, float typeX, float nameX, float signRight, float y,
        ICanvas canvas)
    {
        if (member.Type is { Length: > 0 })
            AppendAlignedText(member.Type, typeX, y, TypeRole.Meta, PixDesignSystem.TextMutedColor, canvas);

        var visibility = ClassMemberColumns.VisibilitySymbol(member);
        if (visibility.Length > 0)
            AppendAlignedText(visibility, signRight, y, TypeRole.Body, PixDesignSystem.NeutralInk(), canvas,
                alignRight: true);

        AppendAlignedText(ClassMemberColumns.DisplayName(member), nameX, y, TypeRole.Body,
            PixDesignSystem.FgColor, canvas);
    }

    private static void AppendAlignedText(string text, float x, float cy, TypeRole role, Color color,
        ICanvas canvas, bool alignRight = false)
    {
        using var paragraph = TextPainter.BuildParagraph(text, float.MaxValue, (float)DesignSystem.Px(role), color);
        canvas.DrawParagraph(paragraph, alignRight ? x - paragraph.LongestLine : x, cy - paragraph.Height / 2);
    }

    private static void AppendLollipop(PositionedClassNode cls, ICanvas canvas)
    {
        var cx = (float)(cls.X + cls.Width / 2);
        var cy = (float)cls.Y + LollipopRadius;
        var fill = Paint.Shared(PixDesignSystem.BgColor);
        fill.IsAntialias = true;
        canvas.DrawCircle(cx, cy, LollipopRadius, fill);
        var stroke = Paint.Shared(PixDesignSystem.MarkerColor, PaintStyle.Stroke,
            (float)PixDesignSystem.Spec.EdgeWidth);
        stroke.IsAntialias = true;
        canvas.DrawCircle(cx, cy, LollipopRadius, stroke);
        PixDesignSystem.AppendText(cls.Label, cx, cy + LollipopRadius + 14, TypeRole.Label, canvas);
    }

    private static void AppendRelationshipLabels(PositionedClassRelationship relationship, ICanvas canvas)
    {
        if (relationship.Points.Count < 2)
            return;

        if (relationship.Label is { } label)
        {
            var position = relationship.LabelPosition ?? VisualLanguage.PathMidpoint(relationship.Points);
            PixDesignSystem.AppendEdgeLabel((float)position.X, (float)position.Y, label, canvas);
        }

        if (relationship.FromCardinality is { } from)
            AppendCardinality(from, relationship.Points[0], relationship.Points[1], canvas);
        if (relationship.ToCardinality is { } to)
            AppendCardinality(to, relationship.Points[^1], relationship.Points[^2], canvas);
    }

    private static void AppendCardinality(string text, Mermaider.Models.Point end, Mermaider.Models.Point toward,
        ICanvas canvas)
    {
        const double distance = 30;
        var dx = toward.X - end.X;
        var dy = toward.Y - end.Y;
        var length = Math.Sqrt(dx * dx + dy * dy);
        var (ux, uy) = length < 0.01 ? (0.0, 1.0) : (dx / length, dy / length);
        var along = Math.Min(distance, Math.Max(length - 8, 8));
        PixDesignSystem.AppendEdgeLabel((float)(end.X + ux * along), (float)(end.Y + uy * along), text, canvas);
    }

    private static void AppendNote(PositionedGraphNote note, ICanvas canvas)
    {
        if (note.LineFrom is { } from && note.LineTo is { } to)
        {
            var line = Paint.Shared(PixDesignSystem.AccentEdge(), PaintStyle.Stroke, 1.25f);
            line.IsAntialias = true;
            line.PathEffect = NoteDotArray;
            line.StrokeCap = StrokeCap.Round;
            canvas.DrawLine((float)from.X, (float)from.Y, (float)to.X, (float)to.Y, line);
        }

        var rect = Rect.FromLTWH((float)note.X, (float)note.Y, (float)note.Width, (float)note.Height);
        var rounded = RRect.FromRectAndRadius(rect, 4, 4);
        var fill = Paint.Shared(PixDesignSystem.AccentTint(1));
        fill.IsAntialias = true;
        canvas.DrawRRect(rounded, fill);
        var stroke = Paint.Shared(PixDesignSystem.AccentEdge(), PaintStyle.Stroke, 1);
        stroke.IsAntialias = true;
        canvas.DrawRRect(rounded, stroke);
        var rail = Paint.Shared(PixDesignSystem.AccentColor);
        rail.IsAntialias = true;
        canvas.DrawRect(Rect.FromLTWH((float)note.X, (float)note.Y, 3, (float)note.Height), rail);

        using var paragraph = TextPainter.BuildParagraph(note.Text, (float)Math.Max(0, note.Width - 20),
            (float)DesignSystem.Px(TypeRole.Caption), PixDesignSystem.AccentInk());
        canvas.DrawParagraph(paragraph, (float)(note.X + note.Width / 2 + 1.5) - paragraph.LongestLine / 2,
            (float)(note.Y + (note.Height - paragraph.Height) / 2));
    }
}