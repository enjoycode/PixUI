namespace PixUI;

[BindableWidget, StylableWidget("TextStyle")]
public abstract partial class TextBase : Widget, ISizable
{
    private int _maxLines = 1;

    protected IParagraph? CachedParagraph { get; private set; }

    #region ====Bindable & Style Properties=====

    [BindableProperty(defaultValue: "string.Empty", listener: "OnTextChanged")]
    public partial BindableProperty<string> Text { get; set; }

    BindableProperty<float?> ISizable.Width
    {
        get => Width.ToBindableProperty();
        set => Width = value;
    }

    BindableProperty<float?> ISizable.Height
    {
        get => Height.ToBindableProperty();
        set => Height = value;
    }

    [BindableProperty(validator: "{0} >= 0", listener: "Relayout")]
    public partial StyleProperty<float?> Width { get; set; }

    [BindableProperty(validator: "{0} >= 0", listener: "Relayout")]
    public partial StyleProperty<float?> Height { get; set; }

    [BindableProperty(defaultValue: "Theme.FontSize", validator: "{0} >= 0", listener: "OnFontSizeChanged")]
    public partial StyleProperty<float> FontSize { get; set; }

    [BindableProperty(defaultValue: "PixUI.FontWeight.Normal", listener: "OnFontWeightChanged")]
    public partial StyleProperty<FontWeight> FontWeight { get; set; }

    [BindableProperty(defaultValue: "Theme.TextColor", listener: "OnTextColorChanged")]
    public partial StyleProperty<Color> TextColor { get; set; }

    #endregion
    
    protected virtual bool ForceHeight { get; } = false;

    public int MaxLines
    {
        set
        {
            if (value <= 0) throw new ArgumentException();
            if (_maxLines != value)
            {
                _maxLines = value;
                if (IsMounted)
                {
                    CachedParagraph?.Dispose();
                    CachedParagraph = null;
                    Relayout();
                }
            }
        }
    }

    protected virtual void OnTextChanged(State? _)
    {
        ClearCachedParagraph();
        DebugLabel = Text.Value;
        if (this is EditableText)
            Repaint();
        else
            Relayout();
    }

    private void OnFontSizeChanged(State<float>? _)
    {
        ClearCachedParagraph();
        Relayout();
    }

    private void OnFontWeightChanged(State<FontWeight>? _)
    {
        ClearCachedParagraph();
        Repaint();
    }

    private void OnTextColorChanged(State<Color>? _)
    {
        ClearCachedParagraph(); //TODO: fast change paragraph color
        Repaint();
    }

    public void ClearCachedParagraph()
    {
        //TODO: fast update font size or color use skia paragraph
        CachedParagraph?.Dispose();
        CachedParagraph = null;
    }

    protected void BuildParagraph(string text, float width)
    {
        //if (_cachedParagraph != null) return;
        CachedParagraph?.Dispose();

        var color = TextColor.Value;
        CachedParagraph = BuildParagraphInternal(text, width, color);
    }

    protected IParagraph BuildParagraphInternal(string text, float width, in Color color)
    {
        FontStyle? fontStyle = new FontStyle(FontWeight.Value, FontSlant.Upright);
        return TextPainter.BuildParagraph(text, width, FontSize.Value, color, fontStyle, _maxLines, ForceHeight);
    }

    protected sealed override float? GetWidth() => Width.Value;

    protected sealed override float? GetHeight() => Height.Value;

    protected override void OnLayout(Size maxSize)
    {
        if (string.IsNullOrEmpty(Text.Value) || Text.Value.Length == 0)
        {
            SetLayoutSize(Width.Value == null ? 0 : maxSize.Width, Height.Value == null ? 0 : maxSize.Height);
            return;
        }

        BuildParagraph(Text.Value, maxSize.Width);

        //TODO:wait skia fix bug
        //https://groups.google.com/g/skia-discuss/c/WXUVWrcgiko?pli=1
        //https://bugs.chromium.org/p/skia/issues/list?q=Area=%22TextLayout%22

        //W = Math.Min(width, _cachedParagraph.LongestLine);
        var textWidth = CachedParagraph!.MaxIntrinsicWidth;
        var textHeight = CachedParagraph.Height;
        SetLayoutSize(
            Width.Value == null ? Math.Min(maxSize.Width, textWidth) : maxSize.Width,
            Height.Value == null ? Math.Min(maxSize.Height, textHeight) : maxSize.Height
        );
    }

    public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
    {
        if (string.IsNullOrEmpty(Text.Value) || Text.Value.Length == 0) return;

        if (CachedParagraph == null) //可能颜色改变后导致的缓存丢失，可以简单重建
        {
            var width = Width.Value == null
                ? AvailableSize.Width
                : Math.Min(Math.Max(0f, Width.Value.Value), AvailableSize.Width);
            BuildParagraph(Text.Value, width);
        }

        //非EditableText超出范围(overflow)裁截绘制区域
        var paragraphWidth = CachedParagraph!.MaxIntrinsicWidth;
        var paragraphHeight = CachedParagraph.Height;
        var overflow = this is not EditableText && (paragraphWidth > W || paragraphHeight > H);
        if (overflow)
        {
            canvas.Save();
            canvas.ClipRect(Rect.FromLTWH(0, 0, W, H), ClipOp.Intersect, false);
        }

        canvas.DrawParagraph(CachedParagraph!, 0, 0);

        if (overflow)
            canvas.Restore();
    }

    protected override void DisposeInternal()
    {
        ClearCachedParagraph();
        base.DisposeInternal();
    }
}