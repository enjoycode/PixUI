namespace PixUI.MarkdownRender;

/// <summary>
/// 预览渲染结果：图片（Picture）/ 错误（Error）/ 纯文本（Text，如聊天侧 ascii mermaid 回退）三态。
/// </summary>
public readonly record struct MarkdownCodePreviewResult(IPicture? Picture, string? Error, string? Text)
{
    public static MarkdownCodePreviewResult Success(IPicture picture) =>
        new(picture ?? throw new ArgumentNullException(nameof(picture)), null, null);

    public static MarkdownCodePreviewResult Failure(string error) =>
        new(null, string.IsNullOrWhiteSpace(error)
            ? throw new ArgumentException("An error description is required.", nameof(error))
            : error, null);

    /// <summary>纯文本产物（无图片）：聊天侧 mermaid ascii 回退用；编辑器侧按失败处理</summary>
    public static MarkdownCodePreviewResult TextOnly(string text) =>
        new(null, null, string.IsNullOrWhiteSpace(text)
            ? throw new ArgumentException("Text is required.", nameof(text))
            : text);

    public bool IsSuccess => Picture != null && Error == null;
}