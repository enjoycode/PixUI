using Markdig.Extensions.Tables;
using Markdig.Syntax;

namespace PixUI.Markdown;

internal sealed class MarkdownTableBlockElement : MarkdownBlockElement
{
    private const float CellPadding = 6;
    private const float ParagraphSpacing = 2;
    private const float BorderWidth = 1f;
    private readonly Table _table;
    private readonly List<TableRowLayout> _rows = [];
    private int _columnCount;
    // 列几何/对齐：每次 Layout 依据 Table.ColumnDefinitions 重算（相对宽度不足时退化为等宽）
    private float[] _columnWidths = [];
    private float[] _columnOffsets = [];
    private TextAlign[] _columnAligns = [];

    public MarkdownTableBlockElement(Table table) : base(table)
    {
        _table = table;
        BuildRows();
    }

    /// <summary>校验表格单元格子块是否均为段落（管道表格解析产物恒满足；工厂构建前的防御性校验，与列表的占位降级口径一致）</summary>
    internal static bool IsSupported(Table table)
    {
        foreach (var row in table.OfType<TableRow>())
        foreach (var cell in row.OfType<TableCell>())
        foreach (var block in cell)
            if (block is not ParagraphBlock)
                return false;

        return true;
    }

    public override void Layout(float availableWidth)
    {
        Width = availableWidth;
        _columnCount = Math.Max(1, Math.Max(_table.ColumnDefinitions.Count,
            _rows.Select(row => row.Cells.Count).DefaultIfEmpty().Max()));
        ComputeColumns(availableWidth);
        var rowTop = 0f;

        foreach (var row in _rows)
        {
            var rowHeight = 24f;
            for (var column = 0; column < row.Cells.Count; column++)
            {
                var cell = row.Cells[column];
                var innerWidth = Math.Max(1, _columnWidths[column] - CellPadding * 2);
                var align = _columnAligns[column];
                var contentHeight = 0f;
                foreach (var paragraph in cell.Paragraphs)
                {
                    paragraph.TextAlign = align;
                    paragraph.Layout(innerWidth);
                    paragraph.Left = Left + _columnOffsets[column] + CellPadding;
                    paragraph.Top = Top + rowTop + CellPadding + contentHeight;
                    contentHeight += paragraph.Height + ParagraphSpacing;
                }

                if (cell.Paragraphs.Count > 0)
                    contentHeight -= ParagraphSpacing;
                rowHeight = Math.Max(rowHeight, contentHeight + CellPadding * 2);
            }

            row.Height = rowHeight;
            rowTop += row.Height;
        }

        Height = rowTop;
    }

    public override void Paint(ICanvas canvas)
    {
        const float half = BorderWidth / 2f;
        EnsureColumns();
        var borderPaint = global::PixUI.Paint.Shared(MarkdownPalette.TableBorder, PaintStyle.Stroke, BorderWidth);

        var y = 0f;
        foreach (var row in _rows)
        {
            for (var column = 0; column < _columnCount; column++)
            {
                if (row.IsHeader)
                    canvas.DrawRect(Rect.FromLTWH(_columnOffsets[column], y, _columnWidths[column], row.Height),
                        global::PixUI.Paint.Shared(MarkdownPalette.TableHeaderBackground));

                if (column >= row.Cells.Count) continue;
                foreach (var paragraph in row.Cells[column].Paragraphs)
                    PaintParagraph(canvas, paragraph);
            }

            y += row.Height;
        }

        if (Width <= 0 || Height <= 0) return;

        // 内部网格线各绘制一次：以分界坐标为中心线，向两侧各溢出半个线宽落入相邻单元格
        for (var column = 1; column < _columnCount; column++)
        {
            var x = _columnOffsets[column];
            canvas.DrawLine(x, 0, x, Height, borderPaint);
        }

        var rowTop = 0f;
        for (var i = 0; i < _rows.Count - 1; i++)
        {
            rowTop += _rows[i].Height;
            canvas.DrawLine(0, rowTop, Width, rowTop, borderPaint);
        }

        // 外边框向内收缩半个线宽，使描边完全位于元素边界之内
        canvas.DrawRect(Rect.FromLTWH(half, half, Width - BorderWidth, Height - BorderWidth), borderPaint);
    }

    public override IEnumerable<MarkdownParagraphElement> GetEditableParagraphs()
    {
        foreach (var row in _rows)
        foreach (var cell in row.Cells)
        foreach (var paragraph in cell.Paragraphs)
            yield return paragraph;
    }

    public override void PaintOverlay(ICanvas canvas, MarkdownParagraphElement? activeParagraph, bool hasFocus)
    {
        foreach (var paragraph in GetEditableParagraphs())
            PaintParagraphOverlay(canvas, paragraph, activeParagraph, hasFocus);
    }

    internal void PaintBoundaryCaret(ICanvas canvas, bool atTail)
    {
        const float caretWidth = 1.5f;
        var left = atTail ? Math.Max(0, Width - caretWidth) : 0;
        canvas.DrawRect(Rect.FromLTWH(left, 0, caretWidth, Height),
            global::PixUI.Paint.Shared(Colors.Black));
    }

    /// <summary>表格列数（与 Layout 的 _columnCount 同口径：列定义数与各行单元格数的最大值）</summary>
    internal int ColumnCount => Math.Max(1, Math.Max(_table.ColumnDefinitions.Count,
        _rows.Select(row => row.Cells.Count).DefaultIfEmpty().Max()));

    /// <summary>段落 → 本表格内的单元格坐标（行, 列）；段落不属于本表格时返回 false</summary>
    internal bool TryGetCellContext(
        MarkdownParagraphElement paragraph, out int rowIndex, out int columnIndex)
    {
        for (var row = 0; row < _rows.Count; row++)
        {
            var cells = _rows[row].Cells;
            for (var column = 0; column < cells.Count; column++)
            {
                if (!cells[column].Paragraphs.Contains(paragraph)) continue;
                rowIndex = row;
                columnIndex = column;
                return true;
            }
        }

        rowIndex = -1;
        columnIndex = -1;
        return false;
    }

    public override MarkdownHitTestResult? HitTest(float x, float y) =>
        HitTestCellParagraph(x, y);

    public override bool InsertParagraphAfter(
        MarkdownParagraphElement paragraph,
        MarkdownParagraphElement insertedParagraph)
    {
        foreach (var row in _rows)
        foreach (var cell in row.Cells)
        {
            var paragraphIndex = cell.Paragraphs.IndexOf(paragraph);
            if (paragraphIndex < 0) continue;

            var blockIndex = cell.Block.IndexOf(paragraph.Block);
            cell.Block.Insert(blockIndex + 1, insertedParagraph.Block);
            cell.Paragraphs.Insert(paragraphIndex + 1, insertedParagraph);
            return true;
        }

        return false;
    }

    public override MarkdownParagraphElement? MergeParagraphIntoPrevious(MarkdownParagraphElement paragraph)
    {
        foreach (var row in _rows)
        foreach (var cell in row.Cells)
        {
            var paragraphIndex = cell.Paragraphs.IndexOf(paragraph);
            if (paragraphIndex < 0) continue;
            if (paragraphIndex == 0) return null;

            var previous = cell.Paragraphs[paragraphIndex - 1];
            previous.AppendParagraph(paragraph);
            cell.Block.Remove(paragraph.Block);
            cell.Paragraphs.RemoveAt(paragraphIndex);
            return previous;
        }

        return null;
    }

    public override IReadOnlyList<MarkdownParagraphElement>? GetParagraphsInContainer(
        MarkdownParagraphElement paragraph)
    {
        foreach (var row in _rows)
        foreach (var cell in row.Cells)
        {
            if (cell.Paragraphs.Contains(paragraph))
                return cell.Paragraphs;
        }

        return null;
    }

    public override void Dispose()
    {
        foreach (var row in _rows)
        foreach (var cell in row.Cells)
        foreach (var paragraph in cell.Paragraphs)
            paragraph.Dispose();
        _rows.Clear();
    }

    private MarkdownHitTestResult? HitTestCellParagraph(float x, float y)
    {
        if (x < 0 || x > Width || y < 0 || y > Height)
            return null;

        EnsureColumns();
        var column = _columnCount - 1;
        for (var c = 0; c < _columnCount; c++)
        {
            if (x < _columnOffsets[c] + _columnWidths[c])
            {
                column = c;
                break;
            }
        }

        var rowTop = 0f;
        foreach (var row in _rows)
        {
            if (y <= rowTop + row.Height && column < row.Cells.Count)
            {
                foreach (var paragraph in row.Cells[column].Paragraphs)
                {
                    if (HitTestParagraph(paragraph, x, y) is { } hit)
                        return hit;
                }

                return null;
            }

            rowTop += row.Height;
        }

        return null;
    }

    private void BuildRows()
    {
        foreach (var row in _table.OfType<TableRow>())
        {
            var rowLayout = new TableRowLayout(row.IsHeader);
            foreach (var cell in row.OfType<TableCell>())
            {
                var unsupportedBlock = cell.FirstOrDefault(block => block is not ParagraphBlock);
                if (unsupportedBlock != null)
                    throw new NotSupportedException(
                        $"Markdown table cell block type '{unsupportedBlock.GetType().Name}' is not supported.");

                var paragraphs = cell.OfType<ParagraphBlock>().ToList();
                if (paragraphs.Count == 0)
                {
                    var empty = new ParagraphBlock { Inline = new Markdig.Syntax.Inlines.ContainerInline() };
                    cell.Add(empty);
                    paragraphs.Add(empty);
                }

                rowLayout.Cells.Add(new TableCellLayout(cell,
                    paragraphs.Select(paragraph => new MarkdownParagraphElement(paragraph)).ToList()));
            }

            _rows.Add(rowLayout);
        }
    }

    private void EnsureColumns()
    {
        if (_columnWidths.Length != _columnCount)
            ComputeColumns(Math.Max(1, Width));
    }

    private void ComputeColumns(float availableWidth)
    {
        var columns = _columnCount;
        if (_columnWidths.Length != columns)
        {
            _columnWidths = new float[columns];
            _columnOffsets = new float[columns];
            _columnAligns = new TextAlign[columns];
        }

        var definitions = _table.ColumnDefinitions;

        // 仅当每列都给出正的相对宽度（Markdig 表格 AST 显式 Width）时按比例分配列宽，否则等宽
        var proportional = definitions.Count >= columns;
        float total = 0;
        if (proportional)
        {
            for (var c = 0; c < columns; c++)
            {
                if (definitions[c].Width <= 0)
                {
                    proportional = false;
                    break;
                }

                total += definitions[c].Width;
            }
        }

        for (var c = 0; c < columns; c++)
        {
            _columnWidths[c] = proportional
                ? availableWidth * definitions[c].Width / total
                : availableWidth / columns;
            _columnAligns[c] = c < definitions.Count
                ? ToTextAlign(definitions[c].Alignment)
                : TextAlign.Left;
        }

        // 尾列吸收累计误差，保证网格线右缘与表宽一致
        var x = 0f;
        for (var c = 0; c < columns; c++)
        {
            _columnOffsets[c] = x;
            x += _columnWidths[c];
        }

        if (columns > 0)
            _columnWidths[columns - 1] = Math.Max(1, availableWidth - _columnOffsets[columns - 1]);
    }

    private static TextAlign ToTextAlign(TableColumnAlign? align) => align switch
    {
        TableColumnAlign.Center => TextAlign.Center,
        TableColumnAlign.Right => TextAlign.Right,
        _ => TextAlign.Left,
    };

    private sealed class TableRowLayout(bool isHeader)
    {
        public bool IsHeader { get; } = isHeader;
        public List<TableCellLayout> Cells { get; } = [];
        public float Height { get; set; }
    }

    private sealed class TableCellLayout(TableCell block, List<MarkdownParagraphElement> paragraphs)
    {
        public TableCell Block { get; } = block;
        public List<MarkdownParagraphElement> Paragraphs { get; } = paragraphs;
    }
}