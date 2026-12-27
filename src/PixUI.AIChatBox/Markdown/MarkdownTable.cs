using Markdig.Extensions.Tables;
using Markdig.Syntax;

namespace PixUI.AIChatBox;

internal sealed class MarkdownTable : MarkdownBlock
{
    private readonly List<List<MarkdownTableCell?>> _rows = [];
    private List<TableColumnAlign?> _alignments = [];
    private TableLayoutResult _layout;
    private int _headerRowCount;

    internal override float Height => _layout.Height;

    internal override void Build(Block node, float availableWidth)
    {
        DisposeRows();

        var table = (Table)node;
        var columnCount = Math.Max(1, Math.Max(table.ColumnDefinitions.Count,
            table.OfType<TableRow>().Select(row => row.OfType<TableCell>().Count()).DefaultIfEmpty().Max()));

        _alignments = new List<TableColumnAlign?>(columnCount);
        for (var c = 0; c < columnCount; c++)
            _alignments.Add(c < table.ColumnDefinitions.Count ? table.ColumnDefinitions[c].Alignment : null);

        foreach (var rowNode in table.OfType<TableRow>())
        {
            var cells = new List<MarkdownTableCell?>(columnCount);
            var columnIndex = 0;
            foreach (var cellNode in rowNode.OfType<TableCell>())
            {
                if (columnIndex < columnCount)
                    cells.Add(CreateCell(cellNode));
                columnIndex++;
            }

            while (cells.Count < columnCount)
                cells.Add(null);
            _rows.Add(cells);
        }

        _headerRowCount = table.OfType<TableRow>().FirstOrDefault()?.IsHeader == true ? 1 : 0;
        _layout = MarkdownTableLayout.Compute(_rows, _headerRowCount, _alignments, availableWidth);
    }

    internal override void Relayout(float availableWidth)
    {
        if (_rows.Count == 0) return;
        _layout = MarkdownTableLayout.Compute(_rows, _headerRowCount, _alignments, availableWidth);
    }

    internal override void OnPaint(ICanvas canvas, ChatBoxController controller)
    {
        MarkdownTableRender.PaintGrid(canvas, _layout, _headerRowCount);

        for (var r = 0; r < _rows.Count; r++)
        {
            var cells = _rows[r];
            for (var c = 0; c < cells.Count && c < _layout.ColumnCount; c++)
            {
                if (cells[c] is not TableCellContent content) continue;
                var rect = _layout.CellContentRects[r][c];
                canvas.Translate(rect.Left, rect.Top);
                content.PaintCell(canvas, controller);
                canvas.Translate(-rect.Left, -rect.Top);
            }
        }
    }

    internal override void Dispose() => DisposeRows();

    private void DisposeRows()
    {
        foreach (var row in _rows)
        foreach (var cell in row)
            cell?.Dispose();
        _rows.Clear();
    }

    private static MarkdownTableCell? CreateCell(TableCell cellNode)
    {
        if (cellNode.Count == 0) return null;
        if (cellNode[0] is not ParagraphBlock paragraphNode || paragraphNode.Inline?.FirstChild == null)
            return null;
        return new TableCellContent(paragraphNode);
    }

    /// <summary>聊天侧单元格包装：单段落（固有宽取 MaxIntrinsicWidth，避免受测量宽度折行影响）</summary>
    private sealed class TableCellContent(ParagraphBlock paragraphNode) : MarkdownTableCell
    {
        private readonly MarkdownParagraph? _paragraph = BuildParagraph(paragraphNode);

        public override float IntrinsicWidth => _paragraph?.MaxIntrinsicWidth ?? 0;

        public override float Height => _paragraph?.Height ?? 0;

        public override void Layout(float width) => _paragraph?.Relayout(width);

        public override void Dispose() => _paragraph?.Dispose();

        public void PaintCell(ICanvas canvas, ChatBoxController controller) =>
            _paragraph?.OnPaint(canvas, controller);

        private static MarkdownParagraph? BuildParagraph(ParagraphBlock paragraphNode)
        {
            var paragraph = new MarkdownParagraph();
            // 暂定宽构建；Compute 会以测量宽/最终宽重排
            paragraph.Build(paragraphNode, 1f);
            return paragraph;
        }
    }
}