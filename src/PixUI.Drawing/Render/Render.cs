namespace PixUI;

public interface IRender
{
    IColorSpace ColorSpaceSRGB { get; }

    IFontCollection FontCollection { get; }

    #region ====Paint====

    IPaint MakePaint();

    IPaint PaintShared(in Color? color = null, PaintStyle style = PaintStyle.Fill, float strokeWidth = 1);

    #endregion

    #region ====Image====

    IImage? MakeImageFromEncodedData(byte[] data);

    IImage? MakeImageFromEncodedData(Stream data);

    IImage MakeImageFromPicture(IPicture picture, SizeI size);

    IPictureRecorder MakePictureRecorder();

    #endregion

    #region ====Shader====

    IShader? MakeShaderRadialGradient(Point center, float radius, Color[] colors, float[]? colorPos, TileMode mode);

    IShader? MakeShaderLinearGradient(Point start, Point end, Color[] colors, float[]? colorPos, TileMode mode);

    IShader? MakeShaderSweepGradient(Point center, ColorF[] colors, float[]? colorPos, TileMode tileMode,
        float startAngle, float endAngle, Matrix3? localMatrix, IColorSpace colorSpace);

    #endregion

    #region ====Paragraph====

    ITextStyle MakeTextStyle();
    IParagraphStyle MakeParagraphStyle();
    IParagraphBuilder MakeParagraphBuilder(IParagraphStyle paragraphStyle);

    #endregion

    ITextBlob? MakeTextBlob(ReadOnlySpan<char> text, IFont font, out float width, Point origin = default);

    IMaskFilter? MakeMaskFilterBlur(BlurStyle blurStyle, float sigma, bool respectCTM);

    IMaskFilter? MakeMaskFilterGamma(float gamma);

    IMaskFilter? MakeMaskFilterClip(byte min, byte max);

    IMaskFilter? MakeMaskFilterShader(IShader shader);

    IBlender MakeBlenderBlendMode(BlendMode mode);

    IBlender? MakeBlenderArithmetic(float k1, float k2, float k3, float k4, bool enforcePMColor);

    #region ====ImageFilter====

    IImageFilter? MakeImageFilterMatrix(Matrix3 matrix, IImageFilter? input);

    IImageFilter? MakeImageFilterBlur(float sigmaX, float sigmaY, TileMode tileMode, IImageFilter? input,
        Rect? cropRect);

    IImageFilter? MakeImageFilterColorFilter(IColorFilter colorFilter, IImageFilter? input, Rect? cropRect);

    IImageFilter? MakeImageFilterCompose(IImageFilter outer, IImageFilter inner);

    IImageFilter? MakeImageFilterCrop(Rect rect, TileMode tileMode, IImageFilter? input);

    IImageFilter? MakeImageFilterDisplacementMapEffect(ColorChannel xChannel, ColorChannel yChannel, float scale,
        IImageFilter displacement, IImageFilter? input, Rect? cropRect);

    IImageFilter? MakeImageFilterDropShadow(float dx, float dy, float sigmaX, float sigmaY,
        Color color, IImageFilter? input, Rect? cropRect);

    IImageFilter? MakeImageFilterDropShadowOnly(float dx, float dy, float sigmaX, float sigmaY,
        Color color, IImageFilter? input, Rect? cropRect);

    IImageFilter? MakeImageFilterEmpty();

    IImageFilter? MakeImageFilterDistantLitDiffuse(Point3 direction, Color lightColor, float surfaceScale, float kd,
        IImageFilter? input, Rect? cropRect);

    IImageFilter? MakeImageFilterPointLitDiffuse(Point3 location, Color lightColor, float surfaceScale, float kd,
        IImageFilter? input, Rect? cropRect);

    IImageFilter? MakeImageFilterSpotLitDiffuse(Point3 location, Point3 target, float specularExponent,
        float cutoffAngle, Color lightColor, float surfaceScale, float kd, IImageFilter? input, Rect? cropRect);

    IImageFilter? MakeImageFilterDistantLitSpecular(Point3 direction, Color lightColor, float surfaceScale, float ks,
        float shininess, IImageFilter? input, Rect? cropRect);

    IImageFilter? MakeImageFilterPointLitSpecular(Point3 location, Color lightColor, float surfaceScale, float ks,
        float shininess, IImageFilter? input, Rect? cropRect);

    IImageFilter? MakeImageFilterSpotLitSpecular(Point3 location, Point3 target, float specularExponent,
        float cutoffAngle, Color lightColor, float surfaceScale, float ks, float shininess, IImageFilter? input,
        Rect? cropRect);

    IImageFilter? MakeImageFilterMatrixConvolution(SizeI kernelSize, ReadOnlySpan<float> kernel, float gain,
        float bias, Point kernelOffset, TileMode tileMode, bool convolveAlpha, IImageFilter? input, Rect? cropRect);

    IImageFilter? MakeImageFilterMerge(IImageFilter? first, IImageFilter? second, Rect? cropRect);

    IImageFilter? MakeImageFilterMerge(IImageFilter?[] filters, Rect? cropRect);

    IImageFilter? MakeImageFilterDilate(float radiusX, float radiusY, IImageFilter? input, Rect? cropRect);

    IImageFilter? MakeImageFilterErode(float radiusX, float radiusY, IImageFilter? input, Rect? cropRect);

    IImageFilter? MakeImageFilterOffset(float dx, float dy, IImageFilter? input, Rect? cropRect);

    IImageFilter? MakeImageFilterPicture(IPicture picture, Rect? cropRect);

    IImageFilter? MakeImageFilterTile(Rect src, Rect dst, IImageFilter input);

    IImageFilter? MakeImageFilterBlendMode(BlendMode mode, IImageFilter? background, IImageFilter? foreground,
        Rect? cropRect);

    IImageFilter? MakeImageFilterBlendMode(IBlender blender, IImageFilter? background, IImageFilter? foreground,
        Rect? cropRect);

    IImageFilter? MakeImageFilterArithmetic(float k1, float k2, float k3, float k4, bool enforcePMColor,
        IImageFilter? background, IImageFilter? foreground, Rect? cropRect);

    IImageFilter? MakeImageFilterImage(IImage image);

    IImageFilter? MakeImageFilterImage(IImage image, Rect src, Rect dst);

    IImageFilter? MakeImageFilterMagnifier(Rect lensBounds, float zoomAmount, float inset, IImageFilter? input,
        Rect? cropRect);

    IImageFilter? MakeImageFilterShader(IShader? shader, bool dither, Rect? cropRect);

    #endregion

    IColorFilter? MakeColorFilterBlendMode(Color color, BlendMode blendMode);

    IColorFilter? MakeColorFilterLighting(Color mul, Color add);

    IColorFilter? MakeColorFilterCompose(IColorFilter outer, IColorFilter inner);

    IColorFilter? MakeColorFilterLumaColor();

    IColorFilter? MakeColorFilterColorMatrix(float[] matrix);

    IPath MakePath();

    IPathBuilder MakePathBuilder();

    IPath MakePathFromSvgData(string svgPath);

    #region ====PathEffects====

    IPathEffect? MakePathEffectDash(float[] intervals, float phase);

    IPathEffect? MakePathEffectCorner(float radius);

    IPathEffect? MakePathEffectDiscrete(float segLength, float deviation, uint seedAssist);

    IPathEffect? MakePathEffect1DPath(IPath path, float advance, float phase, Path1DPathEffectStyle style);

    IPathEffect? MakePathEffect2DLine(float width, Matrix3 matrix);

    IPathEffect? MakePathEffect2DPath(Matrix3 matrix, IPath path);

    IPathEffect? MakePathEffectCompose(IPathEffect outer, IPathEffect inner);

    IPathEffect? MakePathEffectSum(IPathEffect first, IPathEffect second);

    IPathEffect? MakePathEffectTrim(float start, float stop, TrimPathEffectMode mode);

    #endregion

    #region ====Surface Factory====

    ISurface MakeSurface(ImageInfo imageInfo);
    ISurface MakeSurface(ImageInfo imageInfo, IntPtr pixels, int rowBytes);

    ISurface MakeSurface(IGpuRecorder recorder, IGpuBackendTexture backendTexture, ColorType colorType);

    ISurface? MakeSurface(IGRContext context, bool budgeted, ImageInfo info,
        int sampleCount, SurfaceOrigin origin, ISurfaceProperties? props, bool shouldCreateWithMips);

    ISurface? MakeSurfaceForWebGL(IGRContext context, int width, int height);

    ISurface? MakeSurfaceForMetalWindow(IGRContext context, IntPtr textureHandle,
        int width, int height, int sampleCount,
        IColorSpace? colorSpace, ISurfaceProperties? surfaceProperties);

    ISurface? MakeSurfaceForDirect3DWindow(IGRContext context, IDirect3DSwapChain swapChain, int bufferIndex,
        int width, int height,
        IColorSpace? colorSpace, ISurfaceProperties? surfaceProperties);

    #endregion

    #region ====Gpu====

    IGpuContext MakeWebGpuContext(IntPtr instanceId, IntPtr deviceId, IntPtr queueId);

    IGpuBackendTexture MakeWebGpuBackendTexture(IntPtr textureId);
    void FlushSurface(IGpuContext gpuContext, IGpuRecorder recorder);

    IGRContext? MakeGRContextWebGL();
    IGRContext? MakeGRContextMetal(IntPtr device, IntPtr queue);

    #region ----Direct3D----

    IGRContext? MakeGRContextDirect3D(out IDirect3DBackendContext direct3DBackendContext);

    IDirect3DSwapChain MakeDirect3DSwapChain(IntPtr windowHandle, IDirect3DBackendContext direct3DBackendContext,
        uint width, uint height);

    IntPtr MakeDirect3DFence(IDirect3DBackendContext direct3DBackendContext, ulong fenceValue);

    IntPtr MakeDirect3DFenceEvent();

    void WaitDirect3DFenceEvent(IntPtr fence, IntPtr fenceEvent, ulong fenceValue);

    #endregion

    #endregion

    #region ====Document====

    IDocument MakeDocumentPdf(Stream stream, float dpi);

    #endregion
}

public static class Render
{
    public static IRender Backend { get; private set; } = null!;

    public static void Init(IRender backend)
    {
        Backend = backend;
    }
}