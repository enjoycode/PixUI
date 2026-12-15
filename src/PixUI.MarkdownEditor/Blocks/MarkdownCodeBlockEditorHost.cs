using Markdig.Helpers;
using Markdig.Syntax;
using PixUI.CodeEditor;

namespace PixUI.Markdown;

internal sealed class MarkdownCodeBlockEditorHost : SingleChildWidget
{
    private readonly FencedCodeBlock _codeBlock;
    private readonly Action _onCodeChanged;
    private float _top;

    internal MarkdownCodeBlockEditorHost(FencedCodeBlock codeBlock, float top, Action onCodeChanged)
    {
        _codeBlock = codeBlock;
        _top = top;
        _onCodeChanged = onCodeChanged;
        IsLayoutTight = false;

        var language = GetLanguage(codeBlock.Info);
        var buffer = new ImmutableTextBuffer();
        Controller = new CodeEditorController(
            $"Markdown.{language ?? "code"}",
            buffer,
            new MarkdownTextMateSyntaxParser(language));
        Controller.Document.Open(GetSource(codeBlock));
        Controller.Document.DocumentChanged += OnDocumentChanged;

        EditorWidget = new CodeEditorWidget(Controller, overlayOnlyWhenFocused: true);
        Child = EditorWidget;
    }

    internal CodeEditorController Controller { get; }
    internal CodeEditorWidget EditorWidget { get; }

    protected override Point LayoutLocation => new(0, _top);

    public override bool ContainsPoint(float x, float y) =>
        IsVisible && base.ContainsPoint(x, y);

    internal void SetBlockTop(float top) => _top = top;

    public override void VisitChildren<TVisitor>(ref TVisitor visitor)
    {
        if (Child != null)
            visitor.Visit(Child);
    }

    private void OnDocumentChanged(DocumentEventArgs e)
    {
        _codeBlock.Lines = new StringLineGroup(Controller.Document.TextContent);
        _onCodeChanged();
    }

    protected override void DisposeInternal()
    {
        Controller.Document.DocumentChanged -= OnDocumentChanged;
        Controller.Dispose();
        base.DisposeInternal();
    }

    internal static string GetSource(FencedCodeBlock block) =>
        block.Lines.ToString().TrimEnd('\r', '\n');

    internal static string? GetLanguage(string? info)
    {
        if (string.IsNullOrWhiteSpace(info)) return null;
        return info.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
    }
}
