namespace PixUI.Markdown;

internal enum ToolbarVectorIcon
{
    Table,
    Code,
    Checklist
}

internal sealed class ToolbarButton : ToolbarItemWidget, IMouseRegion
{
    internal const float ButtonSize = 28;
    private const float IconSize = 16;
    private const float IconStrokeWidth = 1.5f;

    private readonly MarkdownCommand _command;
    private readonly ToolbarVectorIcon _vectorIcon;
    private readonly IParagraph? _label;
    private readonly bool _strikeThrough;
    private readonly MouseRegion _mouseRegion;
    private bool _hovered;

    public ToolbarButton(MarkdownEditorController controller, MarkdownCommand command, string glyph,
        FontWeight fontWeight = FontWeight.Normal, FontSlant fontSlant = FontSlant.Upright,
        bool strikeThrough = false) : base(controller)
    {
        _command = command;
        _strikeThrough = strikeThrough;
        _label = BuildLabel(glyph, fontWeight, fontSlant);
        _mouseRegion = new MouseRegion(() => Window!.Cursors.Hand);
        _mouseRegion.PointerDown += OnPointerDown;
        _mouseRegion.HoverChanged += OnHoverChanged;
    }

    public ToolbarButton(MarkdownEditorController controller, MarkdownCommand command, ToolbarVectorIcon vectorIcon) :
        base(controller)
    {
        _command = command;
        _vectorIcon = vectorIcon;
        _mouseRegion = new MouseRegion(() => Window!.Cursors.Hand);
        _mouseRegion.PointerDown += OnPointerDown;
        _mouseRegion.HoverChanged += OnHoverChanged;
    }

    public MouseRegion MouseRegion => _mouseRegion;

    protected override void OnLayout(Size maxSize) => SetLayoutSize(ButtonSize, ButtonSize);

    private void OnPointerDown(PointerEvent e)
    {
        if (e.Buttons != PointerButtons.Left) return;
        // 消费点击事件，避免继续向其它 MouseRegion 传播
        e.StopPropagate();
        if (_command.CanExecute())
            _command.Execute();
    }

    private void OnHoverChanged(bool hovered)
    {
        if (_hovered == hovered) return;
        _hovered = hovered;
        Repaint();
    }

    public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
    {
        if (W <= 0 || H <= 0 || canvas.IsClipEmpty) return;

        if (_hovered)
            canvas.DrawRRect(
                RRect.FromRectAndRadius(Rect.FromLTWH(0, 0, W, H), 4, 4),
                global::PixUI.Paint.Shared(MarkdownPalette.ToolbarHover));

        var label = _label;
        if (label != null)
        {
            var labelX = (W - label.MaxIntrinsicWidth) / 2;
            var labelY = (H - label.Height) / 2;
            canvas.DrawParagraph(label, labelX, labelY);
            if (_strikeThrough)
            {
                var strikeY = labelY + label.Height / 2;
                canvas.DrawLine(labelX, strikeY, labelX + label.MaxIntrinsicWidth, strikeY,
                    global::PixUI.Paint.Shared(Theme.TextColor, PaintStyle.Stroke, IconStrokeWidth));
            }
        }
        else
        {
            PaintVectorIcon(canvas, (W - IconSize) / 2, (H - IconSize) / 2);
        }
    }

    protected override void DisposeInternal()
    {
        _label?.Dispose();
        base.DisposeInternal();
    }

    private void PaintVectorIcon(ICanvas canvas, float x, float y)
    {
        var paint = global::PixUI.Paint.Shared(Theme.TextColor, PaintStyle.Stroke, IconStrokeWidth);
        switch (_vectorIcon)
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

    internal static IParagraph BuildLabel(string text, FontWeight weight, FontSlant slant)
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