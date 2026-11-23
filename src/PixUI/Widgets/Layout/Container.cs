namespace PixUI;

[BindableWidget]
public sealed partial class Container : SingleChildWidget, ISizable
{
    public Container()
    {
        IsLayoutTight = false; //暂默认布局时充满可用空间
    }

    public override bool IsOpaque => FillColor.Value is { IsOpaque: true };

    [BindableProperty(listener: "Repaint")]
    public partial BindableProperty<Color?> FillColor { get; set; }
    
    [BindableProperty(validator: "{0} >= 0", listener: "Relayout")]
    public partial BindableProperty<float?> Width { get; set; }

    [BindableProperty(validator: "{0} >= 0", listener: "Relayout")]
    public partial BindableProperty<float?> Height { get; set; }
    
    public override float? GetWidth() => Width.Value;
    
    public override float? GetHeight() => Height.Value;

    public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
    {
        if (FillColor.Value != null)
            canvas.DrawRect(Rect.FromLTWH(0, 0, W, H), Paint.Shared(FillColor.Value.Value));

        PaintChildren(canvas, area);
    }
}