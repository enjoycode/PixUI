using System.Runtime.InteropServices;

namespace PixUI.Drawing.Skia;

unsafe partial class SkiaApi
{
    // sk_imagefilter_t* sk_imagefilter_new_arithmetic(float k1, float k2, float k3, float k4, bool enforcePMColor, const sk_imagefilter_t* background, const sk_imagefilter_t* foreground, const sk_rect_t* cropRect)
    [LibraryImport(SKIA)]
    internal static partial sk_imagefilter_t sk_imagefilter_new_arithmetic(Single k1, Single k2, Single k3, Single k4,
        [MarshalAs(UnmanagedType.I1)] bool enforcePMColor, sk_imagefilter_t background, sk_imagefilter_t foreground,
        SKRect* cropRect);

    // sk_imagefilter_t* sk_imagefilter_new_blend(sk_blendmode_t mode, const sk_imagefilter_t* background, const sk_imagefilter_t* foreground, const sk_rect_t* cropRect)
    [LibraryImport(SKIA)]
    internal static partial sk_imagefilter_t sk_imagefilter_new_blend(BlendMode mode, sk_imagefilter_t background,
        sk_imagefilter_t foreground, SKRect* cropRect);


    // sk_imagefilter_t* sk_imagefilter_new_blender(sk_blender_t* blender, const sk_imagefilter_t* background, const sk_imagefilter_t* foreground, const sk_rect_t* cropRect)
    [LibraryImport(SKIA)]
    internal static partial sk_imagefilter_t sk_imagefilter_new_blender(sk_blender_t blender,
        sk_imagefilter_t background, sk_imagefilter_t foreground, SKRect* cropRect);

    // sk_imagefilter_t* sk_imagefilter_new_blur(float sigmaX, float sigmaY, sk_shader_tilemode_t tileMode, const sk_imagefilter_t* input, const sk_rect_t* cropRect)
    [LibraryImport(SKIA)]
    internal static partial sk_imagefilter_t sk_imagefilter_new_blur(Single sigmaX, Single sigmaY,
        SKShaderTileMode tileMode, sk_imagefilter_t input, SKRect* cropRect);

    // sk_imagefilter_t* sk_imagefilter_new_color_filter(sk_colorfilter_t* cf, const sk_imagefilter_t* input, const sk_rect_t* cropRect)
    [LibraryImport(SKIA)]
    internal static partial sk_imagefilter_t sk_imagefilter_new_color_filter(sk_colorfilter_t cf,
        sk_imagefilter_t input, SKRect* cropRect);


    // sk_imagefilter_t* sk_imagefilter_new_compose(const sk_imagefilter_t* outer, const sk_imagefilter_t* inner)
    [LibraryImport(SKIA)]
    internal static partial sk_imagefilter_t sk_imagefilter_new_compose(sk_imagefilter_t outer, sk_imagefilter_t inner);

    // sk_imagefilter_t* sk_imagefilter_new_crop(const sk_rect_t* rect, sk_shader_tilemode_t tileMode, const sk_imagefilter_t* input)
    [LibraryImport(SKIA)]
    internal static partial sk_imagefilter_t sk_imagefilter_new_crop(SKRect* rect, SKShaderTileMode tileMode,
        sk_imagefilter_t input);

    // sk_imagefilter_t* sk_imagefilter_new_dilate(float radiusX, float radiusY, const sk_imagefilter_t* input, const sk_rect_t* cropRect)
    [LibraryImport(SKIA)]
    internal static partial sk_imagefilter_t sk_imagefilter_new_dilate(Single radiusX, Single radiusY,
        sk_imagefilter_t input, SKRect* cropRect);

    // sk_imagefilter_t* sk_imagefilter_new_displacement_map_effect(sk_color_channel_t xChannelSelector, sk_color_channel_t yChannelSelector, float scale, const sk_imagefilter_t* displacement, const sk_imagefilter_t* color, const sk_rect_t* cropRect)
    [LibraryImport(SKIA)]
    internal static partial sk_imagefilter_t sk_imagefilter_new_displacement_map_effect(ColorChannel xChannelSelector,
        ColorChannel yChannelSelector, Single scale, sk_imagefilter_t displacement, sk_imagefilter_t color,
        SKRect* cropRect);

    // sk_imagefilter_t* sk_imagefilter_new_distant_lit_diffuse(const sk_point3_t* direction, sk_color_t lightColor, float surfaceScale, float kd, const sk_imagefilter_t* input, const sk_rect_t* cropRect)
    [LibraryImport(SKIA)]
    internal static partial sk_imagefilter_t sk_imagefilter_new_distant_lit_diffuse(Point3* direction,
        UInt32 lightColor, Single surfaceScale, Single kd, sk_imagefilter_t input, SKRect* cropRect);

    // sk_imagefilter_t* sk_imagefilter_new_distant_lit_specular(const sk_point3_t* direction, sk_color_t lightColor, float surfaceScale, float ks, float shininess, const sk_imagefilter_t* input, const sk_rect_t* cropRect)
    [LibraryImport(SKIA)]
    internal static partial sk_imagefilter_t sk_imagefilter_new_distant_lit_specular(Point3* direction,
        UInt32 lightColor, Single surfaceScale, Single ks, Single shininess, sk_imagefilter_t input, SKRect* cropRect);

    // sk_imagefilter_t* sk_imagefilter_new_drop_shadow(float dx, float dy, float sigmaX, float sigmaY, sk_color_t color, const sk_imagefilter_t* input, const sk_rect_t* cropRect)
    [LibraryImport(SKIA)]
    internal static partial sk_imagefilter_t sk_imagefilter_new_drop_shadow(Single dx, Single dy, Single sigmaX,
        Single sigmaY, UInt32 color, sk_imagefilter_t input, SKRect* cropRect);

    // sk_imagefilter_t* sk_imagefilter_new_drop_shadow_only(float dx, float dy, float sigmaX, float sigmaY, sk_color_t color, const sk_imagefilter_t* input, const sk_rect_t* cropRect)
    [LibraryImport(SKIA)]
    internal static partial sk_imagefilter_t sk_imagefilter_new_drop_shadow_only(Single dx, Single dy, Single sigmaX,
        Single sigmaY, UInt32 color, sk_imagefilter_t input, SKRect* cropRect);

    // sk_imagefilter_t* sk_imagefilter_new_empty()
    [LibraryImport(SKIA)]
    internal static partial sk_imagefilter_t sk_imagefilter_new_empty();

    // sk_imagefilter_t* sk_imagefilter_new_erode(float radiusX, float radiusY, const sk_imagefilter_t* input, const sk_rect_t* cropRect)
    [LibraryImport(SKIA)]
    internal static partial sk_imagefilter_t sk_imagefilter_new_erode(Single radiusX, Single radiusY,
        sk_imagefilter_t input, SKRect* cropRect);

    // sk_imagefilter_t* sk_imagefilter_new_image(sk_image_t* image, const sk_rect_t* srcRect, const sk_rect_t* dstRect, const sk_sampling_options_t* sampling)
    [LibraryImport(SKIA)]
    internal static partial sk_imagefilter_t sk_imagefilter_new_image(sk_image_t image, SKRect* srcRect,
        SKRect* dstRect, SKSamplingOptions* sampling);

    // sk_imagefilter_t* sk_imagefilter_new_image_simple(sk_image_t* image, const sk_sampling_options_t* sampling)
    [LibraryImport(SKIA)]
    internal static partial sk_imagefilter_t sk_imagefilter_new_image_simple(sk_image_t image,
        SKSamplingOptions* sampling);

    // sk_imagefilter_t* sk_imagefilter_new_magnifier(const sk_rect_t* lensBounds, float zoomAmount, float inset, const sk_sampling_options_t* sampling, const sk_imagefilter_t* input, const sk_rect_t* cropRect)
    [LibraryImport(SKIA)]
    internal static partial sk_imagefilter_t sk_imagefilter_new_magnifier(SKRect* lensBounds, Single zoomAmount,
        Single inset, SKSamplingOptions* sampling, sk_imagefilter_t input, SKRect* cropRect);

    // sk_imagefilter_t* sk_imagefilter_new_matrix_convolution(const sk_isize_t* kernelSize, const float[-1] kernel, float gain, float bias, const sk_ipoint_t* kernelOffset, sk_shader_tilemode_t ctileMode, bool convolveAlpha, const sk_imagefilter_t* input, const sk_rect_t* cropRect)
    [LibraryImport(SKIA)]
    internal static partial sk_imagefilter_t sk_imagefilter_new_matrix_convolution(SKSizeI* kernelSize, Single* kernel,
        Single gain, Single bias, SKPointI* kernelOffset, SKShaderTileMode ctileMode,
        [MarshalAs(UnmanagedType.I1)] bool convolveAlpha, sk_imagefilter_t input, SKRect* cropRect);

    // sk_imagefilter_t* sk_imagefilter_new_matrix_transform(const sk_matrix_t* cmatrix, const sk_sampling_options_t* sampling, const sk_imagefilter_t* input)
    [LibraryImport(SKIA)]
    internal static partial sk_imagefilter_t sk_imagefilter_new_matrix_transform(SKMatrix* cmatrix,
        SKSamplingOptions* sampling, sk_imagefilter_t input);

    // sk_imagefilter_t* sk_imagefilter_new_merge(const sk_imagefilter_t*[-1] cfilters, int count, const sk_rect_t* cropRect)
    [LibraryImport(SKIA)]
    internal static partial sk_imagefilter_t sk_imagefilter_new_merge(sk_imagefilter_t* cfilters, Int32 count,
        SKRect* cropRect);

    // sk_imagefilter_t* sk_imagefilter_new_merge_simple(const sk_imagefilter_t* first, const sk_imagefilter_t* second, const sk_rect_t* cropRect)
    [LibraryImport(SKIA)]
    internal static partial sk_imagefilter_t sk_imagefilter_new_merge_simple(sk_imagefilter_t first,
        sk_imagefilter_t second, SKRect* cropRect);

    // sk_imagefilter_t* sk_imagefilter_new_offset(float dx, float dy, const sk_imagefilter_t* input, const sk_rect_t* cropRect)
    [LibraryImport(SKIA)]
    internal static partial sk_imagefilter_t sk_imagefilter_new_offset(Single dx, Single dy, sk_imagefilter_t input,
        SKRect* cropRect);


    // sk_imagefilter_t* sk_imagefilter_new_picture(const sk_picture_t* picture)
    [LibraryImport(SKIA)]
    internal static partial sk_imagefilter_t sk_imagefilter_new_picture(sk_picture_t picture);


    // sk_imagefilter_t* sk_imagefilter_new_picture_with_rect(const sk_picture_t* picture, const sk_rect_t* targetRect)
    [LibraryImport(SKIA)]
    internal static partial sk_imagefilter_t sk_imagefilter_new_picture_with_rect(sk_picture_t picture,
        SKRect* targetRect);

    // sk_imagefilter_t* sk_imagefilter_new_point_lit_diffuse(const sk_point3_t* location, sk_color_t lightColor, float surfaceScale, float kd, const sk_imagefilter_t* input, const sk_rect_t* cropRect)
    [LibraryImport(SKIA)]
    internal static partial sk_imagefilter_t sk_imagefilter_new_point_lit_diffuse(Point3* location, UInt32 lightColor,
        Single surfaceScale, Single kd, sk_imagefilter_t input, SKRect* cropRect);

    // sk_imagefilter_t* sk_imagefilter_new_point_lit_specular(const sk_point3_t* location, sk_color_t lightColor, float surfaceScale, float ks, float shininess, const sk_imagefilter_t* input, const sk_rect_t* cropRect)
    [LibraryImport(SKIA)]
    internal static partial sk_imagefilter_t sk_imagefilter_new_point_lit_specular(Point3* location,
        UInt32 lightColor, Single surfaceScale, Single ks, Single shininess, sk_imagefilter_t input, SKRect* cropRect);

    // sk_imagefilter_t* sk_imagefilter_new_shader(const sk_shader_t* shader, bool dither, const sk_rect_t* cropRect)
    [LibraryImport(SKIA)]
    internal static partial sk_imagefilter_t sk_imagefilter_new_shader(sk_shader_t shader,
        [MarshalAs(UnmanagedType.I1)] bool dither, SKRect* cropRect);


    // sk_imagefilter_t* sk_imagefilter_new_spot_lit_diffuse(const sk_point3_t* location, const sk_point3_t* target, float specularExponent, float cutoffAngle, sk_color_t lightColor, float surfaceScale, float kd, const sk_imagefilter_t* input, const sk_rect_t* cropRect)
    [LibraryImport(SKIA)]
    internal static partial sk_imagefilter_t sk_imagefilter_new_spot_lit_diffuse(Point3* location, Point3* target,
        Single specularExponent, Single cutoffAngle, UInt32 lightColor, Single surfaceScale, Single kd,
        sk_imagefilter_t input, SKRect* cropRect);

    // sk_imagefilter_t* sk_imagefilter_new_spot_lit_specular(const sk_point3_t* location, const sk_point3_t* target, float specularExponent, float cutoffAngle, sk_color_t lightColor, float surfaceScale, float ks, float shininess, const sk_imagefilter_t* input, const sk_rect_t* cropRect)
    [LibraryImport(SKIA)]
    internal static partial sk_imagefilter_t sk_imagefilter_new_spot_lit_specular(Point3* location, Point3* target,
        Single specularExponent, Single cutoffAngle, UInt32 lightColor, Single surfaceScale, Single ks,
        Single shininess, sk_imagefilter_t input, SKRect* cropRect);

    // sk_imagefilter_t* sk_imagefilter_new_tile(const sk_rect_t* src, const sk_rect_t* dst, const sk_imagefilter_t* input)
    [LibraryImport(SKIA)]
    internal static partial sk_imagefilter_t sk_imagefilter_new_tile(SKRect* src, SKRect* dst, sk_imagefilter_t input);

    // void sk_imagefilter_unref(sk_imagefilter_t* cfilter)
    [LibraryImport(SKIA)]
    internal static partial void sk_imagefilter_unref(sk_imagefilter_t cfilter);
}