using Markdig.Extensions.Tables;

namespace PixUI.MarkdownRender;

/// <summary>
/// 表格布局结果（表局部坐标）：列宽/对齐/行几何/单元格矩形。
/// ColumnWidths 为内容列宽（不含 padding）；CellRects 含 padding，CellContentRects 已内缩 CellPadding。
/// </summary>
public readonly struct TableLayoutResult
{
    internal TableLayoutResult(int rowCount, int columnCount, float width, float height,
        IReadOnlyList<float> columnWidths, IReadOnlyList<TableColumnAlign> columnAlignments,
        IReadOnlyList<float> rowTops, IReadOnlyList<float> rowHeights,
        IReadOnlyList<IReadOnlyList<Rect>> cellRects, IReadOnlyList<IReadOnlyList<Rect>> cellContentRects)
    {
        RowCount = rowCount;
        ColumnCount = columnCount;
        Width = width;
        Height = height;
        ColumnWidths = columnWidths;
        ColumnAlignments = columnAlignments;
        RowTops = rowTops;
        RowHeights = rowHeights;
        CellRects = cellRects;
        CellContentRects = cellContentRects;
    }

    public int RowCount { get; }
    public int ColumnCount { get; }

    /// <summary>含 padding 总宽；全列可容纳时取自然宽（可小于 availableWidth）</summary>
    public float Width { get; }

    /// <summary>总高度（Σ 行高，含每行上下 padding）</summary>
    public float Height { get; }

    /// <summary>内容列宽（不含 padding）</summary>
    public IReadOnlyList<float> ColumnWidths { get; }

    /// <summary>归一化后逐列对齐（null → Left）</summary>
    public IReadOnlyList<TableColumnAlign> ColumnAlignments { get; }

    /// <summary>行顶（各行按含 padding 的行高堆叠，互不重叠）</summary>
    public IReadOnlyList<float> RowTops { get; }

    public IReadOnlyList<float> RowHeights { get; }

    /// <summary>[行][列] 整格矩形（含 padding）</summary>
    public IReadOnlyList<IReadOnlyList<Rect>> CellRects { get; }

    /// <summary>[行][列] 内容矩形（已扣 CellPadding）</summary>
    public IReadOnlyList<IReadOnlyList<Rect>> CellContentRects { get; }

    public Rect GetCellRect(int row, int col, bool contentOnly = false)
    {
        if (row < 0 || row >= RowCount || col < 0 || col >= ColumnCount) return default;
        return contentOnly ? CellContentRects[row][col] : CellRects[row][col];
    }
}

/// <summary>
/// 表格布局计算：内容自适应列宽（content-fit）+ 逐列对齐。
/// 算法：测量（测量宽 = availableWidth − 2×CellPadding）→ 固有宽 ≤ 均值列固定（加微小松弛消除
/// 浮点临界折行）、余下均分 → 所有列按最终分配宽重排（行高以放置宽为准，与宿主的单元格内容放置一致）
/// → 行高/行顶/单元格矩形。行距 0（行直接相邻，由网格线分隔）。
/// </summary>
public static class MarkdownTableLayout
{
    /// <summary>固定列宽浮点松弛：content-fit 列宽 = 实测最长行宽（LongestLine，float），
    /// 宿主的单元格内容放置会按列宽重排，恰等于文本宽度的排版可能因 float/double 精度临界而折行
    /// （行高与放置几何失配）；0.01 在部分平台/字体下仍不足，取 1px（视觉不可感知，留足舍入余量）</summary>
    public const float FixedColumnWidthSlack = 1f;

    public static TableLayoutResult Compute(
        IReadOnlyList<IReadOnlyList<MarkdownTableCell?>> rows,
        int headerRowCount,
        IReadOnlyList<TableColumnAlign?> alignments,
        float availableWidth)
    {
        var rowCount = rows.Count;
        var columnCount = 0;
        foreach (var row in rows)
            columnCount = Math.Max(columnCount, row.Count);
        columnCount = Math.Max(columnCount, alignments.Count);

        if (rowCount == 0 || columnCount == 0)
            return new TableLayoutResult(Math.Max(0, rowCount), columnCount, 0, 0,
                [], [], [], [], [], []);

        var padding = MarkdownTableRender.CellPadding;
        var measureWidth = Math.Max(1, availableWidth - padding * 2);

        // ① 测量 + ② 列固有宽（缺省单元格按空处理）
        var intrinsic = new float[columnCount];
        for (var r = 0; r < rowCount; r++)
        {
            var row = rows[r];
            for (var c = 0; c < columnCount; c++)
            {
                var cell = c < row.Count ? row[c] : null;
                if (cell == null) continue;
                cell.Layout(measureWidth);
                intrinsic[c] = Math.Max(intrinsic[c], cell.IntrinsicWidth);
            }
        }

        // ③ 分配（content-fit）：固有宽 ≤ 均值的列固定，余下均分剩余宽度
        var widths = new float[columnCount];
        var isFixed = new bool[columnCount];
        var totalWidth = Math.Max(0, availableWidth - padding * 2 * columnCount);
        var average = totalWidth / columnCount;
        var fixedWidth = 0f;
        var fixedCount = 0;
        for (var c = 0; c < columnCount; c++)
        {
            if (intrinsic[c] > average) continue;
            widths[c] = intrinsic[c] > 0 ? intrinsic[c] + FixedColumnWidthSlack : 0;
            isFixed[c] = true;
            fixedWidth += widths[c];
            fixedCount++;
        }

        if (fixedCount < columnCount)
        {
            var share = (totalWidth - fixedWidth) / (columnCount - fixedCount);
            for (var c = 0; c < columnCount; c++)
                if (!isFixed[c])
                    widths[c] = share;
        }

        // ④ 重排：所有列按最终分配宽重布局——行高必须以放置宽为准（与宿主单元格内容放置一致）；
        // 固定列同样重排：测量宽与内容宽的折行数可能不同
        for (var c = 0; c < columnCount; c++)
        {
            for (var r = 0; r < rowCount; r++)
            {
                var cell = c < rows[r].Count ? rows[r][c] : null;
                cell?.Layout(widths[c]);
            }
        }

        // ⑤ 几何：列偏移（含 padding）、行高（max 单元格高）、行顶、单元格/内容矩形
        var columnOffsets = new float[columnCount];
        var x = 0f;
        for (var c = 0; c < columnCount; c++)
        {
            columnOffsets[c] = x;
            x += widths[c] + padding * 2;
        }

        var rowTops = new float[rowCount];
        var rowHeights = new float[rowCount];
        var cellRects = new List<List<Rect>>(rowCount);
        var cellContentRects = new List<List<Rect>>(rowCount);
        var totalHeight = 0f;
        for (var r = 0; r < rowCount; r++)
        {
            rowTops[r] = totalHeight;
            var rowHeight = 0f;
            var row = rows[r];
            for (var c = 0; c < columnCount; c++)
            {
                var cell = c < row.Count ? row[c] : null;
                rowHeight = Math.Max(rowHeight, cell?.Height ?? 0);
            }

            // 行高含上下 padding（与 CellRect/内容矩形口径一致；行距 0）
            rowHeights[r] = rowHeight + padding * 2;

            var rects = new List<Rect>(columnCount);
            var contentRects = new List<Rect>(columnCount);
            for (var c = 0; c < columnCount; c++)
            {
                var rect = Rect.FromLTWH(columnOffsets[c], rowTops[r],
                    widths[c] + padding * 2, rowHeights[r]);
                rects.Add(rect);
                contentRects.Add(Rect.FromLTWH(rect.Left + padding, rect.Top + padding,
                    Math.Max(0, rect.Width - padding * 2), Math.Max(0, rect.Height - padding * 2)));
            }

            cellRects.Add(rects);
            cellContentRects.Add(contentRects);
            totalHeight += rowHeights[r];
        }

        var normalizedAlignments = new TableColumnAlign[columnCount];
        for (var c = 0; c < columnCount; c++)
            normalizedAlignments[c] = c < alignments.Count
                ? alignments[c] ?? TableColumnAlign.Left
                : TableColumnAlign.Left;

        return new TableLayoutResult(rowCount, columnCount, x, totalHeight,
            widths, normalizedAlignments, rowTops, rowHeights, cellRects, cellContentRects);
    }
}