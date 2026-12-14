using System.IO;
using Markdig;
using Markdig.Renderers.Normalize;
using Markdig.Syntax;

namespace PixUI.Markdown;

public sealed class MarkdownEditor : Widget, IMouseRegion, IFocusable
{
    private const float ParagraphSpacing = 8;
    private readonly MarkdownPipeline _pipeline = new MarkdownPipelineBuilder()
        .UseEmphasisExtras()
        .UsePipeTables()
        .UseTaskLists()
        .Build();
    private readonly List<MarkdownBlockElement> _blocks = [];
    private readonly IReadOnlyList<MarkdownBlockElement> _readOnlyBlocks;
    private readonly MarkdownEditorDecorator _decoration;
    private readonly MarkdownEditorToolbar? _toolbar;
    private MarkdownDocument _document = new();
    private Block? _insertAnchorBlock;

    public MarkdownEditor(string markdown = "", bool showToolbar = false)
    {
        _readOnlyBlocks = _blocks.AsReadOnly();
        _toolbar = showToolbar ? new MarkdownEditorToolbar() : null;
        MouseRegion = new MouseRegion(() =>
            _toolbar?.HitTest(_lastPointerX, _lastPointerY) != null ? Cursors.Hand : Cursors.IBeam);
        MouseRegion.PointerDown += OnPointerDown;
        MouseRegion.PointerMove += OnPointerMove;

        FocusNode = new FocusNode(true);
        FocusNode.FocusChanged += OnFocusChanged;
        FocusNode.TextInput += OnTextInput;
        FocusNode.KeyDown += OnKeyDown;

        _decoration = new MarkdownEditorDecorator(this);
        SelectionManager = new MarkdownSelectionManager(this);
        SetMarkdown(markdown);
    }

    public MouseRegion MouseRegion { get; }
    public FocusNode FocusNode { get; }
    public MarkdownSelectionManager SelectionManager { get; }
    public IReadOnlyList<MarkdownBlockElement> Blocks => _readOnlyBlocks;
    public bool HasToolbar => _toolbar != null;

    public string Markdown
    {
        get => SerializeDocument();
        set => SetMarkdown(value);
    }

    public MarkdownHitTestResult? HitTestBlock(float x, float y)
    {
        for (var i = _blocks.Count - 1; i >= 0; i--)
        {
            var block = _blocks[i];
            var hit = block.HitTest(x, y - block.Top);
            if (hit.HasValue)
                return hit;
        }

        return null;
    }

    protected override void OnLayout(Size maxSize)
    {
        _toolbar?.Layout(maxSize.Width);
        var y = _toolbar?.Height ?? 0;
        for (var i = 0; i < _blocks.Count; i++)
        {
            var block = _blocks[i];
            block.Top = y;
            block.Layout(maxSize.Width);
            y += block.Height;
            if (i < _blocks.Count - 1)
                y += ParagraphSpacing;
        }

        SetLayoutSize(maxSize.Width, Math.Min(maxSize.Height, y));
    }

    public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
    {
        if (W <= 0 || H <= 0 || canvas.IsClipEmpty) return;

        _toolbar?.Paint(canvas, W);
        foreach (var block in _blocks)
        {
            if (block.Top >= H || block.Top + block.Height <= 0) continue;

            canvas.Save();
            canvas.Translate(0, block.Top);
            block.Paint(canvas);
            canvas.Restore();
        }
    }

    internal void PaintOverlay(ICanvas canvas, MarkdownParagraphElement? activeParagraph, bool hasFocus)
    {
        foreach (var block in _blocks)
        {
            canvas.Save();
            canvas.Translate(0, block.Top);
            block.PaintOverlay(canvas, activeParagraph, hasFocus);
            canvas.Restore();
        }
    }

    protected override void DisposeInternal()
    {
        _toolbar?.Dispose();
        SelectionManager.SetActiveParagraph(null);
        SelectionManager.SetFocused(false);
        foreach (var block in _blocks)
            block.Dispose();
        _blocks.Clear();
        base.DisposeInternal();
    }

    protected override void OnMounted()
    {
        Overlay?.Show(_decoration);
        base.OnMounted();
    }

    protected override void OnUnmounted()
    {
        if (_decoration.Parent is Overlay overlay)
            overlay.Remove(_decoration);
        base.OnUnmounted();
    }

    private void SetMarkdown(string markdown)
    {
        ArgumentNullException.ThrowIfNull(markdown);
        SelectionManager.SetActiveParagraph(null);

        var document = Markdig.Markdown.Parse(markdown, _pipeline);
        var blocks = new List<MarkdownBlockElement>();
        try
        {
            foreach (var block in document)
                blocks.Add(MarkdownBlockElementFactory.Create(block));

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
            block.Dispose();
        _blocks.Clear();
        _blocks.AddRange(blocks);
        _document = document;
        SelectionManager.SetActiveParagraph(GetEditableParagraphs().FirstOrDefault());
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

    private void OnPointerDown(PointerEvent e)
    {
        if (e.Buttons != PointerButtons.Left) return;

        _lastPointerX = e.X;
        _lastPointerY = e.Y;
        var toolbarAction = _toolbar?.HitTest(e.X, e.Y);
        if (toolbarAction.HasValue)
        {
            PerformToolbarAction(toolbarAction.Value);
            return;
        }

        var hit = HitTestBlock(e.X, e.Y);
        if (hit is not { } hitResult)
        {
            _insertAnchorBlock = _blocks.LastOrDefault()?.Block;
            return;
        }

        _insertAnchorBlock = hitResult.Block.Block;
        var paragraph = hitResult.Block as MarkdownParagraphElement ??
                        hitResult.Target as MarkdownParagraphElement;
        if (paragraph != null)
        {
            SelectionManager.BeginSelection(paragraph, hitResult.X, hitResult.Y);
        }
        else
        {
            RepaintSelectionOverlay();
        }
    }

    private void OnPointerMove(PointerEvent e)
    {
        _lastPointerX = e.X;
        _lastPointerY = e.Y;
        if (_toolbar is { } toolbar && toolbar.SetHovered(toolbar.HitTest(e.X, e.Y)))
            Repaint();

        if (e.Buttons != PointerButtons.Left || SelectionManager.ActiveParagraph is not { } paragraph) return;

        var localY = Math.Clamp(e.Y - paragraph.Top, 0, paragraph.Height);
        var localX = Math.Clamp(e.X - paragraph.Left, 0, paragraph.Width);
        SelectionManager.UpdateSelection(localX, localY);
    }

    private void OnFocusChanged(FocusChangedEvent e)
    {
        if (e.IsFocused)
        {
            SelectionManager.SetActiveParagraph(
                SelectionManager.ActiveParagraph ?? GetEditableParagraphs().FirstOrDefault());
            e.Window.StartTextInput();
        }
        else
        {
            e.Window.StopTextInput();
        }

        SelectionManager.SetFocused(e.IsFocused);
    }

    private void OnTextInput(string text)
    {
        if (!SelectionManager.InsertText(text)) return;
        InvalidateTextAndOverlay();
    }

    private void OnKeyDown(KeyEvent e)
    {
        if (SelectionManager.ActiveParagraph == null) return;

        switch (e.KeyCode)
        {
            case Keys.Back:
                if (!SelectionManager.DeleteBackward()) return;
                InvalidateTextAndOverlay();
                break;
            case Keys.Delete:
                if (!SelectionManager.DeleteForward()) return;
                InvalidateTextAndOverlay();
                break;
            case Keys.Left:
                if (!SelectionManager.MoveCaret(-1)) return;
                RepaintSelectionOverlay();
                break;
            case Keys.Right:
                if (!SelectionManager.MoveCaret(1)) return;
                RepaintSelectionOverlay();
                break;
            case Keys.Up:
                if (!SelectionManager.MoveCaretVertical(-1)) return;
                RepaintSelectionOverlay();
                break;
            case Keys.Down:
                if (!SelectionManager.MoveCaretVertical(1)) return;
                RepaintSelectionOverlay();
                break;
            case Keys.Home:
                if (!(e.Control || e.KeyData.HasFlag(Keys.Meta)
                        ? SelectionManager.MoveCaretToCellEdge(false)
                        : SelectionManager.MoveCaretToLineEdge(false))) return;
                RepaintSelectionOverlay();
                break;
            case Keys.End:
                if (!(e.Control || e.KeyData.HasFlag(Keys.Meta)
                        ? SelectionManager.MoveCaretToCellEdge(true)
                        : SelectionManager.MoveCaretToLineEdge(true))) return;
                RepaintSelectionOverlay();
                break;
            case Keys.Return:
                if (!InsertParagraphAfterCaret()) return;
                InvalidateTextAndOverlay();
                break;
            default:
                return;
        }

        e.StopPropagate();
    }

    private bool InsertParagraphAfterCaret()
    {
        if (SelectionManager.ActiveTableBoundary is { } boundaryTable)
            return InsertParagraphAtTableBoundary(boundaryTable, SelectionManager.IsTableTailBoundary);

        var activeParagraph = SelectionManager.ActiveParagraph;
        if (activeParagraph == null) return false;

        var topLevelBlock = FindTopLevelBlock(activeParagraph);
        if (topLevelBlock == null) return false;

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
        activeParagraph.SplitAtCaretInto(insertedParagraph);
        _insertAnchorBlock = insertedParagraph.Block;
        SelectionManager.SetActiveParagraph(insertedParagraph);
        return true;
    }

    private bool InsertParagraphAtTableBoundary(MarkdownTableBlockElement table, bool after)
    {
        var documentIndex = _document.IndexOf(table.Block);
        if (documentIndex < 0)
            throw new InvalidOperationException("The table is not part of the Markdown document.");

        var blockIndex = _blocks.IndexOf(table);
        if (blockIndex < 0)
            throw new InvalidOperationException("The table is not part of the Markdown editor.");

        var paragraph = CreateEmptyParagraphElement();
        var insertIndex = after ? blockIndex + 1 : blockIndex;
        _document.Insert(after ? documentIndex + 1 : documentIndex, paragraph.Block);
        _blocks.Insert(insertIndex, paragraph);
        _insertAnchorBlock = paragraph.Block;
        SelectionManager.SetActiveParagraph(paragraph);
        paragraph.CollapseSelectionToEnd();
        return true;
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
            _insertAnchorBlock = previous.Block;
            SelectionManager.SetActiveParagraph(previous);
            paragraph.Dispose();
            return true;
        }

        var mergedParagraph = topLevelBlock.MergeParagraphIntoPrevious(paragraph);
        if (mergedParagraph == null) return false;

        _insertAnchorBlock = topLevelBlock.Block;
        SelectionManager.SetActiveParagraph(mergedParagraph);
        paragraph.Dispose();
        return true;
    }

    private IEnumerable<MarkdownParagraphElement> GetEditableParagraphs() =>
        _blocks.SelectMany(block => block.GetEditableParagraphs());

    internal MarkdownParagraphElement? FindAdjacentEditableParagraph(
        MarkdownParagraphElement paragraph,
        bool previous)
    {
        var paragraphs = GetEditableParagraphs().ToList();
        var index = paragraphs.IndexOf(paragraph);
        var adjacentIndex = index + (previous ? -1 : 1);
        return index >= 0 && adjacentIndex >= 0 && adjacentIndex < paragraphs.Count
            ? paragraphs[adjacentIndex]
            : null;
    }

    internal void PaintTableBoundaryCaret(
        ICanvas canvas,
        MarkdownTableBlockElement table,
        bool atTail)
    {
        canvas.Save();
        canvas.Translate(0, table.Top);
        table.PaintBoundaryCaret(canvas, atTail);
        canvas.Restore();
    }

    internal MarkdownParagraphElement? FindVerticalAdjacentEditableParagraph(
        MarkdownParagraphElement paragraph,
        bool previous,
        float globalX)
    {
        var candidates = GetEditableParagraphs()
            .Where(candidate => !ReferenceEquals(candidate, paragraph) &&
                                (previous
                                    ? candidate.Top + candidate.Height <= paragraph.Top + 1
                                    : candidate.Top >= paragraph.Top + paragraph.Height - 1))
            .Select(candidate => new
            {
                Paragraph = candidate,
                VerticalDistance = previous
                    ? paragraph.Top - (candidate.Top + candidate.Height)
                    : candidate.Top - (paragraph.Top + paragraph.Height),
                HorizontalDistance = globalX < candidate.Left
                    ? candidate.Left - globalX
                    : globalX > candidate.Left + candidate.Width
                        ? globalX - candidate.Left - candidate.Width
                        : 0
            });

        return candidates
            .OrderBy(candidate => candidate.VerticalDistance)
            .ThenBy(candidate => candidate.HorizontalDistance)
            .Select(candidate => candidate.Paragraph)
            .FirstOrDefault();
    }

    internal MarkdownBlockElement? FindTopLevelBlock(MarkdownParagraphElement paragraph) =>
        _blocks.FirstOrDefault(block => block.GetEditableParagraphs().Contains(paragraph));

    internal void RepaintSelectionOverlay() => _decoration.Repaint();

    private void InvalidateTextAndOverlay()
    {
        Relayout();
        Repaint();
        RepaintSelectionOverlay();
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
        var paragraph = new ParagraphBlock { Inline = new Markdig.Syntax.Inlines.ContainerInline() };
        var element = (MarkdownParagraphElement)MarkdownBlockElementFactory.Create(paragraph);
        InsertBlock(paragraph, element);
        SelectionManager.SetActiveParagraph(element);
        element.CollapseSelectionToEnd();
    }

    private void PerformToolbarAction(MarkdownToolbarAction action)
    {
        switch (action)
        {
            case MarkdownToolbarAction.Bold:
                ToggleBold();
                break;
            case MarkdownToolbarAction.Italic:
                ToggleItalic();
                break;
            case MarkdownToolbarAction.Strikethrough:
                ToggleStrikethrough();
                break;
            case MarkdownToolbarAction.InsertTable:
                InsertTable();
                break;
            case MarkdownToolbarAction.InsertCodeBlock:
                InsertCodeBlock();
                break;
            case MarkdownToolbarAction.InsertTaskList:
                InsertTaskList();
                break;
            case MarkdownToolbarAction.InsertParagraph:
                InsertParagraph();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(action), action, null);
        }
    }

    private void ToggleInlineFormat(Func<MarkdownParagraphElement, bool> toggle)
    {
        var paragraph = SelectionManager.ActiveParagraph;
        if (paragraph == null || !toggle(paragraph)) return;
        if (SelectionManager.HasSelection)
            InvalidateTextAndOverlay();
        else
            RepaintSelectionOverlay();
    }

    private void InsertMarkdownBlock(string markdown)
    {
        var parsedDocument = Markdig.Markdown.Parse(markdown, _pipeline);
        if (parsedDocument.Count == 0)
            throw new InvalidOperationException("The toolbar Markdown snippet did not produce a block.");

        var parsedBlocks = parsedDocument.ToArray();
        var elements = new List<MarkdownBlockElement>(parsedBlocks.Length);
        try
        {
            foreach (var block in parsedBlocks)
                elements.Add(MarkdownBlockElementFactory.Create(block));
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
        _document.Insert(index, block);
        _blocks.Insert(index, element);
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

    private float _lastPointerX;
    private float _lastPointerY;
}
