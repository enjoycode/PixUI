using Markdig.Extensions.TaskLists;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace PixUI.Markdown;

internal sealed class MarkdownListBlockElement : MarkdownBlockElement
{
    private const float MarkerWidth = 20;
    private readonly ListBlock _listBlock;
    private readonly List<ListItemLayout> _items = [];

    public MarkdownListBlockElement(ListBlock block) : base(block)
    {
        _listBlock = block;
    }

    public override void Layout(float availableWidth)
    {
        DisposeItems();
        Width = availableWidth;

        foreach (var item in _listBlock)
        {
            if (item is not ListItemBlock listItem) continue;

            var paragraphBlock = listItem.Descendants<ParagraphBlock>().FirstOrDefault();
            var text = MarkdownBlockText.FromInline(paragraphBlock?.Inline);
            var task = paragraphBlock?.Inline?.Descendants<TaskList>().FirstOrDefault();
            var paragraph = BuildParagraph(text, Math.Max(1, availableWidth - MarkerWidth - 8));
            _items.Add(new ListItemLayout(paragraph, task != null, task?.Checked ?? false));
        }

        Height = _items.Sum(item => item.Height);
    }

    public override void Paint(ICanvas canvas)
    {
        var y = 0f;
        foreach (var item in _items)
        {
            var markerY = y + Math.Max(4, (item.Height - 10) / 2);
            if (item.IsTask)
            {
                var rect = Rect.FromLTWH(3, markerY, 10, 10);
                canvas.DrawRect(rect, global::PixUI.Paint.Shared(new Color(0xFF777777), PaintStyle.Stroke));
                if (item.IsChecked)
                {
                    var paint = global::PixUI.Paint.Shared(new Color(0xFF333333), PaintStyle.Stroke, 1.5f);
                    canvas.DrawLine(rect.Left + 2, rect.Top + 5, rect.Left + 4, rect.Bottom - 2, paint);
                    canvas.DrawLine(rect.Left + 4, rect.Bottom - 2, rect.Right - 1, rect.Top + 2, paint);
                }
            }
            else
            {
                canvas.DrawCircle(8, markerY + 5, 2, global::PixUI.Paint.Shared(new Color(0xFF777777)));
            }

            canvas.DrawParagraph(item.Paragraph, MarkerWidth, y + 2);
            y += item.Height;
        }
    }

    public override MarkdownHitTestResult? HitTest(float x, float y) =>
        x >= 0 && x <= Width && y >= 0 && y <= Height
            ? new MarkdownHitTestResult(this, x, y)
            : null;

    public override void Dispose() => DisposeItems();

    private static IParagraph BuildParagraph(string text, float width)
    {
        using var paragraphStyle = ParagraphStyle.Create();
        using var textStyle = TextStyle.Create();
        textStyle.Color = Theme.TextColor;
        textStyle.FontSize = Theme.FontSize;
        paragraphStyle.TextStyle = textStyle;
        paragraphStyle.Height = 1;

        using var builder = ParagraphBuilder.Create(paragraphStyle);
        builder.AddText(text);
        var paragraph = builder.Build();
        paragraph.Layout(width);
        return paragraph;
    }

    private void DisposeItems()
    {
        foreach (var item in _items)
            item.Paragraph.Dispose();
        _items.Clear();
    }

    private sealed class ListItemLayout(IParagraph paragraph, bool isTask, bool isChecked)
    {
        public IParagraph Paragraph { get; } = paragraph;
        public bool IsTask { get; } = isTask;
        public bool IsChecked { get; } = isChecked;
        public float Height => Math.Max(Theme.FontSize + 6, Paragraph.Height + 4);
    }
}
