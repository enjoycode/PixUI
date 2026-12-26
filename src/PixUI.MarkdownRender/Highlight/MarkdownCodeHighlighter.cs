using TextMateSharp.Grammars;
using TextMateSharp.Internal.Grammars;
using TextMateSharp.Registry;

namespace PixUI.MarkdownRender;

/// <summary>
/// 代码块语法高亮：合并聊天侧旧 CodeTokenizer 与编辑器旧 CodeHighlighter（两侧原本各持一个
/// TextMateSharp LightPlus Registry，重复加载）。语法/颜色/增量规则栈缓存均 static 共享。
/// 注意：mermaid 语言不走高亮（由 IMarkdownCodePreviewRenderer 预览承载）。
/// </summary>
public sealed class MarkdownCodeHighlighter
{
    private static readonly TimeSpan RuleTimeout = TimeSpan.FromMilliseconds(100);
    private static readonly Registry Registry = new(new RegistryOptions(ThemeName.LightPlus));
    private static readonly TextMateSharp.Themes.Theme Theme = Registry.GetTheme();
    private static readonly Dictionary<string, IGrammar?> GrammarCache = [];
    private static readonly Dictionary<int, Color> ColorCache = [];

    private static readonly Color DefaultColorValue = ResolveDefaultColor();

    /// <summary>无高亮 token 时的默认色：LightPlus editor.foreground（解析失败回退黑色）</summary>
    public static Color DefaultColor => DefaultColorValue;

    private readonly IGrammar? _grammar;
    private readonly List<IStateStack?> _lineStates = [null];
    private readonly List<CodeLineTokens?> _tokenCache = [];
    private int _tokenizedUpTo;

    public MarkdownCodeHighlighter(string? language)
    {
        _grammar = LoadGrammar(language);
    }

    public bool HasGrammar => _grammar != null;

    public void InvalidateFrom(int line)
    {
        line = Math.Max(0, line);
        _tokenizedUpTo = Math.Min(_tokenizedUpTo, line);
        if (_lineStates.Count > _tokenizedUpTo + 1)
            _lineStates.RemoveRange(_tokenizedUpTo + 1, _lineStates.Count - _tokenizedUpTo - 1);
        if (_tokenCache.Count > _tokenizedUpTo)
            _tokenCache.RemoveRange(_tokenizedUpTo + 1, _tokenCache.Count - _tokenizedUpTo - 1);
    }

    public CodeLineTokens? GetTokens(int line) =>
        line >= 0 && line < _tokenCache.Count ? _tokenCache[line] : null;

    public void TokenizeRange(IReadOnlyList<string> lines, int start, int end)
    {
        if (_grammar == null) return;
        start = Math.Clamp(start, 0, lines.Count);
        end = Math.Clamp(end, 0, lines.Count);
        if (end <= start) return;

        if (_tokenizedUpTo > lines.Count)
        {
            _tokenizedUpTo = lines.Count;
            _tokenCache.RemoveRange(lines.Count, Math.Max(0, _tokenCache.Count - lines.Count));
            if (_lineStates.Count > _tokenizedUpTo + 1)
                _lineStates.RemoveRange(_tokenizedUpTo + 1, _lineStates.Count - _tokenizedUpTo - 1);
        }

        while (_tokenCache.Count < lines.Count) _tokenCache.Add(null);

        while (_tokenizedUpTo < end)
        {
            var index = _tokenizedUpTo;
            var state = _lineStates[index];
            var result = _grammar.TokenizeLine2(lines[index].AsMemory(), state, RuleTimeout);
            _lineStates.Add(result.RuleStack);
            _tokenCache[index] = BuildTokens(lines[index], result.Tokens);
            _tokenizedUpTo = index + 1;
        }
    }

    private CodeLineTokens BuildTokens(string lineText, int[]? tokens)
    {
        var spans = new List<CodeTokenSpan>();
        if (tokens == null)
        {
            if (lineText.Length > 0)
                spans.Add(new CodeTokenSpan(0, lineText.Length, DefaultColor));
            return new CodeLineTokens(spans.ToArray());
        }

        var position = 0;
        for (var i = 0; i + 1 < tokens.Length; i += 2)
        {
            var start = Math.Clamp(tokens[i], position, lineText.Length);
            var end = i + 3 < tokens.Length
                ? Math.Clamp(tokens[i + 2], start, lineText.Length)
                : lineText.Length;
            if (end <= start) continue;
            if (start > position)
                spans.Add(new CodeTokenSpan(position, start - position, DefaultColor));
            spans.Add(new CodeTokenSpan(start, end - start, ResolveColor(tokens[i + 1])));
            position = end;
        }

        if (position < lineText.Length)
            spans.Add(new CodeTokenSpan(position, lineText.Length - position, DefaultColor));

        return new CodeLineTokens(spans.ToArray());
    }

    private static Color ResolveColor(int metadata)
    {
        var colorId = EncodedTokenAttributes.GetForeground(metadata);
        if (colorId <= 0) return DefaultColorValue;
        if (!ColorCache.TryGetValue(colorId, out var color))
        {
            var hex = Theme.GetColor(colorId);
            color = !string.IsNullOrEmpty(hex) && Color.TryParse(hex, out var parsed) ? parsed : DefaultColorValue;
            ColorCache[colorId] = color;
        }

        return color;
    }

    private static IGrammar? LoadGrammar(string? language)
    {
        var scopeName = language?.Trim().ToLowerInvariant() switch
        {
            "csharp" or "cs" or "c#" => "source.cs",
            "json" => "source.json",
            "javascript" or "js" => "source.js",
            "typescript" or "ts" => "source.ts",
            "python" or "py" => "source.python",
            "html" => "text.html.basic",
            "css" => "source.css",
            "yaml" or "yml" => "source.yaml",
            _ => null
        };

        if (scopeName == null) return null;
        if (!GrammarCache.TryGetValue(scopeName, out var grammar))
        {
            grammar = Registry.LoadGrammar(scopeName);
            GrammarCache[scopeName] = grammar;
        }

        return grammar;
    }

    private static Color ResolveDefaultColor()
    {
        try
        {
            var hex = Theme.GetGuiColorDictionary()["editor.foreground"];
            if (!string.IsNullOrEmpty(hex) && Color.TryParse(hex, out var parsed))
                return parsed;
        }
        catch (Exception ex)
        {
            Log.Debug($"MarkdownCodeHighlighter: resolve editor.foreground failed, fallback to black. {ex.Message}");
        }

        return new Color(0xFF000000);
    }
}