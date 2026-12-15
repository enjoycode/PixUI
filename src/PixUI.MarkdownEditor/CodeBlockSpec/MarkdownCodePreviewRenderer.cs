namespace PixUI.Markdown;

public interface IMarkdownCodePreviewRenderer
{
    bool CanRender(string language);
    MarkdownCodePreviewResult Render(string language, string source, float availableWidth);
}

public readonly record struct MarkdownCodePreviewResult(IPicture? Picture, string? Error)
{
    public static MarkdownCodePreviewResult Success(IPicture picture) =>
        new(picture ?? throw new ArgumentNullException(nameof(picture)), null);

    public static MarkdownCodePreviewResult Failure(string error) =>
        new(null, string.IsNullOrWhiteSpace(error)
            ? throw new ArgumentException("An error description is required.", nameof(error))
            : error);

    public bool IsSuccess => Picture != null && Error == null;
}
