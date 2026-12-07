namespace PixUI.Drawing.Skia;

public sealed unsafe class SKPixmap : SKObject
{
    internal SKPixmap(IntPtr handle, bool owns) : base(handle, owns)
    {
    }

    public SKPixmap() : this(SkiaApi.sk_pixmap_new(), true)
    {
        if (Handle == IntPtr.Zero)
            throw new InvalidOperationException("Unable to create a SKPixmap.");
    }

    // this is not meant to be anything but a GC reference to keep the actual pixel data alive
    internal SKObject? pixelSource;

    public bool Encode(Stream dst, EncodedImageFormat encoder, int quality)
    {
        _ = dst ?? throw new ArgumentNullException(nameof(dst));
        using var wrapped = new SKManagedWStream(dst);
        return Encode(wrapped, encoder, quality);
    }

    public bool Encode(SKWStream dst, EncodedImageFormat encoder, int quality)
        => encoder switch
        {
            EncodedImageFormat.Jpeg =>
                Encode(dst, new SKJpegEncoderOptions() { Quality = quality }),
            EncodedImageFormat.Png =>
                Encode(dst, new SKPngEncoderOptions()),
            EncodedImageFormat.Webp when quality == 100 =>
                Encode(dst, new SKWebpEncoderOptions { Compression = SKWebpEncoderCompression.Lossless, Quality = 75 }),
            EncodedImageFormat.Webp =>
                Encode(dst,
                    new SKWebpEncoderOptions { Compression = SKWebpEncoderCompression.Lossy, Quality = quality }),
            _ => false,
        };

    public bool Encode(SKWStream dst, SKJpegEncoderOptions options)
    {
        _ = dst ?? throw new ArgumentNullException(nameof(dst));
        var result = SkiaApi.sk_jpegencoder_encode(dst.Handle, Handle, &options);
        GC.KeepAlive(this);
        GC.KeepAlive(dst);
        return result;
    }

    public bool Encode(SKWStream dst, SKPngEncoderOptions options)
    {
        _ = dst ?? throw new ArgumentNullException(nameof(dst));
        var result = SkiaApi.sk_pngencoder_encode(dst.Handle, Handle, &options);
        GC.KeepAlive(this);
        GC.KeepAlive(dst);
        return result;
    }

    public bool Encode(SKWStream dst, SKWebpEncoderOptions options)
    {
        _ = dst ?? throw new ArgumentNullException(nameof(dst));
        var result = SkiaApi.sk_webpencoder_encode(dst.Handle, Handle, &options);
        GC.KeepAlive(this);
        GC.KeepAlive(dst);
        return result;
    }
}