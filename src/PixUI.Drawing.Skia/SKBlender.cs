namespace PixUI.Drawing.Skia;

public sealed class SKBlender : SKObject, ISKReferenceCounted, IBlender
{
    private static readonly Dictionary<BlendMode, SKBlender> BlendModeBlenders;

    static SKBlender()
    {
        var modes = new[]
        {
            BlendMode.Clear,
            BlendMode.Src,
            BlendMode.Dst,
            BlendMode.SrcOver,
            BlendMode.DstOver,
            BlendMode.SrcIn,
            BlendMode.DstIn,
            BlendMode.SrcOut,
            BlendMode.DstOut,
            BlendMode.SrcATop,
            BlendMode.DstATop,
            BlendMode.Xor,
            BlendMode.Plus,
            BlendMode.Modulate,
            BlendMode.Screen,
            BlendMode.Overlay,
            BlendMode.Darken,
            BlendMode.Lighten,
            BlendMode.ColorDodge,
            BlendMode.ColorBurn,
            BlendMode.HardLight,
            BlendMode.SoftLight,
            BlendMode.Difference,
            BlendMode.Exclusion,
            BlendMode.Multiply,
            BlendMode.Hue,
            BlendMode.Saturation,
            BlendMode.Color,
            BlendMode.Luminosity,
        };

        BlendModeBlenders = new Dictionary<BlendMode, SKBlender>(modes.Length);
        foreach (var mode in modes)
        {
            BlendModeBlenders[mode] =
                GetDisposeProtectedObject(SkiaApi.sk_blender_new_mode(mode), owns: false, unrefExisting: false)!;
        }
    }

    internal SKBlender(IntPtr handle, bool owns) : base(handle, owns) { }

    public static SKBlender CreateBlendMode(BlendMode mode)
    {
        if (!BlendModeBlenders.TryGetValue(mode, out var blender))
            throw new ArgumentOutOfRangeException(nameof(mode));
        return blender;
    }

    public static SKBlender? CreateArithmetic(float k1, float k2, float k3, float k4, bool enforcePMColor) =>
        GetObject(SkiaApi.sk_blender_new_arithmetic(k1, k2, k3, k4, enforcePMColor));

    internal static SKBlender? GetObject(IntPtr handle) =>
        GetOrAddObject(handle, (h, o) => new SKBlender(h, o));

    private static SKBlender? GetDisposeProtectedObject(IntPtr handle, bool owns, bool unrefExisting) =>
        GetOrAddDisposeProtectedObject(handle, owns, unrefExisting, (h, o) => new SKBlender(h, o));
}
