namespace PixUI.Drawing.Skia;

public sealed unsafe class SKShader : SKObject, ISKReferenceCounted, IShader
{
    private SKShader(IntPtr handle, bool owns) : base(handle, owns) { }

    internal static SKShader? GetObject(IntPtr handle) =>
        GetOrAddObject(handle, (h, o) => new SKShader(h, o));

    public static SKShader? CreateLinearGradient(Point start, Point end, Color[] colors, float[]? colorPos,
        TileMode mode)
    {
        if (colors == null)
            throw new ArgumentNullException(nameof(colors));
        if (colorPos != null && colors.Length != colorPos.Length)
            throw new ArgumentException("The number of colors must match the number of color positions.");

        var points = stackalloc Point[] { start, end };
        fixed (Color* c = colors)
        fixed (float* cp = colorPos)
        {
            return GetObject(
                SkiaApi.sk_shader_new_linear_gradient(points, (uint*)c, cp, colors.Length, mode, null));
        }
    }

    public static SKShader? CreateRadialGradient(Point center, float radius, Color[] colors, float[]? colorPos,
        TileMode mode)
    {
        if (colors == null)
            throw new ArgumentNullException(nameof(colors));
        if (colorPos != null && colors.Length != colorPos.Length)
            throw new ArgumentException("The number of colors must match the number of color positions.");

        fixed (Color* c = colors)
        fixed (float* cp = colorPos)
        {
            return GetObject(SkiaApi.sk_shader_new_radial_gradient(&center, radius, (uint*)c, cp, colors.Length,
                mode, null));
        }
    }

    public static SKShader? CreateSweepGradient(SKPoint center, ColorF[] colors, SKColorSpace colorspace,
        float[]? colorPos, TileMode tileMode, float startAngle, float endAngle, SKMatrix localMatrix)
    {
        if (colors == null)
            throw new ArgumentNullException(nameof(colors));
        if (colorPos != null && colors.Length != colorPos.Length)
            throw new ArgumentException("The number of colors must match the number of color positions.");

        fixed (ColorF* c = colors)
        fixed (float* cp = colorPos)
        {
            var shader = GetObject(SkiaApi.sk_shader_new_sweep_gradient_color4f(&center, c,
                colorspace?.Handle ?? IntPtr.Zero, cp, colors.Length, tileMode, startAngle, endAngle, &localMatrix));
            GC.KeepAlive(colorspace);
            return shader;
        }
    }

    public static SKShader? CreateImage(SKImage src) => CreateImage(src, TileMode.Clamp, TileMode.Clamp);

    public static SKShader? CreateImage(SKImage src, TileMode tmx, TileMode tmy)
    {
        if (src == null)
            throw new ArgumentNullException(nameof(src));
        return src.ToShader(tmx, tmy) as SKShader;
    }

    public static SKShader? CreateImage(SKImage src, TileMode tmx, TileMode tmy, Matrix3 localMatrix)
    {
        if (src == null)
            throw new ArgumentNullException(nameof(src));
        return src.ToShader(tmx, tmy, localMatrix) as SKShader;
    }
}