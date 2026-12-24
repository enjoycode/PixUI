using Markdig.Syntax;

namespace PixUI.Markdown;

/// <summary>
/// 分隔线（thematic break，即 Markdown 中单独成行的 ---/*** /___）：自绘一条水平线；
/// 无可编辑段落，命中后走通用的整块选择/删除路径
/// </summary>
internal sealed class MarkdownThematicBreakElement : MarkdownBlockElement
{
    private const float RuleHeight = 16;

    public MarkdownThematicBreakElement(ThematicBreakBlock block) : base(block)
    {
    }

    public override void Layout(float availableWidth)
    {
        Width = availableWidth;
        Height = RuleHeight;
    }

    public override void Paint(ICanvas canvas)
    {
        canvas.DrawLine(0, Height / 2, Width, Height / 2,
            global::PixUI.Paint.Shared(MarkdownPalette.HorizontalRule, PaintStyle.Stroke, 1));
    }

    public override MarkdownHitTestResult? HitTest(float x, float y)
    {
        if (x < 0 || x > Width || y < 0 || y > Height)
            return null;

        return new MarkdownHitTestResult(this, x, y);
    }

    public override void Dispose()
    {
    }
}
