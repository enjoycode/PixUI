using Markdig.Syntax;

namespace PixUI.AIChatBox;

internal sealed class MarkdownThematicBreak : MarkdownBlock
{
    internal override float Height => 16;
    private float _availableWidth;

    internal override void Build(Block node, float availableWidth) => _availableWidth = availableWidth;
    internal override void Relayout(float availableWidth) => _availableWidth = availableWidth;

    internal override void OnPaint(ICanvas canvas, ChatBoxController controller)
    {
        // 横线宽度用布局宽度：嵌套上下文（引用/列表内）不溢出 controller.Width
        canvas.DrawLine(0, Height / 2, _availableWidth, Height / 2,
            Paint.Shared(ChatBoxTheme.HorizontalRuleColor, PaintStyle.Stroke, 1));
    }
}