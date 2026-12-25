using System.IO;
using Markdig;
using Markdig.Renderers.Normalize;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace PixUI.Markdown;

/// <summary>
/// 文档同步与序列化：SetMarkdown 全量重建、NormalizeRenderer 序列化（全文/单块/行内）、
/// 块元素增量同步（SyncBlockElements/RecreateBlockElementAt）与代码块回调装配
/// </summary>
public sealed partial class MarkdownEditor
{
    private void SetMarkdown(string markdown)
    {
        ArgumentNullException.ThrowIfNull(markdown);
        _undoStack.ClearAll();
        CloseCodeLanguageMenu();
        CloseTableContextMenu();
        SelectionManager.SetActiveParagraph(null);

        var document = Markdig.Markdown.Parse(markdown, _pipeline);
        var blocks = new List<MarkdownBlockElement>();
        try
        {
            foreach (var block in document)
            {
                var element = MarkdownBlockElementFactory.Create(block);
                InitializeCodeBlock(element);
                blocks.Add(element);
            }

            if (blocks.Count == 0)
            {
                var paragraph = new ParagraphBlock { Inline = new Markdig.Syntax.Inlines.ContainerInline() };
                document.Add(paragraph);
                blocks.Add(MarkdownBlockElementFactory.Create(paragraph));
            }
        }
        catch
        {
            foreach (var block in blocks)
                block.Dispose();
            throw;
        }

        foreach (var block in _blocks)
        {
            block.Dispose();
        }

        _blocks.Clear();
        _blocks.AddRange(blocks);
        InvalidateBlockOwnerCache();
        _activeCodeBlock = null;
        // 整体替换文档时重置滚动偏移（内容高度将在下次布局重算）
        _scrollController.Reset();

        _document = document;
        SelectionManager.SetActiveParagraph(GetAllEditableParagraphs().FirstOrDefault());
        _insertAnchorBlock = SelectionManager.ActiveParagraph == null
            ? _blocks.LastOrDefault()?.Block
            : FindTopLevelBlock(SelectionManager.ActiveParagraph)?.Block;

        if (IsMounted)
        {
            Relayout();
            RepaintSelectionOverlay();
        }
    }

    private string SerializeDocument()
    {
        using var writer = new StringWriter();
        var renderer = new NormalizeRenderer(writer, null);
        _pipeline.Setup(renderer);
        renderer.Render(_document);
        return writer.ToString();
    }

    /// <summary>
    /// 将单个块序列化为规范化 Markdown 文本（复制选区时使用）
    /// </summary>
    internal string SerializeBlock(Block block)
    {
        using var writer = new StringWriter();
        var renderer = new NormalizeRenderer(writer, null);
        _pipeline.Setup(renderer);
        renderer.Render(block);
        return writer.ToString().TrimEnd();
    }

    /// <summary>
    /// 将行内容器序列化为规范化 Markdown 文本（复制部分选区时使用）
    /// </summary>
    internal string SerializeInline(ContainerInline inline)
    {
        return SerializeBlock(new ParagraphBlock { Inline = inline });
    }

    private void OnCodeBlockChanged()
    {
        Relayout();
        Repaint();
        RepaintSelectionOverlay();
    }

    private void InitializeCodeBlock(MarkdownBlockElement element)
    {
        switch (element)
        {
            case MarkdownCodeBlockElement codeBlock:
                codeBlock.InitializeEditor(Controller, OnCodeBlockChanged, _codePreviewRenderer);
                break;
            case MarkdownQuoteBlockElement quote:
                // 引用子元素中的代码块递归初始化（引用是唯一可能嵌套其他块元素的容器）
                foreach (var child in quote.ChildElements)
                    InitializeCodeBlock(child);
                break;
        }
    }

    private void SyncBlockElements()
    {
        var documentBlocks = new HashSet<Block>(_document);
        for (var i = _blocks.Count - 1; i >= 0; i--)
        {
            var element = _blocks[i];
            if (documentBlocks.Contains(element.Block)) continue;
            if (ReferenceEquals(element, _activeCodeBlock))
                _activeCodeBlock = null;
            element.Dispose();
            _blocks.RemoveAt(i);
        }

        var index = 0;
        foreach (var block in _document)
        {
            if (!_blocks.Exists(element => ReferenceEquals(element.Block, block)))
            {
                var element = MarkdownBlockElementFactory.Create(block);
                InitializeCodeBlock(element);
                _blocks.Insert(index, element);
            }

            index++;
        }

        InvalidateBlockOwnerCache();
    }

    private void RecreateBlockElementAt(int index)
    {
        var oldElement = _blocks[index];
        var block = oldElement.Block;
        if (ReferenceEquals(oldElement, _activeCodeBlock))
            _activeCodeBlock = null;
        oldElement.Dispose();
        var element = MarkdownBlockElementFactory.Create(block);
        InitializeCodeBlock(element);
        _blocks[index] = element;
        InvalidateBlockOwnerCache();
    }

    private MarkdownBlockElement? FindTopLevelElementBySubtree(Block block)
    {
        foreach (var element in _blocks)
        {
            if (SubtreeContains(element.Block, block))
                return element;
        }

        return null;
    }

    private static bool SubtreeContains(Block root, Block target)
    {
        if (ReferenceEquals(root, target)) return true;
        if (root is not ContainerBlock container) return false;
        foreach (var child in container)
        {
            if (SubtreeContains(child, target)) return true;
        }

        return false;
    }

    private MarkdownParagraphElement? FindParagraphByBlock(Block paragraphBlock)
    {
        foreach (var element in _blocks)
        {
            foreach (var paragraph in element.GetEditableParagraphs())
            {
                if (ReferenceEquals(paragraph.Block, paragraphBlock))
                    return paragraph;
            }
        }

        return null;
    }

    /// <summary>沿属主链解析段落的最近直接属主元素：顶层元素自身，或经引用子元素下钻后直接拥有该段落的表格/列表/引用容器</summary>
    internal MarkdownBlockElement? FindDirectOwner(MarkdownParagraphElement paragraph)
    {
        var current = FindTopLevelBlock(paragraph);
        if (current == null) return null;

        while (current is MarkdownQuoteBlockElement quote)
        {
            var child = quote.FindOwnerChild(paragraph);
            if (child == null) break; // 段落为该引用的直接子级
            current = child;
        }

        return current;
    }
}