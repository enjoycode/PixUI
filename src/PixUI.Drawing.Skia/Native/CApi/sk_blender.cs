using System.Runtime.InteropServices;

namespace PixUI.Drawing.Skia;

unsafe partial class SkiaApi
{
    // sk_blender_t* sk_blender_new_arithmetic(float k1, float k2, float k3, float k4, bool enforcePMColor)
    [LibraryImport(SKIA)]
    internal static partial sk_blender_t sk_blender_new_arithmetic(Single k1, Single k2, Single k3, Single k4,
        [MarshalAs(UnmanagedType.I1)] bool enforcePMColor);

    // sk_blender_t* sk_blender_new_mode(sk_blendmode_t mode)
    [LibraryImport(SKIA)]
    internal static partial sk_blender_t sk_blender_new_mode(BlendMode mode);
}
