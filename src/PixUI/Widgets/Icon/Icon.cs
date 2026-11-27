namespace PixUI;

/// <summary>
/// 字体图标组件
/// </summary>
[StylableWidget, BindableWidget]
public sealed partial class Icon : Widget
{
    public Icon() { }

    public Icon(BindableProperty<IconData> data)
    {
        Data = data.Value;
    }

    private IconGlyph _glyph;

    [BindableProperty(listener: "OnDataChanged")]
    public partial BindableProperty<IconData> Data { get; set; }

    [BindableProperty(defaultValue: "Theme.FontSize", listener: "OnSizeChanged")]
    public partial StyleProperty<float> Size { get; set; }

    [BindableProperty(defaultValue: "Theme.IconColor")]
    public partial StyleProperty<Color> Color { get; set; }

    private void OnDataChanged(State? _)
    {
        if (_glyph.Font == null)
        {
            _glyph = new IconGlyph(Data.Value, Size.Value);
        }
        else
        {
            //TODO: 比较IconData.Asset是否相同
            _glyph.GlyphId = _glyph.Font.GetGlyph(Data.Value.CodePoint);
        }
        Repaint();
    }

    private void OnSizeChanged(State<float>? _)
    {
        if (_glyph.Font == null) return;
        _glyph.Font.Size = Size.Value;
        Relayout();
    }

    protected override void OnLayout(Size maxSize)
    {
        var size = Size.Value; //TODO: measure font size
        SetLayoutSize(Math.Max(0, Math.Min(maxSize.Width, size)),
            Math.Max(0, Math.Min(maxSize.Height, size)));
    }

    public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
    {
        var color = Color.Value;
        _glyph.Paint(canvas, color);
    }

    protected override void DisposeInternal()
    {
        _glyph.Dispose();
        base.DisposeInternal();
    }
}