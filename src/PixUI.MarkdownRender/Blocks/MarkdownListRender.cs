using System.Globalization;
using Markdig.Syntax;

namespace PixUI.MarkdownRender;

/// <summary>
/// 列表标记共享绘制：无序圆点 / 有序标号 / 任务复选框（两侧统一为编辑器现画法）。
/// 标号文本由宿主经 BuildOrderedLabel 生成传入；标记字体经 CreateMarkerFont 创建（宿主缓存实例）。
/// 列表布局/命中/编辑仍归宿主元素，本类只提供度量、几何与绘制。
/// </summary>
public static class MarkdownListRender
{
    public const float MarkerWidth = 20;

    /// <summary>标记行顶偏移：按首行高度垂直居中（无首行信息时回退 Theme.FontSize + 6）</summary>
    public static float GetMarkerY(float itemTop, float? firstLineHeight) =>
        itemTop + Math.Max(4, ((firstLineHeight ?? Theme.FontSize + 6) - 10) / 2);

    /// <summary>任务复选框矩形（10×10，位于缩进 + 3 处）</summary>
    public static Rect GetTaskCheckboxRect(float indent, float itemTop, float? firstLineHeight)
    {
        var markerY = GetMarkerY(itemTop, firstLineHeight);
        return Rect.FromLTWH(indent + 3, markerY, 10, 10);
    }

    /// <summary>标记字体（Theme.FontSize；浏览器环境走 DefaultFamilyName，其余 DefaultFallback）</summary>
    public static IFont CreateMarkerFont()
    {
        var typeface = OperatingSystem.IsBrowser()
            ? FontCollection.FindTypeface(FontCollection.DefaultFamilyName, false, false)
            : FontCollection.DefaultFallback('X', null, false, false);
        return typeface!.MakeFont(Theme.FontSize);
    }

    /// <summary>有序列表标号：OrderedStart（解析失败按 1 起）+ 项序号 + 分隔符（OrderedDelimiter，0 → .）</summary>
    public static string BuildOrderedLabel(ListBlock list, int itemIndex)
    {
        var start = 0;
        if (list.OrderedStart != null)
            int.TryParse(list.OrderedStart, NumberStyles.Integer, CultureInfo.InvariantCulture, out start);
        var delimiter = list.OrderedDelimiter == 0 ? '.' : list.OrderedDelimiter;
        return $"{(start == 0 ? 1 : start) + itemIndex}{delimiter}";
    }

    /// <summary>
    /// 绘制单个项的标记：任务复选框（含对勾）/ 有序标号（右对齐于标记槽）/ 无序圆点。
    /// orderedLabel 为 null 表示无序；markerFont 仅有序标号需要（宿主缓存）。
    /// </summary>
    public static void PaintMarker(ICanvas canvas, float indent, float itemTop, float? firstLineHeight,
        string? orderedLabel, bool isTask, bool isChecked, IFont markerFont)
    {
        if (isTask)
        {
            var rect = GetTaskCheckboxRect(indent, itemTop, firstLineHeight);
            canvas.DrawRect(rect, Paint.Shared(MarkdownPalette.ListMarker, PaintStyle.Stroke));
            if (isChecked)
            {
                var paint = Paint.Shared(MarkdownPalette.CheckboxCheckMark, PaintStyle.Stroke, 1.5f);
                canvas.DrawLine(rect.Left + 2, rect.Top + 5, rect.Left + 4, rect.Bottom - 2, paint);
                canvas.DrawLine(rect.Left + 4, rect.Bottom - 2, rect.Right - 1, rect.Top + 2, paint);
            }

            return;
        }

        var markerY = GetMarkerY(itemTop, firstLineHeight);
        if (orderedLabel != null)
        {
            var x = indent + MarkerWidth - 2 - markerFont.MeasureString(orderedLabel).Width;
            canvas.DrawString(orderedLabel, x, markerY + 8, markerFont, Theme.TextColor);
            return;
        }

        canvas.DrawCircle(indent + 8, markerY + 5, 2, Paint.Shared(MarkdownPalette.ListMarker));
    }
}
