namespace PixUI.MarkdownRender;

/// <summary>
/// 代码块预览渲染器（mermaid 等）：编辑器经构造函数注入、聊天侧内部持有实现。
/// 自 MarkdownEditor 旧同名接口迁入，结果类型补 Text 纯文本回退（承载聊天侧 ascii mermaid）。
/// </summary>
public interface IMarkdownCodePreviewRenderer
{
    bool CanRender(string language);
    MarkdownCodePreviewResult Render(string language, string source, float availableWidth);
}