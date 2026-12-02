using Markdig.Syntax;

namespace PixUI.AIChatBox;

internal sealed class MarkdownQuote : MarkdownBlock
{
    private readonly List<MarkdownBlock> _blocks = [];
    private const float QUOTE_WIDTH = 4f;

    internal override float Height => _blocks.Sum(b => b.Height);

    internal override void Build(Block node, float availableWidth)
    {
        var quoteNode = (QuoteBlock)node;

        foreach (var child in quoteNode)
        {
            var block = MarkdownElement.CreateBlock(child);
            block.Build(child, availableWidth - QUOTE_WIDTH);
            _blocks.Add(block);
        }
    }

    internal override void Relayout(float availableWidth)
    {
        foreach (var block in _blocks)
        {
            block.Relayout(availableWidth - QUOTE_WIDTH);
        }
    }

    internal override void OnPaint(ICanvas canvas, ChatBoxController controller)
    {
        //draw quote
        var rect = Rect.FromLTWH(0, 0, controller.Width, Height);
        canvas.DrawRect(rect, Paint.Shared(ChatBoxTheme.QuoteBackgroundColor));
        rect = Rect.FromLTWH(0, 0, QUOTE_WIDTH, Height);
        canvas.DrawRect(rect, Paint.Shared(ChatBoxTheme.QuoteColor));

        //draw children
        canvas.Translate(QUOTE_WIDTH, 0);
        var offsetY = 0f;
        foreach (var block in _blocks)
        {
            canvas.Translate(0, offsetY);
            block.OnPaint(canvas, controller);
            canvas.Translate(0, -QUOTE_WIDTH);
            offsetY += block.Height;
        }

        canvas.Translate(-QUOTE_WIDTH, 0);
    }

    internal override void Dispose()
    {
        foreach (var block in _blocks)
            block.Dispose();
    }
}