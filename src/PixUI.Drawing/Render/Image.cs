namespace PixUI;

public interface IImage : IDisposable
{
    AlphaType AlphaType { get; }

    int Width { get; }

    int Height { get; }

    bool Encode(Stream dst, EncodedImageFormat format, int quality);

    IShader? ToShader(TileMode tileX = TileMode.Clamp, TileMode tileY = TileMode.Clamp);
    IShader? ToShader(TileMode tileX, TileMode tileY, Matrix3 localMatrix);
}

public interface IPicture : IDisposable
{
    Rect CullRect { get; }
}

public static class Image
{
    public static IImage? FromEncodedData(byte[] data) => Render.Backend.MakeImageFromEncodedData(data);

    public static IImage? FromEncodedData(Stream data) => Render.Backend.MakeImageFromEncodedData(data);

    public static IImage FromPicture(IPicture picture, SizeI size) =>
        Render.Backend.MakeImageFromPicture(picture, size);
}