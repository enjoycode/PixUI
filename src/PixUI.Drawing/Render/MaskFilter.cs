namespace PixUI;

public interface IMaskFilter : IDisposable { }

public static class MaskFilter
{
    private const float BlurSigmaScale = 0.57735f;

    public static float ConvertRadiusToSigma(float radius) =>
        radius > 0 ? BlurSigmaScale * radius + 0.5f : 0.0f;

    public static float ConvertSigmaToRadius(float sigma) =>
        sigma > 0.5f ? (sigma - 0.5f) / BlurSigmaScale : 0.0f;

    public static IMaskFilter? CreateBlur(BlurStyle blurStyle, float sigma, bool respectCTM = true)
        => Render.Backend.MakeMaskFilterBlur(blurStyle, sigma, respectCTM);

    public static IMaskFilter? CreateGamma(float gamma)
        => Render.Backend.MakeMaskFilterGamma(gamma);

    public static IMaskFilter? CreateClip(byte min, byte max)
        => Render.Backend.MakeMaskFilterClip(min, max);

    public static IMaskFilter? CreateShader(IShader shader)
        => Render.Backend.MakeMaskFilterShader(shader);
}