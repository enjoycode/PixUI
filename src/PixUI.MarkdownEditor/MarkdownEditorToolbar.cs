namespace PixUI.Markdown;

internal sealed class MarkdownEditorToolbar : IDisposable
{
    private const float HorizontalPadding = 8;
    private const float VerticalPadding = 4;
    private const float ButtonHeight = 28;
    private const float ButtonSpacing = 4;
    private const float IconSize = 16;
    private const float IconStrokeWidth = 1.5f;
    private const float SeparatorSpacing = 8;
    private const float SeparatorWidth = 1;

    private readonly List<ToolbarItem> _items;

    public MarkdownEditorToolbar()
    {
        _items =
        [
            new(MarkdownToolbarAction.Bold, "B", FontWeight.Bold, FontSlant.Upright),
            new(MarkdownToolbarAction.Italic, "I", FontWeight.Normal, FontSlant.Italic),
            new(MarkdownToolbarAction.Strikethrough, "S", strikeThrough: true),
            new ToolbarItem(),
            new(MarkdownToolbarAction.InsertTable, ToolbarVectorIcon.Table),
            new(MarkdownToolbarAction.InsertCodeBlock, ToolbarVectorIcon.Code),
            new(MarkdownToolbarAction.InsertTaskList, ToolbarVectorIcon.Checklist),
            new(MarkdownToolbarAction.InsertParagraph, "\u00B6", FontWeight.Normal, FontSlant.Upright)
        ];
    }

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
            if (item.IsSeparator)
            {
                var separatorX = rect.Left + rect.Width / 2;
                canvas.DrawLine(separatorX, rect.Top + 6, separatorX, rect.Bottom - 6,
                    global::PixUI.Paint.Shared(new Color(0xFFD0D0D0), PaintStyle.Stroke));
                continue;
            }

            if (item.Action == _hoveredAction)
                canvas.DrawRRect(
                    RRect.FromRectAndRadius(rect, 4, 4),
                    global::PixUI.Paint.Shared(new Color(0xFFE1E1E1)));

            var label = item.Label;
            if (label != null)
            {
                var labelX = rect.Left + (rect.Width - label.MaxIntrinsicWidth) / 2;
                var labelY = rect.Top + (rect.Height - label.Height) / 2;
                canvas.DrawParagraph(label, labelX, labelY);
                if (item.StrikeThrough)
                {
                    var strikeY = labelY + label.Height / 2;
                    canvas.DrawLine(labelX, strikeY, labelX + label.MaxIntrinsicWidth, strikeY,
                        global::PixUI.Paint.Shared(Theme.TextColor, PaintStyle.Stroke, IconStrokeWidth));
                }
            }
            else
            {
                item.PaintVectorIcon(canvas,
                    rect.Left + (rect.Width - IconSize) / 2,
                    rect.Top + (rect.Height - IconSize) / 2);
            }
        }
    }

    public MarkdownToolbarAction? HitTest(float x, float y)
    {
        foreach (var item in _items)
        {
            if (item.Action is { } action && item.Bounds.Contains(x, y))
                return action;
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

    private enum ToolbarVectorIcon
    {
        Table,
        Code,
        Checklist
    }

    private sealed class ToolbarItem : IDisposable
    {
        public ToolbarItem(MarkdownToolbarAction action, string glyph,
            FontWeight weight = FontWeight.Normal, FontSlant slant = FontSlant.Upright,
            bool strikeThrough = false)
        {
            Action = action;
            StrikeThrough = strikeThrough;
            Label = BuildLabel(glyph, weight, slant);
            Width = ButtonHeight;
        }

        public ToolbarItem(MarkdownToolbarAction action, ToolbarVectorIcon vectorIcon)
        {
            Action = action;
            VectorIcon = vectorIcon;
            Width = ButtonHeight;
        }

        internal ToolbarItem()
        {
            IsSeparator = true;
            Width = SeparatorSpacing * 2 + SeparatorWidth;
        }

        public MarkdownToolbarAction? Action { get; }
        public bool IsSeparator { get; }
        public bool StrikeThrough { get; }
        private ToolbarVectorIcon VectorIcon { get; }
        public IParagraph? Label { get; }
        public float Width { get; }
        public Rect Bounds { get; private set; }

        public void SetLocation(float x, float y) =>
            Bounds = Rect.FromLTWH(x, y, Width, ButtonHeight);

        public void PaintVectorIcon(ICanvas canvas, float x, float y)
        {
            var paint = global::PixUI.Paint.Shared(Theme.TextColor, PaintStyle.Stroke, IconStrokeWidth);
            switch (VectorIcon)
            {
                case ToolbarVectorIcon.Table:
                    canvas.DrawRect(Rect.FromLTWH(x, y + 1, IconSize, IconSize - 2), paint);
                    canvas.DrawLine(x + 6, y + 1, x + 6, y + IconSize - 1, paint);
                    canvas.DrawLine(x, y + 5.5f, x + IconSize, y + 5.5f, paint);
                    canvas.DrawLine(x, y + 10.5f, x + IconSize, y + 10.5f, paint);
                    break;
                case ToolbarVectorIcon.Code:
                    canvas.DrawLine(x + 5, y + 4, x + 1, y + 8, paint);
                    canvas.DrawLine(x + 1, y + 8, x + 5, y + 12, paint);
                    canvas.DrawLine(x + 11, y + 4, x + 15, y + 8, paint);
                    canvas.DrawLine(x + 15, y + 8, x + 11, y + 12, paint);
                    canvas.DrawLine(x + 9, y + 3, x + 7, y + 13, paint);
                    break;
                case ToolbarVectorIcon.Checklist:
                    canvas.DrawRect(Rect.FromLTWH(x, y + 1, 6, 6), paint);
                    canvas.DrawLine(x + 1.4f, y + 4, x + 2.6f, y + 5.4f, paint);
                    canvas.DrawLine(x + 2.6f, y + 5.4f, x + 4.7f, y + 2.5f, paint);
                    canvas.DrawLine(x + 8, y + 4, x + IconSize, y + 4, paint);
                    canvas.DrawRect(Rect.FromLTWH(x, y + 9, 6, 6), paint);
                    canvas.DrawLine(x + 8, y + 12, x + IconSize, y + 12, paint);
                    break;
                default:
                    break;
            }
        }

        public void Dispose() => Label?.Dispose();

        private static IParagraph BuildLabel(string text, FontWeight weight, FontSlant slant)
        {
            using var paragraphStyle = ParagraphStyle.Create();
            using var textStyle = TextStyle.Create();
            textStyle.Color = Theme.TextColor;
            textStyle.FontSize = (float)Theme.FontSize + 2;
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