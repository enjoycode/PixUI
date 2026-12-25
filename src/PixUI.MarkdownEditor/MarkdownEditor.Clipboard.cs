using Markdig;
using Markdig.Syntax;

namespace PixUI.Markdown;

/// <summary>
/// 剪贴板：复制/剪切/粘贴（异步读写统一走 MarkdownClipboard），粘贴按内容分档（内联合并 / 顶层插入）
/// </summary>
public sealed partial class MarkdownEditor
{
    private void CopyCodeBlock(string code) => MarkdownClipboard.WriteText(Window, code);

    private void CopyToClipboard(string text) => MarkdownClipboard.WriteText(Window, text);

    private void CopySelection()
    {
        var markdown = SelectionManager.GetSelectedMarkdown();
        if (markdown.Length == 0) return;
        CopyToClipboard(markdown);
    }

    private void CutSelection()
    {
        var markdown = SelectionManager.GetSelectedMarkdown();
        if (markdown.Length == 0) return;

        CopyToClipboard(markdown);
        if (!RunTrackedEdit(() => SelectionManager.DeleteSelection())) return;
        InvalidateTextAndOverlay();
    }

    private void PasteFromClipboard()
    {
        // 读回异步：await 后经所属窗口的应用回UI线程并重校验编辑器仍挂载，避免写回已销毁/失焦状态
        MarkdownClipboard.ReadTextThen(
            Window,
            () => IsMounted,
            text =>
            {
                if (!RunTrackedEdit(() => PasteText(text))) return;
                InvalidateTextAndOverlay();
            });
    }

    private bool PasteText(string text)
    {
        var parsedDocument = Markdig.Markdown.Parse(text, _pipeline);
        if (parsedDocument.Count == 0) return false;

        var isSingleParagraph = parsedDocument.Count == 1 && parsedDocument[0] is ParagraphBlock;
        if (isSingleParagraph && SelectionManager.ActiveTableBoundary == null &&
            !SelectionManager.HasCrossBlockSelection &&
            SelectionManager.ActiveParagraph != null &&
            TryPasteInlineAtCaret((ParagraphBlock)parsedDocument[0]))
            return true;

        return PasteBlocksAsTopLevel(parsedDocument);
    }

    private bool TryPasteInlineAtCaret(ParagraphBlock paragraphBlock)
    {
        return SelectionManager.ActiveParagraph?.InsertParsedInlines(paragraphBlock) == true;
    }

    private bool PasteBlocksAsTopLevel(MarkdownDocument parsedDocument)
    {
        var parsedBlocks = parsedDocument.ToArray();
        var elements = new List<MarkdownBlockElement>(parsedBlocks.Length);
        try
        {
            foreach (var block in parsedBlocks)
            {
                var element = MarkdownBlockElementFactory.Create(block);
                if (element is MarkdownUnsupportedBlockElement)
                {
                    // 含未支持块（如 HTML 块、含不支持子块的引用块）时整体为空操作，维持粘贴分档规格
                    element.Dispose();
                    foreach (var created in elements)
                        created.Dispose();
                    return false;
                }

                InitializeCodeBlock(element);
                elements.Add(element);
            }
        }
        catch (NotSupportedException)
        {
            foreach (var element in elements)
                element.Dispose();
            return false;
        }

        SelectionManager.DeleteSelection();
        if (SelectionManager.HasCrossBlockSelection)
        {
            foreach (var element in elements)
                element.Dispose();
            return false;
        }

        var insertIndex = ComputePasteInsertIndex();
        for (var i = 0; i < parsedBlocks.Length; i++)
        {
            parsedDocument.Remove(parsedBlocks[i]);
            InsertBlock(parsedBlocks[i], elements[i], insertIndex + i);
        }

        FocusPastedResult(elements[^1]);
        return true;
    }

    private int ComputePasteInsertIndex()
    {
        if (SelectionManager.ActiveTableBoundary is { } boundaryTable)
        {
            var tableIndex = IndexOfBlock(boundaryTable);
            if (tableIndex < 0)
                throw new InvalidOperationException("The table is not part of the Markdown document.");
            return SelectionManager.IsTableTailBoundary ? tableIndex + 1 : tableIndex;
        }

        var activeParagraph = SelectionManager.ActiveParagraph;
        if (activeParagraph == null)
            return GetInsertIndex();

        var topLevelBlock = FindTopLevelBlock(activeParagraph);
        if (topLevelBlock == null)
            return GetInsertIndex();

        var elementIndex = IndexOfBlock(topLevelBlock);
        if (elementIndex < 0)
            throw new InvalidOperationException("The active block is not part of the Markdown editor.");

        // 表格单元格/列表项内的段落：插在所属顶层块之后，不破坏容器结构
        if (!ReferenceEquals(topLevelBlock, activeParagraph))
            return elementIndex + 1;

        // 顶层段落/标题：光标在开头插在前面、在结尾插在后面，否则在光标处拆分后插在两段之间
        if (activeParagraph.IsCaretAtStart)
            return elementIndex;
        if (activeParagraph.CaretPosition == activeParagraph.Text.Length &&
            activeParagraph.SelectionStart == activeParagraph.SelectionEnd)
            return elementIndex + 1;

        var documentIndex = _document.IndexOf(activeParagraph.Block);
        if (documentIndex < 0)
            throw new InvalidOperationException("The active paragraph is not part of the Markdown document.");

        var insertedParagraph = CreateEmptyParagraphElement();
        _document.Insert(documentIndex + 1, insertedParagraph.Block);
        _blocks.Insert(elementIndex + 1, insertedParagraph);
        InvalidateBlockOwnerCache();
        activeParagraph.SplitAtCaretInto(insertedParagraph);
        _insertAnchorBlock = insertedParagraph.Block;
        SelectionManager.SetActiveParagraph(insertedParagraph);
        return elementIndex + 1;
    }

    private void FocusPastedResult(MarkdownBlockElement lastElement)
    {
        if (lastElement is MarkdownParagraphElement paragraph)
        {
            SelectionManager.SetActiveParagraph(paragraph);
            paragraph.MoveCaretToParagraphEdge(true);
            return;
        }

        SelectionManager.SetActiveParagraph(null);
    }
}
