namespace PixUI.Drawing.Skia;

public sealed class SKImage : SKObject, ISKReferenceCounted, IImage
{
    internal SKImage(IntPtr x, bool owns) : base(x, owns) { }

    public int Width => SkiaApi.sk_image_get_width(Handle);

    public int Height => SkiaApi.sk_image_get_height(Handle);

    public uint UniqueId => SkiaApi.sk_image_get_unique_id(Handle);

    public AlphaType AlphaType => SkiaApi.sk_image_get_alpha_type(Handle);

    public bool IsTextureBacked => SkiaApi.sk_image_is_texture_backed(Handle);
    public bool IsLazyGenerated => SkiaApi.sk_image_is_lazy_generated(Handle);

    internal static SKImage? GetObject(IntPtr handle) =>
        GetOrAddObject(handle, (h, o) => new SKImage(h, o));

    public static SKImage? FromEncodedData(SKData data)
    {
        if (data == null)
            throw new ArgumentNullException(nameof(data));

        var handle = SkiaApi.sk_image_new_from_encoded(data.Handle);
        return GetObject(handle);
    }

    public static SKImage? FromEncodedData(byte[] data)
    {
        if (data == null)
            throw new ArgumentNullException(nameof(data));
        if (data.Length == 0)
            throw new ArgumentException("The data buffer was empty.");

        using var skdata = SKData.CreateCopy(data);
        return FromEncodedData(skdata)!;
    }

    public static SKImage? FromEncodedData(Stream data)
    {
        using var skdata = SKData.Create(data);
        return skdata == null ? null : FromEncodedData(skdata);
    }

    public static unsafe SKImage FromPicture(SKPicture picture, SizeI dimensions) =>
        FromPicture(picture, dimensions, null, null, false, SKColorSpace.SRGB, null);

    private static unsafe SKImage FromPicture(SKPicture picture, SKSizeI dimensions, Matrix3* matrix, SKPaint? paint,
        bool useFloatingPointBitDepth, SKColorSpace colorspace, SKSurfaceProperties? props)
    {
        if (picture == null)
            throw new ArgumentNullException(nameof(picture));

        var p = paint?.Handle ?? IntPtr.Zero;
        var cs = colorspace?.Handle ?? IntPtr.Zero;
        var prps = props?.Handle ?? IntPtr.Zero;
        var image = GetObject(SkiaApi.sk_image_new_from_picture(picture.Handle, &dimensions, matrix, p,
            useFloatingPointBitDepth, cs, prps));
        GC.KeepAlive(picture);
        GC.KeepAlive(paint);
        GC.KeepAlive(colorspace);
        GC.KeepAlive(props);
        return image;
    }

    public bool Encode(Stream dst, EncodedImageFormat format, int quality)
    {
        var raster = ToRasterImage(true);
        try
        {
            using var pixmap = raster.PeekPixels();
            return pixmap != null && pixmap.Encode(dst, format, quality);
        }
        finally
        {
            if (this != raster)
                raster.Dispose();
        }
    }

    public bool PeekPixels(SKPixmap pixmap)
    {
        var result = SkiaApi.sk_image_peek_pixels(Handle, pixmap.Handle);
        GC.KeepAlive(this);
        GC.KeepAlive(pixmap);
        if (result)
            pixmap.pixelSource = this;
        return result;
    }

    public SKPixmap? PeekPixels()
    {
        var pixmap = new SKPixmap();
        if (!PeekPixels(pixmap))
        {
            pixmap.Dispose();
            pixmap = null;
        }

        return pixmap;
    }

    public SKImage ToRasterImage(bool ensurePixelData)
    {
        var image = ensurePixelData
            ? GetObject(SkiaApi.sk_image_make_raster_image(Handle))
            : GetObject(SkiaApi.sk_image_make_non_texture_image(Handle));
        GC.KeepAlive(this);
        return image!;
    }

    #region ====ToShader====

    public unsafe IShader? ToShader(TileMode tileX = TileMode.Clamp, TileMode tileY = TileMode.Clamp) =>
        SKShader.GetObject(SkiaApi.sk_image_make_shader(Handle, tileX, tileY, null, null));

    public unsafe IShader? ToShader(TileMode tileX, TileMode tileY, Matrix3 localMatrix) =>
        SKShader.GetObject(SkiaApi.sk_image_make_shader(Handle, tileX, tileY, null, &localMatrix));

    #endregion

    internal static SKImage ToTextureImage(SKGraphiteRecorder recorder, SKImage image, bool mipmapped)
    {
        if (recorder == null)
            throw new ArgumentNullException(nameof(recorder));
        if (image == null)
            throw new ArgumentNullException(nameof(image));

        return GetObject(SkiaApi.sk_graphite_image_make_texture(recorder.Handle, image.Handle, mipmapped));
    }
}