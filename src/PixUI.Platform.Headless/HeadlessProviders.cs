namespace PixUI.Platform.Headless;

internal sealed class HeadlessCursor : Cursor
{
}

internal sealed class HeadlessCursors : IPlatformCursors
{
    private readonly Cursor _arrow = new HeadlessCursor();
    private readonly Cursor _hand = new HeadlessCursor();
    private readonly Cursor _move = new HeadlessCursor();
    private readonly Cursor _ibeam = new HeadlessCursor();
    private readonly Cursor _resizeLR = new HeadlessCursor();
    private readonly Cursor _resizeUD = new HeadlessCursor();
    private readonly Cursor _resizeBottomRight = new HeadlessCursor();

    public Cursor Arrow => _arrow;
    public Cursor Hand => _hand;
    public Cursor Move => _move;
    public Cursor IBeam => _ibeam;
    public Cursor ResizeLR => _resizeLR;
    public Cursor ResizeUD => _resizeUD;

    public Cursor ResizeBottomRight => _resizeBottomRight;

    public void SetCursor(Cursor cursor)
    {
    }
}

internal sealed class HeadlessClipboard : IPlatformClipboard
{
    private string? _text;

    public ValueTask WriteText(string text)
    {
        _text = text;
        return ValueTask.CompletedTask;
    }

    public ValueTask<string?> ReadText() => ValueTask.FromResult(_text);
}

internal sealed class HeadlessFileDialog : IPlatformFileDialog
{
    public Task<OpenFileResult[]> OpenFileAsync(OpenFileOptions options) =>
        Task.FromResult(Array.Empty<OpenFileResult>());

    public Task SaveFileAsync(SaveFileOptions options) => Task.CompletedTask;
}