namespace PixUI.Drawing.Skia;

public sealed class SKMaskFilter : SKObject, ISKReferenceCounted, IMaskFilter
{
    //public const int TableMaxLength = 256;

    private SKMaskFilter(IntPtr handle, bool owns) : base(handle, owns) { }

    internal static SKMaskFilter? GetObject(IntPtr handle) =>
        GetOrAddObject(handle, (h, o) => new SKMaskFilter(h, o));

    public static SKMaskFilter? CreateBlur(BlurStyle blurStyle, float sigma)
        => GetObject(SkiaApi.sk_maskfilter_new_blur(blurStyle, sigma));

    public static SKMaskFilter? CreateBlur(BlurStyle blurStyle, float sigma, bool respectCTM)
    {
        return GetObject(SkiaApi.sk_maskfilter_new_blur_with_flags(blurStyle, sigma, respectCTM));
    }

    public static SKMaskFilter? CreateGamma(float gamma)
    {
        return GetObject(SkiaApi.sk_maskfilter_new_gamma(gamma));
    }

    public static SKMaskFilter? CreateClip(byte min, byte max)
    {
        return GetObject(SkiaApi.sk_maskfilter_new_clip(min, max));
    }

    public static SKMaskFilter? CreateShader(SKShader shader)
    {
        if (shader == null)
            throw new ArgumentNullException(nameof(shader));

        var maskFilter = GetObject(SkiaApi.sk_maskfilter_new_shader(shader.Handle));
        GC.KeepAlive(shader);
        return maskFilter;
    }
}