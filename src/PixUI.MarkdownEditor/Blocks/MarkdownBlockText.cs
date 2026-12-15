using Markdig.Extensions.TaskLists;
using Markdig.Syntax.Inlines;
using System.Text;

namespace PixUI.Markdown;

internal static class MarkdownBlockText
{
    public static string FromInline(ContainerInline? inline)
    {
        if (inline == null) return string.Empty;

        var builder = new StringBuilder();
        AppendInline(builder, inline);
        return builder.ToString();
    }

    private static void AppendInline(StringBuilder builder, ContainerInline inline)
    {
        for (var child = inline.FirstChild; child != null; child = child.NextSibling)
        {
            switch (child)
            {
                case LiteralInline literal:
                    builder.Append(literal.Content.ToString());
                    break;
                case CodeInline code:
                    builder.Append(code.Content);
                    break;
                case LineBreakInline:
                    builder.AppendLine();
                    break;
                case TaskList:
                    break;
                case ContainerInline nested:
                    AppendInline(builder, nested);
                    break;
                case HtmlInline html:
                    builder.Append(html.Tag);
                    break;
            }
        }
    }
}
