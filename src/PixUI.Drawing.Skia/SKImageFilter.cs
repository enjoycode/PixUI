namespace PixUI.Drawing.Skia;

public sealed unsafe class SKImageFilter : SKObject, ISKReferenceCounted, IImageFilter
{
    private SKImageFilter(IntPtr handle, bool owns) : base(handle, owns) { }

    internal static SKImageFilter? GetObject(IntPtr handle) =>
        GetOrAddObject(handle, (h, o) => new SKImageFilter(h, o));

    public static SKImageFilter? CreateBlendMode(BlendMode mode, SKImageFilter? background, SKImageFilter? foreground)
        => CreateBlendMode(mode, background, foreground, null);

    private static SKImageFilter? CreateBlendMode(BlendMode mode, SKImageFilter? background, SKImageFilter? foreground,
        Rect* cropRect)
    {
        var filter = GetObject(SkiaApi.sk_imagefilter_new_blend(mode, background?.Handle ?? IntPtr.Zero,
            foreground?.Handle ?? IntPtr.Zero, cropRect));
        GC.KeepAlive(background);
        GC.KeepAlive(foreground);
        return filter;
    }

    public static SKImageFilter? CreateBlur(float sigmaX, float sigmaY, TileMode tileMode,
        SKImageFilter? input) => CreateBlur(sigmaX, sigmaY, tileMode, input, null);

    private static SKImageFilter? CreateBlur(float sigmaX, float sigmaY, SKShaderTileMode tileMode,
        SKImageFilter? input, SKRect* cropRect)
    {
        var filter = GetObject(SkiaApi.sk_imagefilter_new_blur(sigmaX, sigmaY, tileMode,
            input?.Handle ?? IntPtr.Zero, cropRect));
        GC.KeepAlive(input);
        return filter;
    }

    public static SKImageFilter? CreateColorFilter(SKColorFilter cf, SKImageFilter? input)
        => CreateColorFilter(cf, input, null);

    private static SKImageFilter? CreateColorFilter(SKColorFilter cf, SKImageFilter? input, SKRect* cropRect)
    {
        _ = cf ?? throw new ArgumentNullException(nameof(cf));
        var filter = GetObject(SkiaApi.sk_imagefilter_new_color_filter(cf.Handle,
            input?.Handle ?? IntPtr.Zero, cropRect));
        GC.KeepAlive(cf);
        GC.KeepAlive(input);
        return filter;
    }

    public static SKImageFilter? CreateCompose(SKImageFilter? outer, SKImageFilter? inner) =>
        GetObject(SkiaApi.sk_imagefilter_new_compose(outer?.Handle ?? IntPtr.Zero, inner?.Handle ?? IntPtr.Zero));

    public static SKImageFilter? CreateDilate(float radiusX, float radiusY, SKImageFilter? input)
        => CreateDilate(radiusX, radiusY, input, null);

    private static SKImageFilter? CreateDilate(float radiusX, float radiusY, SKImageFilter? input, SKRect* cropRect)
    {
        var filter = GetObject(SkiaApi.sk_imagefilter_new_dilate(radiusX, radiusY,
            input?.Handle ?? IntPtr.Zero, cropRect));
        GC.KeepAlive(input);
        return filter;
    }

    public static SKImageFilter? CreateDisplacementMapEffect(ColorChannel xChannel,
        ColorChannel yChannel, float scale, SKImageFilter? displacement, SKImageFilter? input) =>
        CreateDisplacementMapEffect(xChannel, yChannel, scale, displacement, input, null);

    private static SKImageFilter? CreateDisplacementMapEffect(ColorChannel xChannelSelector,
        ColorChannel yChannelSelector, float scale, SKImageFilter? displacement, SKImageFilter? input, SKRect* cropRect)
    {
        _ = displacement ?? throw new ArgumentNullException(nameof(displacement));
        var filter = GetObject(SkiaApi.sk_imagefilter_new_displacement_map_effect(xChannelSelector, yChannelSelector,
            scale, displacement.Handle, input?.Handle ?? IntPtr.Zero, cropRect));
        GC.KeepAlive(displacement);
        GC.KeepAlive(input);
        return filter;
    }

    public static SKImageFilter? CreateDropShadow(float dx, float dy, float sigmaX, float sigmaY, Color color,
        SKImageFilter? input) => CreateDropShadow(dx, dy, sigmaX, sigmaY, color, input, null);

    private static SKImageFilter? CreateDropShadow(float dx, float dy, float sigmaX, float sigmaY, Color color,
        SKImageFilter? input, SKRect* cropRect)
    {
        var filter = GetObject(SkiaApi.sk_imagefilter_new_drop_shadow(dx, dy, sigmaX, sigmaY, (uint)color,
            input?.Handle ?? IntPtr.Zero, cropRect));
        GC.KeepAlive(input);
        return filter;
    }

    public static SKImageFilter? CreateDropShadowOnly(float dx, float dy, float sigmaX, float sigmaY, Color color,
        SKImageFilter? input) => CreateDropShadowOnly(dx, dy, sigmaX, sigmaY, color, input, null);

    private static SKImageFilter? CreateDropShadowOnly(float dx, float dy, float sigmaX, float sigmaY, Color color,
        SKImageFilter? input, SKRect* cropRect)
    {
        var filter = GetObject(SkiaApi.sk_imagefilter_new_drop_shadow_only(dx, dy, sigmaX, sigmaY, (uint)color,
            input?.Handle ?? IntPtr.Zero, cropRect));
        GC.KeepAlive(input);
        return filter;
    }

    public static SKImageFilter? CreateErode(float radiusX, float radiusY, SKImageFilter? input)
        => CreateErode(radiusX, radiusY, input, null);

    private static SKImageFilter? CreateErode(float radiusX, float radiusY, SKImageFilter? input, SKRect* cropRect)
    {
        var filter = GetObject(SkiaApi.sk_imagefilter_new_erode(radiusX, radiusY,
            input?.Handle ?? IntPtr.Zero, cropRect));
        GC.KeepAlive(input);
        return filter;
    }

    //TODO: others
}