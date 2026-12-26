using Markdig.Extensions.Tables;
using Markdig.Parsers;
using Markdig.Syntax;

namespace PixUI.AIChatBox;

internal sealed class MarkdownElement : MessageElement
{
    private readonly List<MarkdownBlock> _blocks = [];
    private string _textBuffer = string.Empty; //TODO: 待Markdig支持流式缓存

    private const float BlockSpacing = 8f; // 顶层块间距：对齐 MarkdownEditor 的 ParagraphSpacing

    internal override float Height =>
        _blocks.Sum(b => b.Height) + Math.Max(0, _blocks.Count - 1) * BlockSpacing;

    internal float Append(string markdown, ChatBoxController controller)
    {
        // 以 Height 属性前后差值作返回值：增量更新须与 Height 口径一致（含顶层块间距），
        // 否则流式累加的 H 偏矮，后续气泡会压住上一条消息末行
        var oldHeight = Height;
        var isNew = _blocks.Count == 0 || string.IsNullOrEmpty(_textBuffer);
        _textBuffer += markdown;
        var newDoc = MarkdownParser.Parse(_textBuffer, controller.MarkdownPipeline);
        if (newDoc.Count == 0)
        {
            //暂简单处理 "\n\n"的情况
            _textBuffer = string.Empty;
            return 0;
        }
        
        Block? lastNode = null;
        foreach (var node in newDoc)
        {
            var block = CreateBlock(node);
            block.Build(node, controller.Width);

            if (isNew)
            {
                _blocks.Add(block);
            }
            else
            {
                _blocks[^1].Dispose();
                _blocks[^1] = block;
            }

            isNew = true;
            lastNode = node;
        }

        if (lastNode != null)
        {
            var lastNodeIsOpen = lastNode.IsOpen;
            if (lastNode is HeadingBlock)
            {
                //特殊处理HeadingBlock，IsOpen始终为false, 只能根据是否换行来判断
                if (_textBuffer.Length <= lastNode.Span.Start + lastNode.Span.Length)
                    lastNodeIsOpen = true;
            }
            else if (lastNode is ListBlock)
            {
                //特殊处理ListBlock, 在追加嵌套的子项时IsOpen为false(子项的IsOpen=true)
                lastNodeIsOpen = true;
            }

            _textBuffer = lastNodeIsOpen ? _textBuffer[lastNode.Span.Start..] : string.Empty;
        }

        return Height - oldHeight;
    }

    internal override void OnLayout(float availableWidth)
    {
        foreach (var block in _blocks)
        {
            block.Relayout(availableWidth);
        }
    }

    internal override void OnPaint(ICanvas canvas, ChatBoxController controller)
    {
        //TODO: 仅画可见区域
        var offsetY = 0f;
        for (var i = 0; i < _blocks.Count; i++)
        {
            var block = _blocks[i];
            block.OnPaint(canvas, controller);

            // 逐块绘制后下移画布（含顶层块间距），否则所有块叠画在同一位置
            var step = block.Height + (i < _blocks.Count - 1 ? BlockSpacing : 0f);
            canvas.Translate(0, step);
            offsetY += step;
        }

        canvas.Translate(0, -offsetY);
    }

    internal static MarkdownBlock CreateBlock(Block node) => node switch
    {
        HeadingBlock => new MarkdownHeading(),
        ParagraphBlock => new MarkdownParagraph(),
        Table => new MarkdownTable(),
        FencedCodeBlock => new MarkdownCodeBlock(),
        ListBlock => new MarkdownList(),
        QuoteBlock => new MarkdownQuote(),
        ThematicBreakBlock => new MarkdownThematicBreak(),
        _ => new MarkdownUnsupported()
    };
}