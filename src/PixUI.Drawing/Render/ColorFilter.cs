namespace PixUI;

public interface IColorFilter : IDisposable { }

public static class ColorFilter
{
    public static IColorFilter? CreateBlendMode(Color c, BlendMode mode) =>
        Render.Backend.MakeColorFilterBlendMode(c, mode);

    public static IColorFilter? CreateLighting(Color mul, Color add) =>
        Render.Backend.MakeColorFilterLighting(mul, add);

    public static IColorFilter? CreateCompose(IColorFilter outer, IColorFilter inner) =>
        Render.Backend.MakeColorFilterCompose(outer, inner);

    public static IColorFilter? CreateLumaColor() =>
        Render.Backend.MakeColorFilterLumaColor();

    public static IColorFilter? CreateColorMatrix(float[] matrix) =>
        Render.Backend.MakeColorFilterColorMatrix(matrix);
}