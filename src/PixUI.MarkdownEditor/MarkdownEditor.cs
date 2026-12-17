using System.IO;
using Markdig;
using Markdig.Extensions.EmphasisExtras;
using Markdig.Parsers;
using Markdig.Renderers.Normalize;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace PixUI.Markdown;

public sealed class MarkdownEditor : Widget, IMouseRegion, IFocusable, IScrollable
{
    private const float ParagraphSpacing = 8;

    private readonly MarkdownPipeline _pipeline = new MarkdownPipelineBuilder()
        .UseEmphasisExtras(EmphasisExtraOptions.Strikethrough)
        .UsePipeTables()
        .UseTaskLists()
        .Build();

    private readonly List<MarkdownBlockElement> _blocks = [];
    private readonly IReadOnlyList<MarkdownBlockElement> _readOnlyBlocks;
    private readonly MarkdownEditorDecorator _decoration;
    private readonly IMarkdownCodePreviewRenderer? _codePreviewRenderer;
    private MarkdownDocument _document = new();
    private Dictionary<MarkdownParagraphElement, MarkdownBlockElement>? _paragraphOwners;
    private Block? _insertAnchorBlock;
    private Cursor? _hoverCursor;
    private readonly MarkdownUndoStack _undoStack = new();
    private MarkdownCodeBlockElement? _activeCodeBlock;
    private bool _codeSelectionDragging;
    private float _lastPointerX = float.NaN;
    private float _lastPointerY = float.NaN;

    public MarkdownEditor(
        MarkdownEditorController controller,
        string markdown = "",
        IMarkdownCodePreviewRenderer? codePreviewRenderer = null)
    {
        Controller = controller;
        Controller.AttachWidget(this);
        _readOnlyBlocks = _blocks.AsReadOnly();
        _codePreviewRenderer = codePreviewRenderer;
        MouseRegion = new MouseRegion(GetHoverCursor, opaque: false);
        MouseRegion.PointerDown += OnPointerDown;
        MouseRegion.PointerMove += OnPointerMove;
        MouseRegion.PointerUp += OnPointerUp;
        MouseRegion.HoverChanged += OnHoverChanged;

        FocusNode = new FocusNode(true);
        FocusNode.FocusChanged += OnFocusChanged;
        FocusNode.TextInput += OnTextInput;
        FocusNode.KeyDown += OnKeyDown;

        _decoration = new MarkdownEditorDecorator(this);
        SelectionManager = new MarkdownSelectionManager(this);
        SetMarkdown(markdown);
    }

    public MarkdownEditorController Controller { get; }

    public MouseRegion MouseRegion { get; }
    public FocusNode FocusNode { get; }
    public MarkdownSelectionManager SelectionManager { get; }
    public IReadOnlyList<MarkdownBlockElement> Blocks => _readOnlyBlocks;

    internal MarkdownUndoStack UndoStack => _undoStack;

    public override void VisitChildren<TVisitor>(ref TVisitor visitor)
    {
    }

    public string Markdown { get => SerializeDocument(); set => SetMarkdown(value); }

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

    #region ====IScrollable====

    public ScrollDirection ScrollDirection => ScrollDirection.Both;

    public ScrollBarVisibility ShowScrollBar => ScrollBarVisibility.Never;

    public float ScrollOffsetX => 0;

    public float ScrollOffsetY => 0;

    public Offset OnScroll(float dx, float dy)
    {
        var consumed = Offset.Empty;
        if (dx != 0 || dy != 0)
        {
            if (!float.IsNaN(_lastPointerX) &&
                HitTestBlock(_lastPointerX, _lastPointerY) is { Block: MarkdownCodeBlockElement codeBlock } &&
                codeBlock.IsEditorArea(_lastPointerY - codeBlock.Top))
            {
                consumed = codeBlock.ScrollCode(dx, dy);
                dx -= consumed.Dx;
                dy -= consumed.Dy;
            }

            if (dx != 0 || dy != 0)
            {
                var outer = FindOuterScrollable();
                if (outer != null)
                {
                    var outerConsumed = outer.OnScroll(dx, dy);
                    consumed = new Offset(consumed.Dx + outerConsumed.Dx, consumed.Dy + outerConsumed.Dy);
                }
            }
        }

        if (!consumed.IsEmpty)
            Repaint();

        return consumed;
    }

    private IScrollable? FindOuterScrollable()
    {
        var widget = Parent;
        while (widget != null)
        {
            if (widget is IScrollable scrollable)
                return scrollable;
            widget = widget.Parent;
        }

        return null;
    }

    #endregion

    private void DeactivateActiveCodeBlock()
    {
        if (_activeCodeBlock == null) return;
        _activeCodeBlock.DeactivateCodeSession();
        _activeCodeBlock = null;
        _codeSelectionDragging = false;
    }

    protected override void OnLayout(Size maxSize)
    {
        var y = 0f;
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
        UpdateTextInputRect();
    }

    public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
    {
        if (W <= 0 || H <= 0 || canvas.IsClipEmpty) return;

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

        if (hasFocus && _activeCodeBlock is { } codeBlock)
        {
            canvas.Save();
            canvas.Translate(0, codeBlock.Top);
            codeBlock.PaintCodeOverlay(canvas);
            canvas.Restore();
        }
    }

    protected override void DisposeInternal()
    {
        SelectionManager.SetActiveParagraph(null);
        SelectionManager.SetFocused(false);
        _activeCodeBlock = null;
        foreach (var block in _blocks)
            block.Dispose();
        _blocks.Clear();
        InvalidateBlockOwnerCache();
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
        _undoStack.ClearAll();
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

    private void OnPointerDown(PointerEvent e)
    {
        if (e.Buttons != PointerButtons.Left) return;
        _lastPointerX = e.X;
        _lastPointerY = e.Y;

        var hit = HitTestBlock(e.X, e.Y);
        UpdateHoverCursor(hit);
        if (hit is not { } hitResult)
        {
            _insertAnchorBlock = _blocks.LastOrDefault()?.Block;
            DeactivateActiveCodeBlock();
            SelectionManager.SetActiveParagraph(null);
            return;
        }

        _insertAnchorBlock = hitResult.Block.Block;
        if (hitResult.Block is MarkdownCodeBlockElement codeBlock &&
            hitResult.Target is MarkdownCodeBlockAction action)
        {
            switch (action)
            {
                case MarkdownCodeBlockAction.Copy:
                    CopyCodeBlock(codeBlock.CodeSource);
                    break;
                case MarkdownCodeBlockAction.TogglePreview:
                    codeBlock.TogglePreview();
                    DeactivateActiveCodeBlock();
                    Relayout();
                    Repaint();
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(action), action, null);
            }

            return;
        }

        if (hitResult.Target is MarkdownTaskCheckboxTarget checkbox)
        {
            RunTrackedEdit(() =>
            {
                checkbox.Paragraph.ToggleTaskChecked();
                return true;
            }, [hitResult.Block.Block]);
            Repaint();
            return;
        }

        if (hitResult.Block is MarkdownCodeBlockElement targetCodeBlock &&
            targetCodeBlock.IsEditorArea(hitResult.Y) &&
            targetCodeBlock.TryBeginEdit(hitResult.X, hitResult.Y))
        {
            if (!ReferenceEquals(_activeCodeBlock, targetCodeBlock))
            {
                DeactivateActiveCodeBlock();
                _activeCodeBlock = targetCodeBlock;
                SelectionManager.SetActiveParagraph(null);
            }

            _codeSelectionDragging = true;
            RepaintSelectionOverlay();
            return;
        }

        DeactivateActiveCodeBlock();
        var paragraph = hitResult.Block as MarkdownParagraphElement ??
                        hitResult.Target as MarkdownParagraphElement;
        if (paragraph != null)
        {
            SelectionManager.BeginSelection(paragraph, hitResult.X, hitResult.Y);
        }
        else
        {
            SelectionManager.BeginBlockSelection(hitResult.Block, e.Y);
        }
    }

    private void OnPointerMove(PointerEvent e)
    {
        _lastPointerX = e.X;
        _lastPointerY = e.Y;

        if (e.Buttons == PointerButtons.None)
        {
            UpdateHoverCursor(HitTestBlock(e.X, e.Y));
            return;
        }

        if (e.Buttons != PointerButtons.Left) return;
        var hit = HitTestBlock(e.X, e.Y);
        if (_codeSelectionDragging && _activeCodeBlock is { } draggingBlock &&
            draggingBlock.TryUpdateEditSelection(e.X, e.Y - draggingBlock.Top))
        {
            RepaintSelectionOverlay();
            return;
        }
        if (hit is not { } hitResult) return;
        if (hitResult.Target is MarkdownTaskCheckboxTarget) return;

        if (hitResult.Block is MarkdownCodeBlockElement codeBlock &&
            codeBlock.IsEditorArea(hitResult.Y) &&
            SelectionManager.IsSelectingFromBlock(codeBlock))
            return;

        var paragraph = hitResult.Block as MarkdownParagraphElement ??
                        hitResult.Target as MarkdownParagraphElement;
        if (paragraph != null)
            SelectionManager.UpdateSelectionOnParagraph(paragraph, hitResult.X, hitResult.Y);
        else
            SelectionManager.UpdateSelectionOnBlock(hitResult.Block, e.Y);
    }

    private void OnPointerUp(PointerEvent e)
    {
        _codeSelectionDragging = false;
        SelectionManager.EndSelection();
    }

    private Cursor GetHoverCursor() => _hoverCursor ?? Cursors.IBeam;

    private void UpdateHoverCursor(MarkdownHitTestResult? hit)
    {
        var cursor = hit?.HoverCursor ?? Cursors.IBeam;
        if (ReferenceEquals(_hoverCursor, cursor)) return;
        _hoverCursor = cursor;
        Cursor.Current = cursor;
    }

    private void OnHoverChanged(bool hover)
    {
        if (!hover) _hoverCursor = null;
    }

    private void OnFocusChanged(FocusChangedEvent e)
    {
        if (e.IsFocused)
        {
            if (_activeCodeBlock == null &&
                SelectionManager.ActiveParagraph == null &&
                !SelectionManager.IsSelecting &&
                !SelectionManager.HasSelection)
                SelectionManager.SetActiveParagraph(GetEditableParagraphs().FirstOrDefault());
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
        if (_activeCodeBlock is { } codeBlock && codeBlock.HandleEditTextInput(text))
            return;

        if (!RunTrackedEdit(() => SelectionManager.InsertText(text))) return;
        InvalidateTextAndOverlay();
    }

    private static void CopyCodeBlock(string code) => MarkdownClipboard.WriteText(code);

    private void OnCodeBlockChanged()
    {
        Relayout();
        Repaint();
        RepaintSelectionOverlay();
    }

    private void InitializeCodeBlock(MarkdownBlockElement element)
    {
        if (element is MarkdownCodeBlockElement codeBlock)
            codeBlock.InitializeEditor(OnCodeBlockChanged, _codePreviewRenderer);
    }

    private void OnKeyDown(KeyEvent e)
    {
        if (_activeCodeBlock is { } codeBlock)
        {
            if (e.KeyCode == Keys.Escape)
            {
                DeactivateActiveCodeBlock();
                RepaintSelectionOverlay();
                e.StopPropagate();
                return;
            }

            var result = codeBlock.HandleEditKeyDown(e);
            if (result != MarkdownCodeKeyResult.NotHandled)
            {
                if (result == MarkdownCodeKeyResult.Caret)
                    RepaintSelectionOverlay();
                e.StopPropagate();
                return;
            }
        }

        if (TryHandleClipboardKeys(e))
        {
            e.StopPropagate();
            return;
        }

        if (TryHandleUndoRedo(e))
        {
            e.StopPropagate();
            return;
        }

        if (SelectionManager.ActiveParagraph == null && !SelectionManager.HasSelection) return;

        switch (e.KeyCode)
        {
            case Keys.Back:
                if (!RunTrackedEdit(() => SelectionManager.DeleteBackward())) return;
                InvalidateTextAndOverlay();
                break;
            case Keys.Delete:
                if (!RunTrackedEdit(() => SelectionManager.DeleteForward())) return;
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
                if (!(e.KeyData.HasFlag(Keys.Shift)
                        ? RunTrackedEdit(() => InsertParagraphInContainerAtCaret() || InsertParagraphAfterCaret())
                        : RunTrackedEdit(() => InsertParagraphAfterCaret())))
                    return;
                InvalidateTextAndOverlay();
                break;
            default:
                return;
        }

        e.StopPropagate();
    }

    private bool TryHandleUndoRedo(KeyEvent e)
    {
        var modifyKey = UIApplication.Current.IsMacOS() ? Keys.Meta : Keys.Control;
        if ((e.KeyData & modifyKey) == 0) return false;

        switch (e.KeyCode)
        {
            case Keys.Z when e.Shift:
                if (!_undoStack.CanRedo) return false;
                _undoStack.Redo();
                return true;
            case Keys.Z:
                if (!_undoStack.CanUndo) return false;
                _undoStack.Undo();
                return true;
            case Keys.Y:
                if (!_undoStack.CanRedo) return false;
                _undoStack.Redo();
                return true;
            default:
                return false;
        }
    }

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
        InvalidateBlockOwnerCache();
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

        SelectionManager.CompleteCrossBlockDeletion(activeParagraph);
        _insertAnchorBlock = activeParagraph.Block;
        return true;
    }

    private void RemoveSelectedBlocks(IReadOnlyCollection<MarkdownBlockElement> blocks)
    {
        foreach (var block in blocks)
        {
            var index = _blocks.IndexOf(block);
            if (index >= 0)
                RemoveTopLevelBlockAt(index);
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

    internal IEnumerable<MarkdownParagraphElement> GetAllEditableParagraphs() =>
        _blocks.SelectMany(block => block.GetEditableParagraphs());

    internal IEnumerable<MarkdownParagraphElement> GetEditableParagraphs() =>
        GetAllEditableParagraphs();

    internal int IndexOfBlock(MarkdownBlockElement block) => _blocks.IndexOf(block);

    internal void PaintBlockSelectionOverlay(ICanvas canvas, MarkdownBlockElement block)
    {
        canvas.Save();
        canvas.Translate(0, block.Top);
        canvas.DrawRect(Rect.FromLTWH(0, 0, block.Width, block.Height),
            global::PixUI.Paint.Shared(new Color(167, 209, 255, 50)));
        canvas.Restore();
    }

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
        FindTopLevelBlockCached(paragraph);

    private MarkdownBlockElement? FindTopLevelBlockCached(MarkdownParagraphElement paragraph)
    {
        var owners = _paragraphOwners ??= BuildParagraphOwnerCache();
        if (owners.TryGetValue(paragraph, out var owner))
            return owner;

        // 未命中：容器内新建的段落不触发结构失效，回退线性查找并回填缓存
        foreach (var block in _blocks)
        {
            foreach (var candidate in block.GetEditableParagraphs())
            {
                if (!ReferenceEquals(candidate, paragraph)) continue;
                owners[paragraph] = block;
                return block;
            }
        }

        return null;
    }

    private Dictionary<MarkdownParagraphElement, MarkdownBlockElement> BuildParagraphOwnerCache()
    {
        var owners = new Dictionary<MarkdownParagraphElement, MarkdownBlockElement>();
        foreach (var block in _blocks)
        {
            foreach (var paragraph in block.GetEditableParagraphs())
                owners[paragraph] = block;
        }

        return owners;
    }

    private void InvalidateBlockOwnerCache() => _paragraphOwners = null;

    /// <summary>当前活动段落所属顶层块的 Markdig Block 引用（无活动段落时为 null）</summary>
    internal Block? ActiveTopLevelBlock
    {
        get
        {
            var paragraph = SelectionManager.ActiveParagraph;
            return paragraph == null ? null : FindTopLevelBlock(paragraph)?.Block;
        }
    }

    /// <summary>枚举作用域顶层块（按引用匹配）内的全部可编辑段落</summary>
    internal IEnumerable<MarkdownParagraphElement> GetParagraphsInScope(IReadOnlyList<Block> scopeTopLevelBlocks)
    {
        foreach (var element in _blocks)
        {
            var isScoped = false;
            for (var i = 0; i < scopeTopLevelBlocks.Count; i++)
            {
                if (ReferenceEquals(scopeTopLevelBlocks[i], element.Block))
                {
                    isScoped = true;
                    break;
                }
            }

            if (!isScoped) continue;
            foreach (var paragraph in element.GetEditableParagraphs())
                yield return paragraph;
        }
    }

    internal void RepaintSelectionOverlay()
    {
        _decoration.Repaint();
        UpdateTextInputRect();
    }

    private void UpdateTextInputRect()
    {
        if (!SelectionManager.HasFocus) return;

        var window = Root?.Window;
        if (window == null) return;

        if (_activeCodeBlock is { } codeBlock &&
            codeBlock.TryGetTextInputRect(out var codeRect))
        {
            var topLeft = LocalToWindow(codeRect.Left, codeRect.Top);
            var bottomRight = LocalToWindow(codeRect.Right, codeRect.Bottom);
            if (bottomRight.X > topLeft.X && bottomRight.Y > topLeft.Y)
                window.SetTextInputRect(
                    Rect.FromLTWH(topLeft.X, topLeft.Y, bottomRight.X - topLeft.X, bottomRight.Y - topLeft.Y));
            return;
        }

        if (SelectionManager.TryGetTextInputRect(out var rect))
            window.SetTextInputRect(rect);
    }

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
        return topLevel != null && ReferenceEquals(topLevel.Block, paragraph.Block);
    }

    private bool ConvertActiveBlockToHeading(int? level)
    {
        var paragraph = SelectionManager.ActiveParagraph;
        if (paragraph == null) return false;
        var topLevel = FindTopLevelBlock(paragraph);
        if (topLevel == null || !ReferenceEquals(topLevel.Block, paragraph.Block)) return false;

        var oldBlock = paragraph.Block;
        var currentLevel = oldBlock is HeadingBlock heading ? heading.Level : 0;
        var targetLevel = level ?? 0;
        if (targetLevel == currentLevel) return false;

        var caret = paragraph.CaretPosition;
        var selectionStart = paragraph.SelectionStart;
        var selectionEnd = paragraph.SelectionEnd;

        var index = _blocks.IndexOf(topLevel);
        var inline = paragraph.BuildInlineTree();
        // 复用源块的 inline parser，运行时新建块（parser 为 null）回退到文档中任一已解析块的 parser
        Block newBlock = targetLevel > 0
            ? new HeadingBlock(oldBlock.Parser ?? FindFirstBlockParser()!) { Level = targetLevel, Inline = inline }
            : new ParagraphBlock { Inline = inline };

        _document.Insert(index, newBlock);
        _document.Remove(oldBlock);
        SyncBlockElements();

        if (_blocks.FirstOrDefault(element => ReferenceEquals(element.Block, newBlock))
            is MarkdownParagraphElement newParagraph)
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

        _insertAnchorBlock = newBlock;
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

    #region ====Clipboard====

    private bool TryHandleClipboardKeys(KeyEvent e)
    {
        var modifyKey = UIApplication.Current.IsMacOS() ? Keys.Meta : Keys.Control;
        if ((e.KeyData & modifyKey) == 0) return false;
        if ((e.KeyData & (Keys.Shift | Keys.Alt)) != 0) return false;

        switch (e.KeyCode)
        {
            case Keys.C:
                if (!SelectionManager.HasSelection) return false;
                CopySelection();
                return true;
            case Keys.X:
                if (!SelectionManager.HasSelection) return false;
                CutSelection();
                return true;
            case Keys.V:
                PasteFromClipboard();
                return true;
            default:
                return false;
        }
    }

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

    private static void CopyToClipboard(string text) => MarkdownClipboard.WriteText(text);

    private void PasteFromClipboard()
    {
        // 读回异步：await 后回 UI 线程并重校验编辑器仍挂载，避免写回已销毁/失焦状态
        MarkdownClipboard.ReadTextThen(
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

    #endregion

    #region ====Undo/Redo====

    internal bool RunTrackedEdit(Func<bool> edit)
    {
        return RunTrackedEdit(edit, null);
    }

    /// <summary>
    /// 编辑事务。撤销快照的 runs/容器捕获仅限 scopeTopLevelBlocks 指定的顶层块子树（null 时按
    /// 跨块选区范围或活动段落顶层块±1 邻块推导）；会修改多个/非相邻顶层块的入口必须显式传作用域
    /// </summary>
    internal bool RunTrackedEdit(Func<bool> edit, IReadOnlyList<Block>? scopeTopLevelBlocks)
    {
        var recorder = MarkdownEditRecorder.Capture(this, scopeTopLevelBlocks ?? ComputeDefaultEditScope());
        var result = edit();
        if (result)
            recorder.Commit();
        return result;
    }

    private IReadOnlyList<Block> ComputeDefaultEditScope()
    {
        if (SelectionManager.HasCrossBlockSelection)
        {
            SelectionManager.GetCrossBlockTopLevelRange(out var start, out var end);
            return CollectTopLevelBlocks(start, end);
        }

        var paragraph = SelectionManager.ActiveParagraph;
        if (paragraph == null)
            return [];

        var index = FindTopLevelBlock(paragraph) is { } owner ? IndexOfBlock(owner) : -1;
        if (index < 0)
            return [];

        // 含相邻顶层块：覆盖段首退格与前一块合并（会修改前一块 runs）的场景
        return CollectTopLevelBlocks(Math.Max(0, index - 1), Math.Min(_blocks.Count - 1, index + 1));
    }

    private IReadOnlyList<Block> CollectTopLevelBlocks(int startIndex, int endIndex)
    {
        if (endIndex < startIndex)
            return [];

        var blocks = new List<Block>(endIndex - startIndex + 1);
        for (var i = startIndex; i <= endIndex; i++)
            blocks.Add(_blocks[i].Block);
        return blocks;
    }

    internal void ApplyMarkdownEdit(MarkdownEditOperation operation, bool toBefore)
    {
        _undoStack.AcceptChanges = false;
        try
        {
            var reconciledChanges = new List<MarkdownContainerChange>();
            var recreatedOwnerBlocks = new List<Block>();
            foreach (var change in operation.ContainerChanges)
            {
                var target = toBefore ? change.BeforeChildren : change.AfterChildren;
                if (target == null) continue;
                reconciledChanges.Add(change);
                if (FindTopLevelElementBySubtree(change.Container) is { } owner &&
                    !recreatedOwnerBlocks.Contains(owner.Block))
                    recreatedOwnerBlocks.Add(owner.Block);
            }

            foreach (var change in operation.ContainerChanges)
            {
                foreach (var child in change.Container.ToArray())
                    change.Container.Remove(child);
            }

            foreach (var change in reconciledChanges)
            {
                var target = toBefore ? change.BeforeChildren : change.AfterChildren;
                foreach (var child in target!)
                    change.Container.Add(child);
            }

            var topLevel = toBefore ? operation.TopLevelBefore : operation.TopLevelAfter;
            if (topLevel != null)
            {
                ReplaceTopLevelBlocks(topLevel);
                SyncBlockElements();
            }

            foreach (var block in recreatedOwnerBlocks)
            {
                var index = _blocks.FindIndex(element => ReferenceEquals(element.Block, block));
                if (index >= 0)
                    RecreateBlockElementAt(index);
            }

            foreach (var change in operation.RunsChanges)
            {
                var paragraph = FindParagraphByBlock(change.ParagraphBlock);
                paragraph?.RestoreRuns(toBefore ? change.OldRuns : change.NewRuns);
            }

            foreach (var change in operation.TaskChanges)
            {
                var paragraph = FindParagraphByBlock(change.ParagraphBlock);
                paragraph?.RestoreTaskChecked(toBefore ? change.OldChecked : change.NewChecked);
            }

            RestoreCaretSnapshot(toBefore ? operation.CaretBefore : operation.CaretAfter);

            UpdateInsertAnchorBlock();
            if (IsMounted)
            {
                Relayout();
                Repaint();
                RepaintSelectionOverlay();
            }
        }
        finally
        {
            _undoStack.AcceptChanges = true;
        }
    }

    private void ReplaceTopLevelBlocks(IReadOnlyList<Block> target)
    {
        var current = new List<Block>(_document);
        foreach (var block in current)
            _document.Remove(block);
        foreach (var block in target)
            _document.Add(block);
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

    internal MarkdownCaretSnapshot? CaptureCaretSnapshot()
    {
        var paragraph = SelectionManager.ActiveParagraph;
        if (paragraph == null) return null;
        var topLevel = FindTopLevelBlock(paragraph);
        if (topLevel == null) return null;

        var ordinal = -1;
        var index = 0;
        foreach (var candidate in topLevel.GetEditableParagraphs())
        {
            if (ReferenceEquals(candidate, paragraph))
            {
                ordinal = index;
                break;
            }

            index++;
        }

        return ordinal < 0
            ? null
            : new MarkdownCaretSnapshot(
                topLevel.Block, ordinal, paragraph.CaretPosition,
                paragraph.SelectionStart, paragraph.SelectionEnd);
    }

    private void RestoreCaretSnapshot(MarkdownCaretSnapshot? snapshot)
    {
        if (snapshot is not { } s)
        {
            SelectionManager.SetActiveParagraph(null);
            return;
        }

        var paragraph = ResolveCaretParagraph(s);
        if (paragraph == null)
        {
            SelectionManager.SetActiveParagraph(null);
            return;
        }

        SelectionManager.SetActiveParagraph(paragraph);
        if (s.SelectionStart == s.SelectionEnd)
            paragraph.SetSelectionRange(s.CaretPosition, s.CaretPosition);
        else
            paragraph.SetSelectionRange(s.SelectionStart, s.SelectionEnd);
    }

    private MarkdownParagraphElement? ResolveCaretParagraph(MarkdownCaretSnapshot snapshot)
    {
        var element = _blocks.FirstOrDefault(element => ReferenceEquals(element.Block, snapshot.TopLevelBlock));
        if (element == null) return null;
        return element.GetEditableParagraphs().ElementAtOrDefault(snapshot.ParagraphOrdinal);
    }

    private void UpdateInsertAnchorBlock()
    {
        if (_insertAnchorBlock != null)
        {
            foreach (var block in _document)
            {
                if (ReferenceEquals(block, _insertAnchorBlock))
                    return;
            }
        }

        _insertAnchorBlock = _document.Count > 0 ? _document.Last() : null;
    }

    #endregion
}