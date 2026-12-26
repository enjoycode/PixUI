using PixUI.Mermaid;

namespace PixUI.AIChatBox;

/// <summary>
/// 聊天侧 mermaid 预览渲染器（共享 IMarkdownCodePreviewRenderer 实现）：
/// PixMermaidRenderer 直接渲染为 IPicture；未实现的图形类型回退 Mermaider ascii（TextOnly）；
/// 其余异常为 Failure，代码块回退为普通高亮渲染。
/// </summary>
internal sealed class MermaidCodePreviewRenderer : IMarkdownCodePreviewRenderer
{
    public bool CanRender(string language) =>
        string.Equals(language, "mermaid", StringComparison.OrdinalIgnoreCase);

    public MarkdownCodePreviewResult Render(string language, string source, float availableWidth)
    {
        if (!CanRender(language))
            return MarkdownCodePreviewResult.Failure("Unsupported preview language: " + language);

        try
        {
            return MarkdownCodePreviewResult.Success(PixMermaidRenderer.RenderPicture(source));
        }
        catch (NotImplementedException)
        {
            return RenderAsciiFallback(source);
        }
        catch (Exception ex)
        {
            return MarkdownCodePreviewResult.Failure(Describe(ex));
        }
    }

    /// <summary>未实现图形类型：Mermaider ascii 回退（聊天侧旧行为）；ascii 自身异常亦降级为 Failure</summary>
    private static MarkdownCodePreviewResult RenderAsciiFallback(string source)
    {
        try
        {
            var ascii = Mermaider.MermaidRenderer.RenderAscii(source);
            return string.IsNullOrWhiteSpace(ascii)
                ? MarkdownCodePreviewResult.Failure("Mermaid ascii fallback returned empty text.")
                : MarkdownCodePreviewResult.TextOnly(ascii);
        }
        catch (Exception ex)
        {
            return MarkdownCodePreviewResult.Failure(Describe(ex));
        }
    }

    private static string Describe(Exception ex) =>
        string.IsNullOrWhiteSpace(ex.Message) ? ex.GetType().Name : ex.Message;
}