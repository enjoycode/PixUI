using Markdig.Extensions.Tables;
using Markdig.Syntax;

namespace PixUI.Markdown;

public abstract class MarkdownBlockElement : IDisposable
{
    protected MarkdownBlockElement(Block block) { Block = block ?? throw new ArgumentNullException(nameof(block)); }

    public Block Block { get; }
    public float Width { get; protected set; }
    public float Height { get; protected set; }
    public float Top { get; internal set; }

    public abstract void Layout(float availableWidth);
    public abstract void Paint(ICanvas canvas);
    public abstract MarkdownHitTestResult? HitTest(float x, float y);
    public abstract void Dispose();

    public virtual IEnumerable<MarkdownParagraphElement> GetEditableParagraphs() { yield break; }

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
    public MarkdownHitTestResult(MarkdownBlockElement block, float x, float y, object? target = null)
    {
        Block = block;
        X = x;
        Y = y;
        Target = target;
    }

    public MarkdownBlockElement Block { get; }
    public float X { get; }
    public float Y { get; }
    public object? Target { get; }

    public Cursor? HoverCursor => Target switch
    {
        MarkdownTaskCheckboxTarget or MarkdownCodeBlockAction => Cursors.Hand,
        _ => null
    };
}

internal sealed class MarkdownTaskCheckboxTarget
{
    public MarkdownTaskCheckboxTarget(MarkdownParagraphElement paragraph) { Paragraph = paragraph; }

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
            Table table => new MarkdownTableBlockElement(table),
            ListBlock listBlock => new MarkdownListBlockElement(listBlock),
            _ => throw new NotSupportedException($"Markdown block type '{block.GetType().Name}' is not supported.")
        };
    }
}