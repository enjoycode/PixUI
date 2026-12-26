using System.Globalization;
using Markdig.Helpers;
using Markdig.Syntax;

namespace PixUI.Markdown;

internal enum MarkdownCodeKeyResult
{
    NotHandled,
    Caret,
    Content
}

internal sealed class CodeEditSession
{
    public const float FontSize = 15;
    public const float LineSpace = 2;
    public const float LineHeight = FontSize + LineSpace * 2;

    internal const float BottomPadding = 8;

    public static float ContentHeight(int lineCount) =>
        Math.Max(1, lineCount) * LineHeight + BottomPadding;

    private const float CaretWidth = 1.5f;
    private const int MaxUndoSteps = 200;
    private const string TabIndentText = "    ";

    // 颜色集中于 MarkdownPalette（动态转发以支持宿主换肤）
    private static Color CodeAreaBackground => MarkdownPalette.CodeAreaBackground;
    private static Color GutterBackground => MarkdownPalette.CodeGutterBackground;
    private static Color LineNumberColor => MarkdownPalette.CodeLineNumber;
    private static Color SelectionColor => MarkdownPalette.SelectionBackground;
    private static Color CaretColor => MarkdownPalette.Caret;
    private static Color DefaultTextColor => MarkdownPalette.CodeText;

    private readonly FencedCodeBlock _codeBlock;
    private MarkdownCodeHighlighter _highlighter;
    private readonly Action _onChanged;

    /// <summary>解析所属窗口（经控制器→编辑器部件→窗口反向引用）；剪贴板路由与粘贴回投UI线程用</summary>
    private readonly Func<UIWindow?> _windowProvider;
    private readonly List<string> _lines = [];
    private readonly List<CachedLine?> _cache = [];
    private readonly Dictionary<string, IParagraph> _numberParagraphs = [];
    private readonly List<UndoSnapshot> _undoStack = [];
    private readonly List<UndoSnapshot> _redoStack = [];

    private float _digitWidth = -1;
    private float _gutterWidth = 40;
    private float _maxTextWidth;
    private float _viewWidth;
    private float _viewHeight;
    private bool _undoGroupOpen;

    private int _anchorLine = -1;
    private int _anchorCol;
    private bool _disposed;

    public CodeEditSession(FencedCodeBlock codeBlock, string? language, Action onChanged,
        Func<UIWindow?> windowProvider)
    {
        _codeBlock = codeBlock;
        _highlighter = new MarkdownCodeHighlighter(language);
        _onChanged = onChanged;
        _windowProvider = windowProvider;
        var source = MarkdownCodeBlockElement.GetSource(codeBlock);
        var normalized = source.Replace("\r\n", "\n").Replace("\r", "\n");
        _lines.AddRange(normalized.Split("\n"));
    }

    public bool IsActive { get; private set; }

    public int CaretLine { get; private set; }

    public int CaretColumn { get; private set; }

    public float ScrollX { get; private set; }

    public float ScrollY { get; private set; }

    public int FirstVisibleLine { get; private set; }

    public int LastVisibleLine { get; private set; }

    public bool HasSelection =>
        _anchorLine >= 0 && (_anchorLine != CaretLine || _anchorCol != CaretColumn);

    // 计入光标宽度余量：EnsureCaretVisible 以 caretX + CaretWidth 对齐右缘，
    // 上限不含该余量会被 ClampScroll 削掉导致光标贴边被裁
    public float MaxScrollX => Math.Max(0, _maxTextWidth + CaretWidth - Math.Max(0, _viewWidth - _gutterWidth));

    public float MaxScrollY => Math.Max(0, ContentHeight(_lines.Count) - _viewHeight);

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;

    /// <summary>切换高亮语言（语言菜单入口）：重建高亮器并失效行段落缓存</summary>
    public void SetLanguage(string? language)
    {
        _highlighter = new MarkdownCodeHighlighter(language);
        InvalidateCacheFrom(0);
    }

    public void PrepareForPaint(float width, float height)
    {
        _viewWidth = width;
        _viewHeight = height;
        UpdateGutterWidth();

        var visibleCount = Math.Max(1, (int)Math.Ceiling(height / LineHeight)) + 1;
        FirstVisibleLine = Math.Clamp((int)(ScrollY / LineHeight), 0, Math.Max(0, _lines.Count - 1));
        LastVisibleLine = Math.Min(_lines.Count - 1, FirstVisibleLine + visibleCount - 1);
        _highlighter.TokenizeRange(_lines, FirstVisibleLine, LastVisibleLine + 1);
        UpdateMaxTextWidth();
        // 先刷新最大文本宽度再夹紧：否则会用上一帧的旧宽度把 EnsureCaretVisible 刚调好的 ScrollX 压回去
        ClampScroll();
    }

    public void PaintCodeArea(ICanvas canvas, float top, float width, float height)
    {
        PrepareForPaint(width, height);
        var textLeft = _gutterWidth;
        var textWidth = Math.Max(0, width - _gutterWidth);

        canvas.DrawRect(Rect.FromLTWH(0, top, width, height), Paint.Shared(CodeAreaBackground));
        canvas.DrawRect(Rect.FromLTWH(0, top, _gutterWidth, height), Paint.Shared(GutterBackground));

        canvas.Save();
        canvas.ClipRect(Rect.FromLTWH(0, top, width, height));
        PaintLines(canvas, top, textLeft, textWidth, height);
        PaintLineNumbers(canvas, top);
        canvas.Restore();
    }

    public void PaintSelectionAndCaret(ICanvas canvas, float top, float width, float height)
    {
        if (!IsActive) return;
        var textWidth = Math.Max(0, width - _gutterWidth);
        canvas.Save();
        canvas.ClipRect(Rect.FromLTWH(_gutterWidth, top, textWidth, height));
        if (HasSelection)
            PaintSelection(canvas, top);
        canvas.DrawRect(GetCaretRect(top, width, height), Paint.Shared(CaretColor));
        canvas.Restore();
    }

    public Rect GetCaretRect(float top, float width, float height)
    {
        PrepareForPaint(width, height);
        var x = _gutterWidth + Math.Max(0, GetCaretTextX()) - ScrollX;
        var y = GetLineDrawY(CaretLine, top);
        var caretHeight = FontSize;
        var topOffset = 0f;
        var paragraph = GetLineParagraph(CaretLine);
        if (paragraph != null)
        {
            var text = _lines[CaretLine];
            var index = text.Length == 0 ? 0 : Math.Min(CaretColumn, text.Length - 1);
            var box = paragraph.GetRectForPosition(index, BoxHeightStyle.Max, BoxWidthStyle.Tight).Rect;
            if (box.Height > 0)
            {
                caretHeight = box.Height;
                topOffset = box.Top;
            }
        }

        return Rect.FromLTWH(x, y + topOffset, CaretWidth, Math.Max(1, caretHeight));
    }

    public void PlaceCaretAt(float x, float y)
    {
        var (line, column) = ResolvePosition(x, y);
        SetCaret(line, column);
    }

    public void UpdateSelectionAt(float x, float y)
    {
        var (line, column) = ResolvePosition(x, y);
        if (_anchorLine < 0)
        {
            SetCaret(line, column);
            return;
        }

        CaretLine = line;
        CaretColumn = column;
        _undoGroupOpen = false;
        EnsureCaretVisible();
    }

    public MarkdownCodeKeyResult HandleKeyDown(KeyEvent e)
    {
        var modifiedKey = (_windowProvider()?.App.IsMacOS() ?? false) ? Keys.Meta : Keys.Control;
        if ((e.KeyData & modifiedKey) != 0)
        {
            switch (e.KeyCode)
            {
                case Keys.A:
                    SelectAll();
                    return MarkdownCodeKeyResult.Caret;
                case Keys.C:
                    CopySelectionToClipboard();
                    return MarkdownCodeKeyResult.Caret;
                case Keys.X:
                    CutSelectionToClipboard();
                    return MarkdownCodeKeyResult.Caret;
                case Keys.V:
                    PasteFromClipboard();
                    return MarkdownCodeKeyResult.Caret;
                case Keys.Z when e.Shift:
                    return Redo() ? MarkdownCodeKeyResult.Content : MarkdownCodeKeyResult.Caret;
                case Keys.Z:
                    return Undo() ? MarkdownCodeKeyResult.Content : MarkdownCodeKeyResult.Caret;
                case Keys.Y:
                    return Redo() ? MarkdownCodeKeyResult.Content : MarkdownCodeKeyResult.Caret;
                default:
                    return MarkdownCodeKeyResult.NotHandled;
            }
        }

        switch (e.KeyCode)
        {
            case Keys.Left:
                MoveCaret(-1);
                return MarkdownCodeKeyResult.Caret;
            case Keys.Right:
                MoveCaret(1);
                return MarkdownCodeKeyResult.Caret;
            case Keys.Up:
                MoveCaretVertical(-1);
                return MarkdownCodeKeyResult.Caret;
            case Keys.Down:
                MoveCaretVertical(1);
                return MarkdownCodeKeyResult.Caret;
            case Keys.Home:
                if (e.Control || e.KeyData.HasFlag(Keys.Meta))
                    MoveCaretToDocumentEdge(false);
                else
                    MoveCaretToLineEdge(false);
                return MarkdownCodeKeyResult.Caret;
            case Keys.End:
                if (e.Control || e.KeyData.HasFlag(Keys.Meta))
                    MoveCaretToDocumentEdge(true);
                else
                    MoveCaretToLineEdge(true);
                return MarkdownCodeKeyResult.Caret;
            case Keys.Back:
                return DeleteBackward() ? MarkdownCodeKeyResult.Content : MarkdownCodeKeyResult.Caret;
            case Keys.Delete:
                return DeleteForward() ? MarkdownCodeKeyResult.Content : MarkdownCodeKeyResult.Caret;
            case Keys.Return:
                return InsertLineBreak() ? MarkdownCodeKeyResult.Content : MarkdownCodeKeyResult.Caret;
            case Keys.Tab:
                return InsertTab() ? MarkdownCodeKeyResult.Content : MarkdownCodeKeyResult.Caret;
            default:
                return MarkdownCodeKeyResult.NotHandled;
        }
    }

    public bool HandleTextInput(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        return InsertText(text);
    }

    public Offset ScrollBy(float dx, float dy)
    {
        var oldX = ScrollX;
        var oldY = ScrollY;
        ScrollX = Math.Clamp(ScrollX + dx, 0, MaxScrollX);
        ScrollY = Math.Clamp(ScrollY + dy, 0, MaxScrollY);
        return new Offset(ScrollX - oldX, ScrollY - oldY);
    }

    public void Dispose()
    {
        _disposed = true;
        foreach (var cached in _cache)
            cached?.Paragraph?.Dispose();
        _cache.Clear();
        foreach (var paragraph in _numberParagraphs.Values)
            paragraph.Dispose();
        _numberParagraphs.Clear();
    }

    private void PaintLines(ICanvas canvas, float top, float textLeft, float textWidth, float height)
    {
        canvas.Save();
        canvas.ClipRect(Rect.FromLTWH(textLeft, top, textWidth, height));
        for (var line = FirstVisibleLine; line <= LastVisibleLine; line++)
        {
            var paragraph = GetLineParagraph(line);
            if (paragraph == null) continue;
            canvas.DrawParagraph(paragraph, textLeft - ScrollX, GetLineDrawY(line, top));
        }

        canvas.Restore();
    }

    private void PaintLineNumbers(ICanvas canvas, float top)
    {
        for (var line = FirstVisibleLine; line <= LastVisibleLine; line++)
        {
            var number = (line + 1).ToString(CultureInfo.InvariantCulture);
            var paragraph = GetNumberParagraph(number);
            canvas.DrawParagraph(paragraph, _gutterWidth - 6 - paragraph.LongestLine, GetLineDrawY(line, top));
        }
    }

    private void PaintSelection(ICanvas canvas, float top)
    {
        var (startLine, startCol, endLine, endCol) = NormalizeSelection();
        var paint = Paint.Shared(SelectionColor);
        for (var line = startLine; line <= endLine; line++)
        {
            var from = line == startLine ? startCol : 0;
            var to = line == endLine ? endCol : _lines[line].Length;
            if (to <= from) continue;
            var paragraph = GetLineParagraph(line);
            if (paragraph == null) continue;
            var text = _lines[line];
            var index = Math.Min(from, text.Length - 1);
            var box = paragraph.GetRectForPosition(index, BoxHeightStyle.Max, BoxWidthStyle.Tight).Rect;
            var left = _gutterWidth + GetColumnX(paragraph, text, from) - ScrollX;
            var right = _gutterWidth + GetColumnX(paragraph, text, to) - ScrollX;
            if (right <= left) continue;
            var y = GetLineDrawY(line, top);
            canvas.DrawRect(Rect.FromLTWH(left, y + box.Top, right - left, box.Height), paint);
        }
    }

    private bool InsertText(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;

        var mergeable = text.Length == 1 && text != "\n";
        PushUndoIfNeeded(mergeable);

        var startLine = CaretLine;
        var startCol = CaretColumn;
        var endLine = CaretLine;
        var endCol = CaretColumn;
        if (HasSelection)
            (startLine, startCol, endLine, endCol) = NormalizeSelection();

        var inserted = text.Replace("\r\n", "\n").Replace("\r", "\n").Split("\n");
        var newLines = new List<string>(_lines.Count + inserted.Length);
        newLines.AddRange(_lines[..startLine]);
        if (inserted.Length == 1)
            newLines.Add(_lines[startLine][..startCol] + inserted[0] + _lines[startLine][endCol..]);
        else
        {
            newLines.Add(_lines[startLine][..startCol] + inserted[0]);
            for (var i = 1; i < inserted.Length - 1; i++)
                newLines.Add(inserted[i]);
            newLines.Add(inserted[^1] + (endLine == startLine ? _lines[endLine][endCol..] : string.Empty));
        }

        newLines.AddRange(_lines[(endLine + 1)..]);

        _lines.Clear();
        _lines.AddRange(newLines);

        CaretLine = startLine + inserted.Length - 1;
        CaretColumn = inserted.Length == 1 ? startCol + inserted[0].Length : inserted[^1].Length;
        _anchorLine = CaretLine;
        _anchorCol = CaretColumn;
        _undoGroupOpen = mergeable;

        _highlighter.InvalidateFrom(startLine);
        InvalidateCacheFrom(startLine);
        WriteBackToBlock();
        EnsureCaretVisible();
        _onChanged();
        return true;
    }

    private bool DeleteSelectionCore()
    {
        if (!HasSelection) return false;
        PushUndoIfNeeded(false);
        var (startLine, startCol, endLine, endCol) = NormalizeSelection();
        _lines[startLine] = _lines[startLine][..startCol] + _lines[endLine][endCol..];
        if (endLine > startLine)
            _lines.RemoveRange(startLine + 1, endLine - startLine);
        // 必须先失效 token/段落缓存再 SetCaret：EnsureCaretVisible 会以旧 token 的 span 截取新文本，导致越界
        _highlighter.InvalidateFrom(startLine);
        InvalidateCacheFrom(startLine);
        SetCaret(startLine, startCol);
        WriteBackToBlock();
        _onChanged();
        return true;
    }

    private bool DeleteBackward()
    {
        if (HasSelection) return DeleteSelectionCore();

        if (CaretColumn > 0)
        {
            var text = _lines[CaretLine];
            var from = PreviousGraphemeStart(text, CaretColumn);
            var mergeable = CaretColumn - from == 1;
            PushUndoIfNeeded(mergeable);
            _lines[CaretLine] = text[..from] + text[CaretColumn..];
            // 必须先失效 token/段落缓存再 SetCaret：EnsureCaretVisible 会以旧 token 的 span 截取新文本，导致越界
            _highlighter.InvalidateFrom(CaretLine);
            InvalidateCacheFrom(CaretLine);
            SetCaret(CaretLine, from);
            _undoGroupOpen = mergeable;
            WriteBackToBlock();
            _onChanged();
            return true;
        }

        if (CaretLine > 0)
        {
            PushUndoIfNeeded(false);
            var previous = _lines[CaretLine - 1];
            _lines[CaretLine - 1] = previous + _lines[CaretLine];
            _lines.RemoveAt(CaretLine);
            CaretLine--;
            // 必须先失效 token/段落缓存再 SetCaret：EnsureCaretVisible 会以旧 token 的 span 截取新文本，导致越界
            _highlighter.InvalidateFrom(CaretLine);
            InvalidateCacheFrom(CaretLine);
            SetCaret(CaretLine, previous.Length);
            _undoGroupOpen = false;
            WriteBackToBlock();
            _onChanged();
            return true;
        }

        return false;
    }

    private bool DeleteForward()
    {
        if (HasSelection) return DeleteSelectionCore();

        var text = _lines[CaretLine];
        if (CaretColumn < text.Length)
        {
            var to = NextGraphemeStart(text, CaretColumn);
            var mergeable = to - CaretColumn == 1;
            PushUndoIfNeeded(mergeable);
            _lines[CaretLine] = text[..CaretColumn] + text[to..];
            // 必须先失效 token/段落缓存再 SetCaret：EnsureCaretVisible 会以旧 token 的 span 截取新文本，导致越界
            _highlighter.InvalidateFrom(CaretLine);
            InvalidateCacheFrom(CaretLine);
            SetCaret(CaretLine, CaretColumn);
            _undoGroupOpen = mergeable;
            WriteBackToBlock();
            _onChanged();
            return true;
        }

        if (CaretLine < _lines.Count - 1)
        {
            PushUndoIfNeeded(false);
            _lines[CaretLine] += _lines[CaretLine + 1];
            _lines.RemoveAt(CaretLine + 1);
            // 必须先失效 token/段落缓存再 SetCaret：EnsureCaretVisible 会以旧 token 的 span 截取新文本，导致越界
            _highlighter.InvalidateFrom(CaretLine);
            InvalidateCacheFrom(CaretLine);
            SetCaret(CaretLine, CaretColumn);
            _undoGroupOpen = false;
            WriteBackToBlock();
            _onChanged();
            return true;
        }

        return false;
    }

    private bool InsertLineBreak()
    {
        if (HasSelection) DeleteSelectionCore();
        var line = _lines[CaretLine];
        var indentLength = line.Length - line.TrimStart().Length;
        var indent = indentLength > 0 ? line[..indentLength] : string.Empty;
        return InsertText("\n" + indent);
    }

    private bool InsertTab()
    {
        if (HasSelection) DeleteSelectionCore();
        return InsertText(TabIndentText);
    }

    private bool MoveCaret(int delta)
    {
        if (HasSelection)
        {
            var (startLine, startCol, endLine, endCol) = NormalizeSelection();
            SetCaret(delta < 0 ? startLine : endLine, delta < 0 ? startCol : endCol);
            return true;
        }

        if (delta < 0)
        {
            if (CaretColumn > 0)
            {
                SetCaret(CaretLine, PreviousGraphemeStart(_lines[CaretLine], CaretColumn));
                return true;
            }

            if (CaretLine > 0)
            {
                SetCaret(CaretLine - 1, _lines[CaretLine - 1].Length);
                return true;
            }

            return false;
        }

        var line = _lines[CaretLine];
        if (CaretColumn < line.Length)
        {
            SetCaret(CaretLine, NextGraphemeStart(line, CaretColumn));
            return true;
        }

        if (CaretLine < _lines.Count - 1)
        {
            SetCaret(CaretLine + 1, 0);
            return true;
        }

        return false;
    }

    private bool MoveCaretVertical(int delta)
    {
        if (HasSelection)
        {
            var (startLine, startCol, endLine, endCol) = NormalizeSelection();
            SetCaret(delta < 0 ? startLine : endLine, delta < 0 ? startCol : endCol);
            return true;
        }

        var targetLine = CaretLine + delta;
        if (targetLine < 0 || targetLine >= _lines.Count) return false;

        var desiredTextX = GetCaretTextX();
        SetCaret(targetLine, CaretColumn);
        var paragraph = GetLineParagraph(targetLine);
        if (paragraph != null && desiredTextX >= 0)
        {
            var position = paragraph.GetGlyphPositionAtCoordinate(desiredTextX, FontSize / 2).Position;
            CaretColumn = ClampToGrapheme(_lines[targetLine], position);
            _anchorCol = CaretColumn;
        }

        EnsureCaretVisible();
        return true;
    }

    private bool MoveCaretToLineEdge(bool toEnd)
    {
        SetCaret(CaretLine, toEnd ? _lines[CaretLine].Length : 0);
        return true;
    }

    private bool MoveCaretToDocumentEdge(bool toEnd)
    {
        if (toEnd)
            SetCaret(_lines.Count - 1, _lines[^1].Length);
        else
            SetCaret(0, 0);
        return true;
    }

    private void SelectAll()
    {
        _anchorLine = 0;
        _anchorCol = 0;
        CaretLine = _lines.Count - 1;
        CaretColumn = _lines[^1].Length;
        _undoGroupOpen = false;
        EnsureCaretVisible();
    }

    private void CopySelectionToClipboard()
    {
        if (!HasSelection) return;
        var (startLine, startCol, endLine, endCol) = NormalizeSelection();
        var text = BuildSelectedText(startLine, startCol, endLine, endCol);
        if (text.Length == 0) return;
        MarkdownClipboard.WriteText(_windowProvider(), text);
    }

    private void CutSelectionToClipboard()
    {
        CopySelectionToClipboard();
        DeleteSelectionCore();
    }

    private void PasteFromClipboard() =>
        MarkdownClipboard.ReadTextThen(_windowProvider(), () => !_disposed && IsActive, text => InsertText(text));

    private string BuildSelectedText(int startLine, int startCol, int endLine, int endCol)
    {
        if (startLine == endLine)
            return _lines[startLine][startCol..endCol];

        var parts = new List<string> { _lines[startLine][startCol..] };
        for (var line = startLine + 1; line < endLine; line++)
            parts.Add(_lines[line]);
        parts.Add(_lines[endLine][..endCol]);
        return string.Join("\n", parts);
    }

    private bool Undo()
    {
        if (_undoStack.Count == 0) return false;
        var snapshot = _undoStack[^1];
        _undoStack.RemoveAt(_undoStack.Count - 1);
        _redoStack.Add(new UndoSnapshot(_lines.ToArray(), CaretLine, CaretColumn, _anchorLine, _anchorCol));
        ApplySnapshot(snapshot);
        return true;
    }

    private bool Redo()
    {
        if (_redoStack.Count == 0) return false;
        var snapshot = _redoStack[^1];
        _redoStack.RemoveAt(_redoStack.Count - 1);
        _undoStack.Add(new UndoSnapshot(_lines.ToArray(), CaretLine, CaretColumn, _anchorLine, _anchorCol));
        ApplySnapshot(snapshot);
        return true;
    }

    private void ApplySnapshot(UndoSnapshot snapshot)
    {
        _lines.Clear();
        _lines.AddRange(snapshot.Lines);
        CaretLine = Math.Clamp(snapshot.CaretLine, 0, _lines.Count - 1);
        CaretColumn = Math.Clamp(snapshot.CaretColumn, 0, _lines[CaretLine].Length);
        if (snapshot.AnchorLine >= 0 && snapshot.AnchorLine < _lines.Count)
        {
            _anchorLine = snapshot.AnchorLine;
            _anchorCol = Math.Clamp(snapshot.AnchorCol, 0, _lines[snapshot.AnchorLine].Length);
        }
        else
        {
            _anchorLine = -1;
            _anchorCol = 0;
        }

        _undoGroupOpen = false;
        _highlighter.InvalidateFrom(0);
        InvalidateCacheFrom(0);
        WriteBackToBlock();
        _onChanged();
        ClampScroll();
    }

    private void PushUndoIfNeeded(bool mergeable)
    {
        if (mergeable && _undoGroupOpen) return;
        _undoStack.Add(new UndoSnapshot(_lines.ToArray(), CaretLine, CaretColumn, _anchorLine, _anchorCol));
        if (_undoStack.Count > MaxUndoSteps)
            _undoStack.RemoveAt(0);
        _redoStack.Clear();
        _undoGroupOpen = true;
    }

    private void SetCaret(int line, int column)
    {
        CaretLine = line;
        // 列必须夹紧到目标行长度：跨行长短不同的上下移动后，token 未就绪时不会留下越界的列
        CaretColumn = Math.Clamp(column, 0, _lines[line].Length);
        _anchorLine = line;
        _anchorCol = CaretColumn;
        _undoGroupOpen = false;
        EnsureCaretVisible();
    }

    private (int StartLine, int StartCol, int EndLine, int EndCol) NormalizeSelection()
    {
        if (_anchorLine < CaretLine || (_anchorLine == CaretLine && _anchorCol <= CaretColumn))
            return (_anchorLine, _anchorCol, CaretLine, CaretColumn);
        return (CaretLine, CaretColumn, _anchorLine, _anchorCol);
    }

    private (int Line, int Column) ResolvePosition(float x, float y)
    {
        var line = Math.Clamp(
            FirstVisibleLine + (int)((y + ScrollY) / LineHeight), 0, Math.Max(0, _lines.Count - 1));
        var textX = Math.Max(0, x - _gutterWidth + ScrollX);
        var paragraph = GetLineParagraph(line);
        var column = 0;
        if (paragraph != null)
        {
            var position = paragraph.GetGlyphPositionAtCoordinate(textX, FontSize / 2).Position;
            column = ClampToGrapheme(_lines[line], position);
        }

        return (line, column);
    }

    private IParagraph? GetLineParagraph(int line)
    {
        if (line < 0 || line >= _lines.Count) return null;

        var text = _lines[line];
        var cached = line < _cache.Count ? _cache[line] : null;
        if (cached != null && cached.Text == text)
            return cached.Paragraph;

        var tokens = _highlighter.GetTokens(line);
        if (_highlighter.HasGrammar && tokens == null)
            return null;

        cached?.Paragraph?.Dispose();
        var entry = new CachedLine
        {
            Text = text,
            Paragraph = BuildLineParagraph(text, tokens)
        };
        while (_cache.Count <= line) _cache.Add(null);
        _cache[line] = entry;
        return entry.Paragraph;
    }

    private IParagraph BuildLineParagraph(string text, CodeLineTokens? tokens)
    {
        using var paragraphStyle = ParagraphStyle.Create();
        paragraphStyle.MaxLines = 1;
        paragraphStyle.Height = 1;
        using var baseStyle = TextStyle.Create();
        baseStyle.FontSize = FontSize;
        baseStyle.Color = DefaultTextColor;
        paragraphStyle.TextStyle = baseStyle;

        using var builder = ParagraphBuilder.Create(paragraphStyle);
        if (tokens == null || tokens.Spans.Length == 0)
        {
            builder.PushStyle(baseStyle);
            builder.AddText(text);
        }
        else
        {
            foreach (var span in tokens.Spans)
            {
                using var spanStyle = TextStyle.Create();
                spanStyle.FontSize = FontSize;
                spanStyle.Color = span.Color;
                builder.PushStyle(spanStyle);
                builder.AddText(text[span.Start..(span.Start + span.Length)]);
                builder.Pop();
            }
        }

        var paragraph = builder.Build();
        paragraph.Layout(float.PositiveInfinity);
        return paragraph;
    }

    private IParagraph GetNumberParagraph(string number)
    {
        if (_numberParagraphs.TryGetValue(number, out var paragraph))
            return paragraph;
        paragraph = BuildTextParagraph(number, LineNumberColor);
        _numberParagraphs[number] = paragraph;
        return paragraph;
    }

    private static IParagraph BuildTextParagraph(string text, Color color)
    {
        using var paragraphStyle = ParagraphStyle.Create();
        paragraphStyle.Height = 1;
        using var textStyle = TextStyle.Create();
        textStyle.FontSize = FontSize;
        textStyle.Color = color;
        paragraphStyle.TextStyle = textStyle;
        using var builder = ParagraphBuilder.Create(paragraphStyle);
        builder.AddText(text);
        var paragraph = builder.Build();
        paragraph.Layout(float.PositiveInfinity);
        return paragraph;
    }

    private void UpdateGutterWidth()
    {
        if (_digitWidth < 0)
        {
            var maxWidth = 0f;
            for (var digit = 0; digit <= 9; digit++)
            {
                using var measure = BuildTextParagraph(digit.ToString(CultureInfo.InvariantCulture), LineNumberColor);
                maxWidth = Math.Max(maxWidth, measure.LongestLine);
            }

            _digitWidth = maxWidth;
        }

        var digits = Math.Max(2, _lines.Count.ToString(CultureInfo.InvariantCulture).Length);
        _gutterWidth = (float)Math.Ceiling(_digitWidth) * digits + 14;
    }

    private void UpdateMaxTextWidth()
    {
        var maxWidth = 0f;
        var count = Math.Min(_cache.Count, _lines.Count);
        for (var line = 0; line < count; line++)
        {
            var paragraph = _cache[line]?.Paragraph;
            if (paragraph != null)
                maxWidth = Math.Max(maxWidth, paragraph.LongestLine);
        }

        _maxTextWidth = maxWidth;
    }

    private void InvalidateCacheFrom(int line)
    {
        for (var i = Math.Max(0, line); i < _cache.Count; i++)
        {
            _cache[i]?.Paragraph?.Dispose();
            _cache[i] = null;
        }
    }

    private void WriteBackToBlock()
    {
        // 逐行构造：StringLineGroup(整段字符串) 的 Count 恒为 1，会丢失行数信息，
        // 导致代码块高度（按 Lines.Count 计算）在编辑后不再随行数增长
        var group = new StringLineGroup(_lines.Count);
        var position = 0;
        for (var i = 0; i < _lines.Count; i++)
        {
            var line = new StringLine(new StringSlice(_lines[i]), i, 0, position, NewLine.LineFeed);
            group.Add(ref line);
            position += _lines[i].Length + 1;
        }

        _codeBlock.Lines = group;
    }

    private void EnsureCaretVisible()
    {
        var caretY = CaretLine * LineHeight;
        if (caretY < ScrollY)
            ScrollY = caretY;
        else if (caretY + LineSpace + LineHeight > ScrollY + _viewHeight)
            ScrollY = caretY + LineSpace + LineHeight - _viewHeight;

        // 编辑后 InvalidateFrom 会清掉 token；不先补齐光标行 token，
        // GetLineParagraph 返回 null 会导致横向跟随被整体跳过（高亮语言下输入不滚动）
        _highlighter.TokenizeRange(_lines, 0, CaretLine + 1);

        var caretX = GetCaretTextX();
        if (caretX >= 0)
        {
            // 光标行最新排版宽度即时并入最大文本宽度，避免同帧 ClampScroll 用旧值抵消本次调整
            var caretParagraph = GetLineParagraph(CaretLine);
            if (caretParagraph != null)
                _maxTextWidth = Math.Max(_maxTextWidth, caretParagraph.LongestLine);

            var textWidth = Math.Max(0, _viewWidth - _gutterWidth);
            if (caretX < ScrollX)
                ScrollX = caretX;
            else if (caretX + CaretWidth > ScrollX + textWidth)
                ScrollX = caretX + CaretWidth - textWidth;
        }

        ScrollX = Math.Max(0, ScrollX);
        ScrollY = Math.Max(0, ScrollY);
    }

    private void ClampScroll()
    {
        ScrollX = Math.Clamp(ScrollX, 0, MaxScrollX);
        ScrollY = Math.Clamp(ScrollY, 0, MaxScrollY);
    }

    private float GetCaretTextX()
    {
        var paragraph = GetLineParagraph(CaretLine);
        if (paragraph == null) return -1;
        var text = _lines[CaretLine];
        if (text.Length == 0) return 0;
        var index = Math.Min(CaretColumn, text.Length - 1);
        var box = paragraph.GetRectForPosition(index, BoxHeightStyle.Max, BoxWidthStyle.Tight).Rect;
        return CaretColumn < text.Length ? box.Left : box.Right;
    }

    private static float GetColumnX(IParagraph paragraph, string text, int column)
    {
        if (text.Length == 0) return 0;
        var index = Math.Min(column, text.Length - 1);
        var box = paragraph.GetRectForPosition(index, BoxHeightStyle.Max, BoxWidthStyle.Tight).Rect;
        return column < text.Length ? box.Left : box.Right;
    }

    private float GetLineDrawY(int line, float top) => top + line * LineHeight - ScrollY + LineSpace;

    private static int NextGraphemeStart(string text, int position)
    {
        var starts = StringInfo.ParseCombiningCharacters(text);
        foreach (var start in starts)
        {
            if (start > position) return start;
        }

        return text.Length;
    }

    private static int PreviousGraphemeStart(string text, int position)
    {
        var starts = StringInfo.ParseCombiningCharacters(text);
        var result = 0;
        foreach (var start in starts)
        {
            if (start < position) result = start;
            else break;
        }

        return result;
    }

    private static int ClampToGrapheme(string text, int position)
    {
        if (text.Length == 0) return 0;
        position = Math.Clamp(position, 0, text.Length);
        if (position >= text.Length) return text.Length;
        var starts = StringInfo.ParseCombiningCharacters(text);
        var result = 0;
        foreach (var start in starts)
        {
            if (start < position) result = start;
            else if (start == position) return position;
            else break;
        }

        return result;
    }

    private sealed class CachedLine
    {
        public string Text = string.Empty;
        public IParagraph? Paragraph;
    }

    private readonly record struct UndoSnapshot(
        string[] Lines,
        int CaretLine,
        int CaretColumn,
        int AnchorLine,
        int AnchorCol);
}