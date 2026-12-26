using Markdig.Extensions.TaskLists;
using Markdig.Syntax.Inlines;

namespace PixUI.MarkdownRender;

/// <summary>
/// Markdig inline 树 → MarkdownSpan 序列，两个宿主共用：
/// 聊天侧段落/标题构建用它（替代旧 ContainerInlineBuilder），编辑器侧 ReadInline 用它
/// （任务列表前缀提取仍由宿主负责）。未知 inline 节点宽容跳过（聊天侧旧实现抛 NotImplementedException）。
/// </summary>
public static class MarkdownInlineWalker
{
    /// <summary>整棵 ContainerInline → span 序列（相邻同格式段已合并）</summary>
    public static List<MarkdownSpan> Walk(ContainerInline? inline)
    {
        var spans = new List<MarkdownSpan>();
        AppendTo(spans, inline);
        return spans;
    }

    /// <summary>追加式入口：继承外部格式/链接上下文（编辑器 InsertParsedInlines 等场景复用）</summary>
    public static void AppendTo(List<MarkdownSpan> sink, ContainerInline? inline,
        MarkdownInlineFormat inherited = MarkdownInlineFormat.None,
        string? linkUrl = null, string? linkTitle = null)
    {
        if (inline == null) return;
        var child = inline.FirstChild;
        while (child != null)
        {
            switch (child)
            {
                case LiteralInline literal:
                    AppendSpan(sink, literal.Content.ToString(), inherited, linkUrl, linkTitle);
                    break;
                case EmphasisInline emphasis:
                    BuildEmphasis(sink, emphasis, inherited, linkUrl, linkTitle);
                    break;
                case CodeInline code:
                    // 代码段不再叠加其他格式（两侧现状一致）
                    AppendSpan(sink, code.ContentSpan.ToString(), MarkdownInlineFormat.Code, linkUrl, linkTitle);
                    break;
                case TaskList:
                    // 任务复选框由列表元素绘制，walker 仅跳过节点（文本前导空格由宿主修剪）
                    break;
                case LineBreakInline:
                    AppendSpan(sink, "\n", inherited, linkUrl, linkTitle);
                    break;
                case LinkInline link:
                    BuildLink(sink, link, inherited);
                    break;
                case HtmlInline html:
                    // TODO: 命中占位；暂保留聊天侧现状（Tag 文本原样渲染）
                    AppendSpan(sink, html.Tag, inherited, linkUrl, linkTitle);
                    break;
                case HtmlEntityInline entity:
                    AppendSpan(sink, entity.Transcoded.Text, inherited, linkUrl, linkTitle);
                    break;
                case ContainerInline container:
                    AppendTo(sink, container, inherited, linkUrl, linkTitle);
                    break;
                default:
                    Log.Debug($"MarkdownInlineWalker: unknown inline {child.GetType().Name} skipped");
                    break;
            }

            child = child.NextSibling;
        }
    }

    private static void BuildEmphasis(List<MarkdownSpan> sink, EmphasisInline emphasis,
        MarkdownInlineFormat inherited, string? linkUrl, string? linkTitle)
    {
        if (emphasis.FirstChild == null) return;

        var format = inherited;
        if (emphasis.DelimiterChar is '*' or '_')
        {
            // count 位运算覆盖常见计数：1→斜体、2→粗体、3→粗斜体
            if ((emphasis.DelimiterCount & 1) == 1) format |= MarkdownInlineFormat.Italic;
            if (emphasis.DelimiterCount >= 2) format |= MarkdownInlineFormat.Bold;
        }
        else if (emphasis.DelimiterChar is '~' && emphasis.DelimiterCount >= 2)
            format |= MarkdownInlineFormat.Strike;

        AppendTo(sink, emphasis, format, linkUrl, linkTitle);
    }

    private static void BuildLink(List<MarkdownSpan> sink, LinkInline link, MarkdownInlineFormat inherited)
    {
        if (link.FirstChild != null)
        {
            // 子级文本优先（链接文本可含粗体/代码等格式）
            AppendTo(sink, link, inherited, link.Url, link.Title);
        }
        else if (!string.IsNullOrEmpty(link.Url))
        {
            // 无子级：回退 Url 文本（聊天侧旧占位行为）
            AppendSpan(sink, link.Url, inherited, link.Url, link.Title);
        }
    }

    private static void AppendSpan(List<MarkdownSpan> sink, string text, MarkdownInlineFormat format,
        string? linkUrl, string? linkTitle)
    {
        if (text.Length == 0) return;

        if (sink.Count > 0)
        {
            var last = sink[^1];
            if (last.Format == format && last.LinkUrl == linkUrl && last.LinkTitle == linkTitle)
            {
                // 相邻同 (Format, LinkUrl, LinkTitle) 合并，减少 PushStyle 次数
                sink[^1] = new MarkdownSpan(last.Text + text, format, linkUrl, linkTitle);
                return;
            }
        }

        sink.Add(new MarkdownSpan(text, format, linkUrl, linkTitle));
    }
}