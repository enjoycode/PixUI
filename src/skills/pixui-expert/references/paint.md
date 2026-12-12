# IPaint

`IPaint` describes how `ICanvas` renders geometry, text, images, and pictures.

`Paint.Shared` resets and reuses one shared instance. Use it only for simple, immediate draw calls. Do not retain the returned reference or assign shaders/filters to it, because the next `Paint.Shared` call can change it. Use `Paint.Create` and dispose the result when a paint needs custom state or outlives one draw call.

## Creation

| API | Description |
|---|---|
| `IPaint Paint.Shared(in Color? color = null, PaintStyle style = PaintStyle.Fill, float strokeWidth = 1)` | Resets and returns the shared paint. Suitable for short-lived fill/stroke draws with default effects. |
| `IPaint Paint.Create()` | Creates a new paint that the caller must dispose. |
| `IPaint Paint.Create(Color color)` | Creates a new paint with the specified color. |
| `IPaint Paint.Create(Color color, PaintStyle style)` | Creates a new paint with the specified color and fill/stroke style. |

## Properties

| Member | Description |
|---|---|
| `PaintStyle Style { get; set; }` | Selects `Fill` or `Stroke` rendering. |
| `Color Color { get; set; }` | Gets or sets the paint color. |
| `float StrokeWidth { get; set; }` | Gets or sets stroke thickness. |
| `BlendMode BlendMode { get; set; }` | Gets or sets how source and destination pixels combine. |
| `bool IsAntialias { get; set; }` | Enables or disables edge smoothing. |
| `float StrokeMiter { get; set; }` | Gets or sets the miter limit used for sharp stroke joins. |
| `StrokeCap StrokeCap { get; set; }` | Gets or sets the stroke end shape: `Butt`, `Round`, or `Square`. |
| `StrokeJoin StrokeJoin { get; set; }` | Gets or sets the stroke join shape: `Miter`, `Round`, or `Bevel`. |
| `IShader? Shader { get; set; }` | Gets or sets a gradient or image pattern used to paint. Set to `null` to clear it. |
| `IMaskFilter? MaskFilter { get; set; }` | Gets or sets a filter applied to the alpha mask, such as blur. Set to `null` to clear it. |
| `IColorFilter? ColorFilter { get; set; }` | Gets or sets a color transformation. Set to `null` to clear it. |
| `IImageFilter? ImageFilter { get; set; }` | Gets or sets an effect applied to the rendered result, such as blur or drop shadow. Set to `null` to clear it. |
| `IPathEffect? PathEffect { get; set; }` | Gets or sets a geometry modification, such as dashes or rounded corners. Set to `null` to clear it. |
| `void Reset()` | Resets the paint properties to their defaults. |

## Effect Factories

These factories can return `null` when the backend cannot create the requested effect.

| API | Description |
|---|---|
| `IShader? Shader.CreateLinearGradient(Point start, Point end, Color[] colors, float[]? colorPos, TileMode mode)` | Creates a linear gradient. When `colorPos` is provided, its length must match `colors`. |
| `IShader? Shader.CreateRadialGradient(Point center, float radius, Color[] colors, float[]? colorPos, TileMode mode)` | Creates a radial gradient. When `colorPos` is provided, its length must match `colors`. |
| `IShader? Shader.CreateSweepGradient(Point center, ColorF[] colors, float[]? colorPos, TileMode tileMode, float startAngle = 0, float endAngle = 360, Matrix3? localMatrix = null, IColorSpace? colorSpace = null)` | Creates a sweep gradient around `center` over the specified angle range. Uses sRGB when `colorSpace` is omitted. When `colorPos` is provided, its length must match `colors`. |
| `IMaskFilter? MaskFilter.CreateBlur(BlurStyle blurStyle, float sigma, bool respectCTM = true)` | Creates an alpha-mask blur. `respectCTM` controls whether the blur respects the current transform. `MaskFilter.ConvertRadiusToSigma` and `MaskFilter.ConvertSigmaToRadius` convert between blur radius and sigma. |
| `IMaskFilter? MaskFilter.CreateGamma(float gamma)` | Creates a mask filter that applies gamma correction. |
| `IMaskFilter? MaskFilter.CreateClip(byte min, byte max)` | Clips mask values to the inclusive `min` and `max` range. |
| `IMaskFilter? MaskFilter.CreateShader(IShader shader)` | Creates a mask filter from a shader. |
| `IImageFilter? ImageFilter.CreateMatrix(Matrix3 matrix, IImageFilter? input = null)` | Applies a matrix transformation to the source or input filter. |
| `IImageFilter? ImageFilter.CreateBlur(float sigmaX, float sigmaY, TileMode tileMode = TileMode.Decal, IImageFilter? input = null, Rect? cropRect = null)` | Creates a Gaussian blur; `tileMode` controls edge handling and `cropRect` limits output. |
| `IImageFilter? ImageFilter.CreateColorFilter(IColorFilter colorFilter, IImageFilter? input = null, Rect? cropRect = null)` | Applies a color filter to the source or input filter. |
| `IImageFilter? ImageFilter.CreateCompose(IImageFilter outer, IImageFilter inner)` | Applies `inner` first, then applies `outer` to its result. |
| `IImageFilter? ImageFilter.CreateCrop(Rect rect, TileMode tileMode = TileMode.Decal, IImageFilter? input = null)` | Restricts the filter output to `rect`, with `tileMode` controlling pixels outside it. |
| `IImageFilter? ImageFilter.CreateDisplacementMapEffect(ColorChannel xChannel, ColorChannel yChannel, float scale, IImageFilter displacement, IImageFilter? input = null, Rect? cropRect = null)` | Uses a displacement map to offset pixels in the selected color channels. |
| `IImageFilter? ImageFilter.CreateDropShadow(float dx, float dy, float sigmaX, float sigmaY, Color color, IImageFilter? input = null, Rect? cropRect = null)` | Creates a drop shadow while retaining the source image. |
| `IImageFilter? ImageFilter.CreateDropShadowOnly(float dx, float dy, float sigmaX, float sigmaY, Color color, IImageFilter? input = null, Rect? cropRect = null)` | Creates only the drop shadow, without the source image. |
| `IImageFilter? ImageFilter.CreateEmpty()` | Creates a filter that produces a transparent result. |
| `IImageFilter? ImageFilter.CreateDistantLitDiffuse(Point3 direction, Color lightColor, float surfaceScale, float kd, IImageFilter? input = null, Rect? cropRect = null)` | Applies distant diffuse lighting with bump mapping. |
| `IImageFilter? ImageFilter.CreatePointLitDiffuse(Point3 location, Color lightColor, float surfaceScale, float kd, IImageFilter? input = null, Rect? cropRect = null)` | Applies point-source diffuse lighting with bump mapping. |
| `IImageFilter? ImageFilter.CreateSpotLitDiffuse(Point3 location, Point3 target, float specularExponent, float cutoffAngle, Color lightColor, float surfaceScale, float kd, IImageFilter? input = null, Rect? cropRect = null)` | Applies spotlight diffuse lighting with bump mapping. |
| `IImageFilter? ImageFilter.CreateDistantLitSpecular(Point3 direction, Color lightColor, float surfaceScale, float ks, float shininess, IImageFilter? input = null, Rect? cropRect = null)` | Applies distant specular lighting with bump mapping. |
| `IImageFilter? ImageFilter.CreatePointLitSpecular(Point3 location, Color lightColor, float surfaceScale, float ks, float shininess, IImageFilter? input = null, Rect? cropRect = null)` | Applies point-source specular lighting with bump mapping. |
| `IImageFilter? ImageFilter.CreateSpotLitSpecular(Point3 location, Point3 target, float specularExponent, float cutoffAngle, Color lightColor, float surfaceScale, float ks, float shininess, IImageFilter? input = null, Rect? cropRect = null)` | Applies spotlight specular lighting with bump mapping. |
| `IImageFilter? ImageFilter.CreateMatrixConvolution(SizeI kernelSize, ReadOnlySpan<float> kernel, float gain, float bias, Point kernelOffset, TileMode tileMode, bool convolveAlpha, IImageFilter? input = null, Rect? cropRect = null)` | Applies a matrix convolution. `kernel.Length` must equal `kernelSize.Width * kernelSize.Height`. |
| `IImageFilter? ImageFilter.CreateMerge(IImageFilter? first, IImageFilter? second, Rect? cropRect = null)` | Merges two filter outputs. |
| `IImageFilter? ImageFilter.CreateMerge(IImageFilter?[] filters, Rect? cropRect = null)` | Merges multiple filter outputs. |
| `IImageFilter? ImageFilter.CreateDilate(float radiusX, float radiusY, IImageFilter? input = null, Rect? cropRect = null)` | Expands bright regions using morphological dilation. |
| `IImageFilter? ImageFilter.CreateErode(float radiusX, float radiusY, IImageFilter? input = null, Rect? cropRect = null)` | Expands dark regions using morphological erosion. |
| `IImageFilter? ImageFilter.CreateOffset(float dx, float dy, IImageFilter? input = null, Rect? cropRect = null)` | Offsets the source image or input filter. |
| `IImageFilter? ImageFilter.CreatePicture(IPicture picture, Rect? cropRect = null)` | Creates a filter that draws a picture, optionally limited to `cropRect`. |
| `IImageFilter? ImageFilter.CreateTile(Rect src, Rect dst, IImageFilter input)` | Tiles the input filter from `src` into `dst`. |
| `IImageFilter? ImageFilter.CreateBlendMode(BlendMode mode, IImageFilter? background, IImageFilter? foreground = null, Rect? cropRect = null)` | Blends background and foreground using `mode`. |
| `IImageFilter? ImageFilter.CreateBlendMode(IBlender blender, IImageFilter? background, IImageFilter? foreground = null, Rect? cropRect = null)` | Blends background and foreground using a custom blender. |
| `IImageFilter? ImageFilter.CreateArithmetic(float k1, float k2, float k3, float k4, bool enforcePMColor, IImageFilter? background = null, IImageFilter? foreground = null, Rect? cropRect = null)` | Combines background and foreground with the arithmetic blend formula. |
| `IImageFilter? ImageFilter.CreateImage(IImage image)` | Creates an image filter from an image. |
| `IImageFilter? ImageFilter.CreateImage(IImage image, Rect src, Rect dst)` | Creates an image filter that maps the source image rectangle to the destination rectangle. |
| `IImageFilter? ImageFilter.CreateMagnifier(Rect lensBounds, float zoomAmount, float inset, IImageFilter? input = null, Rect? cropRect = null)` | Magnifies the image within the lens bounds. |
| `IImageFilter? ImageFilter.CreateShader(IShader? shader, bool dither = false, Rect? cropRect = null)` | Creates an image filter that renders a shader. |
| `IColorFilter? ColorFilter.CreateBlendMode(Color c, BlendMode mode)` | Creates a color filter that blends with the specified color using the given blend mode. |
| `IColorFilter? ColorFilter.CreateLighting(Color mul, Color add)` | Multiplies each color channel by `mul` and adds `add`. |
| `IColorFilter? ColorFilter.CreateCompose(IColorFilter outer, IColorFilter inner)` | Applies `inner` first, then applies `outer` to its result. |
| `IColorFilter? ColorFilter.CreateLumaColor()` | Converts color to its grayscale luma representation. |
| `IColorFilter? ColorFilter.CreateColorMatrix(float[] matrix)` | Applies a 4×5 color matrix. `matrix` must contain exactly 20 values. |
| `IPathEffect? PathEffect.CreateDash(float[] intervals, float phase)` | Creates a dash effect. `intervals` must contain an even number of entries. |
| `IPathEffect? PathEffect.CreateCorner(float radius)` | Creates a corner-rounding effect. |
| `IPathEffect? PathEffect.CreateDiscrete(float segLength, float deviation, uint seedAssist)` | Creates a path effect that subdivides segments and offsets them by a random deviation. |
| `IPathEffect? PathEffect.Create1DPath(IPath path, float advance, float phase, Path1DPathEffectStyle style)` | Stamps `path` repeatedly along the source path using the specified placement style. |
| `IPathEffect? PathEffect.Create2DLine(float width, Matrix3 matrix)` | Applies a repeated 2D line pattern using `matrix`. |
| `IPathEffect? PathEffect.Create2DPath(Matrix3 matrix, IPath path)` | Applies a repeated 2D path pattern using `matrix`. |
| `IPathEffect? PathEffect.CreateCompose(IPathEffect outer, IPathEffect inner)` | Applies `inner` first, then applies `outer` to its result. |
| `IPathEffect? PathEffect.CreateSum(IPathEffect first, IPathEffect second)` | Combines two path effects by applying both to the source path. |
| `IPathEffect? PathEffect.CreateTrim(float start, float stop, TrimPathEffectMode mode = TrimPathEffectMode.Normal)` | Trims each path to the specified start/stop interval. |
| `IBlender Blender.CreateBlendMode(BlendMode mode)` | Creates a blender that applies the specified blend mode. |
| `IBlender? Blender.CreateArithmetic(float k1, float k2, float k3, float k4, bool enforcePMColor)` | Creates a blender using the arithmetic blend formula. |

## Related Enums

| Enum | Values and role |
|---|---|
| `PaintStyle` | `Fill` or `Stroke`. |
| `StrokeCap` | `Butt`, `Round`, or `Square` stroke ends. |
| `StrokeJoin` | `Miter`, `Round`, or `Bevel` stroke joins. |
| `BlendMode` | Source/destination pixel combination modes. |
| `TileMode` | `Clamp`, `Repeat`, `Mirror`, or `Decal` tiling for shaders and blur effects. |
| `BlurStyle` | `Normal`, `Solid`, `Outer`, or `Inner` mask blur style. |
| `ColorChannel` | `R`, `G`, `B`, or `A` channel selectors for displacement maps. |
| `Path1DPathEffectStyle` | `Translate`, `Rotate`, or `Morph` placement for 1D path effects. |
| `TrimPathEffectMode` | `Normal` or `Inverted` path trimming. |

## Examples

```csharp
canvas.DrawRect(rect, Paint.Shared(Colors.Blue));

using var paint = Paint.Create(Colors.Blue, PaintStyle.Stroke);
paint.StrokeWidth = 2f;
paint.IsAntialias = true;
paint.PathEffect = PathEffect.CreateDash([4f, 2f], 0);
canvas.DrawPath(path, paint);
```

```csharp
using var paint = Paint.Create();
paint.Shader = Shader.CreateLinearGradient(
    Point.Empty,
    new Point(100, 0),
    [Colors.Red, Colors.Blue],
    null,
    TileMode.Clamp);
canvas.DrawRect(rect, paint);
```
