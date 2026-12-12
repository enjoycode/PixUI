namespace PixUI;

public interface IImageFilter : IDisposable { }

public static class ImageFilter
{
    public static IImageFilter? CreateMatrix(Matrix3 matrix, IImageFilter? input = null)
        => Render.Backend.MakeImageFilterMatrix(matrix, input);

    public static IImageFilter? CreateBlur(float sigmaX, float sigmaY, TileMode tileMode = TileMode.Decal,
        IImageFilter? input = null, Rect? cropRect = null)
        => Render.Backend.MakeImageFilterBlur(sigmaX, sigmaY, tileMode, input, cropRect);

    public static IImageFilter? CreateColorFilter(IColorFilter colorFilter, IImageFilter? input = null,
        Rect? cropRect = null)
        => Render.Backend.MakeImageFilterColorFilter(colorFilter, input, cropRect);

    public static IImageFilter? CreateCompose(IImageFilter outer, IImageFilter inner)
        => Render.Backend.MakeImageFilterCompose(outer, inner);

    public static IImageFilter? CreateCrop(Rect rect, TileMode tileMode = TileMode.Decal,
        IImageFilter? input = null)
        => Render.Backend.MakeImageFilterCrop(rect, tileMode, input);

    public static IImageFilter? CreateDisplacementMapEffect(ColorChannel xChannel, ColorChannel yChannel, float scale,
        IImageFilter displacement, IImageFilter? input = null, Rect? cropRect = null)
        => Render.Backend.MakeImageFilterDisplacementMapEffect(xChannel, yChannel, scale, displacement, input,
            cropRect);

    public static IImageFilter? CreateDropShadow(float dx, float dy, float sigmaX, float sigmaY,
        Color color, IImageFilter? input = null, Rect? cropRect = null)
        => Render.Backend.MakeImageFilterDropShadow(dx, dy, sigmaX, sigmaY, color, input, cropRect);

    public static IImageFilter? CreateDropShadowOnly(float dx, float dy, float sigmaX, float sigmaY,
        Color color, IImageFilter? input = null, Rect? cropRect = null)
        => Render.Backend.MakeImageFilterDropShadowOnly(dx, dy, sigmaX, sigmaY, color, input, cropRect);

    public static IImageFilter? CreateEmpty()
        => Render.Backend.MakeImageFilterEmpty();

    public static IImageFilter? CreateDistantLitDiffuse(Point3 direction, Color lightColor, float surfaceScale,
        float kd, IImageFilter? input = null, Rect? cropRect = null)
        => Render.Backend.MakeImageFilterDistantLitDiffuse(direction, lightColor, surfaceScale, kd, input, cropRect);

    public static IImageFilter? CreatePointLitDiffuse(Point3 location, Color lightColor, float surfaceScale, float kd,
        IImageFilter? input = null, Rect? cropRect = null)
        => Render.Backend.MakeImageFilterPointLitDiffuse(location, lightColor, surfaceScale, kd, input, cropRect);

    public static IImageFilter? CreateSpotLitDiffuse(Point3 location, Point3 target, float specularExponent,
        float cutoffAngle, Color lightColor, float surfaceScale, float kd, IImageFilter? input = null,
        Rect? cropRect = null)
        => Render.Backend.MakeImageFilterSpotLitDiffuse(location, target, specularExponent, cutoffAngle, lightColor,
            surfaceScale, kd, input, cropRect);

    public static IImageFilter? CreateDistantLitSpecular(Point3 direction, Color lightColor, float surfaceScale,
        float ks, float shininess, IImageFilter? input = null, Rect? cropRect = null)
        => Render.Backend.MakeImageFilterDistantLitSpecular(direction, lightColor, surfaceScale, ks, shininess, input,
            cropRect);

    public static IImageFilter? CreatePointLitSpecular(Point3 location, Color lightColor, float surfaceScale, float ks,
        float shininess, IImageFilter? input = null, Rect? cropRect = null)
        => Render.Backend.MakeImageFilterPointLitSpecular(location, lightColor, surfaceScale, ks, shininess, input,
            cropRect);

    public static IImageFilter? CreateSpotLitSpecular(Point3 location, Point3 target, float specularExponent,
        float cutoffAngle, Color lightColor, float surfaceScale, float ks, float shininess,
        IImageFilter? input = null, Rect? cropRect = null)
        => Render.Backend.MakeImageFilterSpotLitSpecular(location, target, specularExponent, cutoffAngle, lightColor,
            surfaceScale, ks, shininess, input, cropRect);

    public static IImageFilter? CreateMatrixConvolution(SizeI kernelSize, ReadOnlySpan<float> kernel, float gain,
        float bias, Point kernelOffset, TileMode tileMode, bool convolveAlpha, IImageFilter? input = null,
        Rect? cropRect = null)
        => Render.Backend.MakeImageFilterMatrixConvolution(kernelSize, kernel, gain, bias, kernelOffset, tileMode,
            convolveAlpha, input, cropRect);

    public static IImageFilter? CreateMerge(IImageFilter? first, IImageFilter? second, Rect? cropRect = null)
        => Render.Backend.MakeImageFilterMerge(first, second, cropRect);

    public static IImageFilter? CreateMerge(IImageFilter?[] filters, Rect? cropRect = null)
        => Render.Backend.MakeImageFilterMerge(filters, cropRect);

    public static IImageFilter? CreateDilate(float radiusX, float radiusY, IImageFilter? input = null,
        Rect? cropRect = null)
        => Render.Backend.MakeImageFilterDilate(radiusX, radiusY, input, cropRect);

    public static IImageFilter? CreateErode(float radiusX, float radiusY, IImageFilter? input = null,
        Rect? cropRect = null)
        => Render.Backend.MakeImageFilterErode(radiusX, radiusY, input, cropRect);

    public static IImageFilter? CreateOffset(float dx, float dy, IImageFilter? input = null, Rect? cropRect = null)
        => Render.Backend.MakeImageFilterOffset(dx, dy, input, cropRect);

    public static IImageFilter? CreatePicture(IPicture picture, Rect? cropRect = null)
        => Render.Backend.MakeImageFilterPicture(picture, cropRect);

    public static IImageFilter? CreateTile(Rect src, Rect dst, IImageFilter input)
        => Render.Backend.MakeImageFilterTile(src, dst, input);

    public static IImageFilter? CreateBlendMode(BlendMode mode, IImageFilter? background,
        IImageFilter? foreground = null, Rect? cropRect = null)
        => Render.Backend.MakeImageFilterBlendMode(mode, background, foreground, cropRect);

    public static IImageFilter? CreateBlendMode(IBlender blender, IImageFilter? background,
        IImageFilter? foreground = null, Rect? cropRect = null)
        => Render.Backend.MakeImageFilterBlendMode(blender, background, foreground, cropRect);

    public static IImageFilter? CreateArithmetic(float k1, float k2, float k3, float k4, bool enforcePMColor,
        IImageFilter? background = null, IImageFilter? foreground = null, Rect? cropRect = null)
        => Render.Backend.MakeImageFilterArithmetic(k1, k2, k3, k4, enforcePMColor, background, foreground,
            cropRect);

    public static IImageFilter? CreateImage(IImage image)
        => Render.Backend.MakeImageFilterImage(image);

    public static IImageFilter? CreateImage(IImage image, Rect src, Rect dst)
        => Render.Backend.MakeImageFilterImage(image, src, dst);

    public static IImageFilter? CreateMagnifier(Rect lensBounds, float zoomAmount, float inset,
        IImageFilter? input = null, Rect? cropRect = null)
        => Render.Backend.MakeImageFilterMagnifier(lensBounds, zoomAmount, inset, input, cropRect);

    public static IImageFilter? CreateShader(IShader? shader, bool dither = false, Rect? cropRect = null)
        => Render.Backend.MakeImageFilterShader(shader, dither, cropRect);
}
