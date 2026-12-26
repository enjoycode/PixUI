namespace PixUI.MarkdownRender;

/// <summary>
/// 行内格式标志（与 MarkdownEditor 旧 InlineFormat 一一对应；聊天侧旧 InlineStyle 并入：
/// Underline 两侧从未产生故移除，Link 由 MarkdownSpan.LinkUrl 表达）
/// </summary>
[Flags]
public enum MarkdownInlineFormat
{
    None = 0,
    Bold = 1,
    Italic = 2,
    Strike = 4,
    Code = 8
}

/// <summary>
/// Markdown 行内中间表示：一段同 (Format, LinkUrl, LinkTitle) 的样式化文本。
/// 由 MarkdownInlineWalker 从 Markdig inline 树产出；聊天侧直接用于段落排版，
/// 编辑器侧与其 TextRun 模型同构（字段一一对应）。
/// </summary>
public readonly struct MarkdownSpan
{
    public MarkdownSpan(string text, MarkdownInlineFormat format, string? linkUrl = null, string? linkTitle = null)
    {
        Text = text;
        Format = format;
        LinkUrl = linkUrl;
        LinkTitle = linkTitle;
    }

    public string Text { get; }
    public MarkdownInlineFormat Format { get; }

    /// <summary>非空即链接（文本仍为子节点文本；无子节点时回退 Url 文本）</summary>
    public string? LinkUrl { get; }

    public string? LinkTitle { get; }
}