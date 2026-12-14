using TextMateSharp.Grammars;
using TextMateSharp.Internal.Grammars;
using TextMateSharp.Registry;
using PixUI.CodeEditor;

namespace PixUI.Markdown;

internal sealed class MarkdownTextMateSyntaxParser : ISyntaxParser
{
    private const int CommentTokenType = 1;
    private const int StringTokenType = 2;
    private const int RegexTokenType = 3;
    private static readonly Registry Registry = new(new RegistryOptions(ThemeName.LightPlus));

    private readonly IGrammar? _grammar;
    private readonly List<IStateStack?> _lineStates = [];
    private int _dirtyStartLine;

    public MarkdownTextMateSyntaxParser(string? language)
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
        _grammar = scopeName == null ? null : Registry.LoadGrammar(scopeName);
    }

    public bool HasSyntaxError => false;
    public PixUI.CodeEditor.Document Document { get; set; } = null!;

    public void BeginEdit(int offset, int length, int textLength)
    {
        if (Document != null!)
            _dirtyStartLine = Math.Min(_dirtyStartLine, Document.OffsetToPosition(offset).Line);
    }

    public void EndEdit(int offset, int length, int textLength) { }

    public char? GetAutoClosingPairs(char ch) => null;
    public bool IsBlockStartBracket(char ch) => false;
    public bool IsBlockEndBracket(char ch) => false;

    public ValueTask<(int, int)> ParseAndTokenize()
    {
        var lineCount = Math.Max(1, Document.TotalNumberOfLines);
        var startLine = Math.Clamp(_dirtyStartLine, 0, lineCount - 1);
        while (_lineStates.Count > startLine)
            _lineStates.RemoveAt(_lineStates.Count - 1);

        IStateStack? state = startLine > 0 && _lineStates.Count >= startLine
            ? _lineStates[startLine - 1]
            : null;

        for (var lineNumber = startLine; lineNumber < lineCount; lineNumber++)
        {
            var line = Document.GetLineSegment(lineNumber);
            line.BeginTokenize();
            var text = Document.GetText(line.Offset, line.Length);
            if (_grammar != null)
            {
                var result = _grammar.TokenizeLine2(text.AsMemory(), state, TimeSpan.FromMilliseconds(100));
                state = result.RuleStack;
                AddTokens(line, result.Tokens);
            }
            else if (line.Length > 0)
            {
                line.AddToken(TokenType.Unknown, line.Offset, line.Length);
            }

            line.EndTokenize();
            _lineStates.Add(state);
        }

        _dirtyStartLine = lineCount;
        return ValueTask.FromResult((startLine, lineCount));
    }

    private static void AddTokens(LineSegment line, int[] tokens)
    {
        for (var index = 0; index < tokens.Length; index += 2)
        {
            var start = Math.Clamp(tokens[index], 0, line.Length);
            var end = index + 2 < tokens.Length
                ? Math.Clamp(tokens[index + 2], start, line.Length)
                : line.Length;
            if (end <= start) continue;

            var metadata = tokens[index + 1];
            var type = EncodedTokenAttributes.GetTokenType(metadata);
            var tokenType = type switch
            {
                CommentTokenType => TokenType.Comment,
                StringTokenType or RegexTokenType => TokenType.LiteralString,
                _ => TokenTypeFromForeground(metadata)
            };
            line.AddToken(tokenType, line.Offset + start, end - start);
        }
    }

    private static TokenType TokenTypeFromForeground(int metadata)
    {
        var color = Registry.GetTheme().GetColor(EncodedTokenAttributes.GetForeground(metadata));
        return color.ToUpperInvariant() switch
        {
            "#0000FF" or "#AF00DB" => TokenType.Keyword,
            "#098658" => TokenType.LiteralNumber,
            "#267F99" => TokenType.Type,
            "#795E26" => TokenType.Function,
            _ => TokenType.Unknown
        };
    }

    public void Dispose() => _lineStates.Clear();
}
