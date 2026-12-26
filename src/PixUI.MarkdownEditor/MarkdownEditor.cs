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
    private readonly ScrollBarDecorator<MarkdownEditor> _scrollBars;
    private readonly IMarkdownCodePreviewRenderer? _codePreviewRenderer;
    private readonly ScrollController _scrollController = new(ScrollDirection.Vertical);
    private float _contentHeight;
    private MarkdownDocument _document = new();
    private Dictionary<MarkdownParagraphElement, MarkdownBlockElement>? _paragraphOwners;
    private Block? _insertAnchorBlock;
    private Cursor? _hoverCursor;
    private readonly MarkdownUndoStack _undoStack = new();
    private MarkdownCodeBlockElement? _activeCodeBlock;
    private bool _codeSelectionDragging;
    private bool _readonly;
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
        _scrollBars = new ScrollBarDecorator<MarkdownEditor>(this, this, () => new Offset(0, MaxScrollOffsetY));
        SelectionManager = new MarkdownSelectionManager(this);
        SetMarkdown(markdown);
    }

    public MarkdownEditorController Controller { get; }

    public MouseRegion MouseRegion { get; }
    public FocusNode FocusNode { get; }
    public MarkdownSelectionManager SelectionManager { get; }
    public IReadOnlyList<MarkdownBlockElement> Blocks => _readOnlyBlocks;

    internal MarkdownUndoStack UndoStack => _undoStack;

    public override void VisitChildren<TVisitor>(ref TVisitor visitor) { }

    public string Markdown
    {
        get => SerializeDocument();
        set => SetMarkdown(value);
    }

    /// <summary>
    /// 只读模式：阻断一切修改文档的用户输入路径（文本输入/删除/回车拆段/剪切/粘贴/撤销重做/
    /// 任务复选框/代码块内容编辑与语言切换/表格右键菜单；工具栏命令 CanExecute 恒为 false，
    /// RunTrackedEdit 统一空操作）；保留光标定位、拖动选择、滚动、mermaid 预览切换与全部复制
    /// 能力（选区复制、代码块内选择复制、代码块 Copy 按钮）；获焦不启动 IME；Markdown setter
    /// 不受影响。切为只读时自动退出代码块编辑态并关闭弹出菜单。
    /// </summary>
    public bool Readonly
    {
        get => _readonly;
        set
        {
            if (_readonly == value) return;
            _readonly = value;
            if (!_readonly) return;
            DeactivateActiveCodeBlock();
            CloseCodeLanguageMenu();
            CloseTableContextMenu();
            if (IsMounted) RepaintSelectionOverlay();
        }
    }

    public MarkdownHitTestResult? HitTestBlock(float x, float y)
    {
        // y 为视口坐标，block.Top 为内容坐标，先换算为内容坐标再命中
        var contentY = y + ScrollOffsetY;
        for (var i = _blocks.Count - 1; i >= 0; i--)
        {
            var block = _blocks[i];
            var hit = block.HitTest(x, contentY - block.Top);
            if (hit.HasValue)
                return hit;
        }

        return null;
    }

    #region ====IScrollable====

    public ScrollDirection ScrollDirection => ScrollDirection.Vertical;

    public ScrollBarVisibility ShowScrollBar => ScrollBarVisibility.Hover;

    public float ScrollOffsetX => 0;

    public float ScrollOffsetY => _scrollController.OffsetY;

    /// <summary>内容总高度（未受视口夹断），OnLayout 时记录</summary>
    internal float ContentHeight => _contentHeight;

    private float MaxScrollOffsetY => Math.Max(0, _contentHeight - H);

    public Offset OnScroll(float dx, float dy)
    {
        var consumed = Offset.Empty;
        if (dx != 0 || dy != 0)
        {
            // 指针下的代码块优先滚动（编辑区内部滚动）
            if (!float.IsNaN(_lastPointerX) &&
                HitTestBlock(_lastPointerX, _lastPointerY) is { Block: MarkdownCodeBlockElement codeBlock } &&
                codeBlock.IsEditorArea(_lastPointerY + ScrollOffsetY - codeBlock.Top))
            {
                consumed = codeBlock.ScrollCode(dx, dy);
                dx -= consumed.Dx;
                dy -= consumed.Dy;
            }

            // 本编辑器视口滚动（仅纵向）
            if (dy != 0)
            {
                var self = _scrollController.OnScroll(0, dy, 0, MaxScrollOffsetY);
                dy -= self.Dy;
                consumed = new Offset(consumed.Dx + self.Dx, consumed.Dy + self.Dy);
            }

            // 仍未消费完（已滚到顶/底界）则链式转发给外层可滚动组件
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

        _contentHeight = y;
        SetLayoutSize(maxSize.Width, Math.Min(maxSize.Height, y));
        if (_scrollController.Clamp(0, MaxScrollOffsetY))
            Repaint();
        EnsureCaretVisible();
        UpdateTextInputRect();

        if (MaxScrollOffsetY == 0)
            _scrollBars.Hide(false);
    }

    public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
    {
        if (W <= 0 || H <= 0 || canvas.IsClipEmpty) return;

        canvas.Save();
        canvas.ClipRect(Rect.FromLTWH(0, 0, W, H));

        var offsetY = ScrollOffsetY;
        foreach (var block in _blocks)
        {
            var top = block.Top - offsetY;
            if (top >= H || top + block.Height <= 0) continue;

            canvas.Translate(0, top);
            block.Paint(canvas);
            canvas.Translate(0, -top);
        }

        canvas.Restore();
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
            // 叠加层画布为内容坐标空间（decorator 已平移滚动偏移）：嵌套代码块 Left 非零，必须补 X 平移，否则选区/光标整体左移
            canvas.Translate(codeBlock.Left, codeBlock.Top);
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
        Window?.Overlay?.Show(_decoration);
        base.OnMounted();
    }

    protected override void OnUnmounted()
    {
        _scrollBars.Hide(true);
        if (_decoration.Parent is Overlay overlay)
            overlay.Remove(_decoration);
        base.OnUnmounted();
    }

    internal IEnumerable<MarkdownParagraphElement> GetAllEditableParagraphs() =>
        _blocks.SelectMany(block => block.GetEditableParagraphs());

    internal int IndexOfBlock(MarkdownBlockElement block) => _blocks.IndexOf(block);

    /// <summary>解析任意（可能嵌套的）块元素所属的顶层元素：在块列表中即自身，否则经 AST 子树定位顶层属主</summary>
    internal MarkdownBlockElement ResolveTopLevelElement(MarkdownBlockElement element)
    {
        if (_blocks.Contains(element)) return element;
        return FindTopLevelElementBySubtree(element.Block) ?? element;
    }

    internal void PaintBlockSelectionOverlay(ICanvas canvas, MarkdownBlockElement block)
    {
        canvas.Save();
        canvas.Translate(0, block.Top);
        canvas.DrawRect(Rect.FromLTWH(block.Left, 0, block.Width, block.Height),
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
        // 与 PaintOverlay 同一坐标空间约定：嵌套表格（如引用内）Left 非零
        canvas.Translate(table.Left, table.Top);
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
        EnsureCaretVisible();
        _decoration.Repaint();
        UpdateTextInputRect();
    }

    /// <summary>
    /// 光标跟随滚动：活动光标（段落光标/表格边界光标）离开视口时最小滚动使其回到视口内。
    /// 代码块内编辑时光标由会话自身内部滚动处理（块本身位置不变），跳过；
    /// 活动段落尚未重新布局时 TryGetCaretContentRect 返回 false（跳过），待 OnLayout 完成后再跟随。
    /// </summary>
    private void EnsureCaretVisible()
    {
        if (!SelectionManager.HasFocus || _activeCodeBlock != null) return;
        if (!SelectionManager.TryGetCaretContentRect(out var caret)) return;

        var offsetY = ScrollOffsetY;
        var delta = 0f;
        if (caret.Top < offsetY)
            delta = caret.Top - offsetY;
        else if (caret.Bottom > offsetY + H)
            delta = caret.Bottom - offsetY - H;
        if (delta == 0) return;

        var consumed = _scrollController.OnScroll(0, delta, 0, MaxScrollOffsetY);
        if (consumed.Dy != 0)
            Repaint();
    }

    private void UpdateTextInputRect()
    {
        if (!SelectionManager.HasFocus) return;

        var window = Window;
        if (window == null) return;

        if (_activeCodeBlock is { } codeBlock &&
            codeBlock.TryGetTextInputRect(out var codeRect))
        {
            // 代码块返回的光标矩形是块局部坐标（y 从 HeaderHeight 起），需加上块 Top 并减去视口滚动偏移
            // 换算为编辑器视口坐标后再 LocalToWindow，否则 IME 候选框会偏移（与 PaintOverlay 绘制路径的 Translate 同源）
            var topLeft = LocalToWindow(codeRect.Left, codeBlock.Top + codeRect.Top - ScrollOffsetY);
            var bottomRight = LocalToWindow(codeRect.Right, codeBlock.Top + codeRect.Bottom - ScrollOffsetY);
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