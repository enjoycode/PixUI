using Markdig.Extensions.Tables;
using Markdig.Syntax;

namespace PixUI.Markdown;

/// <summary>
/// 表格结构编辑与右键上下文菜单：以光标所在单元格为锚插入行/列
/// （AST 手术 + 表格块元素重建 + 光标还原，全程走 RunTrackedEdit 可撤销）；
/// 右键命中表格单元格段落时光标定位到点击处并弹出插入菜单
/// </summary>
public sealed partial class MarkdownEditor
{
    private MarkdownTableContextMenu? _tableContextMenu;

    internal bool IsTableContextMenuOpen => _tableContextMenu != null;

    internal MarkdownTableContextMenu? ActiveTableContextMenu => _tableContextMenu;

    /// <summary>在光标所在单元格左侧插入一列</summary>
    public void InsertTableColumnLeft() => InsertTableColumn(before: true);

    /// <summary>在光标所在单元格右侧插入一列</summary>
    public void InsertTableColumnRight() => InsertTableColumn(before: false);

    /// <summary>在光标所在单元格上方插入一行（光标在表头行时按 GFM 语法无效，空操作）</summary>
    public void InsertTableRowAbove() => InsertTableRow(above: true);

    /// <summary>在光标所在单元格下方插入一行</summary>
    public void InsertTableRowBelow() => InsertTableRow(above: false);

    /// <summary>光标所在单元格上方能否插入行（表头行的上方项在菜单中置灰）</summary>
    internal bool CanInsertTableRowAboveAtCaret
    {
        get
        {
            if (!TryResolveActiveCell(out var table, out var rowIndex, out _)) return false;
            return !(rowIndex == 0 && ((Table)table.Block)[rowIndex] is TableRow { IsHeader: true });
        }
    }

    private bool TryResolveActiveCell(
        out MarkdownTableBlockElement table, out int rowIndex, out int columnIndex)
    {
        table = null!;
        rowIndex = -1;
        columnIndex = -1;
        if (SelectionManager.ActiveParagraph is not { } paragraph) return false;
        if (FindDirectOwner(paragraph) is not MarkdownTableBlockElement tableElement) return false;
        if (!tableElement.TryGetCellContext(paragraph, out rowIndex, out columnIndex)) return false;
        table = tableElement;
        return true;
    }

    private void InsertTableColumn(bool before)
    {
        if (!TryResolveActiveCell(out var table, out _, out var activeColumn)) return;

        var anchorParagraphBlock = SelectionManager.ActiveParagraph!.Block;
        var caret = SelectionManager.ActiveParagraph.CaretPosition;
        var insertColumn = before ? activeColumn : activeColumn + 1;

        if (!RunTrackedEdit(() =>
            {
                var astTable = (Table)table.Block;

                // 列定义：新列复制相邻列的对齐与宽度（宽度为正值时整表保持按比例分配列宽）
                var definitions = astTable.ColumnDefinitions;
                var definitionIndex = Math.Min(insertColumn, definitions.Count);
                var definition = new TableColumnDefinition();
                if (definitions.Count > 0)
                {
                    var sourceIndex = Math.Min(definitionIndex, definitions.Count - 1);
                    definition.Alignment = definitions[sourceIndex].Alignment;
                    definition.Width = definitions[sourceIndex].Width;
                }

                definitions.Insert(definitionIndex, definition);

                // 每个行（含表头行）同步插入单元格，保持各行列数一致
                foreach (var row in astTable.OfType<TableRow>())
                {
                    row.Insert(Math.Min(insertColumn, row.Count), CreateEmptyTableCell());
                    for (var column = 0; column < row.Count; column++)
                        if (row[column] is TableCell indexedCell)
                            indexedCell.ColumnIndex = column;
                }

                RebuildTableElementAndRestoreCaret(table, anchorParagraphBlock, caret);
                return true;
            }))
            return;

        if (IsMounted)
            InvalidateTextAndOverlay();
    }

    private void InsertTableRow(bool above)
    {
        if (!TryResolveActiveCell(out var table, out var rowIndex, out _)) return;

        // GFM 语法要求表头为第一行：表头行的上方无效
        if (above && rowIndex == 0 && ((Table)table.Block)[rowIndex] is TableRow { IsHeader: true }) return;

        var anchorParagraphBlock = SelectionManager.ActiveParagraph!.Block;
        var caret = SelectionManager.ActiveParagraph.CaretPosition;
        var insertRow = above ? rowIndex : rowIndex + 1;

        if (!RunTrackedEdit(() =>
            {
                var newRow = new TableRow();
                for (var column = 0; column < table.ColumnCount; column++)
                    newRow.Add(CreateEmptyTableCell());
                ((Table)table.Block).Insert(insertRow, newRow);

                RebuildTableElementAndRestoreCaret(table, anchorParagraphBlock, caret);
                return true;
            }))
            return;

        if (IsMounted)
            InvalidateTextAndOverlay();
    }

    private static TableCell CreateEmptyTableCell()
    {
        var cell = new TableCell();
        cell.Add(new ParagraphBlock { Inline = new Markdig.Syntax.Inlines.ContainerInline() });
        return cell;
    }

    /// <summary>表格 AST 修改后重建表格块元素，并把光标还原到原单元格的段落（以 ParagraphBlock 引用定位）</summary>
    private void RebuildTableElementAndRestoreCaret(
        MarkdownTableBlockElement table, Block anchorParagraphBlock, int caret)
    {
        // 顶层表格重建自身；引用内表格重建顶层属主（子元素随 AST 一一重建）
        if (FindTopLevelElementBySubtree(table.Block) is { } owner &&
            _blocks.IndexOf(owner) is int ownerIndex && ownerIndex >= 0)
            RecreateBlockElementAt(ownerIndex);

        var paragraph = FindParagraphByBlock(anchorParagraphBlock);
        if (paragraph == null)
        {
            SelectionManager.SetActiveParagraph(null);
            return;
        }

        caret = Math.Clamp(caret, 0, paragraph.Text.Length);
        SelectionManager.SetActiveParagraph(paragraph);
        paragraph.SetSelectionRange(caret, caret);
    }

    /// <summary>右键命中表格单元格段落：光标定位到点击处并弹出插入菜单；其余目标不弹菜单</summary>
    private void OnRightPointerDown(PointerEvent e)
    {
        if (HitTestBlock(e.X, e.Y) is not { } hit) return;
        var paragraph = hit.Block as MarkdownParagraphElement ?? hit.Target as MarkdownParagraphElement;
        if (paragraph == null || FindDirectOwner(paragraph) is not MarkdownTableBlockElement) return;

        SelectionManager.BeginSelection(paragraph, hit.X, hit.Y);
        if (Readonly) return; // 只读模式不弹菜单（菜单项均为修改操作）
        ShowTableContextMenu(e.X, e.Y);
    }

    private void ShowTableContextMenu(float x, float y)
    {
        CloseTableContextMenu();
        var overlay = Window?.Overlay;
        if (overlay == null) return;

        _tableContextMenu = new MarkdownTableContextMenu(overlay, FocusNode, this, CloseTableContextMenu);
        var origin = LocalToWindow(x, y);
        _tableContextMenu.ShowAt(Rect.FromLTWH(origin.X, origin.Y, 0, 0));
    }

    private void CloseTableContextMenu()
    {
        if (_tableContextMenu == null) return;
        var menu = _tableContextMenu;
        _tableContextMenu = null;
        menu.Hide();
        menu.Dispose();
    }
}