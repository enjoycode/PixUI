namespace PixUI;

public interface IPathEffect : IDisposable { }

public static class PathEffect
{
    public static IPathEffect? CreateDash(float[] intervals, float phase)
        => Render.Backend.MakePathEffectDash(intervals, phase);

    public static IPathEffect? CreateCorner(float radius)
        => Render.Backend.MakePathEffectCorner(radius);
    
    public static IPathEffect? CreateDiscrete(float segLength, float deviation, uint seedAssist)
        => Render.Backend.MakePathEffectDiscrete(segLength, deviation, seedAssist);

    public static IPathEffect? Create1DPath(IPath path, float advance, float phase, Path1DPathEffectStyle style)
        => Render.Backend.MakePathEffect1DPath(path, advance, phase, style);

    public static IPathEffect? Create2DLine(float width, Matrix3 matrix)
        => Render.Backend.MakePathEffect2DLine(width, matrix);

    public static IPathEffect? Create2DPath(Matrix3 matrix, IPath path)
        => Render.Backend.MakePathEffect2DPath(matrix, path);

    public static IPathEffect? CreateCompose(IPathEffect outer, IPathEffect inner)
        => Render.Backend.MakePathEffectCompose(outer, inner);

    public static IPathEffect? CreateSum(IPathEffect first, IPathEffect second)
        => Render.Backend.MakePathEffectSum(first, second);

    public static IPathEffect? CreateTrim(float start, float stop, TrimPathEffectMode mode = TrimPathEffectMode.Normal)
        => Render.Backend.MakePathEffectTrim(start, stop, mode);
}