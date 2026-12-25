using Markdig.Syntax;

namespace PixUI.AIChatBox;

internal sealed class MarkdownQuote : MarkdownBlock
{
    private readonly List<MarkdownBlock> _blocks = [];
    private const float QUOTE_WIDTH = 4f;

    // 与 MarkdownEditor 引用布局对齐：嵌套引用子级附加缩进（竖条不贴上父文字）、子块间距
    private const float NestedQuoteIndent = 4f;
    private const float ChildSpacing = 2f;
    private float _availableWidth;

    internal override float Height =>
        _blocks.Sum(b => b.Height) + Math.Max(0, _blocks.Count - 1) * ChildSpacing;

    internal override void Build(Block node, float availableWidth)
    {
        var quoteNode = (QuoteBlock)node;
        _availableWidth = availableWidth;

        // 重建前清理旧子块（流式追加每次新建实例，此处防原地重建重复）
        _blocks.ForEach(b => b.Dispose());
        _blocks.Clear();
        foreach (var child in quoteNode)
        {
            var block = MarkdownElement.CreateBlock(child);
            block.Build(child, availableWidth - ChildInset(block));
            _blocks.Add(block);
        }
    }

    internal override void Relayout(float availableWidth)
    {
        _availableWidth = availableWidth;
        foreach (var block in _blocks)
        {
            block.Relayout(availableWidth - ChildInset(block));
        }
    }

    internal override void OnPaint(ICanvas canvas, ChatBoxController controller)
    {
        //draw quote
        var rect = Rect.FromLTWH(0, 0, _availableWidth, Height);
        canvas.DrawRect(rect, Paint.Shared(ChatBoxTheme.QuoteBackgroundColor));
        rect = Rect.FromLTWH(0, 0, QUOTE_WIDTH, Height);
        canvas.DrawRect(rect, Paint.Shared(ChatBoxTheme.QuoteColor));

        //draw children
        var offsetY = 0f;
        for (var i = 0; i < _blocks.Count; i++)
        {
            var block = _blocks[i];
            var inset = ChildInset(block);
            canvas.Translate(inset, offsetY);
            block.OnPaint(canvas, controller);
            canvas.Translate(-inset, -offsetY);
            offsetY += block.Height + (i < _blocks.Count - 1 ? ChildSpacing : 0f);
        }
    }

    /// <summary>子块水平内缩：引用竖条宽度；嵌套引用子级附加缩进（与 MarkdownEditor 对齐）</summary>
    private float ChildInset(MarkdownBlock block) =>
        QUOTE_WIDTH + (block is MarkdownQuote ? NestedQuoteIndent : 0f);

    internal override void Dispose()
    {
        foreach (var block in _blocks)
            block.Dispose();
    }
}