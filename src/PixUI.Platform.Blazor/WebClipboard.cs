using System.Runtime.Versioning;

namespace PixUI.Platform.Blazor;

[SupportedOSPlatform("browser")]
public sealed class WebClipboard : IPlatformClipboard
{
    public ValueTask WriteText(UIWindow? owner, string text) => new(WebBrowser.ClipboardWriteText(text));

    public ValueTask<string?> ReadText(UIWindow? owner) => new(WebBrowser.ClipboardReadText());
}