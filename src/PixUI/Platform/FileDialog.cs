namespace PixUI.Platform;

public interface IPlatformFileDialog
{
    Task<OpenFileResult[]> OpenFileAsync(OpenFileOptions options);

    Task SaveFileAsync(SaveFileOptions options);
}

public readonly struct OpenFileOptions
{
    public OpenFileOptions() { }

    public string Title { get; init; } = string.Empty;

    public bool AllowMultiple { get; init; } = false;

    public int MaxFileSize { get; init; } = 2 * 1024 * 1024;
}

public readonly struct OpenFileResult
{
    public OpenFileResult() { }

    public string FileName { get; init; } = string.Empty;

    /// <summary>
    /// 待读取文件的输出流
    /// </summary>
    public Stream FileStream { get; init; } = Stream.Null;
}

public readonly struct SaveFileOptions
{
    public SaveFileOptions() { }

    public string Title { get; init; } = string.Empty;
    public string FileName { get; init; } = string.Empty;

    /// <summary>
    /// 待写入文件的输入流
    /// </summary>
    public Stream FileStream { get; init; } = Stream.Null;
}

/// <summary>
/// 文件对话框展示入口——UIWindow 接收者；widget 调用点经 Widget.Window（未挂载为 null）。
/// 窗口为 null/未挂接时优雅跳过（Open 返回空结果、Save 直接完成）。
/// </summary>
public static class FileDialogExtensions
{
    #region ====UIWindow? 接收者（显式窗口）====

    public static Task<OpenFileResult[]> OpenFileAsync(this UIWindow? window, OpenFileOptions options)
        => window?.App is { } app
            ? app.FileDialogProvider.OpenFileAsync(options)
            : Task.FromResult(Array.Empty<OpenFileResult>());

    public static Task SaveFileAsync(this UIWindow? window, SaveFileOptions options)
        => window?.App is { } app
            ? app.FileDialogProvider.SaveFileAsync(options)
            : Task.CompletedTask;

    #endregion
}
