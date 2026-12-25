using Markdig.Extensions.Tables;
using Markdig.Syntax;

namespace PixUI.Markdown;

public abstract class MarkdownBlockElement : IDisposable
{
    protected MarkdownBlockElement(Block block)
    {
        Block = block ?? throw new ArgumentNullException(nameof(block));
    }

    public Block Block { get; }
    public float Width { get; protected set; }
    public float Height { get; protected set; }
    public float Top { get; internal set; }

    /// <summary>元素在编辑器坐标系中的左偏移（由上属容器或编辑器写入；顶层元素恒为 0）</summary>
    public float Left { get; internal set; }

    // ==== 坐标约定 ====
    // 顶层块的 Top 由编辑器 OnLayout 写入（编辑器坐标系）；
    // 容器块（表格/列表/引用子元素）内的子段落 Left/Top 统一由属主 Layout 写为**编辑器坐标系**（含属主块偏移；
    // 属主自身的 Left/Top 由其上属容器或编辑器写入，顶层元素 Left 恒为 0），
    // 与顶层段落自身的位置语义一致。由于编辑器绘制/叠加层绘制前已把画布平移到位移 (0, block.Top) 的
    // 块坐标系，子类绘制或命中子段落时必须经本基类下方三个方法统一换算，禁止自行散落 "- Top" 运算。

    /// <summary>在编辑器坐标系绘制子段落（内部完成 块坐标系 → 段落坐标 的平移）</summary>
    protected void PaintParagraph(ICanvas canvas, MarkdownParagraphElement paragraph)
    {
        canvas.Save();
        canvas.Translate(paragraph.Left - Left, paragraph.Top - Top);
        paragraph.Paint(canvas);
        canvas.Restore();
    }

    /// <summary>在编辑器坐标系的叠加层上绘制子段落光标/选区（同 PaintParagraph 的换算约定）</summary>
    protected void PaintParagraphOverlay(
        ICanvas canvas, MarkdownParagraphElement paragraph, MarkdownParagraphElement? activeParagraph, bool hasFocus)
    {
        canvas.Save();
        canvas.Translate(paragraph.Left - Left, paragraph.Top - Top);
        paragraph.PaintOverlay(canvas, activeParagraph, hasFocus);
        canvas.Restore();
    }

    /// <summary>以本块局部坐标命中子段落，命中结果回填为段落局部坐标（HitTest 入参约定一致）</summary>
    protected MarkdownHitTestResult? HitTestParagraph(MarkdownParagraphElement paragraph, float x, float y)
    {
        var hit = paragraph.HitTest(x - (paragraph.Left - Left), y - (paragraph.Top - Top));
        return hit.HasValue ? new MarkdownHitTestResult(this, hit.Value.X, hit.Value.Y, paragraph) : null;
    }

    public abstract void Layout(float availableWidth);
    public abstract void Paint(ICanvas canvas);
    public abstract MarkdownHitTestResult? HitTest(float x, float y);
    public abstract void Dispose();

    public virtual IEnumerable<MarkdownParagraphElement> GetEditableParagraphs()
    {
        yield break;
    }

    public virtual void PaintOverlay(ICanvas canvas, MarkdownParagraphElement? activeParagraph, bool hasFocus) { }

    public virtual bool InsertParagraphAfter(
        MarkdownParagraphElement paragraph,
        MarkdownParagraphElement insertedParagraph) => false;

    public virtual bool InsertParagraphInContainer(
        MarkdownParagraphElement paragraph,
        MarkdownParagraphElement insertedParagraph)
        => InsertParagraphAfter(paragraph, insertedParagraph);

    public virtual MarkdownParagraphElement? MergeParagraphIntoPrevious(MarkdownParagraphElement paragraph) => null;

    public virtual bool IsTrailingEmptyItem(MarkdownParagraphElement paragraph) => false;

    public virtual (MarkdownParagraphElement? LandingParagraph, bool ListEmptied) RemoveTrailingEmptyItem(
        MarkdownParagraphElement paragraph) => (null, false);

    public virtual IReadOnlyList<MarkdownParagraphElement>? GetParagraphsInContainer(
        MarkdownParagraphElement paragraph) => null;
}

public readonly struct MarkdownHitTestResult
{
    public MarkdownHitTestResult(MarkdownBlockElement block, float x, float y, object? target = null,
        MarkdownBlockElement? owner = null)
    {
        Block = block;
        X = x;
        Y = y;
        Target = target;
        Owner = owner ?? block;
    }

    public MarkdownBlockElement Block { get; }
    public float X { get; }
    public float Y { get; }
    public object? Target { get; }

    /// <summary>命中元素所属的顶层属主元素（编辑器块列表中的元素）；默认为命中元素自身，容器元素回传嵌套命中时盖章</summary>
    public MarkdownBlockElement Owner { get; }

    public Cursor? HoverCursor(IPlatformCursors cursors) => Target switch
    {
        MarkdownTaskCheckboxTarget or MarkdownCodeBlockAction => cursors.Hand,
        _ => null
    };
}

internal sealed class MarkdownTaskCheckboxTarget
{
    public MarkdownTaskCheckboxTarget(MarkdownParagraphElement paragraph)
    {
        Paragraph = paragraph;
    }

    public MarkdownParagraphElement Paragraph { get; }
}

public static class MarkdownBlockElementFactory
{
    public static MarkdownBlockElement Create(Block block)
    {
        ArgumentNullException.ThrowIfNull(block);
        return block switch
        {
            ParagraphBlock paragraph => new MarkdownParagraphElement(paragraph),
            HeadingBlock heading => new MarkdownParagraphElement(heading, heading.Level),
            FencedCodeBlock codeBlock => new MarkdownCodeBlockElement(codeBlock),
            // 表格单元格仅支持段落，含不支持子块时整表降级为占位（管道表格解析产物恒满足，属防御性校验）
            Table table => MarkdownTableBlockElement.IsSupported(table)
                ? new MarkdownTableBlockElement(table)
                : new MarkdownUnsupportedBlockElement(table),
            // 列表仅支持项内段落/嵌套列表子块，含不支持子块（引用/代码围栏等）时整列表降级为占位
            ListBlock listBlock => MarkdownListBlockElement.IsSupported(listBlock)
                ? new MarkdownListBlockElement(listBlock)
                : new MarkdownUnsupportedBlockElement(listBlock),
            // 引用块仅支持段落/标题/嵌套引用子树，含不支持的子块时整块降级为占位
            QuoteBlock quote => MarkdownQuoteBlockElement.IsSupported(quote)
                ? new MarkdownQuoteBlockElement(quote)
                : new MarkdownUnsupportedBlockElement(quote),
            ThematicBreakBlock thematicBreak => new MarkdownThematicBreakElement(thematicBreak),
            // 未知块类型回退为占位元素（参照 PixUI.AIChatBox 的 MarkdownUnsupported），不再抛异常
            _ => new MarkdownUnsupportedBlockElement(block)
        };
    }
}