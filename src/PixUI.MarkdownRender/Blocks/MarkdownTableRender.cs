namespace PixUI.MarkdownRender;

/// <summary>
/// 表格共享度量与网格绘制：表头底色 + 外框/内部分隔线（单一路径描边，取代聊天侧旧「每格 DrawRect」双边框）。
/// 不画单元格文本——文本由宿主平移至 CellContentRects 原点绘制。
/// </summary>
public static class MarkdownTableRender
{
    /// <summary>单元格内边距（拍板：编辑器值；聊天侧旧值 2 废弃）</summary>
    public const float CellPadding = 6;

    /// <summary>同一单元格内多段落堆叠间距（编辑器现值；行距为 0）</summary>
    public const float CellParagraphSpacing = 2;

    public const float BorderWidth = 1f;

    /// <summary>绘制表头底色（前 headerRowCount 行）+ 网格线；layout 为空几何时跳过</summary>
    public static void PaintGrid(ICanvas canvas, in TableLayoutResult layout, int headerRowCount)
    {
        if (layout.RowCount == 0 || layout.ColumnCount == 0 || layout.Width <= 0 || layout.Height <= 0)
            return;

        if (headerRowCount > 0)
        {
            var headerPaint = Paint.Shared(MarkdownPalette.TableHeaderBackground);
            var rows = Math.Min(headerRowCount, layout.RowCount);
            for (var r = 0; r < rows; r++)
                canvas.DrawRect(
                    Rect.FromLTWH(0, layout.RowTops[r], layout.Width, layout.RowHeights[r]), headerPaint);
        }

        var borderPaint = Paint.Shared(MarkdownPalette.TableBorder, PaintStyle.Stroke, BorderWidth);

        // 内部竖线：以分界坐标为中心线
        for (var c = 1; c < layout.ColumnCount; c++)
        {
            var x = layout.CellRects[0][c].Left;
            canvas.DrawLine(x, 0, x, layout.Height, borderPaint);
        }

        // 内部横线：行分界
        for (var r = 1; r < layout.RowCount; r++)
        {
            var y = layout.RowTops[r];
            canvas.DrawLine(0, y, layout.Width, y, borderPaint);
        }

        // 外框向内收缩半个线宽，使描边完全位于元素边界之内
        const float half = BorderWidth / 2f;
        canvas.DrawRect(Rect.FromLTWH(half, half, layout.Width - BorderWidth, layout.Height - BorderWidth),
            borderPaint);
    }
}
