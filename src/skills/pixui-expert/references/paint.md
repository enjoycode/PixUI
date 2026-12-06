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
| `IMaskFilter? MaskFilter.CreateBlur(BlurStyle blurStyle, float sigma)` | Creates an alpha-mask blur. `MaskFilter.ConvertRadiusToSigma` and `MaskFilter.ConvertSigmaToRadius` convert between blur radius and sigma. |
| `IImageFilter? ImageFilter.CreateDropShadow(float dx, float dy, float sigmaX, float sigmaY, Color color, IImageFilter? input)` | Creates a drop-shadow effect. `input` optionally chains another image filter. |
| `IImageFilter? ImageFilter.CreateBlur(float sigmaX, float sigmaY, TileMode tileMode, IImageFilter? input)` | Creates a blur effect. `input` optionally chains another image filter. |
| `IColorFilter? ColorFilter.CreateBlendMode(Color c, BlendMode mode)` | Creates a color filter that blends with the specified color using the given blend mode. |
| `IPathEffect? PathEffect.CreateDash(float[] intervals, float phase)` | Creates a dash effect. `intervals` must contain an even number of entries. |
| `IPathEffect? PathEffect.CreateCorner(float radius)` | Creates a corner-rounding effect. |

## Related Enums

| Enum | Values and role |
|---|---|
| `PaintStyle` | `Fill` or `Stroke`. |
| `StrokeCap` | `Butt`, `Round`, or `Square` stroke ends. |
| `StrokeJoin` | `Miter`, `Round`, or `Bevel` stroke joins. |
| `BlendMode` | Source/destination pixel combination modes. |
| `TileMode` | `Clamp`, `Repeat`, `Mirror`, or `Decal` tiling for shaders and blur effects. |
| `BlurStyle` | `Normal`, `Solid`, `Outer`, or `Inner` mask blur style. |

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
