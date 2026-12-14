namespace PixUI.Markdown;

internal sealed class MarkdownEditorToolbar : IDisposable
{
    private const float HorizontalPadding = 8;
    private const float VerticalPadding = 4;
    private const float ButtonHeight = 28;
    private const float ButtonSpacing = 4;
    private readonly List<ToolbarItem> _items =
    [
        new(MarkdownToolbarAction.Bold, "Bold", FontWeight.Bold, FontSlant.Upright),
        new(MarkdownToolbarAction.Italic, "Italic", FontWeight.Normal, FontSlant.Italic),
        new(MarkdownToolbarAction.Strikethrough, "Strike"),
        new(MarkdownToolbarAction.InsertTable, "Table"),
        new(MarkdownToolbarAction.InsertCodeBlock, "Code"),
        new(MarkdownToolbarAction.InsertTaskList, "Task list"),
        new(MarkdownToolbarAction.InsertParagraph, "Paragraph")
    ];

    private MarkdownToolbarAction? _hoveredAction;

    public float Height { get; private set; }

    public void Layout(float availableWidth)
    {
        var x = HorizontalPadding;
        var y = VerticalPadding;
        var rowHeight = ButtonHeight;
        var maxX = Math.Max(HorizontalPadding, availableWidth - HorizontalPadding);

        foreach (var item in _items)
        {
            if (x > HorizontalPadding && x + item.Width > maxX)
            {
                x = HorizontalPadding;
                y += rowHeight + ButtonSpacing;
            }

            item.SetLocation(x, y);
            x += item.Width + ButtonSpacing;
        }

        Height = y + rowHeight + VerticalPadding;
    }

    public void Paint(ICanvas canvas, float width)
    {
        canvas.DrawRect(Rect.FromLTWH(0, 0, width, Height), global::PixUI.Paint.Shared(new Color(0xFFF4F4F4)));
        canvas.DrawLine(0, Height, width, Height, global::PixUI.Paint.Shared(new Color(0xFFD0D0D0)));

        foreach (var item in _items)
        {
            var rect = item.Bounds;
            var color = item.Action == _hoveredAction
                ? new Color(0xFFE1E1E1)
                : new Color(0xFFFFFFFF);
            canvas.DrawRRect(
                RRect.FromRectAndRadius(rect, 4, 4),
                global::PixUI.Paint.Shared(color));
            canvas.DrawRRect(
                RRect.FromRectAndRadius(rect, 4, 4),
                global::PixUI.Paint.Shared(new Color(0xFFD0D0D0), PaintStyle.Stroke));
            canvas.DrawParagraph(item.Label, rect.Left + (rect.Width - item.Label.MaxIntrinsicWidth) / 2,
                rect.Top + (rect.Height - item.Label.Height) / 2);
        }
    }

    public MarkdownToolbarAction? HitTest(float x, float y)
    {
        foreach (var item in _items)
        {
            if (item.Bounds.Contains(x, y))
                return item.Action;
        }

        return null;
    }

    public bool SetHovered(MarkdownToolbarAction? action)
    {
        if (_hoveredAction == action) return false;
        _hoveredAction = action;
        return true;
    }

    public void Dispose()
    {
        foreach (var item in _items)
            item.Dispose();
    }

    private sealed class ToolbarItem : IDisposable
    {
        public ToolbarItem(MarkdownToolbarAction action, string text,
            FontWeight weight = FontWeight.Normal, FontSlant slant = FontSlant.Upright)
        {
            Action = action;
            Label = BuildLabel(text, weight, slant);
            Width = Math.Max(ButtonHeight, Label.MaxIntrinsicWidth + 16);
        }

        public MarkdownToolbarAction Action { get; }
        public IParagraph Label { get; }
        public float Width { get; }
        public Rect Bounds { get; private set; }

        public void SetLocation(float x, float y) =>
            Bounds = Rect.FromLTWH(x, y, Width, ButtonHeight);

        public void Dispose() => Label.Dispose();

        private static IParagraph BuildLabel(string text, FontWeight weight, FontSlant slant)
        {
            using var paragraphStyle = ParagraphStyle.Create();
            using var textStyle = TextStyle.Create();
            textStyle.Color = Theme.TextColor;
            textStyle.FontSize = Theme.FontSize;
            textStyle.FontStyle = new FontStyle(weight, slant);
            paragraphStyle.TextStyle = textStyle;
            paragraphStyle.Height = 1;

            using var builder = ParagraphBuilder.Create(paragraphStyle);
            builder.AddText(text);
            var paragraph = builder.Build();
            paragraph.Layout(float.MaxValue);
            return paragraph;
        }
    }
}

internal enum MarkdownToolbarAction
{
    Bold,
    Italic,
    Strikethrough,
    InsertTable,
    InsertCodeBlock,
    InsertTaskList,
    InsertParagraph
}
