using System.Globalization;
using System.Text;
using Markdig.Extensions.TaskLists;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace PixUI.Markdown;

public sealed class MarkdownParagraphElement : MarkdownBlockElement
{
    private static readonly float[] HeadingFontScale = [1f, 2.0f, 1.6f, 1.35f, 1.2f, 1.1f, 1.0f];

    private readonly LeafBlock _leafBlock;
    private readonly int _headingLevel;
    private readonly List<TextRun> _runs = [];
    private TaskList? _taskList;
    private IParagraph? _paragraph;
    private float _availableWidth;
    private float _laidOutWidth = -1f;
    private TextAlign _textAlign = TextAlign.Left;
    private string? _textCache;
    private int[]? _textElementStarts;
    private int _caretPosition;
    private int _selectionAnchor;
    private int _selectionStart;
    private int _selectionEnd;
    private InlineFormat? _typingFormatOverride;

    public MarkdownParagraphElement(LeafBlock block, int headingLevel = 0) : base(block)
    {
        _leafBlock = block;
        _headingLevel = headingLevel;
        ReadInline(block.Inline, InlineFormat.None, null);
        if (_taskList != null)
            StripLeadingWhitespace();
        EnsureRun();
    }

    public string Text => _textCache ??= ComputeText();
    public int CaretPosition => _caretPosition;
    public int SelectionStart => _selectionStart;
    public int SelectionEnd => _selectionEnd;
    internal float Left { get; set; }

    /// <summary>排版后首行高度(未排版或无行时回退总高)。
    /// 供列表标记等按首行对齐使用：总Height含全部换行行的高度，多行条目直接用它会让标记漂到段落中部</summary>
    internal float FirstLineHeight =>
        _paragraph is { Lines: > 0 } ? (float)_paragraph.GetLineMetricsAt(0).Height : Height;

    /// <summary>
    /// 段落内各行水平对齐（表格按列 ColumnDefinitions.Alignment 写入；默认左对齐，
    /// 变化时重建排版，命中/光标矩形随对齐位置自动正确）
    /// </summary>
    internal TextAlign TextAlign
    {
        get => _textAlign;
        set
        {
            if (_textAlign == value) return;
            _textAlign = value;
            RebuildParagraphLayout();
        }
    }

    public override void Layout(float availableWidth)
    {
        var width = Math.Max(1, availableWidth);
        _availableWidth = width;
        // 宽度未变且段落缓存有效时复用既有排版，避免每次击键触发全文重建
        if (_paragraph == null || Math.Abs(width - _laidOutWidth) > 0.01f)
        {
            _paragraph?.Dispose();
            _paragraph = BuildParagraph(width);
            _laidOutWidth = width;
        }

        Width = width;
        Height = Math.Max(Theme.FontSize + 6, _paragraph.Height);
    }

    public override void Paint(ICanvas canvas)
    {
        if (_paragraph == null)
            Layout(Math.Max(1, Width));

        canvas.DrawParagraph(_paragraph!, 0, 0);
        PaintStrikethrough(canvas);
    }

    public override MarkdownHitTestResult? HitTest(float x, float y) =>
        x >= 0 && x <= Width && y >= 0 && y <= Height
            ? new MarkdownHitTestResult(this, x, y)
            : null;

    public override IEnumerable<MarkdownParagraphElement> GetEditableParagraphs()
    {
        yield return this;
    }

    public override void PaintOverlay(ICanvas canvas, MarkdownParagraphElement? activeParagraph, bool hasFocus)
    {
        if (_paragraph == null) return;
        if (_selectionStart != _selectionEnd)
            PaintSelection(canvas);
        if (hasFocus && ReferenceEquals(activeParagraph, this))
            PaintCaret(canvas);
    }

    internal void BeginSelection(float x, float y)
    {
        _typingFormatOverride = null;
        var position = GetPositionAt(x, y);
        _caretPosition = _selectionAnchor = position;
        _selectionStart = _selectionEnd = position;
    }

    internal void UpdateSelection(float x, float y)
    {
        _typingFormatOverride = null;
        var position = GetPositionAt(x, y);
        _caretPosition = position;
        _selectionStart = Math.Min(_selectionAnchor, position);
        _selectionEnd = Math.Max(_selectionAnchor, position);
    }

    internal int GetCaretPositionAt(float x, float y) => GetPositionAt(x, y);

    internal void SetSelectionRange(int anchor, int focus)
    {
        _typingFormatOverride = null;
        var text = Text;
        _selectionAnchor = ClampToTextElement(Math.Clamp(anchor, 0, text.Length));
        _caretPosition = ClampToTextElement(Math.Clamp(focus, 0, text.Length));
        _selectionStart = Math.Min(_selectionAnchor, _caretPosition);
        _selectionEnd = Math.Max(_selectionAnchor, _caretPosition);
    }

    internal bool MoveCaret(int delta)
    {
        var position = _caretPosition;

        if (_selectionStart != _selectionEnd)
            position = delta < 0 ? _selectionStart : _selectionEnd;
        else if (delta < 0)
            position = PreviousTextElementStart(position);
        else
            position = NextTextElementStart(position);

        return SetCaret(position);
    }

    internal bool MoveCaretToLineEdge(bool toEnd)
    {
        if (_paragraph == null || _paragraph.Lines == 0) return false;

        var line = GetLineAtPosition(_caretPosition);
        var metrics = _paragraph.GetLineMetricsAt(line);
        var position = toEnd ? (int)metrics.EndIndex : (int)metrics.StartIndex;
        return SetCaret(position);
    }

    internal float GetCaretX()
    {
        if (_paragraph == null || Text.Length == 0) return 0;

        var index = _caretPosition < Text.Length ? _caretPosition : Text.Length - 1;
        var rect = _paragraph.GetRectForPosition(index, BoxHeightStyle.Max, BoxWidthStyle.Tight).Rect;
        return _caretPosition < Text.Length ? rect.Left : rect.Right;
    }

    internal bool TryMoveCaretVertical(int delta, float desiredX, out bool atBoundary)
    {
        atBoundary = false;
        if (_paragraph == null || _paragraph.Lines == 0)
        {
            atBoundary = true;
            return false;
        }

        if (_selectionStart != _selectionEnd)
            return SetCaret(delta < 0 ? _selectionStart : _selectionEnd);

        var targetLine = GetLineAtPosition(_caretPosition) + delta;
        if (targetLine < 0 || targetLine >= _paragraph.Lines)
        {
            atBoundary = true;
            return false;
        }

        return MoveCaretToVisualLine(targetLine, desiredX);
    }

    internal bool MoveCaretToVerticalEdge(bool toEnd, float desiredX)
    {
        if (_paragraph == null || _paragraph.Lines == 0) return false;
        return MoveCaretToVisualLine(toEnd ? _paragraph.Lines - 1 : 0, desiredX);
    }

    internal bool InsertText(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;

        ReplaceText(_selectionStart, _selectionEnd, text);
        return true;
    }

    /// <summary>
    /// 在光标/选区处插入解析后的行内内容（粘贴用），保留其行内格式
    /// </summary>
    internal bool InsertParsedInlines(ParagraphBlock paragraphBlock)
    {
        var temporary = new MarkdownParagraphElement(paragraphBlock);
        var parsed = temporary.CaptureRuns();
        temporary.Dispose();

        var insertedLength = 0;
        foreach (var run in parsed)
            insertedLength += run.Text.Length;
        if (insertedLength == 0) return false;

        var oldText = Text;
        var start = ClampToTextElement(Math.Clamp(_selectionStart, 0, oldText.Length));
        var end = ClampToTextElement(Math.Clamp(_selectionEnd, start, oldText.Length));

        var runs = new List<TextRun>();
        var textOffset = 0;
        var inserted = false;
        foreach (var run in _runs)
        {
            var runStart = textOffset;
            var runEnd = runStart + run.Text.Length;
            textOffset = runEnd;

            var prefixEnd = Math.Min(runEnd, start);
            if (prefixEnd > runStart)
                AppendRun(runs, run.Text[..(prefixEnd - runStart)], run.Format, run.LinkUrl, run.LinkTitle);

            if (!inserted && start <= runEnd)
            {
                foreach (var parsedRun in parsed)
                    AppendRun(runs, parsedRun.Text, parsedRun.Format, parsedRun.LinkUrl, parsedRun.LinkTitle);
                inserted = true;
            }

            var suffixStart = Math.Max(runStart, end);
            if (suffixStart < runEnd)
                AppendRun(runs, run.Text[(suffixStart - runStart)..], run.Format, run.LinkUrl, run.LinkTitle);
        }

        if (!inserted)
            foreach (var parsedRun in parsed)
                AppendRun(runs, parsedRun.Text, parsedRun.Format, parsedRun.LinkUrl, parsedRun.LinkTitle);

        _runs.Clear();
        _runs.AddRange(runs);
        EnsureRun();
        InvalidateTextCache();
        RebuildInlineTree();

        _typingFormatOverride = null;
        _caretPosition = _selectionAnchor = _selectionStart = _selectionEnd = start + insertedLength;
        RebuildParagraphLayout();
        return true;
    }

    internal bool ToggleBold() => ToggleFormat(InlineFormat.Bold);

    internal bool ToggleItalic() => ToggleFormat(InlineFormat.Italic);

    internal bool ToggleStrikethrough() => ToggleFormat(InlineFormat.Strike);

    internal bool DeleteBackward()
    {
        if (_selectionStart != _selectionEnd)
        {
            ReplaceText(_selectionStart, _selectionEnd, string.Empty);
            return true;
        }

        if (_caretPosition == 0) return false;
        var start = PreviousTextElementStart(_caretPosition);
        ReplaceText(start, _caretPosition, string.Empty);
        return true;
    }

    internal bool DeleteForward()
    {
        if (_selectionStart != _selectionEnd)
        {
            ReplaceText(_selectionStart, _selectionEnd, string.Empty);
            return true;
        }

        var end = NextTextElementStart(_caretPosition);
        if (end == _caretPosition) return false;
        ReplaceText(_caretPosition, end, string.Empty);
        return true;
    }

    internal void DeleteTextRange(int start, int end) =>
        ReplaceText(start, end, string.Empty);

    /// <summary>
    /// 构建指定子范围的行内树（复制部分选区时使用）：按文本范围截取 runs 并保留行内格式
    /// </summary>
    internal ContainerInline BuildRangeInlineTree(int start, int end)
    {
        var text = Text;
        var from = ClampToTextElement(Math.Clamp(Math.Min(start, end), 0, text.Length));
        var to = ClampToTextElement(Math.Clamp(Math.Max(start, end), from, text.Length));

        var runs = new List<TextRun>();
        var offset = 0;
        foreach (var run in _runs)
        {
            var runStart = offset;
            var runEnd = runStart + run.Text.Length;
            offset = runEnd;
            var takeStart = Math.Max(runStart, from);
            var takeEnd = Math.Min(runEnd, to);
            if (takeStart < takeEnd)
                AppendRun(runs, run.Text[(takeStart - runStart)..(takeEnd - runStart)],
                    run.Format, run.LinkUrl, run.LinkTitle);
        }

        var root = new ContainerInline();
        foreach (var run in runs)
        {
            if (run.Text.Length == 0) continue;
            root.AppendChild(BuildRunInline(run));
        }

        return root;
    }

    internal void CollapseSelectionToEnd()
    {
        _caretPosition = _selectionAnchor = _selectionStart = _selectionEnd = Text.Length;
    }

    internal void ClearSelection()
    {
        _typingFormatOverride = null;
        _selectionAnchor = _selectionStart = _selectionEnd = _caretPosition;
    }

    internal bool MoveCaretToParagraphEdge(bool toEnd) =>
        SetCaret(toEnd ? Text.Length : 0);

    internal bool IsCaretAtStart => _caretPosition == 0 && _selectionStart == _selectionEnd;

    internal bool IsTaskItem => _taskList != null;

    internal bool TaskChecked => _taskList?.Checked ?? false;

    internal void SetTaskListPrefix(TaskList? taskList) => _taskList = taskList;

    internal void ToggleTaskChecked()
    {
        if (_taskList == null) return;
        _taskList.Checked = !_taskList.Checked;
        RebuildInlineTree();
    }

    internal List<TextRun> CaptureRuns()
    {
        var runs = new List<TextRun>(_runs.Count);
        foreach (var run in _runs)
            runs.Add(new TextRun(run.Text, run.Format, run.LinkUrl, run.LinkTitle));
        return runs;
    }

    internal void RestoreRuns(List<TextRun> runs)
    {
        _runs.Clear();
        foreach (var run in runs)
            _runs.Add(new TextRun(run.Text, run.Format, run.LinkUrl, run.LinkTitle));
        EnsureRun();
        InvalidateTextCache();
        _typingFormatOverride = null;
        RebuildInlineTree();
        RebuildParagraphLayout();
    }

    internal bool? CaptureTaskChecked() => _taskList?.Checked;

    internal void RestoreTaskChecked(bool isChecked)
    {
        if (_taskList == null || _taskList.Checked == isChecked) return;
        _taskList.Checked = isChecked;
        RebuildInlineTree();
    }

    public override void Dispose()
    {
        _paragraph?.Dispose();
        _paragraph = null;
        _laidOutWidth = -1f;
    }

    internal void AppendParagraph(MarkdownParagraphElement paragraph)
    {
        var caretPosition = Text.Length;
        foreach (var run in paragraph._runs)
            AppendRun(_runs, run.Text, run.Format, run.LinkUrl, run.LinkTitle);

        EnsureRun();
        InvalidateTextCache();
        RebuildInlineTree();
        RebuildParagraphLayout();
        SetCaret(caretPosition);
    }

    internal void SplitAtCaretInto(MarkdownParagraphElement suffix)
    {
        if (_selectionStart != _selectionEnd)
            ReplaceText(_selectionStart, _selectionEnd, string.Empty);

        var splitPosition = _caretPosition;
        var prefixRuns = new List<TextRun>();
        var suffixRuns = new List<TextRun>();
        var textOffset = 0;
        foreach (var run in _runs)
        {
            var prefixLength = Math.Clamp(splitPosition - textOffset, 0, run.Text.Length);
            if (prefixLength > 0)
                AppendRun(prefixRuns, run.Text[..prefixLength], run.Format, run.LinkUrl, run.LinkTitle);
            if (prefixLength < run.Text.Length)
                AppendRun(suffixRuns, run.Text[prefixLength..], run.Format, run.LinkUrl, run.LinkTitle);
            textOffset += run.Text.Length;
        }

        _runs.Clear();
        _runs.AddRange(prefixRuns);
        EnsureRun();
        suffix._runs.Clear();
        suffix._runs.AddRange(suffixRuns);
        suffix.EnsureRun();
        InvalidateTextCache();
        suffix.InvalidateTextCache();

        _typingFormatOverride = null;
        suffix._typingFormatOverride = null;
        RebuildInlineTree();
        suffix.RebuildInlineTree();

        RebuildParagraphLayout();
        suffix.RebuildParagraphLayout();

        _caretPosition = _selectionAnchor = _selectionStart = _selectionEnd = splitPosition;
        suffix._caretPosition = suffix._selectionAnchor = suffix._selectionStart = suffix._selectionEnd = 0;
    }

    private IParagraph BuildParagraph(float width)
    {
        using var paragraphStyle = ParagraphStyle.Create();
        using var defaultStyle = CreateTextStyle(InlineFormat.None, null, _headingLevel);
        paragraphStyle.TextStyle = defaultStyle;
        paragraphStyle.Height = 1;
        paragraphStyle.TextAlign = _textAlign;

        using var builder = ParagraphBuilder.Create(paragraphStyle);
        foreach (var run in _runs)
        {
            if (run.Text.Length == 0) continue;

            using var style = CreateTextStyle(run.Format, run.LinkUrl, _headingLevel);
            builder.PushStyle(style);
            builder.AddText(run.Text.AsSpan());
            builder.Pop();
        }

        var paragraph = builder.Build();
        paragraph.Layout(width);
        return paragraph;
    }

    private static ITextStyle CreateTextStyle(InlineFormat format, string? linkUrl, int headingLevel)
    {
        var style = TextStyle.Create();
        style.FontSize = headingLevel > 0
            ? (float)Theme.FontSize * HeadingFontScale[headingLevel]
            : Theme.FontSize;
        style.Color = linkUrl != null
            ? MarkdownPalette.InlineLinkColor
            : (format & InlineFormat.Code) != 0 ? MarkdownPalette.InlineCodeColor : Theme.TextColor;
        var bold = (format & InlineFormat.Bold) != 0 || headingLevel > 0;
        style.FontStyle = new FontStyle(
            bold ? FontWeight.Bold : FontWeight.Normal,
            (format & InlineFormat.Italic) != 0 ? FontSlant.Italic : FontSlant.Upright);
        return style;
    }

    private void PaintSelection(ICanvas canvas)
    {
        var paint = global::PixUI.Paint.Shared(MarkdownPalette.SelectionBackground);
        var rects = new List<Rect>();

        for (var index = _selectionStart; index < _selectionEnd; index++)
        {
            var rect = _paragraph!.GetRectForPosition(index, BoxHeightStyle.Max, BoxWidthStyle.Tight).Rect;
            if (rect.Width <= 0 || rect.Height <= 0) continue;

            var adjacent = rects.FindIndex(existing =>
                Math.Abs(existing.Top - rect.Top) < 1 &&
                Math.Abs(existing.Bottom - rect.Bottom) < 1 &&
                rect.Left <= existing.Right + 1 &&
                rect.Right >= existing.Left - 1);
            if (adjacent < 0)
            {
                rects.Add(rect);
                continue;
            }

            var previous = rects[adjacent];
            var left = Math.Min(previous.Left, rect.Left);
            var top = Math.Min(previous.Top, rect.Top);
            var right = Math.Max(previous.Right, rect.Right);
            var bottom = Math.Max(previous.Bottom, rect.Bottom);
            rects[adjacent] = Rect.FromLTWH(left, top, right - left, bottom - top);
        }

        foreach (var rect in rects)
            canvas.DrawRect(rect, paint);
    }

    internal Rect GetCaretRect()
    {
        if (_paragraph == null)
            Layout(Math.Max(1, Width));

        var text = Text;
        if (text.Length == 0)
        {
            var lineHeight = _paragraph!.Lines == 0
                ? Height
                : (float)_paragraph.GetLineMetricsAt(0).Height;
            return Rect.FromLTWH(0, 0, 1.5f, Math.Max(1, lineHeight));
        }

        if (_caretPosition < text.Length)
        {
            var box = _paragraph!.GetRectForPosition(_caretPosition, BoxHeightStyle.Max, BoxWidthStyle.Tight).Rect;
            return Rect.FromLTWH(box.Left, box.Top, 1.5f, Math.Max(1, box.Height));
        }
        else
        {
            var index = text.Length - 1;
            var box = _paragraph!.GetRectForPosition(index, BoxHeightStyle.Max, BoxWidthStyle.Tight).Rect;
            return Rect.FromLTWH(box.Right, box.Top, 1.5f, Math.Max(1, box.Height));
        }
    }

    private void PaintCaret(ICanvas canvas)
    {
        canvas.DrawRect(GetCaretRect(), global::PixUI.Paint.Shared(MarkdownPalette.Caret));
    }

    private void PaintStrikethrough(ICanvas canvas)
    {
        var paint = global::PixUI.Paint.Shared(Theme.TextColor, PaintStyle.Stroke, 1);
        var offset = 0;
        foreach (var run in _runs)
        {
            if ((run.Format & InlineFormat.Strike) != 0)
            {
                foreach (var characterStart in StringInfo.ParseCombiningCharacters(run.Text))
                {
                    var rect = _paragraph!.GetRectForPosition(offset + characterStart,
                        BoxHeightStyle.Max, BoxWidthStyle.Tight).Rect;
                    if (rect.Width <= 0 || rect.Height <= 0) continue;

                    var y = rect.Top + rect.Height * 0.55f;
                    canvas.DrawLine(rect.Left, y, rect.Right, y, paint);
                }
            }

            offset += run.Text.Length;
        }
    }

    private int GetPositionAt(float x, float y)
    {
        if (_paragraph == null || Text.Length == 0) return 0;
        var position = _paragraph.GetGlyphPositionAtCoordinate(x, y).Position;
        return ClampToTextElement(Math.Clamp(position, 0, Text.Length));
    }

    private bool SetCaret(int position)
    {
        position = ClampToTextElement(Math.Clamp(position, 0, Text.Length));
        if (_caretPosition == position && _selectionStart == _selectionEnd) return false;
        _typingFormatOverride = null;
        _caretPosition = _selectionAnchor = _selectionStart = _selectionEnd = position;
        return true;
    }

    private void ReplaceText(int start, int end, string replacement)
    {
        var oldText = Text;
        start = ClampToTextElement(Math.Clamp(start, 0, oldText.Length));
        end = ClampToTextElement(Math.Clamp(end, start, oldText.Length));

        var runs = new List<TextRun>();
        var textOffset = 0;
        var insertionStyle = GetStyleAt(start);
        if (_typingFormatOverride is { } typingFormat)
            insertionStyle = new TextRun(insertionStyle.Text, typingFormat,
                insertionStyle.LinkUrl, insertionStyle.LinkTitle);
        var inserted = false;

        foreach (var run in _runs)
        {
            var runStart = textOffset;
            var runEnd = runStart + run.Text.Length;
            textOffset = runEnd;

            var prefixEnd = Math.Min(runEnd, start);
            if (prefixEnd > runStart)
                AppendRun(runs, run.Text[..(prefixEnd - runStart)], run.Format, run.LinkUrl, run.LinkTitle);

            if (!inserted && start <= runEnd)
            {
                if (replacement.Length > 0)
                    AppendRun(runs, replacement, insertionStyle.Format,
                        insertionStyle.LinkUrl, insertionStyle.LinkTitle);
                inserted = true;
            }

            var suffixStart = Math.Max(runStart, end);
            if (suffixStart < runEnd)
                AppendRun(runs, run.Text[(suffixStart - runStart)..], run.Format, run.LinkUrl, run.LinkTitle);
        }

        if (!inserted && replacement.Length > 0)
            AppendRun(runs, replacement, insertionStyle.Format,
                insertionStyle.LinkUrl, insertionStyle.LinkTitle);

        _runs.Clear();
        _runs.AddRange(runs);
        EnsureRun();
        InvalidateTextCache();
        RebuildInlineTree();

        _caretPosition = start + replacement.Length;
        _selectionAnchor = _selectionStart = _selectionEnd = _caretPosition;
        RebuildParagraphLayout();
    }

    private bool ToggleFormat(InlineFormat format)
    {
        if (_selectionStart == _selectionEnd)
        {
            var current = _typingFormatOverride ?? GetStyleAt(_caretPosition).Format;
            _typingFormatOverride = current ^ format;
            return true;
        }

        var applyFormat = false;
        var offset = 0;
        foreach (var run in _runs)
        {
            var end = offset + run.Text.Length;
            if (end > _selectionStart && offset < _selectionEnd && (run.Format & format) == 0)
            {
                applyFormat = true;
                break;
            }

            offset = end;
        }

        var transformed = new List<TextRun>();
        offset = 0;
        foreach (var run in _runs)
        {
            var runStart = offset;
            var runEnd = runStart + run.Text.Length;
            offset = runEnd;

            var selectedStart = Math.Max(runStart, _selectionStart);
            var selectedEnd = Math.Min(runEnd, _selectionEnd);
            if (selectedStart >= selectedEnd)
            {
                AppendRun(transformed, run.Text, run.Format, run.LinkUrl, run.LinkTitle);
                continue;
            }

            if (selectedStart > runStart)
                AppendRun(transformed, run.Text[..(selectedStart - runStart)],
                    run.Format, run.LinkUrl, run.LinkTitle);

            var selectedFormat = applyFormat ? run.Format | format : run.Format & ~format;
            AppendRun(transformed, run.Text[(selectedStart - runStart)..(selectedEnd - runStart)],
                selectedFormat, run.LinkUrl, run.LinkTitle);

            if (selectedEnd < runEnd)
                AppendRun(transformed, run.Text[(selectedEnd - runStart)..],
                    run.Format, run.LinkUrl, run.LinkTitle);
        }

        _runs.Clear();
        _runs.AddRange(transformed);
        EnsureRun();
        InvalidateTextCache();
        _typingFormatOverride = null;
        RebuildInlineTree();
        RebuildParagraphLayout();
        return true;
    }

    private void RebuildParagraphLayout()
    {
        _paragraph?.Dispose();
        _paragraph = _availableWidth > 0 ? BuildParagraph(_availableWidth) : null;
        _laidOutWidth = _availableWidth;
        if (_paragraph == null) return;

        Width = _availableWidth;
        Height = Math.Max(Theme.FontSize + 6, _paragraph.Height);
    }

    private TextRun GetStyleAt(int position)
    {
        var offset = 0;
        foreach (var run in _runs)
        {
            if (position <= offset + run.Text.Length)
                return run;
            offset += run.Text.Length;
        }

        return _runs.Count == 0
            ? new TextRun(string.Empty, InlineFormat.None, null, null)
            : _runs[^1];
    }

    private void ReadInline(ContainerInline? container, InlineFormat format, (string? Url, string? Title)? link)
    {
        if (container == null) return;

        for (var inline = container.FirstChild; inline != null; inline = inline.NextSibling)
        {
            switch (inline)
            {
                case LiteralInline literal:
                    AppendRun(_runs, literal.Content.ToString(), format, link?.Url, link?.Title);
                    break;
                case EmphasisInline emphasis:
                    ReadInline(emphasis, ApplyEmphasis(format, emphasis), link);
                    break;
                case CodeInline code:
                    AppendRun(_runs, code.Content.ToString(), format | InlineFormat.Code, link?.Url, link?.Title);
                    break;
                case LineBreakInline:
                    AppendRun(_runs, "\n", format, link?.Url, link?.Title);
                    break;
                case LinkInline linkInline:
                    if (linkInline.FirstChild != null)
                        ReadInline(linkInline, format, (linkInline.Url, linkInline.Title));
                    else
                        AppendRun(_runs, linkInline.Url ?? string.Empty, format, linkInline.Url, linkInline.Title);
                    break;
                case HtmlInline html:
                    AppendRun(_runs, html.Tag, format, link?.Url, link?.Title);
                    break;
                case HtmlEntityInline entity:
                    AppendRun(_runs, entity.Transcoded.Text, format, link?.Url, link?.Title);
                    break;
                case ContainerInline nested:
                    ReadInline(nested, format, link);
                    break;
                case TaskList taskList:
                    if (_taskList == null && _runs.TrueForAll(run => run.Text.Trim().Length == 0))
                        _taskList = taskList;
                    break;
                default:
                    throw new NotSupportedException($"Markdown inline type '{inline.GetType().Name}' is not supported.");
            }
        }
    }

    private static InlineFormat ApplyEmphasis(InlineFormat format, EmphasisInline emphasis)
    {
        if (emphasis.DelimiterChar is '*' or '_')
        {
            if (emphasis.DelimiterCount == 1) return format | InlineFormat.Italic;
            if (emphasis.DelimiterCount == 2) return format | InlineFormat.Bold;
        }
        else if (emphasis.DelimiterChar == '~' && emphasis.DelimiterCount == 2)
        {
            return format | InlineFormat.Strike;
        }

        return format;
    }

    private void RebuildInlineTree()
    {
        _leafBlock.Inline = BuildInlineTree();
    }

    /// <summary>
    /// 由当前 runs 构建 ContainerInline，供块类型转换时写入新块
    /// </summary>
    internal ContainerInline BuildInlineTree()
    {
        var root = new ContainerInline();
        if (_taskList != null)
        {
            var taskList = new TaskList { Checked = _taskList.Checked };
            root.AppendChild(taskList);
            root.AppendChild(new LiteralInline(" "));
            _taskList = taskList;
        }

        foreach (var run in _runs)
        {
            if (run.Text.Length == 0) continue;
            root.AppendChild(BuildRunInline(run));
        }

        return root;
    }

    private static Inline WrapInline(Inline child, char delimiter, int count)
    {
        var emphasis = new EmphasisInline { DelimiterChar = delimiter, DelimiterCount = count };
        emphasis.AppendChild(child);
        return emphasis;
    }

    private static Inline BuildRunInline(TextRun run)
    {
        Inline inline = (run.Format & InlineFormat.Code) != 0
            ? new CodeInline(run.Text)
            : new LiteralInline(run.Text);
        if ((run.Format & InlineFormat.Bold) != 0)
            inline = WrapInline(inline, '*', 2);
        if ((run.Format & InlineFormat.Italic) != 0)
            inline = WrapInline(inline, '*', 1);
        if ((run.Format & InlineFormat.Strike) != 0)
            inline = WrapInline(inline, '~', 2);
        if (run.LinkUrl != null)
        {
            var link = new LinkInline { Url = run.LinkUrl, Title = run.LinkTitle };
            link.AppendChild(inline);
            inline = link;
        }

        return inline;
    }

    private void EnsureRun()
    {
        if (_runs.Count == 0)
            _runs.Add(new TextRun(string.Empty, InlineFormat.None, null, null));
    }

    private void StripLeadingWhitespace()
    {
        foreach (var run in _runs)
        {
            var trimmed = run.Text.TrimStart();
            if (trimmed.Length > 0)
            {
                run.Text = trimmed;
                return;
            }

            run.Text = string.Empty;
        }
    }

    private static void AppendRun(List<TextRun> runs, string text, InlineFormat format, string? linkUrl,
        string? linkTitle = null)
    {
        if (text.Length == 0) return;

        if (runs.Count > 0)
        {
            var last = runs[^1];
            if (last.Format == format && last.LinkUrl == linkUrl && last.LinkTitle == linkTitle)
            {
                last.Text += text;
                return;
            }
        }

        runs.Add(new TextRun(text, format, linkUrl, linkTitle));
    }

    private int GetLineAtPosition(int position)
    {
        for (var line = 0; line < _paragraph!.Lines; line++)
        {
            var metrics = _paragraph.GetLineMetricsAt(line);
            if (position < (int)metrics.EndIndex ||
                (line == _paragraph.Lines - 1 && position <= (int)metrics.EndIndex))
                return line;
        }

        return Math.Max(0, _paragraph.Lines - 1);
    }

    private bool MoveCaretToVisualLine(int line, float desiredX)
    {
        var text = Text;
        var metrics = _paragraph!.GetLineMetricsAt(line);
        var lineTop = 0f;
        for (var i = 0; i < line; i++)
            lineTop += (float)_paragraph.GetLineMetricsAt(i).Height;

        var y = lineTop + (float)metrics.Height / 2;
        var position = _paragraph.GetGlyphPositionAtCoordinate(desiredX, y).Position;
        var start = Math.Clamp((int)metrics.StartIndex, 0, text.Length);
        var end = Math.Clamp((int)metrics.EndIndex, start, text.Length);
        position = Math.Clamp(position, start, end);
        return SetCaret(ClampToTextElement(position));
    }

    private string ComputeText()
    {
        if (_runs.Count == 1) return _runs[0].Text;
        var builder = new StringBuilder();
        foreach (var run in _runs)
            builder.Append(run.Text);
        return builder.ToString();
    }

    private void InvalidateTextCache()
    {
        _textCache = null;
        _textElementStarts = null;
    }

    // 字素起点表随 runs 缓存，变更时经 InvalidateTextCache 失效
    private int[] TextElementStarts => _textElementStarts ??= StringInfo.ParseCombiningCharacters(Text);

    private int PreviousTextElementStart(int position)
    {
        if (position <= 0) return 0;
        var previous = 0;
        foreach (var start in TextElementStarts)
        {
            if (start >= position) break;
            previous = start;
        }

        return previous;
    }

    private int NextTextElementStart(int position)
    {
        foreach (var start in TextElementStarts)
        {
            if (start > position) return start;
        }

        return Text.Length;
    }

    private int ClampToTextElement(int position)
    {
        var text = Text;
        if (position >= text.Length) return text.Length;
        var result = 0;
        foreach (var start in TextElementStarts)
        {
            if (start > position) break;
            result = start;
        }

        return result;
    }

    internal sealed class TextRun(string text, InlineFormat format, string? linkUrl, string? linkTitle)
    {
        public string Text = text;
        public InlineFormat Format = format;
        public string? LinkUrl = linkUrl;
        public string? LinkTitle = linkTitle;
    }

    [Flags]
    internal enum InlineFormat
    {
        None = 0,
        Bold = 1,
        Italic = 2,
        Strike = 4,
        Code = 8
    }
}