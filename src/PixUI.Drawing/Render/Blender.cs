namespace PixUI;

public interface IBlender : IDisposable { }

public static class Blender
{
    public static IBlender CreateBlendMode(BlendMode mode)
        => Render.Backend.MakeBlenderBlendMode(mode);

    public static IBlender? CreateArithmetic(float k1, float k2, float k3, float k4, bool enforcePMColor)
        => Render.Backend.MakeBlenderArithmetic(k1, k2, k3, k4, enforcePMColor);
}