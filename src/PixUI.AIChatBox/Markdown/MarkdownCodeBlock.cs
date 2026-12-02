using Markdig.Syntax;
using PixUI.Mermaid;
using TextMateSharp.Grammars;
using TextMateSharp.Internal.Grammars;

namespace PixUI.AIChatBox;

internal sealed class MarkdownCodeBlock : MarkdownBlock
{
    private const float _padding = 2f;
    private const float _doublePadding = _padding * 2f;
    private const float _cmdBarHeight = 20;
    private readonly List<CodeLineInfo> _lines = [];
    private string? _language;
    private IParagraph? _languageParagraph;
    private IPicture? _picture;

    internal override float Height => _picture != null
        ? _picture.CullRect.Height + _cmdBarHeight + _doublePadding
        : _lines.Sum(l => l.Height) + _cmdBarHeight + _doublePadding;

    internal override void Build(Block node, float availableWidth)
    {
        foreach (var oldLine in _lines)
            oldLine.Paragraph?.Dispose();
        _lines.Clear();

        var codeNode = (FencedCodeBlock)node;
        _language = codeNode.Info;
        BuildLanguageParagraph();

        if (codeNode.Lines.Count == 0) return;
        if (TryBuildMermaid(codeNode)) return;

        //TODO: 因仅追加考虑只处理追加的行
        var gramma = CodeTokenizer.GetGramma(_language);
        if (gramma == null)
            BuildWithoutGramma(codeNode);
        else
            BuildWithGramma(codeNode, gramma);
    }

    private bool TryBuildMermaid(FencedCodeBlock codeNode)
    {
        if (codeNode.IsOpen || _language != "mermaid")
            return false;

        var text = codeNode.Lines.ToString();
        try
        {
            _picture = PixMermaidRenderer.RenderPicture(text);
        }
        catch (NotImplementedException ex)
        {
            if (ex.Message == nameof(Mermaider.Models.DiagramType.Mindmap))
                return false; //不支持ascii
            //Fallback to ascii diagram
            var asciiMermaid = Mermaider.MermaidRenderer.RenderAscii(text);
            BuildAsciiMermaid(asciiMermaid);
        }
        catch (Exception)
        {
            return false;
        }

        return true;
    }

    private void BuildAsciiMermaid(string ascii)
    {
        using var pb = ParagraphBuilder.Create(ChatBoxTheme.ParagraphStyle);
        using var textStyle = TextStyle.Create();
        textStyle.Color = CodeTokenizer.EditorForeground;
        pb.PushStyle(textStyle);
        pb.AddText(ascii);
        pb.Pop();
        var ph = pb.Build();
        ph.Layout(float.MaxValue);
        _lines.Add(new CodeLineInfo() { Paragraph = ph });
    }

    private void BuildLanguageParagraph()
    {
        if (string.IsNullOrEmpty(_language)) return;

        using var pb = ParagraphBuilder.Create(ChatBoxTheme.ParagraphStyle);
        using var textStyle = TextStyle.Create();
        textStyle.Color = CodeTokenizer.EditorForeground;
        pb.PushStyle(textStyle);
        pb.AddText(_language);
        pb.Pop();
        _languageParagraph = pb.Build();
        _languageParagraph.Layout(float.MaxValue);
    }

    private void BuildWithoutGramma(FencedCodeBlock node)
    {
        using var textStyle = TextStyle.Create();
        textStyle.Color = CodeTokenizer.EditorForeground;
        for (var i = 0; i < node.Lines.Count; i++)
        {
            var line = node.Lines.Lines[i];
            IParagraph? lineParagraph = null;
            if (!line.Slice.IsEmpty)
            {
                using var pb = ParagraphBuilder.Create(ChatBoxTheme.ParagraphStyle);
                pb.PushStyle(textStyle);
                pb.AddText(line.Slice.AsSpan());
                pb.Pop();
                lineParagraph = pb.Build();
                lineParagraph.Layout(float.MaxValue);
            }

            _lines.Add(new CodeLineInfo() { Paragraph = lineParagraph });
        }
    }

    private void BuildWithGramma(FencedCodeBlock node, IGrammar grammar)
    {
        IStateStack? ruleStack = null;
        for (var i = 0; i < node.Lines.Count; i++)
        {
            var line = node.Lines.Lines[i];
            IParagraph? lineParagraph = null;
            var slice = line.Slice;
            if (slice is { Text: not null, IsEmpty: false })
            {
                using var pb = ParagraphBuilder.Create(ChatBoxTheme.ParagraphStyle);
                var span = slice.Text.AsMemory(slice.Start, slice.Length);
                var result = grammar.TokenizeLine2(span, ruleStack, TimeSpan.MaxValue);
                ruleStack = result.RuleStack;

                var tokens = result.Tokens;
                for (int j = 0; j < tokens.Length; j += 2)
                {
                    int startIndex = tokens[j];
                    int endIndex = j + 2 < tokens.Length ? tokens[j + 2] : slice.Length;
                    int metadata = tokens[j + 1];

                    int foregroundId = EncodedTokenAttributes.GetForeground(metadata);
                    // var fontStyle = EncodedTokenAttributes.GetFontStyle(metadata);
                    // int backgroundId = EncodedTokenAttributes.GetBackground(metadata);

                    var textColor = CodeTokenizer.GetColor(foregroundId);

                    var textStyle = TextStyle.Create();
                    textStyle.Color = textColor;
                    textStyle.FontSize = ChatBoxTheme.FontSize;
                    pb.PushStyle(textStyle);
                    pb.AddText(slice.AsSpan()[startIndex..endIndex]);
                    pb.Pop();
                }

                lineParagraph = pb.Build();
                lineParagraph.Layout(float.MaxValue);
            }

            _lines.Add(new CodeLineInfo() { Paragraph = lineParagraph });
        }
    }

    internal override void Relayout(float availableWidth) { }

    internal override void OnPaint(ICanvas canvas, ChatBoxController controller)
    {
        var background = CodeTokenizer.EditorBackground;
        if (background == ChatBoxTheme.BackgroundColor)
            background = ChatBoxTheme.IsDarkTheme
                ? Color.Lerp(background, new Color(0xFF, 0xFF, 0xFF, background.Alpha), 0.1)!.Value
                : Color.Lerp(background, new Color(0, 0, 0, background.Alpha), 0.1)!.Value;

        var rect = Rect.FromLTWH(_padding, _padding, controller.Width - _doublePadding, Height - _doublePadding);
        canvas.Save();
        canvas.ClipRect(rect);

        //draw border and background
        var round = RRect.FromRectAndRadius(rect, 3, 3);
        canvas.DrawRRect(round, Paint.Shared(background));

        var offsetY = _padding;
        //draw command bar
        if (_languageParagraph != null)
            canvas.DrawParagraph(_languageParagraph, 5, offsetY);
        offsetY += _cmdBarHeight;
        canvas.DrawLine(rect.X, offsetY, rect.Right, offsetY,
            Paint.Shared(CodeTokenizer.EditorForeground, PaintStyle.Stroke));

        //draw lines or diagram
        if (_picture != null)
        {
            canvas.DrawPicture(_picture, 0, offsetY);
        }
        else
        {
            foreach (var line in _lines)
            {
                canvas.Translate(0, offsetY);
                if (line.Paragraph != null)
                    canvas.DrawParagraph(line.Paragraph, 5, 0);
                canvas.Translate(0, -offsetY);
                offsetY += line.Height;
            }
        }

        canvas.Restore();
    }

    private readonly struct CodeLineInfo
    {
        public IParagraph? Paragraph { get; init; } //null = empty line
        public float Height => Paragraph?.Height ?? 16 /*TODO: empty line height*/;
    }
}