namespace PixUI.Drawing.Skia;

public sealed class SkiaRender : IRender
{
    public IColorSpace ColorSpaceSRGB => SKColorSpace.SRGB;

    public IFontCollection FontCollection { get; } = new SKFontCollection();

    public IPaint MakePaint() => new SKPaint();

    public IPaint PaintShared(in Color? color = null, PaintStyle style = PaintStyle.Fill, float strokeWidth = 1)
        => SKPaint.Shared(color, style, strokeWidth);

    public IImage? MakeImageFromEncodedData(byte[] data) => SKImage.FromEncodedData(data);

    public IImage? MakeImageFromEncodedData(Stream data) => SKImage.FromEncodedData(data);

    public IImage MakeImageFromPicture(IPicture picture, SizeI size) => SKImage.FromPicture((SKPicture)picture, size);

    public IPictureRecorder MakePictureRecorder() => new SKPictureRecorder();

    public IShader? MakeShaderRadialGradient(Point center, float radius, Color[] colors, float[]? colorPos,
        TileMode mode)
        => SKShader.CreateRadialGradient(center, radius, colors, colorPos, mode);

    public IShader? MakeShaderLinearGradient(Point start, Point end, Color[] colors, float[]? colorPos, TileMode mode)
        => SKShader.CreateLinearGradient(start, end, colors, colorPos, mode);

    public IShader? MakeShaderSweepGradient(Point center, ColorF[] colors, float[]? colorPos, TileMode tileMode,
        float startAngle, float endAngle, Matrix3? localMatrix, IColorSpace colorSpace)
        => SKShader.CreateSweepGradient(center, colors, (SKColorSpace)colorSpace, colorPos, tileMode, startAngle,
            endAngle, localMatrix ?? Matrix3.Identity);

    public IMaskFilter? MakeMaskFilterBlur(BlurStyle blurStyle, float sigma, bool respectCTM)
        => SKMaskFilter.CreateBlur(blurStyle, sigma, respectCTM);

    public IMaskFilter? MakeMaskFilterGamma(float gamma)
        => SKMaskFilter.CreateGamma(gamma);

    public IMaskFilter? MakeMaskFilterClip(byte min, byte max)
        => SKMaskFilter.CreateClip(min, max);

    public IMaskFilter? MakeMaskFilterShader(IShader shader)
        => SKMaskFilter.CreateShader((SKShader)shader);

    public IBlender MakeBlenderBlendMode(BlendMode mode)
        => SKBlender.CreateBlendMode(mode);

    public IBlender? MakeBlenderArithmetic(float k1, float k2, float k3, float k4, bool enforcePMColor)
        => SKBlender.CreateArithmetic(k1, k2, k3, k4, enforcePMColor);

    public IImageFilter? MakeImageFilterMatrix(Matrix3 matrix, IImageFilter? input)
        => SKImageFilter.CreateMatrix(matrix, default, ToSkiaImageFilter(input));

    public IImageFilter? MakeImageFilterBlur(float sigmaX, float sigmaY, TileMode tileMode, IImageFilter? input,
        Rect? cropRect)
        => SKImageFilter.CreateBlur(sigmaX, sigmaY, tileMode, ToSkiaImageFilter(input), cropRect);

    public IImageFilter? MakeImageFilterColorFilter(IColorFilter colorFilter, IImageFilter? input, Rect? cropRect)
        => SKImageFilter.CreateColorFilter((SKColorFilter)colorFilter, ToSkiaImageFilter(input), cropRect);

    public IImageFilter? MakeImageFilterCompose(IImageFilter outer, IImageFilter inner)
        => SKImageFilter.CreateCompose((SKImageFilter)outer, (SKImageFilter)inner);

    public IImageFilter? MakeImageFilterCrop(Rect rect, TileMode tileMode, IImageFilter? input)
        => SKImageFilter.CreateCrop(rect, tileMode, ToSkiaImageFilter(input));

    public IImageFilter? MakeImageFilterDisplacementMapEffect(ColorChannel xChannel, ColorChannel yChannel,
        float scale, IImageFilter displacement, IImageFilter? input, Rect? cropRect)
        => SKImageFilter.CreateDisplacementMapEffect(xChannel, yChannel, scale, (SKImageFilter)displacement,
            ToSkiaImageFilter(input), cropRect);

    public IImageFilter? MakeImageFilterDropShadow(float dx, float dy, float sigmaX, float sigmaY,
        Color color, IImageFilter? input, Rect? cropRect)
        => SKImageFilter.CreateDropShadow(dx, dy, sigmaX, sigmaY, color, ToSkiaImageFilter(input), cropRect);

    public IImageFilter? MakeImageFilterDropShadowOnly(float dx, float dy, float sigmaX, float sigmaY,
        Color color, IImageFilter? input, Rect? cropRect)
        => SKImageFilter.CreateDropShadowOnly(dx, dy, sigmaX, sigmaY, color, ToSkiaImageFilter(input), cropRect);

    public IImageFilter? MakeImageFilterEmpty()
        => SKImageFilter.CreateEmpty();

    public IImageFilter? MakeImageFilterDistantLitDiffuse(Point3 direction, Color lightColor, float surfaceScale,
        float kd, IImageFilter? input, Rect? cropRect)
        => SKImageFilter.CreateDistantLitDiffuse(direction, lightColor, surfaceScale, kd,
            ToSkiaImageFilter(input), cropRect);

    public IImageFilter? MakeImageFilterPointLitDiffuse(Point3 location, Color lightColor, float surfaceScale,
        float kd, IImageFilter? input, Rect? cropRect)
        => SKImageFilter.CreatePointLitDiffuse(location, lightColor, surfaceScale, kd,
            ToSkiaImageFilter(input), cropRect);

    public IImageFilter? MakeImageFilterSpotLitDiffuse(Point3 location, Point3 target, float specularExponent,
        float cutoffAngle, Color lightColor, float surfaceScale, float kd, IImageFilter? input, Rect? cropRect)
        => SKImageFilter.CreateSpotLitDiffuse(location, target, specularExponent, cutoffAngle, lightColor, surfaceScale,
            kd, ToSkiaImageFilter(input), cropRect);

    public IImageFilter? MakeImageFilterDistantLitSpecular(Point3 direction, Color lightColor, float surfaceScale,
        float ks, float shininess, IImageFilter? input, Rect? cropRect)
        => SKImageFilter.CreateDistantLitSpecular(direction, lightColor, surfaceScale, ks, shininess,
            ToSkiaImageFilter(input), cropRect);

    public IImageFilter? MakeImageFilterPointLitSpecular(Point3 location, Color lightColor, float surfaceScale,
        float ks, float shininess, IImageFilter? input, Rect? cropRect)
        => SKImageFilter.CreatePointLitSpecular(location, lightColor, surfaceScale, ks, shininess,
            ToSkiaImageFilter(input), cropRect);

    public IImageFilter? MakeImageFilterSpotLitSpecular(Point3 location, Point3 target, float specularExponent,
        float cutoffAngle, Color lightColor, float surfaceScale, float ks, float shininess, IImageFilter? input,
        Rect? cropRect)
        => SKImageFilter.CreateSpotLitSpecular(location, target, specularExponent, cutoffAngle, lightColor,
            surfaceScale, ks, shininess, ToSkiaImageFilter(input), cropRect);

    public IImageFilter? MakeImageFilterMatrixConvolution(SizeI kernelSize, ReadOnlySpan<float> kernel, float gain,
        float bias, Point kernelOffset, TileMode tileMode, bool convolveAlpha, IImageFilter? input, Rect? cropRect)
        => SKImageFilter.CreateMatrixConvolution(kernelSize, kernel, gain, bias, kernelOffset, tileMode,
            convolveAlpha, ToSkiaImageFilter(input), cropRect);

    public IImageFilter? MakeImageFilterMerge(IImageFilter? first, IImageFilter? second, Rect? cropRect)
        => SKImageFilter.CreateMerge(ToSkiaImageFilter(first), ToSkiaImageFilter(second), cropRect);

    public IImageFilter? MakeImageFilterMerge(IImageFilter?[] filters, Rect? cropRect)
    {
        var skFilters = new SKImageFilter?[filters.Length];
        for (var i = 0; i < filters.Length; i++)
            skFilters[i] = ToSkiaImageFilter(filters[i]);
        return SKImageFilter.CreateMerge(skFilters, cropRect);
    }

    public IImageFilter? MakeImageFilterDilate(float radiusX, float radiusY, IImageFilter? input, Rect? cropRect)
        => SKImageFilter.CreateDilate(radiusX, radiusY, ToSkiaImageFilter(input), cropRect);

    public IImageFilter? MakeImageFilterErode(float radiusX, float radiusY, IImageFilter? input, Rect? cropRect)
        => SKImageFilter.CreateErode(radiusX, radiusY, ToSkiaImageFilter(input), cropRect);

    public IImageFilter? MakeImageFilterOffset(float dx, float dy, IImageFilter? input, Rect? cropRect)
        => SKImageFilter.CreateOffset(dx, dy, ToSkiaImageFilter(input), cropRect);

    public IImageFilter? MakeImageFilterPicture(IPicture picture, Rect? cropRect)
        => SKImageFilter.CreatePicture((SKPicture)picture, cropRect);

    public IImageFilter? MakeImageFilterTile(Rect src, Rect dst, IImageFilter input)
        => SKImageFilter.CreateTile(src, dst, (SKImageFilter)input);

    public IImageFilter? MakeImageFilterBlendMode(BlendMode mode, IImageFilter? background,
        IImageFilter? foreground, Rect? cropRect)
        => SKImageFilter.CreateBlendMode(mode, ToSkiaImageFilter(background), ToSkiaImageFilter(foreground), cropRect);

    public IImageFilter? MakeImageFilterBlendMode(IBlender blender, IImageFilter? background,
        IImageFilter? foreground, Rect? cropRect)
        => SKImageFilter.CreateBlendMode((SKBlender)blender, ToSkiaImageFilter(background),
            ToSkiaImageFilter(foreground), cropRect);

    public IImageFilter? MakeImageFilterArithmetic(float k1, float k2, float k3, float k4, bool enforcePMColor,
        IImageFilter? background, IImageFilter? foreground, Rect? cropRect)
        => SKImageFilter.CreateArithmetic(k1, k2, k3, k4, enforcePMColor, ToSkiaImageFilter(background),
            ToSkiaImageFilter(foreground), cropRect);

    public IImageFilter? MakeImageFilterImage(IImage image)
        => SKImageFilter.CreateImage((SKImage)image);

    public IImageFilter? MakeImageFilterImage(IImage image, Rect src, Rect dst)
        => SKImageFilter.CreateImage((SKImage)image, src, dst, default);

    public IImageFilter? MakeImageFilterMagnifier(Rect lensBounds, float zoomAmount, float inset,
        IImageFilter? input, Rect? cropRect)
        => SKImageFilter.CreateMagnifier(lensBounds, zoomAmount, inset, default, ToSkiaImageFilter(input), cropRect);

    public IImageFilter? MakeImageFilterShader(IShader? shader, bool dither, Rect? cropRect)
        => SKImageFilter.CreateShader((SKShader?)shader, dither, cropRect);

    private static SKImageFilter? ToSkiaImageFilter(IImageFilter? filter) => (SKImageFilter?)filter;

    public IColorFilter? MakeColorFilterBlendMode(Color color, BlendMode blendMode)
        => SKColorFilter.CreateBlendMode(color, blendMode);

    public IColorFilter? MakeColorFilterLighting(Color mul, Color add)
        => SKColorFilter.CreateLighting(mul, add);

    public IColorFilter? MakeColorFilterCompose(IColorFilter outer, IColorFilter inner)
        => SKColorFilter.CreateCompose((SKColorFilter)outer, (SKColorFilter)inner);

    public IColorFilter? MakeColorFilterLumaColor()
        => SKColorFilter.CreateLumaColor();

    public IColorFilter? MakeColorFilterColorMatrix(float[] matrix)
        => SKColorFilter.CreateColorMatrix(matrix);

    public ITextStyle MakeTextStyle() => new SKTextStyle();

    public IParagraphStyle MakeParagraphStyle() => new SKParagraphStyle();

    public IParagraphBuilder MakeParagraphBuilder(IParagraphStyle paragraphStyle) =>
        new SKParagraphBuilder((SKParagraphStyle)paragraphStyle);

    public ITextBlob? MakeTextBlob(ReadOnlySpan<char> text, IFont font, out float width, Point origin = default)
        => SKTextBlob.Create(text, font, out width, origin);

    public IPath MakePath() => new SKPath();

    public IPathBuilder MakePathBuilder() => new SKPathBuilder();

    public IPath MakePathFromSvgData(string svgPath) => SKPath.ParseSvgPathData(svgPath);

    public IPathEffect? MakePathEffectDash(float[] intervals, float phase) =>
        SKPathEffect.CreateDash(intervals, phase);

    public IPathEffect? MakePathEffectCorner(float radius) => SKPathEffect.CreateCorner(radius);

    public IPathEffect? MakePathEffectDiscrete(float segLength, float deviation, uint seedAssist)
        => SKPathEffect.CreateDiscrete(segLength, deviation, seedAssist);

    public IPathEffect? MakePathEffect1DPath(IPath path, float advance, float phase, Path1DPathEffectStyle style)
        => SKPathEffect.Create1DPath((SKPath)path, advance, phase, style);

    public IPathEffect? MakePathEffect2DLine(float width, Matrix3 matrix)
        => SKPathEffect.Create2DLine(width, matrix);

    public IPathEffect? MakePathEffect2DPath(Matrix3 matrix, IPath path)
        => SKPathEffect.Create2DPath(matrix, (SKPath)path);

    public IPathEffect? MakePathEffectCompose(IPathEffect outer, IPathEffect inner)
        => SKPathEffect.CreateCompose((SKPathEffect)outer, (SKPathEffect)inner);

    public IPathEffect? MakePathEffectSum(IPathEffect first, IPathEffect second)
        => SKPathEffect.CreateSum((SKPathEffect)first, (SKPathEffect)second);

    public IPathEffect? MakePathEffectTrim(float start, float stop, TrimPathEffectMode mode)
        => SKPathEffect.CreateTrim(start, stop, mode);

    public IGpuContext MakeWebGpuContext(IntPtr instanceId, IntPtr deviceId, IntPtr queueId)
    {
        var backendContext = new SKGraphiteDawnBackendContext
        {
            WgpuInstance = instanceId,
            WgpuDevice = deviceId,
            WgpuQueue = queueId,
        };
        return SKGraphiteContext.CreateDawn(backendContext)
               ?? throw new InvalidOperationException("SKGraphiteContext.CreateDawn returned null.");
    }

    public IGpuBackendTexture MakeWebGpuBackendTexture(IntPtr textureId)
    {
        return SKGraphiteBackendTexture.CreateDawn(textureId) ??
               throw new InvalidOperationException("SKGraphiteBackendTexture.CreateDawn returned null.");
    }

    public void FlushSurface(IGpuContext gpuContext, IGpuRecorder gpuRecorder)
    {
        var context = (SKGraphiteContext)gpuContext;
        var recorder = (SKGraphiteRecorder)gpuRecorder;
        using (var recording = recorder.Snap() ??
                               throw new InvalidOperationException("Recorder.Snap() returned null."))
        {
            if (context.InsertRecording(recording) != SKGraphiteInsertStatus.Success)
                throw new InvalidOperationException("InsertRecording did not report Success.");
        }

        var done = context.Submit(new SKGraphiteSubmitInfo { Sync = false });
#if DEBUG
        if (!done) throw new Exception("Failed to submit.");
#endif
    }

    public ISurface MakeSurface(IGpuRecorder recorder, IGpuBackendTexture backendTexture, ColorType colorType)
    {
#if SK_GRAPHITE
        return SKSurface.Create((SKGraphiteRecorder)recorder, (SKGraphiteBackendTexture)backendTexture, colorType)
               ?? throw new InvalidOperationException("SKSurface.Create returned null on Graphite.");
#else
        throw new NotSupportedException("MakeSurface for Graphite is not supported.");
#endif
    }

    public IGRContext? MakeGRContextWebGL()
    {
        var glInterface = GRGlInterface.Create();
        if (glInterface == null) throw new Exception("Can't create WebGL Interface");

        return GRContext.CreateGl(glInterface);
    }

    public IGRContext? MakeGRContextMetal(IntPtr device, IntPtr queue) => GRContext.CreateMetal(device, queue);

    public IGRContext? MakeGRContextDirect3D(out IDirect3DBackendContext direct3DBackendContext)
    {
        var backend = new Direct3DBackendContext(SkiaApi.gr_d3d_new_backend_context());
        direct3DBackendContext = backend;
        return GRContext.CreateDirect3D(backend.Handle);
    }

    public ISurface MakeSurface(ImageInfo imageInfo) => SKSurface.Create(imageInfo);

    public ISurface MakeSurface(ImageInfo imageInfo, IntPtr pixels, int rowBytes) =>
        SKSurface.Create(imageInfo, pixels, rowBytes);

    public ISurface? MakeSurface(IGRContext context, bool budgeted, ImageInfo info, int sampleCount,
        SurfaceOrigin origin, ISurfaceProperties? props, bool shouldCreateWithMips) =>
#if !SK_GRAPHITE
        SKSurface.Create((GRRecordingContext)context, budgeted, info, sampleCount, origin, props, shouldCreateWithMips);
#else
        throw new NotSupportedException("MakeSurface for Graphite is not supported.");
#endif

    public ISurface? MakeSurfaceForWebGL(IGRContext context, int width, int height) =>
#if !SK_GRAPHITE
        SKSurface.CreateGLOnScreen((GRContext)context, width, height);
#else
        throw new NotSupportedException("MakeSurface for Graphite is not supported.");
#endif

    public unsafe ISurface? MakeSurfaceForMetalWindow(IGRContext context, IntPtr textureHandle,
        int width, int height, int sampleCount,
        IColorSpace? colorSpace, ISurfaceProperties? surfaceProperties)
    {
#if !SK_GRAPHITE
        var fbInfo = new GRMtlTextureInfoNative();
        fbInfo.fTexture = (void*)textureHandle;

        using var backendRt = GRBackendRenderTarget.CreateMetal(width, height, sampleCount, fbInfo);
        return SKSurface.Create((GRContext)context, backendRt, SurfaceOrigin.TopLeft,
            ColorType.Bgra8888, colorSpace as SKColorSpace, surfaceProperties as SKSurfaceProperties);
#else
        throw new NotSupportedException("MakeSurface for Graphite is not supported.");
#endif
    }

    public ISurface? MakeSurfaceForDirect3DWindow(IGRContext context, IDirect3DSwapChain swapChain, int bufferIndex,
        int width, int height,
        IColorSpace? colorSpace, ISurfaceProperties? surfaceProperties)
    {
#if !SK_GRAPHITE
        var backBuffer = SkiaApi.gr_d3d_swapchain_get_buffer(((Direct3DSwapChain)swapChain).Handle, bufferIndex);
        using var backendRt = GRBackendRenderTarget.CreateDirect3D(width, height, backBuffer);
        return SKSurface.Create((GRContext)context, backendRt, SurfaceOrigin.TopLeft,
            ColorType.Rgba8888, colorSpace as SKColorSpace, surfaceProperties as SKSurfaceProperties);
#else
        throw new NotSupportedException("MakeSurface for Graphite is not supported.");
#endif
    }

    public IDirect3DSwapChain MakeDirect3DSwapChain(IntPtr windowHandle, IDirect3DBackendContext direct3DBackendContext,
        uint width, uint height) =>
#if !SK_GRAPHITE
        new Direct3DSwapChain(SkiaApi.gr_d3d_new_swapchain(windowHandle,
            ((Direct3DBackendContext)direct3DBackendContext).Handle, width, height));
#else
        throw new NotSupportedException("MakeSurface for Graphite is not supported.");
#endif

    public IntPtr MakeDirect3DFence(IDirect3DBackendContext direct3DBackendContext, ulong fenceValue)
    {
#if !SK_GRAPHITE
        return SkiaApi.gr_d3d_new_fence(((Direct3DBackendContext)direct3DBackendContext).Handle, fenceValue);
#else
        throw new NotSupportedException("MakeDirect3DFence for Graphite is not supported.");
#endif
    }

    public IntPtr MakeDirect3DFenceEvent()
    {
#if !SK_GRAPHITE
        return SkiaApi.gr_d3d_new_fence_event();
#else
        throw new NotSupportedException("MakeDirect3DFenceEvent for Graphite is not supported.");
#endif
    }

    public void WaitDirect3DFenceEvent(IntPtr fence, IntPtr fenceEvent, ulong fenceValue)
    {
#if !SK_GRAPHITE
        SkiaApi.gr_d3d_wait_fence_event(fence, fenceEvent, fenceValue);
#else
        throw new NotSupportedException("WaitDirect3DFenceEvent for Graphite is not supported.");
#endif
    }

    public IDocument MakeDocumentPdf(Stream stream, float dpi) => SKDocument.CreatePdf(stream, dpi);
}