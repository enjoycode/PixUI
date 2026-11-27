namespace PixUI;

[StylableWidget, BindableWidget]
public sealed partial class Card : SingleChildWidget, ISizable
{
    internal static readonly DefaultStyle<ShapeBorder> DefaultShape =
        new RoundedRectangleBorder(null, BorderRadius.All(Radius.Circular(4)));
    
    [BindableProperty(validator: "{0} >= 0", listener: "Relayout")]
    public partial BindableProperty<float?> Width { get; set; }

    [BindableProperty(validator: "{0} >= 0", listener: "Relayout")]
    public partial BindableProperty<float?> Height { get; set; }
    
    [BindableProperty(listener: "Relayout")]
    public partial BindableProperty<EdgeInsets> Padding { get; set; }
    
    [BindableProperty(defaultValue: "Theme.BackgroundColor")]
    public partial StyleProperty<Color> Color { get; set; }

    [BindableProperty(defaultValue: "Theme.ShadowColor")]
    public partial StyleProperty<Color> ShadowColor { get; set; }

    [BindableProperty(defaultValue: "2f")] public partial BindableProperty<float> Elevation { get; set; }

    [BindableProperty(defaultValue: "EdgeInsets.All(4)", listener: "Relayout")]
    public partial StyleProperty<EdgeInsets> Margin { get; set; }

    [BindableProperty(defaultValue: "Card.DefaultShape", listener: "Relayout")]
    public partial StyleProperty<ShapeBorder> Shape { get; set; }

    protected override float? GetWidth() => Width.Value;

    protected override float? GetHeight() => Height.Value;
    
    protected override EdgeInsets GetPadding() => Padding.Value;

    #region ====Overrides====

    //TODO:方形框无Margin且不透明背景
    //protected internal override bool IsOpaque => _color != null && _color.Value.Alpha == 0;

    protected override void OnLayout(Size maxSize)
    {
        if (Child == null)
        {
            SetLayoutSize(maxSize);
            return;
        }

        var margin = Margin.Value;
        var padding = Padding.Value;

        Child.PerformLayout(new(maxSize.Width - margin.Horizontal - padding.Horizontal,
            maxSize.Height - margin.Vertical - padding.Vertical));
        Child.SetLayoutLocation(margin.Left + padding.Left, margin.Top + padding.Top);
        SetLayoutSize(Child.W + margin.Horizontal + padding.Horizontal, Child.H + margin.Vertical + padding.Vertical);
    }

    private Rect GetChildRect()
    {
        var margin = Margin.Value;
        return Rect.FromLTWH(margin.Left, margin.Top, W - margin.Left - margin.Right,
            H - margin.Top - margin.Bottom);
    }

    public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
    {
        var color = Color.Value;
        var shadowColor = ShadowColor.Value;
        var elevation = Elevation.Value;
        var rect = GetChildRect();
        var shape = Shape.Value;
        var outerPath = shape.GetOuterPath(rect);

        //先画阴影
        if (elevation > 0)
        {
            canvas.Save();
            canvas.ClipPath(outerPath, ClipOp.Difference, true);
            canvas.DrawShadow(outerPath, shadowColor, elevation,
                shadowColor.Alpha != 0xFF, Root!.Window.ScaleFactor);
            canvas.Restore();
        }

        //Clip外形后填充背景及边框
        canvas.Save();
        canvas.ClipPath(outerPath, ClipOp.Intersect, true);
        var fill = Paint.Shared(color);
        canvas.DrawRect(rect, fill);
        shape.Paint(canvas, rect);

        PaintChildren(canvas, area);

        canvas.Restore();
    }

    #endregion
}