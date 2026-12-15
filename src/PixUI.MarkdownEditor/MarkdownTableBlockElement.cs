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

    public MarkdownTableBlockElement(Table table) : base(table)
    {
        _table = table;
        BuildRows();
    }

    public override void Layout(float availableWidth)
    {
        Width = availableWidth;
        _columnCount = Math.Max(1, Math.Max(_table.ColumnDefinitions.Count,
            _rows.Select(row => row.Cells.Count).DefaultIfEmpty().Max()));
        var cellWidth = Math.Max(1, availableWidth / _columnCount);
        var rowTop = 0f;

        foreach (var row in _rows)
        {
            var rowHeight = 24f;
            for (var column = 0; column < row.Cells.Count; column++)
            {
                var cell = row.Cells[column];
                var contentHeight = 0f;
                foreach (var paragraph in cell.Paragraphs)
                {
                    paragraph.Layout(Math.Max(1, cellWidth - CellPadding * 2));
                    paragraph.Left = column * cellWidth + CellPadding;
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
        var cellWidth = Width / _columnCount;
        var borderPaint = global::PixUI.Paint.Shared(new Color(0xFFB8B8B8), PaintStyle.Stroke, BorderWidth);

        var y = 0f;
        foreach (var row in _rows)
        {
            for (var column = 0; column < _columnCount; column++)
            {
                if (row.IsHeader)
                    canvas.DrawRect(Rect.FromLTWH(column * cellWidth, y, cellWidth, row.Height),
                        global::PixUI.Paint.Shared(new Color(0xFFF1F1F1)));

                if (column >= row.Cells.Count) continue;
                foreach (var paragraph in row.Cells[column].Paragraphs)
                {
                    canvas.Save();
                    canvas.Translate(paragraph.Left, paragraph.Top - Top);
                    paragraph.Paint(canvas);
                    canvas.Restore();
                }
            }

            y += row.Height;
        }

        if (Width <= 0 || Height <= 0) return;

        // 内部网格线各绘制一次：以分界坐标为中心线，向两侧各溢出半个线宽落入相邻单元格
        for (var column = 1; column < _columnCount; column++)
        {
            var x = column * cellWidth;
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
        {
            canvas.Save();
            canvas.Translate(paragraph.Left, paragraph.Top - Top);
            paragraph.PaintOverlay(canvas, activeParagraph, hasFocus);
            canvas.Restore();
        }
    }

    internal void PaintBoundaryCaret(ICanvas canvas, bool atTail)
    {
        const float caretWidth = 1.5f;
        var left = atTail ? Math.Max(0, Width - caretWidth) : 0;
        canvas.DrawRect(Rect.FromLTWH(left, 0, caretWidth, Height),
            global::PixUI.Paint.Shared(Colors.Black));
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

        var cellWidth = Width / _columnCount;
        var column = Math.Min(_columnCount - 1, (int)(x / cellWidth));
        var rowTop = 0f;
        foreach (var row in _rows)
        {
            if (y <= rowTop + row.Height && column < row.Cells.Count)
            {
                foreach (var paragraph in row.Cells[column].Paragraphs)
                {
                    var paragraphY = paragraph.Top - Top;
                    var hit = paragraph.HitTest(x - paragraph.Left, y - paragraphY);
                    if (hit.HasValue)
                        return new MarkdownHitTestResult(this, hit.Value.X, hit.Value.Y, paragraph);
                }

                return new MarkdownHitTestResult(this, x, y);
            }

            rowTop += row.Height;
        }

        return new MarkdownHitTestResult(this, x, y);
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