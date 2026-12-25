using Markdig.Syntax;

namespace PixUI.Markdown;

/// <summary>
/// 引用块元素：左侧竖条 + 缩进内容区，引用内段落与标题复用 MarkdownParagraphElement，
/// 嵌套引用递归组合为引用元素；仅支持子树全为段落/标题叶子块与满足同样约束的嵌套引用
/// （IsSupported 递归校验），含列表/代码围栏/表格等不支持子块时由工厂整体降级为
/// MarkdownUnsupportedBlockElement 占位，构造函数不因合法 markdown 抛异常
/// </summary>
internal sealed class MarkdownQuoteBlockElement : MarkdownBlockElement
{
    private const float QuoteBarWidth = 3;

    private const float QuotePadding = 8;

    // 每层嵌套的缩进步长：竖条 + 段落内边距 + 预留间距（保证嵌套竖条不贴上级文字）
    private const float IndentStep = QuoteBarWidth + QuotePadding + 4;
    private const float ChildSpacing = 2;

    private readonly QuoteLayout _rootLayout;

    public MarkdownQuoteBlockElement(QuoteBlock block) : base(block)
    {
        _rootLayout = BuildQuoteLayout(block);
    }

    /// <summary>递归校验块是否为引用块支持的内容：段落/标题叶子块，或满足同样约束的嵌套引用</summary>
    internal static bool IsSupported(Block block)
    {
        return block switch
        {
            ParagraphBlock or HeadingBlock => true,
            QuoteBlock quote => IsQuoteChildrenSupported(quote),
            _ => false
        };
    }

    private static bool IsQuoteChildrenSupported(QuoteBlock quote)
    {
        foreach (var child in quote)
        {
            if (!IsSupported(child))
                return false;
        }

        return true;
    }

    public override void Layout(float availableWidth)
    {
        Width = availableWidth;
        Height = LayoutQuote(_rootLayout, availableWidth, 0, 0);
    }

    public override void Paint(ICanvas canvas)
    {
        PaintQuote(_rootLayout, canvas, 0);
    }

    public override MarkdownHitTestResult? HitTest(float x, float y)
    {
        if (x < 0 || x > Width || y < 0 || y > Height)
            return null;

        // 竖条/空白区等未命中段落的位置按整块命中（与分隔线/占位块的整块选择一致）
        return HitTestQuote(_rootLayout, x, y) ?? new MarkdownHitTestResult(this, x, y);
    }

    public override IEnumerable<MarkdownParagraphElement> GetEditableParagraphs()
    {
        foreach (var paragraph in EnumerateParagraphs(_rootLayout))
            yield return paragraph;
    }

    public override void PaintOverlay(
        ICanvas canvas, MarkdownParagraphElement? activeParagraph, bool hasFocus)
    {
        PaintOverlayQuote(_rootLayout, canvas, activeParagraph, hasFocus);
    }

    /// <summary>回车在同一引用容器内拆出新段落（区别于列表：不新建列表项、不迁移后续兄弟块）</summary>
    public override bool InsertParagraphAfter(
        MarkdownParagraphElement paragraph,
        MarkdownParagraphElement insertedParagraph)
    {
        var (layout, index) = FindChildOwner(_rootLayout, paragraph);
        if (layout == null || index < 0) return false;

        var blockIndex = layout.Block.IndexOf(paragraph.Block);
        if (blockIndex < 0) return false;

        layout.Block.Insert(blockIndex + 1, insertedParagraph.Block);
        layout.Children.Insert(index + 1, QuoteChildLayout.ParagraphChild(insertedParagraph));
        return true;
    }

    /// <summary>段首回退：与容器内前一 paragraph 合并；无前一 paragraph 或前兄弟是嵌套引用时 no-op</summary>
    public override MarkdownParagraphElement? MergeParagraphIntoPrevious(MarkdownParagraphElement paragraph)
    {
        var (layout, index) = FindChildOwner(_rootLayout, paragraph);
        if (layout == null || index <= 0) return null;

        var previous = layout.Children[index - 1].Paragraph;
        if (previous == null) return null;

        previous.AppendParagraph(paragraph);
        layout.Block.Remove(paragraph.Block);
        layout.Children.RemoveAt(index);
        return previous;
    }

    public override IReadOnlyList<MarkdownParagraphElement>? GetParagraphsInContainer(
        MarkdownParagraphElement paragraph)
    {
        foreach (var layout in EnumerateLayouts(_rootLayout))
        {
            if (!layout.Children.Any(child => ReferenceEquals(child.Paragraph, paragraph)))
                continue;

            return layout.Children
                .Where(child => child.Paragraph != null)
                .Select(child => child.Paragraph!)
                .ToList();
        }

        return null;
    }

    public override void Dispose()
    {
        DisposeQuote(_rootLayout);
    }

    private float LayoutQuote(QuoteLayout layout, float availableWidth, int depth, float relativeTop)
    {
        var indent = depth * IndentStep;
        var contentLeft = indent + QuoteBarWidth + QuotePadding;
        var contentWidth = Math.Max(1, availableWidth - contentLeft);
        var y = relativeTop;
        foreach (var child in layout.Children)
        {
            if (child.Paragraph is { } paragraph)
            {
                paragraph.Layout(contentWidth);
                paragraph.Left = contentLeft;
                paragraph.Top = Top + y;
                y += paragraph.Height + ChildSpacing;
            }
            else if (child.NestedQuote is { } nested)
            {
                y += LayoutQuote(nested, availableWidth, depth + 1, y);
            }
        }

        if (layout.Children.Count > 0)
            y -= ChildSpacing;

        layout.RelativeTop = relativeTop;
        layout.Height = y - relativeTop;
        return y - relativeTop;
    }

    private void PaintQuote(QuoteLayout layout, ICanvas canvas, int depth)
    {
        var indent = depth * IndentStep;
        canvas.DrawRect(Rect.FromLTWH(indent, layout.RelativeTop, QuoteBarWidth, layout.Height),
            global::PixUI.Paint.Shared(MarkdownPalette.QuoteBar));

        foreach (var child in layout.Children)
        {
            if (child.Paragraph is { } paragraph)
                PaintParagraph(canvas, paragraph);
            else if (child.NestedQuote is { } nested)
                PaintQuote(nested, canvas, depth + 1);
        }
    }

    private void PaintOverlayQuote(
        QuoteLayout layout, ICanvas canvas, MarkdownParagraphElement? activeParagraph, bool hasFocus)
    {
        foreach (var child in layout.Children)
        {
            if (child.Paragraph is { } paragraph)
                PaintParagraphOverlay(canvas, paragraph, activeParagraph, hasFocus);
            else if (child.NestedQuote is { } nested)
                PaintOverlayQuote(nested, canvas, activeParagraph, hasFocus);
        }
    }

    private MarkdownHitTestResult? HitTestQuote(QuoteLayout layout, float x, float y)
    {
        foreach (var child in layout.Children)
        {
            if (child.Paragraph is { } paragraph)
            {
                if (HitTestParagraph(paragraph, x, y) is { } hit)
                    return hit;
            }
            else if (child.NestedQuote is { } nested && HitTestQuote(nested, x, y) is { } hit)
            {
                return hit;
            }
        }

        return null;
    }

    private static IEnumerable<MarkdownParagraphElement> EnumerateParagraphs(QuoteLayout layout)
    {
        foreach (var child in layout.Children)
        {
            if (child.Paragraph is { } paragraph)
                yield return paragraph;

            if (child.NestedQuote is { } nested)
                foreach (var nestedParagraph in EnumerateParagraphs(nested))
                    yield return nestedParagraph;
        }
    }

    private static IEnumerable<QuoteLayout> EnumerateLayouts(QuoteLayout layout)
    {
        yield return layout;

        foreach (var child in layout.Children)
        {
            if (child.NestedQuote is { } nested)
                foreach (var childLayout in EnumerateLayouts(nested))
                    yield return childLayout;
        }
    }

    private static (QuoteLayout? Layout, int Index) FindChildOwner(
        QuoteLayout layout, MarkdownParagraphElement paragraph)
    {
        foreach (var owner in EnumerateLayouts(layout))
        {
            for (var i = 0; i < owner.Children.Count; i++)
            {
                if (ReferenceEquals(owner.Children[i].Paragraph, paragraph))
                    return (owner, i);
            }
        }

        return (null, -1);
    }

    private static QuoteLayout BuildQuoteLayout(QuoteBlock block)
    {
        var layout = new QuoteLayout(block);
        foreach (var child in block)
        {
            switch (child)
            {
                case ParagraphBlock paragraphBlock:
                    layout.Children.Add(QuoteChildLayout.ParagraphChild(new MarkdownParagraphElement(paragraphBlock)));
                    break;
                case HeadingBlock headingBlock:
                    layout.Children.Add(QuoteChildLayout.ParagraphChild(
                        new MarkdownParagraphElement(headingBlock, headingBlock.Level)));
                    break;
                case QuoteBlock nestedQuoteBlock:
                    layout.Children.Add(QuoteChildLayout.NestedQuoteChild(BuildQuoteLayout(nestedQuoteBlock)));
                    break;
                default:
                    // IsSupported 已在工厂层保证不会到达此处；与列表块保持一致保留防御性校验
                    throw new NotSupportedException(
                        $"Markdown quote child type {child.GetType().Name} is not supported.");
            }
        }

        return layout;
    }

    private static void DisposeQuote(QuoteLayout layout)
    {
        foreach (var child in layout.Children)
        {
            child.Paragraph?.Dispose();

            if (child.NestedQuote is { } nested)
                DisposeQuote(nested);
        }
    }

    private sealed class QuoteChildLayout
    {
        private QuoteChildLayout(MarkdownParagraphElement? paragraph, QuoteLayout? nestedQuote)
        {
            Paragraph = paragraph;
            NestedQuote = nestedQuote;
        }

        public MarkdownParagraphElement? Paragraph { get; }
        public QuoteLayout? NestedQuote { get; }

        public static QuoteChildLayout ParagraphChild(MarkdownParagraphElement paragraph) => new(paragraph, null);

        public static QuoteChildLayout NestedQuoteChild(QuoteLayout nestedQuote) => new(null, nestedQuote);
    }

    private sealed class QuoteLayout(QuoteBlock block)
    {
        public QuoteBlock Block { get; } = block;
        public List<QuoteChildLayout> Children { get; } = [];
        public float RelativeTop { get; set; }
        public float Height { get; set; }
    }
}