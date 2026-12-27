using Markdig.Extensions.TaskLists;
using Markdig.Syntax;

namespace PixUI.AIChatBox;

internal sealed class MarkdownParagraph : MarkdownBlock
{
    private IParagraph? _paragraph;
    private List<MarkdownSpan> _spans = [];

    internal override float Height => _paragraph?.Height ?? 0;

    internal float Width => _paragraph?.LongestLine ?? 0;

    /// <summary>段落最大固有宽（不随当前排版宽度变化；共享表格固有列宽测量用）</summary>
    internal float MaxIntrinsicWidth => _paragraph?.MaxIntrinsicWidth ?? 0;

    /// <summary>排版后首行高度（列表标记按首行对齐用；未排版或无行时回退总高）</summary>
    internal float FirstLineHeight =>
        _paragraph is { Lines: > 0 } ? (float)_paragraph.GetLineMetricsAt(0).Height : Height;

    internal override void Build(Block node, float availableWidth)
    {
        _paragraph?.Dispose();
        _paragraph = null;
        var paraNode = (ParagraphBlock)node;
        var inline = paraNode.Inline;
        if (inline?.FirstChild == null) return;

        _spans = MarkdownInlineWalker.Walk(inline);
        if (inline.FirstChild is TaskList)
            TrimLeadingWhitespace(_spans);
        _paragraph = MarkdownTypography.BuildParagraph(_spans, availableWidth);
    }

    internal override void Relayout(float availableWidth)
    {
        if (_paragraph == null || (_paragraph.Lines <= 1 && Width <= availableWidth)) return;
        _paragraph?.Layout(availableWidth);
    }

    internal override void OnPaint(ICanvas canvas, ChatBoxController controller)
    {
        if (_paragraph == null) return;

        canvas.DrawParagraph(_paragraph, 0, 0);
        MarkdownTypography.PaintStrikethrough(canvas, _paragraph, _spans);
    }

    internal override void Dispose() => _paragraph?.Dispose();

    /// <summary>任务列表复选框后的前导空格（Markdig 在 TaskList 后留 " " 字面量）；只修剪首个非空段</summary>
    private static void TrimLeadingWhitespace(List<MarkdownSpan> spans)
    {
        for (var i = 0; i < spans.Count; i++)
        {
            var trimmed = spans[i].Text.TrimStart();
            if (trimmed.Length == 0) continue;

            if (trimmed.Length < spans[i].Text.Length)
                spans[i] = new MarkdownSpan(trimmed, spans[i].Format, spans[i].LinkUrl, spans[i].LinkTitle);
            break;
        }
    }
}