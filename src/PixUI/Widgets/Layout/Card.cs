namespace PixUI;

[StylableWidget<CardStyle>, BindableWidget]
public sealed partial class Card : SingleChildWidget, ISizable
{
    [BindableProperty(validator: "{0} >= 0", listener: "Relayout")]
    public partial BindableProperty<float?> Width { get; set; }

    [BindableProperty(validator: "{0} >= 0", listener: "Relayout")]
    public partial BindableProperty<float?> Height { get; set; }

    public override float? GetWidth() => Width.Value;

    public override float? GetHeight() => Height.Value;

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

        var style = GetStyle();
        var margin = style.Margin.Value;
        var padding = Padding?.Value ?? EdgeInsets.All(0);

        Child.PerformLayout(new(maxSize.Width - margin.Horizontal - padding.Horizontal,
            maxSize.Height - margin.Vertical - padding.Vertical));
        Child.SetLayoutLocation(margin.Left + padding.Left, margin.Top + padding.Top);
        SetLayoutSize(Child.W + margin.Horizontal + padding.Horizontal, Child.H + margin.Vertical + padding.Vertical);
    }

    private Rect GetChildRect(CardStyle style)
    {
        var margin = style.Margin.Value;
        return Rect.FromLTWH(margin.Left, margin.Top, W - margin.Left - margin.Right,
            H - margin.Top - margin.Bottom);
    }

    public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
    {
        var style = GetStyle();
        var color = style.Color.Value;
        var shadowColor = style.ShadowColor.Value;
        var elevation = style.Elevation.Value;
        var rect = GetChildRect(style);
        var shape = style.Shape.Value;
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

[StyleObject<Card>]
public sealed partial class CardStyle : Style<Card, CardStyle>, IStyle<CardStyle>
{
    public static CardStyle? Default { get; set; }

    private static readonly ShapeBorder DefaultShape =
        new RoundedRectangleBorder(null, BorderRadius.All(Radius.Circular(4)));

    [BindableProperty(defaultValue: "Theme.BackgroundColor")]
    public partial BindableProperty<Color> Color { get; set; }

    [BindableProperty(defaultValue: "Theme.ShadowColor")]
    public partial BindableProperty<Color> ShadowColor { get; set; }

    [BindableProperty(defaultValue: "2f")] public partial BindableProperty<float> Elevation { get; set; }

    [BindableProperty(defaultValue: "EdgeInsets.All(4)", listener: "Relayout")]
    public partial BindableProperty<EdgeInsets> Margin { get; set; }

    [BindableProperty(defaultValue: "DefaultShape", listener: "Relayout")]
    public partial BindableProperty<ShapeBorder> Shape { get; set; }
}