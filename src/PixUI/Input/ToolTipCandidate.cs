namespace PixUI;

/// <summary>
/// A tooltip candidate resolved from a mouse region.
/// </summary>
public readonly struct ToolTipCandidate
{
    public ToolTipCandidate(object key, Widget content, Point? position = null, TimeSpan? showDelay = null)
    {
        Key = key ?? throw new ArgumentNullException(nameof(key));
        Content = content ?? throw new ArgumentNullException(nameof(content));
        if (showDelay is { } delay && delay < TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(showDelay));

        Position = position;
        ShowDelay = showDelay;
    }

    public object Key { get; }

    public Widget Content { get; }

    /// <summary>
    /// Optional window-relative top-left position. When omitted, the pointer position is used.
    /// </summary>
    public Point? Position { get; }

    public TimeSpan? ShowDelay { get; }
}
