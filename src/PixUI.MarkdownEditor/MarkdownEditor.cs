using Markdig;
using Markdig.Extensions.EmphasisExtras;
using Markdig.Syntax;

namespace PixUI.Markdown;

public sealed partial class MarkdownEditor : Widget, IMouseRegion, IFocusable, IScrollable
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
        CloseCodeLanguageMenu();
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

    internal IEnumerable<MarkdownParagraphElement> GetAllEditableParagraphs() =>
        _blocks.SelectMany(block => block.GetEditableParagraphs());

    internal int IndexOfBlock(MarkdownBlockElement block) => _blocks.IndexOf(block);

    internal void PaintBlockSelectionOverlay(ICanvas canvas, MarkdownBlockElement block)
    {
        canvas.Save();
        canvas.Translate(0, block.Top);
        canvas.DrawRect(Rect.FromLTWH(0, 0, block.Width, block.Height),
            global::PixUI.Paint.Shared(MarkdownPalette.SelectionBackground));
        canvas.Restore();
    }

    internal MarkdownParagraphElement? FindAdjacentEditableParagraph(
        MarkdownParagraphElement paragraph,
        bool previous)
    {
        var paragraphs = GetAllEditableParagraphs().ToList();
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
        var candidates = GetAllEditableParagraphs()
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
            // 代码块返回的光标矩形是块局部坐标（y 从 HeaderHeight 起），需加上块 Top 换算为编辑器坐标后再 LocalToWindow，
            // 否则 IME 候选框会整体偏上一个块 Top（与 PaintOverlay 绘制路径的 Translate(0, block.Top) 同源）
            var topLeft = LocalToWindow(codeRect.Left, codeBlock.Top + codeRect.Top);
            var bottomRight = LocalToWindow(codeRect.Right, codeBlock.Top + codeRect.Bottom);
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

}