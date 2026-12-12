namespace PixUI.Drawing.Skia;

public sealed unsafe class SKImageFilter : SKObject, ISKReferenceCounted, IImageFilter
{
    private SKImageFilter(IntPtr handle, bool owns) : base(handle, owns) { }

    internal static SKImageFilter? GetObject(IntPtr handle) =>
        GetOrAddObject(handle, (h, o) => new SKImageFilter(h, o));

    public static SKImageFilter? CreateMatrix(Matrix3 matrix, SKSamplingOptions sampling = default,
        SKImageFilter? input = null)
    {
        var filter = GetObject(SkiaApi.sk_imagefilter_new_matrix_transform(&matrix, &sampling,
            input?.Handle ?? IntPtr.Zero));
        GC.KeepAlive(input);
        return filter;
    }

    public static SKImageFilter? CreateBlur(float sigmaX, float sigmaY, TileMode tileMode = TileMode.Decal,
        SKImageFilter? input = null, Rect? cropRect = null)
    {
        var crop = cropRect.GetValueOrDefault();
        var filter = GetObject(SkiaApi.sk_imagefilter_new_blur(sigmaX, sigmaY, tileMode,
            input?.Handle ?? IntPtr.Zero, cropRect.HasValue ? &crop : null));
        GC.KeepAlive(input);
        return filter;
    }

    public static SKImageFilter? CreateColorFilter(SKColorFilter cf, SKImageFilter? input = null,
        Rect? cropRect = null)
    {
        _ = cf ?? throw new ArgumentNullException(nameof(cf));
        var crop = cropRect.GetValueOrDefault();
        var filter = GetObject(SkiaApi.sk_imagefilter_new_color_filter(cf.Handle,
            input?.Handle ?? IntPtr.Zero, cropRect.HasValue ? &crop : null));
        GC.KeepAlive(cf);
        GC.KeepAlive(input);
        return filter;
    }

    public static SKImageFilter? CreateCompose(SKImageFilter? outer, SKImageFilter? inner)
    {
        _ = outer ?? throw new ArgumentNullException(nameof(outer));
        _ = inner ?? throw new ArgumentNullException(nameof(inner));
        var filter = GetObject(SkiaApi.sk_imagefilter_new_compose(outer.Handle, inner.Handle));
        GC.KeepAlive(outer);
        GC.KeepAlive(inner);
        return filter;
    }

    public static SKImageFilter? CreateCrop(Rect rect, TileMode tileMode = TileMode.Decal,
        SKImageFilter? input = null)
    {
        var filter = GetObject(SkiaApi.sk_imagefilter_new_crop(&rect, tileMode,
            input?.Handle ?? IntPtr.Zero));
        GC.KeepAlive(input);
        return filter;
    }

    public static SKImageFilter? CreateDisplacementMapEffect(ColorChannel xChannel, ColorChannel yChannel,
        float scale, SKImageFilter displacement, SKImageFilter? input = null, Rect? cropRect = null)
    {
        _ = displacement ?? throw new ArgumentNullException(nameof(displacement));
        var crop = cropRect.GetValueOrDefault();
        var filter = GetObject(SkiaApi.sk_imagefilter_new_displacement_map_effect(xChannel, yChannel, scale,
            displacement.Handle, input?.Handle ?? IntPtr.Zero, cropRect.HasValue ? &crop : null));
        GC.KeepAlive(displacement);
        GC.KeepAlive(input);
        return filter;
    }

    public static SKImageFilter? CreateDropShadow(float dx, float dy, float sigmaX, float sigmaY, Color color,
        SKImageFilter? input = null, Rect? cropRect = null)
    {
        var crop = cropRect.GetValueOrDefault();
        var filter = GetObject(SkiaApi.sk_imagefilter_new_drop_shadow(dx, dy, sigmaX, sigmaY, (uint)color,
            input?.Handle ?? IntPtr.Zero, cropRect.HasValue ? &crop : null));
        GC.KeepAlive(input);
        return filter;
    }

    public static SKImageFilter? CreateDropShadowOnly(float dx, float dy, float sigmaX, float sigmaY, Color color,
        SKImageFilter? input = null, Rect? cropRect = null)
    {
        var crop = cropRect.GetValueOrDefault();
        var filter = GetObject(SkiaApi.sk_imagefilter_new_drop_shadow_only(dx, dy, sigmaX, sigmaY, (uint)color,
            input?.Handle ?? IntPtr.Zero, cropRect.HasValue ? &crop : null));
        GC.KeepAlive(input);
        return filter;
    }

    public static SKImageFilter? CreateEmpty() =>
        GetObject(SkiaApi.sk_imagefilter_new_empty());

    public static SKImageFilter? CreateDistantLitDiffuse(Point3 direction, Color lightColor, float surfaceScale,
        float kd, SKImageFilter? input = null, Rect? cropRect = null)
    {
        var crop = cropRect.GetValueOrDefault();
        var filter = GetObject(SkiaApi.sk_imagefilter_new_distant_lit_diffuse(&direction, (uint)lightColor,
            surfaceScale, kd, input?.Handle ?? IntPtr.Zero, cropRect.HasValue ? &crop : null));
        GC.KeepAlive(input);
        return filter;
    }

    public static SKImageFilter? CreatePointLitDiffuse(Point3 location, Color lightColor, float surfaceScale,
        float kd, SKImageFilter? input = null, Rect? cropRect = null)
    {
        var crop = cropRect.GetValueOrDefault();
        var filter = GetObject(SkiaApi.sk_imagefilter_new_point_lit_diffuse(&location, (uint)lightColor,
            surfaceScale, kd, input?.Handle ?? IntPtr.Zero, cropRect.HasValue ? &crop : null));
        GC.KeepAlive(input);
        return filter;
    }

    public static SKImageFilter? CreateSpotLitDiffuse(Point3 location, Point3 target, float specularExponent,
        float cutoffAngle, Color lightColor, float surfaceScale, float kd, SKImageFilter? input = null,
        Rect? cropRect = null)
    {
        var crop = cropRect.GetValueOrDefault();
        var filter = GetObject(SkiaApi.sk_imagefilter_new_spot_lit_diffuse(&location, &target, specularExponent,
            cutoffAngle, (uint)lightColor, surfaceScale, kd, input?.Handle ?? IntPtr.Zero,
            cropRect.HasValue ? &crop : null));
        GC.KeepAlive(input);
        return filter;
    }

    public static SKImageFilter? CreateDistantLitSpecular(Point3 direction, Color lightColor, float surfaceScale,
        float ks, float shininess, SKImageFilter? input = null, Rect? cropRect = null)
    {
        var crop = cropRect.GetValueOrDefault();
        var filter = GetObject(SkiaApi.sk_imagefilter_new_distant_lit_specular(&direction, (uint)lightColor,
            surfaceScale, ks, shininess, input?.Handle ?? IntPtr.Zero, cropRect.HasValue ? &crop : null));
        GC.KeepAlive(input);
        return filter;
    }

    public static SKImageFilter? CreatePointLitSpecular(Point3 location, Color lightColor, float surfaceScale,
        float ks, float shininess, SKImageFilter? input = null, Rect? cropRect = null)
    {
        var crop = cropRect.GetValueOrDefault();
        var filter = GetObject(SkiaApi.sk_imagefilter_new_point_lit_specular(&location, (uint)lightColor,
            surfaceScale, ks, shininess, input?.Handle ?? IntPtr.Zero, cropRect.HasValue ? &crop : null));
        GC.KeepAlive(input);
        return filter;
    }

    public static SKImageFilter? CreateSpotLitSpecular(Point3 location, Point3 target, float specularExponent,
        float cutoffAngle, Color lightColor, float surfaceScale, float ks, float shininess,
        SKImageFilter? input = null, Rect? cropRect = null)
    {
        var crop = cropRect.GetValueOrDefault();
        var filter = GetObject(SkiaApi.sk_imagefilter_new_spot_lit_specular(&location, &target, specularExponent,
            cutoffAngle, (uint)lightColor, surfaceScale, ks, shininess, input?.Handle ?? IntPtr.Zero,
            cropRect.HasValue ? &crop : null));
        GC.KeepAlive(input);
        return filter;
    }

    public static SKImageFilter? CreateMatrixConvolution(SizeI kernelSize, ReadOnlySpan<float> kernel, float gain,
        float bias, Point kernelOffset, TileMode tileMode, bool convolveAlpha, SKImageFilter? input = null,
        Rect? cropRect = null)
    {
        if (kernel.Length != kernelSize.Width * kernelSize.Height)
            throw new ArgumentException("Kernel length must match the dimensions of the kernel size (Width * Height).",
                nameof(kernel));
        var crop = cropRect.GetValueOrDefault();
        fixed (float* k = kernel)
        {
            var filter = GetObject(SkiaApi.sk_imagefilter_new_matrix_convolution(&kernelSize, k, gain, bias,
                &kernelOffset, tileMode, convolveAlpha, input?.Handle ?? IntPtr.Zero,
                cropRect.HasValue ? &crop : null));
            GC.KeepAlive(input);
            return filter;
        }
    }

    public static SKImageFilter? CreateMerge(SKImageFilter? first, SKImageFilter? second,
        Rect? cropRect = null)
    {
        var crop = cropRect.GetValueOrDefault();
        var filter = GetObject(SkiaApi.sk_imagefilter_new_merge_simple(first?.Handle ?? IntPtr.Zero,
            second?.Handle ?? IntPtr.Zero, cropRect.HasValue ? &crop : null));
        GC.KeepAlive(first);
        GC.KeepAlive(second);
        return filter;
    }

    public static SKImageFilter? CreateMerge(ReadOnlySpan<SKImageFilter> filters, Rect? cropRect = null)
    {
        var handles = new IntPtr[filters.Length];
        for (var i = 0; i < filters.Length; i++)
            handles[i] = filters[i]?.Handle ?? IntPtr.Zero;

        var crop = cropRect.GetValueOrDefault();
        fixed (IntPtr* h = handles)
            return GetObject(SkiaApi.sk_imagefilter_new_merge(h, filters.Length,
                cropRect.HasValue ? &crop : null));
    }

    public static SKImageFilter? CreateDilate(float radiusX, float radiusY, SKImageFilter? input = null,
        Rect? cropRect = null)
    {
        var crop = cropRect.GetValueOrDefault();
        var filter = GetObject(SkiaApi.sk_imagefilter_new_dilate(radiusX, radiusY,
            input?.Handle ?? IntPtr.Zero, cropRect.HasValue ? &crop : null));
        GC.KeepAlive(input);
        return filter;
    }

    public static SKImageFilter? CreateErode(float radiusX, float radiusY, SKImageFilter? input = null,
        Rect? cropRect = null)
    {
        var crop = cropRect.GetValueOrDefault();
        var filter = GetObject(SkiaApi.sk_imagefilter_new_erode(radiusX, radiusY,
            input?.Handle ?? IntPtr.Zero, cropRect.HasValue ? &crop : null));
        GC.KeepAlive(input);
        return filter;
    }

    public static SKImageFilter? CreateOffset(float dx, float dy, SKImageFilter? input = null,
        Rect? cropRect = null)
    {
        var crop = cropRect.GetValueOrDefault();
        var filter = GetObject(SkiaApi.sk_imagefilter_new_offset(dx, dy,
            input?.Handle ?? IntPtr.Zero, cropRect.HasValue ? &crop : null));
        GC.KeepAlive(input);
        return filter;
    }

    public static SKImageFilter? CreatePicture(SKPicture picture, Rect? cropRect = null)
    {
        _ = picture ?? throw new ArgumentNullException(nameof(picture));
        var crop = cropRect.GetValueOrDefault();
        var filter = cropRect.HasValue
            ? SkiaApi.sk_imagefilter_new_picture_with_rect(picture.Handle, &crop)
            : SkiaApi.sk_imagefilter_new_picture(picture.Handle);
        GC.KeepAlive(picture);
        return GetObject(filter);
    }

    public static SKImageFilter? CreateTile(Rect src, Rect dst, SKImageFilter input)
    {
        _ = input ?? throw new ArgumentNullException(nameof(input));
        var filter = GetObject(SkiaApi.sk_imagefilter_new_tile(&src, &dst, input.Handle));
        GC.KeepAlive(input);
        return filter;
    }

    public static SKImageFilter? CreateBlendMode(BlendMode mode, SKImageFilter? background,
        SKImageFilter? foreground = null, Rect? cropRect = null)
    {
        var crop = cropRect.GetValueOrDefault();
        var filter = GetObject(SkiaApi.sk_imagefilter_new_blend(mode, background?.Handle ?? IntPtr.Zero,
            foreground?.Handle ?? IntPtr.Zero, cropRect.HasValue ? &crop : null));
        GC.KeepAlive(background);
        GC.KeepAlive(foreground);
        return filter;
    }

    public static SKImageFilter? CreateBlendMode(SKBlender blender, SKImageFilter? background,
        SKImageFilter? foreground = null, Rect? cropRect = null)
    {
        _ = blender ?? throw new ArgumentNullException(nameof(blender));
        var crop = cropRect.GetValueOrDefault();
        var filter = GetObject(SkiaApi.sk_imagefilter_new_blender(blender.Handle, background?.Handle ?? IntPtr.Zero,
            foreground?.Handle ?? IntPtr.Zero, cropRect.HasValue ? &crop : null));
        GC.KeepAlive(blender);
        GC.KeepAlive(background);
        GC.KeepAlive(foreground);
        return filter;
    }

    public static SKImageFilter? CreateArithmetic(float k1, float k2, float k3, float k4, bool enforcePMColor,
        SKImageFilter? background = null, SKImageFilter? foreground = null, Rect? cropRect = null)
    {
        var crop = cropRect.GetValueOrDefault();
        var filter = GetObject(SkiaApi.sk_imagefilter_new_arithmetic(k1, k2, k3, k4, enforcePMColor,
            background?.Handle ?? IntPtr.Zero, foreground?.Handle ?? IntPtr.Zero,
            cropRect.HasValue ? &crop : null));
        GC.KeepAlive(background);
        GC.KeepAlive(foreground);
        return filter;
    }

    public static SKImageFilter? CreateImage(SKImage image, SKSamplingOptions sampling = default)
    {
        _ = image ?? throw new ArgumentNullException(nameof(image));
        var filter = GetObject(SkiaApi.sk_imagefilter_new_image_simple(image.Handle, &sampling));
        GC.KeepAlive(image);
        return filter;
    }

    public static SKImageFilter? CreateImage(SKImage image, Rect src, Rect dst, SKSamplingOptions sampling)
    {
        _ = image ?? throw new ArgumentNullException(nameof(image));
        var filter = GetObject(SkiaApi.sk_imagefilter_new_image(image.Handle, &src, &dst, &sampling));
        GC.KeepAlive(image);
        return filter;
    }

    public static SKImageFilter? CreateMagnifier(Rect lensBounds, float zoomAmount, float inset,
        SKSamplingOptions sampling, SKImageFilter? input = null, Rect? cropRect = null)
    {
        var crop = cropRect.GetValueOrDefault();
        var filter = GetObject(SkiaApi.sk_imagefilter_new_magnifier(&lensBounds, zoomAmount, inset, &sampling,
            input?.Handle ?? IntPtr.Zero, cropRect.HasValue ? &crop : null));
        GC.KeepAlive(input);
        return filter;
    }

    public static SKImageFilter? CreateShader(SKShader? shader, bool dither = false, Rect? cropRect = null)
    {
        var crop = cropRect.GetValueOrDefault();
        var filter = GetObject(SkiaApi.sk_imagefilter_new_shader(shader?.Handle ?? IntPtr.Zero, dither,
            cropRect.HasValue ? &crop : null));
        GC.KeepAlive(shader);
        return filter;
    }
}
