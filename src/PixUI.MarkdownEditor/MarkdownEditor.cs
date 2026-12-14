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
    private MarkdownParagraphElement? _activeParagraph;
    private Block? _insertAnchorBlock;
    private bool _isFocused;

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
        SetMarkdown(markdown);
    }

    public MouseRegion MouseRegion { get; }
    public FocusNode FocusNode { get; }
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

    internal void PaintOverlay(ICanvas canvas)
    {
        foreach (var block in _blocks)
        {
            canvas.Save();
            canvas.Translate(0, block.Top);
            block.PaintOverlay(canvas);
            canvas.Restore();
        }
    }

    protected override void DisposeInternal()
    {
        _toolbar?.Dispose();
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
        _activeParagraph = GetEditableParagraphs().FirstOrDefault();
        _insertAnchorBlock = _activeParagraph == null
            ? _blocks.LastOrDefault()?.Block
            : FindTopLevelBlock(_activeParagraph)?.Block;
        SetFocusedParagraph(_isFocused ? _activeParagraph : null);

        if (IsMounted)
        {
            Relayout();
            _decoration.Repaint();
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
            _activeParagraph = paragraph;
            SetFocusedParagraph(paragraph);
            paragraph.BeginSelection(hitResult.X, hitResult.Y);
            _decoration.Repaint();
        }
        else
        {
            _decoration.Repaint();
        }
    }

    private void OnPointerMove(PointerEvent e)
    {
        _lastPointerX = e.X;
        _lastPointerY = e.Y;
        if (_toolbar is { } toolbar && toolbar.SetHovered(toolbar.HitTest(e.X, e.Y)))
            Repaint();

        if (e.Buttons != PointerButtons.Left || _activeParagraph == null) return;

        var paragraph = _activeParagraph;
        var localY = Math.Clamp(e.Y - paragraph.Top, 0, paragraph.Height);
        var localX = Math.Clamp(e.X - paragraph.Left, 0, paragraph.Width);
        paragraph.UpdateSelection(localX, localY);
        _decoration.Repaint();
    }

    private void OnFocusChanged(FocusChangedEvent e)
    {
        _isFocused = e.IsFocused;
        if (e.IsFocused)
        {
            _activeParagraph ??= GetEditableParagraphs().FirstOrDefault();
            e.Window.StartTextInput();
        }
        else
        {
            e.Window.StopTextInput();
        }

        SetFocusedParagraph(e.IsFocused ? _activeParagraph : null);
        _decoration.Repaint();
    }

    private void OnTextInput(string text)
    {
        if (_activeParagraph == null || !_activeParagraph.InsertText(text)) return;
        InvalidateTextAndOverlay();
    }

    private void OnKeyDown(KeyEvent e)
    {
        if (_activeParagraph == null) return;

        switch (e.KeyCode)
        {
            case Keys.Back:
                if (!_activeParagraph.DeleteBackward()) return;
                InvalidateTextAndOverlay();
                break;
            case Keys.Delete:
                if (!_activeParagraph.DeleteForward()) return;
                InvalidateTextAndOverlay();
                break;
            case Keys.Left:
                if (!_activeParagraph.MoveCaret(-1)) return;
                _decoration.Repaint();
                break;
            case Keys.Right:
                if (!_activeParagraph.MoveCaret(1)) return;
                _decoration.Repaint();
                break;
            case Keys.Home:
                if (!_activeParagraph.MoveCaretToLineEdge(false)) return;
                _decoration.Repaint();
                break;
            case Keys.End:
                if (!_activeParagraph.MoveCaretToLineEdge(true)) return;
                _decoration.Repaint();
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
        if (_activeParagraph == null || !_activeParagraph.IsCaretAtEnd)
            return false;

        foreach (var block in _blocks)
        {
            var insertedParagraph = block.InsertParagraphAfter(_activeParagraph);
            if (insertedParagraph == null) continue;

            _activeParagraph = insertedParagraph;
            _insertAnchorBlock = block.Block;
            insertedParagraph.CollapseSelectionToEnd();
            SetFocusedParagraph(insertedParagraph);
            return true;
        }

        var paragraph = new ParagraphBlock { Inline = new Markdig.Syntax.Inlines.ContainerInline() };
        var documentIndex = _document.IndexOf(_activeParagraph.Block);
        if (documentIndex < 0)
            throw new InvalidOperationException("The active paragraph is not part of the Markdown document.");

        _document.Insert(documentIndex + 1, paragraph);
        var element = (MarkdownParagraphElement)MarkdownBlockElementFactory.Create(paragraph);
        var elementIndex = _blocks.IndexOf(_activeParagraph);
        _blocks.Insert(elementIndex + 1, element);
        _activeParagraph = element;
        _insertAnchorBlock = element.Block;
        element.CollapseSelectionToEnd();
        SetFocusedParagraph(element);
        return true;
    }

    private void SetFocusedParagraph(MarkdownParagraphElement? paragraph)
    {
        foreach (var item in GetEditableParagraphs())
            item.SetFocused(ReferenceEquals(item, paragraph));
    }

    private IEnumerable<MarkdownParagraphElement> GetEditableParagraphs() =>
        _blocks.SelectMany(block => block.GetEditableParagraphs());

    private MarkdownBlockElement? FindTopLevelBlock(MarkdownParagraphElement paragraph) =>
        _blocks.FirstOrDefault(block => block.GetEditableParagraphs().Contains(paragraph));

    private void InvalidateTextAndOverlay()
    {
        Relayout();
        Repaint();
        _decoration.Repaint();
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
        _activeParagraph = element;
        element.CollapseSelectionToEnd();
        SetFocusedParagraph(_isFocused ? element : null);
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
        if (_activeParagraph == null || !toggle(_activeParagraph)) return;
        if (_activeParagraph.SelectionStart != _activeParagraph.SelectionEnd)
            InvalidateTextAndOverlay();
        else
            _decoration.Repaint();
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
            _decoration.Repaint();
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
