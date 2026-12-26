namespace PixUI.MarkdownRender;

/// <summary>单个语法高亮 token 区间（颜色已解析自 TextMateSharp 主题）</summary>
public readonly struct CodeTokenSpan
{
    public CodeTokenSpan(int start, int length, Color color)
    {
        Start = start;
        Length = length;
        Color = color;
    }

    public int Start { get; }
    public int Length { get; }
    public Color Color { get; }
}

/// <summary>一行代码的高亮结果</summary>
public sealed class CodeLineTokens
{
    public CodeLineTokens(CodeTokenSpan[] spans)
    {
        Spans = spans;
    }

    public CodeTokenSpan[] Spans { get; }
}