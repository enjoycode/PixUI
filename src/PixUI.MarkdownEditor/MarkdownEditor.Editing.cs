using Markdig.Parsers;
using Markdig.Syntax;

namespace PixUI.Markdown;

/// <summary>
/// 编辑事务与公共命令：段落拆分/合并、跨块删除、容器内插段、
/// 格式切换/插入块/标题转换等工具栏与快捷键共用的编辑入口
/// </summary>
public sealed partial class MarkdownEditor
{
    private bool InsertParagraphAfterCaret()
    {
        if (SelectionManager.ActiveTableBoundary is { } boundaryTable)
            return InsertParagraphAtTableBoundary(boundaryTable, SelectionManager.IsTableTailBoundary);

        var activeParagraph = SelectionManager.ActiveParagraph;
        if (activeParagraph == null) return false;

        var topLevelBlock = FindTopLevelBlock(activeParagraph);
        if (topLevelBlock == null) return false;

        if (topLevelBlock != activeParagraph &&
            topLevelBlock.IsTrailingEmptyItem(activeParagraph))
            return ExitTrailingEmptyListItem(topLevelBlock, activeParagraph);

        var insertedParagraph = CreateEmptyParagraphElement();
        if (topLevelBlock != activeParagraph)
        {
            if (!topLevelBlock.InsertParagraphAfter(activeParagraph, insertedParagraph))
            {
                insertedParagraph.Dispose();
                return false;
            }

            activeParagraph.SplitAtCaretInto(insertedParagraph);
            _insertAnchorBlock = topLevelBlock.Block;
            SelectionManager.SetActiveParagraph(insertedParagraph);
            return true;
        }

        var documentIndex = _document.IndexOf(activeParagraph.Block);
        if (documentIndex < 0)
        {
            insertedParagraph.Dispose();
            throw new InvalidOperationException("The active paragraph is not part of the Markdown document.");
        }

        var elementIndex = _blocks.IndexOf(activeParagraph);
        if (elementIndex < 0)
        {
            insertedParagraph.Dispose();
            throw new InvalidOperationException("The active paragraph is not part of the Markdown editor.");
        }

        _document.Insert(documentIndex + 1, insertedParagraph.Block);
        _blocks.Insert(elementIndex + 1, insertedParagraph);
        InvalidateBlockOwnerCache();
        activeParagraph.SplitAtCaretInto(insertedParagraph);
        _insertAnchorBlock = insertedParagraph.Block;
        SelectionManager.SetActiveParagraph(insertedParagraph);
        return true;
    }

    private bool ExitTrailingEmptyListItem(
        MarkdownBlockElement listBlock,
        MarkdownParagraphElement activeParagraph)
    {
        var (landingParagraph, listEmptied) = listBlock.RemoveTrailingEmptyItem(activeParagraph);
        if (landingParagraph != null)
        {
            _insertAnchorBlock = listBlock.Block;
            SelectionManager.SetActiveParagraph(landingParagraph);
            activeParagraph.Dispose();
            return true;
        }

        var documentIndex = _document.IndexOf(listBlock.Block);
        if (documentIndex < 0)
            throw new InvalidOperationException("The list block is not part of the Markdown document.");

        var elementIndex = _blocks.IndexOf(listBlock);
        if (elementIndex < 0)
            throw new InvalidOperationException("The list block is not part of the Markdown editor.");

        var insertedParagraph = CreateEmptyParagraphElement();
        if (listEmptied)
        {
            _document.Remove(listBlock.Block);
            _blocks.RemoveAt(elementIndex);
            _blocks.Insert(elementIndex, insertedParagraph);
            _document.Insert(documentIndex, insertedParagraph.Block);
            listBlock.Dispose();
        }
        else
        {
            _blocks.Insert(elementIndex + 1, insertedParagraph);
            _document.Insert(documentIndex + 1, insertedParagraph.Block);
        }

        InvalidateBlockOwnerCache();
        _insertAnchorBlock = insertedParagraph.Block;
        SelectionManager.SetActiveParagraph(insertedParagraph);
        activeParagraph.Dispose();
        return true;
    }

    private bool InsertParagraphInContainerAtCaret()
    {
        var activeParagraph = SelectionManager.ActiveParagraph;
        if (activeParagraph == null) return false;

        var topLevelBlock = FindTopLevelBlock(activeParagraph);
        if (topLevelBlock == null || ReferenceEquals(topLevelBlock, activeParagraph))
            return false;

        var insertedParagraph = CreateEmptyParagraphElement();
        if (!topLevelBlock.InsertParagraphInContainer(activeParagraph, insertedParagraph))
        {
            insertedParagraph.Dispose();
            return false;
        }

        activeParagraph.SplitAtCaretInto(insertedParagraph);
        _insertAnchorBlock = topLevelBlock.Block;
        SelectionManager.SetActiveParagraph(insertedParagraph);
        return true;
    }

    private bool InsertParagraphAtTableBoundary(MarkdownTableBlockElement table, bool after)
    {
        var paragraph = CreateEmptyParagraphElement();

        // 顶层表格：在表格前后插入段落
        if (ReferenceEquals(FindTopLevelElementBySubtree(table.Block)?.Block, table.Block))
        {
            var documentIndex = _document.IndexOf(table.Block);
            if (documentIndex < 0)
                throw new InvalidOperationException("The table is not part of the Markdown document.");

            var blockIndex = _blocks.IndexOf(table);
            if (blockIndex < 0)
                throw new InvalidOperationException("The table is not part of the Markdown editor.");

            var insertIndex = after ? blockIndex + 1 : blockIndex;
            _document.Insert(after ? documentIndex + 1 : documentIndex, paragraph.Block);
            _blocks.Insert(insertIndex, paragraph);
            InvalidateBlockOwnerCache();
            _insertAnchorBlock = paragraph.Block;
            SelectionManager.SetActiveParagraph(paragraph);
            paragraph.CollapseSelectionToEnd();
            return true;
        }

        // 引用内表格：在引用内表格前后插入段落（退出保持在引用内，与尾部空列表项退出语义一致）
        if (FindTopLevelElementBySubtree(table.Block) is MarkdownQuoteBlockElement quote &&
            quote.Block is QuoteBlock quoteAst)
        {
            var quoteIndex = quoteAst.IndexOf(table.Block);
            if (quoteIndex < 0)
            {
                paragraph.Dispose();
                return false;
            }

            quote.InsertParagraphAdjacentTo(table.Block, after, paragraph);
            InvalidateBlockOwnerCache();
            _insertAnchorBlock = quote.Block;
            SelectionManager.SetActiveParagraph(paragraph);
            paragraph.CollapseSelectionToEnd();
            return true;
        }

        paragraph.Dispose();
        return false;
    }

    private static MarkdownParagraphElement CreateEmptyParagraphElement()
    {
        var paragraph = new ParagraphBlock { Inline = new Markdig.Syntax.Inlines.ContainerInline() };
        return (MarkdownParagraphElement)MarkdownBlockElementFactory.Create(paragraph);
    }

    internal bool MergeParagraphIntoPrevious(MarkdownParagraphElement paragraph)
    {
        var topLevelBlock = FindTopLevelBlock(paragraph);
        if (topLevelBlock == null) return false;

        if (topLevelBlock is MarkdownParagraphElement)
        {
            var index = _blocks.IndexOf(topLevelBlock);
            if (index <= 0 || _blocks[index - 1] is not MarkdownParagraphElement previous)
                return false;

            previous.AppendParagraph(paragraph);
            _document.Remove(paragraph.Block);
            _blocks.RemoveAt(index);
            InvalidateBlockOwnerCache();
            _insertAnchorBlock = previous.Block;
            SelectionManager.SetActiveParagraph(previous);
            paragraph.Dispose();
            return true;
        }

        if (topLevelBlock is MarkdownListBlockElement list &&
            list.IsSoleEmptyTopLevelItem(paragraph))
        {
            var index = _blocks.IndexOf(topLevelBlock);
            RemoveTopLevelBlockAt(index);

            var previous = index > 0 ? _blocks[index - 1] : null;
            var landing = previous?.GetEditableParagraphs().LastOrDefault();
            _insertAnchorBlock = previous?.Block;
            SelectionManager.SetActiveParagraph(landing);
            landing?.MoveCaretToParagraphEdge(true);
            return true;
        }

        var mergedParagraph = topLevelBlock.MergeParagraphIntoPrevious(paragraph);
        if (mergedParagraph == null) return false;

        _insertAnchorBlock = topLevelBlock.Block;
        SelectionManager.SetActiveParagraph(mergedParagraph);
        paragraph.Dispose();
        return true;
    }

    internal bool DeleteEmptyParagraphIntoPrevious(MarkdownParagraphElement paragraph)
    {
        var topLevelBlock = FindTopLevelBlock(paragraph);
        if (!ReferenceEquals(topLevelBlock, paragraph)) return false;
        if (paragraph.Text.Length != 0) return false;

        var index = _blocks.IndexOf(paragraph);
        if (index <= 0) return false;
        var previous = _blocks[index - 1];
        if (previous is MarkdownParagraphElement) return false;

        var landing = previous.GetEditableParagraphs().LastOrDefault();
        if (landing == null) return false;

        _document.Remove(paragraph.Block);
        _blocks.RemoveAt(index);
        InvalidateBlockOwnerCache();
        _insertAnchorBlock = previous.Block;
        SelectionManager.SetActiveParagraph(landing);
        landing.MoveCaretToParagraphEdge(true);
        paragraph.Dispose();
        return true;
    }

    internal bool DeleteCrossBlockSelection(MarkdownCrossBlockSelection selection)
    {
        var startParagraph = selection.StartParagraph;
        var endParagraph = selection.EndParagraph;
        MarkdownParagraphElement? activeParagraph;

        if (startParagraph != null && endParagraph != null &&
            !ReferenceEquals(startParagraph, endParagraph))
        {
            startParagraph.DeleteTextRange(selection.StartPosition, startParagraph.Text.Length);

            if (selection.StartBlockIndex == selection.EndBlockIndex)
            {
                endParagraph.DeleteTextRange(0, selection.EndPosition);
                var topLevelBlock = FindTopLevelBlock(startParagraph);
                var paragraphs = topLevelBlock?.GetEditableParagraphs().ToArray() ?? [];
                var startIdx = Array.FindIndex(paragraphs, p => ReferenceEquals(p, startParagraph));
                var endIdx = Array.FindIndex(paragraphs, p => ReferenceEquals(p, endParagraph));
                for (var index = startIdx + 1; index <= endIdx; index++)
                {
                    if (topLevelBlock!.MergeParagraphIntoPrevious(paragraphs[index]) == null)
                        return false;
                }
            }
            else
            {
                endParagraph.DeleteTextRange(0, selection.EndPosition);
                startParagraph.AppendParagraph(endParagraph);
            }

            for (var index = selection.EndBlockIndex; index > selection.StartBlockIndex; index--)
                RemoveTopLevelBlockAt(index);
            activeParagraph = startParagraph;
        }
        else if (startParagraph != null)
        {
            startParagraph.DeleteTextRange(selection.StartPosition, startParagraph.Text.Length);
            RemoveSelectedBlocks(selection.SelectedBlocks);

            var startIndex = _blocks.IndexOf(startParagraph);
            if (startIndex >= 0 && startIndex + 1 < _blocks.Count &&
                _blocks[startIndex + 1] is MarkdownParagraphElement nextParagraph)
            {
                startParagraph.AppendParagraph(nextParagraph);
                RemoveTopLevelBlockAt(startIndex + 1);
            }

            activeParagraph = startParagraph;
        }
        else if (endParagraph != null)
        {
            endParagraph.DeleteTextRange(0, selection.EndPosition);
            RemoveSelectedBlocks(selection.SelectedBlocks);

            var endIndex = _blocks.IndexOf(endParagraph);
            if (endIndex > 0 && _blocks[endIndex - 1] is MarkdownParagraphElement previousParagraph)
            {
                previousParagraph.AppendParagraph(endParagraph);
                RemoveTopLevelBlockAt(endIndex);
                activeParagraph = previousParagraph;
            }
            else
            {
                activeParagraph = endParagraph;
            }
        }
        else
        {
            var insertIndex = Math.Clamp(selection.StartBlockIndex, 0, _blocks.Count);
            RemoveSelectedBlocks(selection.SelectedBlocks);
            insertIndex = Math.Min(insertIndex, _blocks.Count);

            var previousParagraph = insertIndex > 0
                ? _blocks[insertIndex - 1] as MarkdownParagraphElement
                : null;
            var nextParagraph = insertIndex < _blocks.Count
                ? _blocks[insertIndex] as MarkdownParagraphElement
                : null;
            if (previousParagraph != null && nextParagraph != null)
            {
                previousParagraph.AppendParagraph(nextParagraph);
                RemoveTopLevelBlockAt(insertIndex);
                activeParagraph = previousParagraph;
            }
            else if (nextParagraph != null)
            {
                activeParagraph = nextParagraph;
                nextParagraph.MoveCaretToParagraphEdge(false);
            }
            else if (previousParagraph != null)
            {
                activeParagraph = previousParagraph;
                previousParagraph.MoveCaretToParagraphEdge(true);
            }
            else
            {
                activeParagraph = CreateEmptyParagraphElement();
                _document.Insert(insertIndex, activeParagraph.Block);
                _blocks.Insert(insertIndex, activeParagraph);
                InvalidateBlockOwnerCache();
            }
        }

        // 属主重建后嵌套端点段落可能已被替换：经 AST 节点重映射到新元素，避免把已释放的旧元素留作活动段落
        activeParagraph = FindParagraphByBlock(activeParagraph.Block) ?? activeParagraph;
        SelectionManager.CompleteCrossBlockDeletion(activeParagraph);
        _insertAnchorBlock = activeParagraph.Block;
        return true;
    }

    private void RemoveSelectedBlocks(IReadOnlyCollection<MarkdownBlockElement> blocks)
    {
        var rebuiltOwners = new List<MarkdownBlockElement>();
        foreach (var block in blocks)
        {
            var index = _blocks.IndexOf(block);
            if (index >= 0)
            {
                RemoveTopLevelBlockAt(index);
                continue;
            }

            // 嵌套子元素（如引用内分隔线）：从属主 AST 摘除，汇总后统一重建属主
            if (ReferenceEquals(block, _activeCodeBlock)) _activeCodeBlock = null;
            if (FindTopLevelElementBySubtree(block.Block) is MarkdownQuoteBlockElement owner &&
                owner.RemoveChildElement(block) && !rebuiltOwners.Contains(owner))
                rebuiltOwners.Add(owner);
        }

        foreach (var owner in rebuiltOwners)
        {
            var index = _blocks.IndexOf(owner);
            if (index >= 0)
                RecreateBlockElementAt(index);
        }
    }

    private void RemoveTopLevelBlockAt(int index)
    {
        var block = _blocks[index];
        if (ReferenceEquals(block, _activeCodeBlock))
            _activeCodeBlock = null;
        _document.Remove(block.Block);
        _blocks.RemoveAt(index);
        block.Dispose();
        InvalidateBlockOwnerCache();
    }

    public void ToggleBold() => ToggleInlineFormat(paragraph => paragraph.ToggleBold());

    public void ToggleItalic() => ToggleInlineFormat(paragraph => paragraph.ToggleItalic());

    public void ToggleStrikethrough() => ToggleInlineFormat(paragraph => paragraph.ToggleStrikethrough());

    public void InsertTable() => InsertMarkdownBlock(
        """
        | Header 1 | Header 2 |
        | --- | --- |
        | Cell 1 | Cell 2 |
        """);

    public void InsertCodeBlock() => InsertMarkdownBlock(
        """
        ```text

        ```
        """);

    public void InsertTaskList() => InsertMarkdownBlock("- [ ] Task item");

    public void InsertParagraph()
    {
        RunTrackedEdit(() =>
        {
            var paragraph = new ParagraphBlock { Inline = new Markdig.Syntax.Inlines.ContainerInline() };
            var element = (MarkdownParagraphElement)MarkdownBlockElementFactory.Create(paragraph);
            InsertBlock(paragraph, element);
            SelectionManager.SetActiveParagraph(element);
            element.CollapseSelectionToEnd();
            return true;
        });
    }

    /// <summary>
    /// 将当前顶层段落块转换为指定级别的标题块；level 为 null 表示转回普通段落，
    /// 与当前级别相同时不做任何修改；表格单元格与列表项内的块不可转换
    /// </summary>
    public void SetHeading(int? level) => RunTrackedEdit(() => ConvertActiveBlockToHeading(level));

    internal bool CanSetHeadingForActiveParagraph()
    {
        var paragraph = SelectionManager.ActiveParagraph;
        if (paragraph == null) return false;
        var topLevel = FindTopLevelBlock(paragraph);
        if (topLevel == null) return false;

        // 顶层段落可转换；引用的直接子级段落也可转换（列表项内等更深层嵌套不支持）
        return ReferenceEquals(topLevel.Block, paragraph.Block) ||
               FindDirectOwner(paragraph) is MarkdownQuoteBlockElement;
    }

    private bool ConvertActiveBlockToHeading(int? level)
    {
        var paragraph = SelectionManager.ActiveParagraph;
        if (paragraph == null) return false;
        var directOwner = FindDirectOwner(paragraph);
        if (directOwner == null) return false;

        var oldBlock = paragraph.Block;
        var currentLevel = oldBlock is HeadingBlock heading ? heading.Level : 0;
        var targetLevel = level ?? 0;
        if (targetLevel == currentLevel) return false;

        var caret = paragraph.CaretPosition;
        var selectionStart = paragraph.SelectionStart;
        var selectionEnd = paragraph.SelectionEnd;

        var inline = paragraph.BuildInlineTree();
        // 复用源块的 inline parser，运行时新建块（parser 为 null）回退到文档中任一已解析块的 parser
        Block newBlock = targetLevel > 0
            ? new HeadingBlock(oldBlock.Parser ?? FindFirstBlockParser()!) { Level = targetLevel, Inline = inline }
            : new ParagraphBlock { Inline = inline };

        if (ReferenceEquals(directOwner.Block, oldBlock))
        {
            // 顶层段落/标题：文档顶层原位替换
            var index = _blocks.IndexOf(directOwner);
            _document.Insert(index, newBlock);
            _document.Remove(oldBlock);
            SyncBlockElements();
        }
        else if (directOwner is MarkdownQuoteBlockElement quote && quote.Block is QuoteBlock quoteAst &&
                 quoteAst.IndexOf(oldBlock) is var quoteIndex && quoteIndex >= 0)
        {
            // 引用的直接子级：在引用 AST 内替换，随后重建顶层属主元素（子元素随 AST 一一重建）
            quoteAst.Insert(quoteIndex, newBlock);
            quoteAst.Remove(oldBlock);
            if (FindTopLevelElementBySubtree(quoteAst) is { } owner &&
                _blocks.IndexOf(owner) is int ownerIndex && ownerIndex >= 0)
                RecreateBlockElementAt(ownerIndex);
        }
        else
        {
            return false;
        }

        var newParagraph = FindParagraphByBlock(newBlock);
        if (newParagraph != null)
        {
            var textLength = newParagraph.Text.Length;
            caret = Math.Min(caret, textLength);
            selectionStart = Math.Min(selectionStart, textLength);
            selectionEnd = Math.Min(selectionEnd, textLength);
            SelectionManager.SetActiveParagraph(newParagraph);
            newParagraph.SetSelectionRange(selectionStart == selectionEnd ? caret : selectionStart, selectionEnd);
        }
        else
        {
            SelectionManager.SetActiveParagraph(null);
        }

        // 嵌套新块的插入锚点须解析为顶层属主（GetInsertIndex 仅认顶层块）
        _insertAnchorBlock = FindTopLevelElementBySubtree(newBlock)?.Block ?? newBlock;
        if (IsMounted)
        {
            Relayout();
            Repaint();
            RepaintSelectionOverlay();
        }

        return true;
    }

    private BlockParser? FindFirstBlockParser()
    {
        foreach (var block in _document)
        {
            if (block.Parser != null)
                return block.Parser;
        }

        return null;
    }

    private void ToggleInlineFormat(Func<MarkdownParagraphElement, bool> toggle)
    {
        var paragraph = SelectionManager.ActiveParagraph;
        if (paragraph == null) return;
        if (!RunTrackedEdit(() => toggle(paragraph))) return;
        if (SelectionManager.HasSelection)
            InvalidateTextAndOverlay();
        else
            RepaintSelectionOverlay();
    }

    private void InsertMarkdownBlock(string markdown)
    {
        RunTrackedEdit(() =>
        {
            InsertMarkdownBlockCore(markdown);
            return true;
        });
    }

    private void InsertMarkdownBlockCore(string markdown)
    {
        var parsedDocument = Markdig.Markdown.Parse(markdown, _pipeline);
        if (parsedDocument.Count == 0)
            throw new InvalidOperationException("The toolbar Markdown snippet did not produce a block.");

        var parsedBlocks = parsedDocument.ToArray();
        var elements = new List<MarkdownBlockElement>(parsedBlocks.Length);
        try
        {
            foreach (var block in parsedBlocks)
            {
                var element = MarkdownBlockElementFactory.Create(block);
                InitializeCodeBlock(element);
                elements.Add(element);
            }
        }
        catch
        {
            foreach (var element in elements)
                element.Dispose();
            throw;
        }

        var index = GetInsertIndex();
        for (var i = 0; i < parsedBlocks.Length; i++)
        {
            parsedDocument.Remove(parsedBlocks[i]);
            InsertBlock(parsedBlocks[i], elements[i], index);
            index++;
        }
    }

    private void InsertBlock(Block block, MarkdownBlockElement element, int? insertIndex = null)
    {
        var index = insertIndex ?? GetInsertIndex();
        InitializeCodeBlock(element);
        _document.Insert(index, block);
        _blocks.Insert(index, element);
        InvalidateBlockOwnerCache();
        _insertAnchorBlock = block;

        if (IsMounted)
        {
            Relayout();
            Repaint();
            RepaintSelectionOverlay();
        }
    }

    private int GetInsertIndex()
    {
        if (_insertAnchorBlock == null)
            return _blocks.Count;

        var index = _blocks.FindIndex(block => ReferenceEquals(block.Block, _insertAnchorBlock));
        if (index < 0)
            throw new InvalidOperationException("The insertion anchor is not part of the Markdown document.");
        return index + 1;
    }
}
