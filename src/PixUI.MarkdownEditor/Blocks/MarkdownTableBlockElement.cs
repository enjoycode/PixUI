using Markdig.Extensions.Tables;
using Markdig.Syntax;

namespace PixUI.Markdown;

internal sealed class MarkdownTableBlockElement : MarkdownBlockElement
{
    private readonly Table _table;
    private readonly List<TableRowLayout> _rows = [];
    private int _columnCount;
    private TableLayoutResult _layout;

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
        _columnCount = Math.Max(1, Math.Max(_table.ColumnDefinitions.Count,
            _rows.Select(row => row.Cells.Count).DefaultIfEmpty().Max()));

        ComputeLayout(availableWidth);
        Width = _layout.Width;

        var aligns = new TextAlign[_layout.ColumnCount];
        for (var c = 0; c < _layout.ColumnCount; c++)
            aligns[c] = ToTextAlign(_layout.ColumnAlignments[c]);

        for (var r = 0; r < _rows.Count; r++)
        {
            var row = _rows[r];
            row.Height = _layout.RowHeights[r];
            for (var c = 0; c < row.Cells.Count && c < _layout.ColumnCount; c++)
            {
                var contentRect = _layout.CellContentRects[r][c];
                var contentHeight = 0f;
                foreach (var paragraph in row.Cells[c].Paragraphs)
                {
                    paragraph.TextAlign = aligns[c];
                    paragraph.Layout(contentRect.Width);
                    paragraph.Left = Left + contentRect.Left;
                    paragraph.Top = Top + contentRect.Top + contentHeight;
                    contentHeight += paragraph.Height + MarkdownTableRender.CellParagraphSpacing;
                }
            }
        }

        Height = _layout.Height;
    }

    private void ComputeLayout(float availableWidth)
    {
        var alignments = new List<TableColumnAlign?>(_columnCount);
        for (var c = 0; c < _columnCount; c++)
            alignments.Add(c < _table.ColumnDefinitions.Count ? _table.ColumnDefinitions[c].Alignment : null);

        var rows = new List<List<MarkdownTableCell?>>(_rows.Count);
        foreach (var row in _rows)
        {
            var cells = new List<MarkdownTableCell?>(_columnCount);
            for (var c = 0; c < _columnCount; c++)
                cells.Add(c < row.Cells.Count ? row.Cells[c].Content : null);
            rows.Add(cells);
        }

        _layout = MarkdownTableLayout.Compute(rows, HeaderRowCount, alignments, availableWidth);
    }

    private int HeaderRowCount => _rows.Count > 0 && _rows[0].IsHeader ? 1 : 0;

    private void EnsureLayout()
    {
        if (_layout.ColumnCount == 0 || _layout.RowCount == 0)
            ComputeLayout(Math.Max(1, Width));
    }

    public override void Paint(ICanvas canvas)
    {
        EnsureLayout();
        MarkdownTableRender.PaintGrid(canvas, _layout, HeaderRowCount);

        foreach (var row in _rows)
        foreach (var cell in row.Cells)
        foreach (var paragraph in cell.Paragraphs)
            PaintParagraph(canvas, paragraph);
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

        EnsureLayout();
        var column = _layout.ColumnCount - 1;
        for (var c = 0; c < _layout.ColumnCount; c++)
        {
            if (x < _layout.CellRects[0][c].Right)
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
        public MarkdownTableCell Content { get; } = new TableCellContent(paragraphs);
    }

    /// <summary>共享布局单元格包装：聚合多段落（单元格内段间距 = MarkdownTableRender.CellParagraphSpacing）；
    /// 固有宽使用段落 MaxIntrinsicWidth，避免视口宽度变化引起折行状态跳变。</summary>
    private sealed class TableCellContent(List<MarkdownParagraphElement> paragraphs) : MarkdownTableCell
    {
        public override float IntrinsicWidth
        {
            get
            {
                var max = 0f;
                foreach (var paragraph in paragraphs)
                    max = Math.Max(max, paragraph.MaxIntrinsicLineWidth);
                return max;
            }
        }

        public override float Height
        {
            get
            {
                var height = 0f;
                for (var i = 0; i < paragraphs.Count; i++)
                    height += paragraphs[i].Height + (i > 0 ? MarkdownTableRender.CellParagraphSpacing : 0);
                return height;
            }
        }

        public override void Layout(float width)
        {
            foreach (var paragraph in paragraphs)
                paragraph.Layout(width);
        }
    }
}