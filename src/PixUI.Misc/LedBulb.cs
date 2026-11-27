namespace PixUI;

[BindableWidget]
public sealed partial class LedBulb : Widget, ISizable
{
    public LedBulb()
    {
        Width = Height = 30;
    }

    [BindableProperty(validator: "{0} >= 0")]
    public partial BindableProperty<float?> Width { get; set; }

    [BindableProperty(validator: "{0} >= 0")]
    public partial BindableProperty<float?> Height { get; set; }

    [BindableProperty(defaultValue: "new Color(153, 255, 54)")]
    public partial BindableProperty<Color> Color { get; set; }

    private Color DarkColor => Colors.Dark(Color.Value);
    private Color DarkDarkColor => Colors.DarkDark(Color.Value);

    [BindableProperty(defaultValue: "true")]
    public partial BindableProperty<bool> On { get; set; }

    protected override float? GetWidth() => Width.Value;
    protected override float? GetHeight() => Height.Value;

    protected override void OnLayout(Size maxSize)
    {
        SetLayoutSize(maxSize.Width, maxSize.Height);
    }

    public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
    {
        // Is the bulb on or off
        var lightColor = On.Value ? Color.Value : DarkColor.WithAlpha(150);
        var darkColor = On.Value ? DarkColor : DarkDarkColor;

        // Calculate the dimensions of the bulb
        var width = W /*- (this.Padding.Left + this.Padding.Right)*/;
        var height = H /*- (this.Padding.Top + this.Padding.Bottom)*/;
        // Diameter is the lesser of width and height
        var diameter = Math.Min(width, height);
        // Subtract 1 pixel so ellipse doesn't get cut off
        diameter = Math.Max(diameter - 1, 1);

        // Draw the background ellipse
        var rectangle = Rect.FromLTWH(0 /*this.Padding.Left*/, 0 /*this.Padding.Top*/, diameter, diameter);
        var paint = Paint.Shared(darkColor);
        paint.IsAntialias = true;
        canvas.DrawOval(rectangle, paint);

        // Draw the glow gradient
        using var gradient1 = Shader.CreateRadialGradient(rectangle.Center, rectangle.Width / 2f,
            [lightColor, lightColor.WithAlpha(0)], null, TileMode.Clamp);
        paint = Paint.Shared();
        paint.Shader = gradient1;
        paint.IsAntialias = true;
        canvas.DrawOval(rectangle, paint);

        // Draw the white reflection gradient
        var offset = Convert.ToInt32(diameter * .15F);
        var diameter1 = Convert.ToInt32(rectangle.Width * .8F);
        var whiteRect = Rect.FromLTWH(rectangle.X - offset, rectangle.Y - offset, diameter1, diameter1);
        var reflectionColor = new Color(255, 255, 255, 180);
        var surroundColor = new Color(255, 255, 255, 0);
        using var gradient2 = Shader.CreateRadialGradient(whiteRect.Center, whiteRect.Width / 2f,
            [reflectionColor, surroundColor], null, TileMode.Clamp);
        paint = Paint.Shared();
        paint.Shader = gradient2;
        paint.IsAntialias = true;
        canvas.DrawOval(whiteRect, paint);

        // Draw the border
        if (On.Value)
        {
            paint = Paint.Shared(Colors.Black.WithAlpha(85), PaintStyle.Stroke);
            paint.IsAntialias = true;
            canvas.DrawOval(rectangle, paint);
        }
    }
}