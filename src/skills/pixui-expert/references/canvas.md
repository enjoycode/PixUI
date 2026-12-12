# ICanvas

`ICanvas` is PixUI's drawing abstraction over the rendering backend. Custom painting receives an instance through `OnPaint(ICanvas canvas, IDirtyArea? area = null)`.

All draw calls are affected by the current transform and clip. `IPaint.Style` decides whether a geometry is filled or stroked. Wrap transform and clip changes in `Save`/`Restore` or `RestoreToCount`.

## Canvas State

| Member | Description |
|---|---|
| `ISurface? Surface { get; }` | Backing surface that owns the canvas. It is nullable and marked for removal, so avoid depending on it in new code. |
| `bool IsClipEmpty { get; }` | Returns `true` when the current clip excludes all drawing. |
| `Rect ClipBounds { get; }` | Gets the current clip bounds in the canvas coordinate space. |
| `int SaveCount { get; }` | Gets the number of currently saved canvas states. |
| `void Dispose()` | Inherits `IDisposable`; the rendering system owns the canvas supplied to painting code. |

## Geometry Drawing

| API | Description |
|---|---|
| `void DrawLine(float x0, float y0, float x1, float y1, IPaint paint)` | Draws a line from `(x0, y0)` to `(x1, y1)`. |
| `void DrawLine(Point x, Point y, IPaint paint)` | Point-based line overload; `x` is the start point and `y` is the end point. |
| `void DrawRect(Rect rect, IPaint paint)` | Draws or fills an axis-aligned rectangle. |
| `void DrawRect(float x, float y, float w, float h, IPaint paint)` | Draws or fills a rectangle from its left, top, width, and height. |
| `void DrawRect(RectI rect, IPaint paint)` | Integer-coordinate rectangle overload. |
| `void DrawRRect(RRect rect, IPaint paint)` | Draws or fills a rounded rectangle. |
| `void DrawDRRect(RRect outer, RRect inner, IPaint paint)` | Draws the region between an outer and an inner rounded rectangle. |
| `void DrawOval(float cx, float cy, float rx, float ry, IPaint paint)` | Draws an ellipse from its center and X/Y radii. |
| `void DrawOval(Rect rect, IPaint paint)` | Draws an ellipse inside the given bounding rectangle. |
| `void DrawCircle(float cx, float cy, float radius, IPaint paint)` | Draws a circle from its center and radius. |
| `void DrawArc(Rect oval, float startAngle, float sweepAngle, bool useCenter, IPaint paint)` | Draws an arc of the given oval. Angles are radians; when `useCenter` is `true`, the center is included to form a chord or pie segment. |
| `void DrawPath(IPath path, IPaint paint)` | Draws an arbitrary path. |

## Text Drawing

| API | Description |
|---|---|
| `void DrawString(string text, float x, float y, IFont font, Color color)` | Draws simple text with its left edge at `x` and baseline at `y`. It creates a shared paint internally, so custom paint effects cannot be supplied. |
| `void DrawTextBlob(ITextBlob textBlob, float x, float y, IPaint paint)` | Draws a prebuilt glyph run at `(x, y)` using the supplied paint. |
| `void DrawParagraph(IParagraph paragraph, float x, float y)` | Draws a laid-out paragraph with its top-left at `(x, y)`. Call `IParagraph.Layout(width)` before painting. |
| `void DrawGlyph(ushort glyphId, float posX, float posY, float originX, float originY, IFont font, IPaint paint)` | Draws one glyph at the given position and origin with the supplied font and paint. |

## Image, Picture, and Shadow Drawing

| API | Description |
|---|---|
| `void DrawImage(IImage image, float x, float y, IPaint? paint = null)` | Draws an image with its top-left at `(x, y)`. |
| `void DrawImage(IImage image, Rect dest, IPaint? paint = null)` | Draws the complete image into the destination rectangle. |
| `void DrawImage(IImage image, Rect source, Rect dest, IPaint? paint = null)` | Draws the source rectangle, in image coordinates, into the destination rectangle. |
| `void DrawPicture(IPicture picture, float x, float y, IPaint? paint = null)` | Draws a recorded picture translated to `(x, y)`. |
| `void DrawPicture(IPicture picture, in Matrix3 matrix, IPaint? paint = null)` | Draws a recorded picture with the supplied transformation matrix. |
| `void DrawShadow(IPath path, Color color, float elevation, bool transparentOccluder, float devicePixelRatio)` | Draws a shadow for a path. `elevation` controls shadow distance/spread, `transparentOccluder` marks the occluding shape as transparent, and `devicePixelRatio` converts logical pixels to device pixels. |

## Clipping

| API | Description |
|---|---|
| `void ClipRect(Rect rect, ClipOp op = ClipOp.Intersect, bool antialias = false)` | Adds a rectangle to the current clip. `ClipOp.Intersect` keeps the overlap; `ClipOp.Difference` removes the rectangle. |
| `void ClipRRect(RRect rRect, ClipOp op = ClipOp.Intersect, bool antialias = false)` | Adds a rounded rectangle to the current clip with the same operations as `ClipRect`. |
| `void ClipPath(IPath path, ClipOp op, bool antialias)` | Adds a path to the current clip. This overload requires explicit `op` and `antialias` values. |

## Transform

| API | Description |
|---|---|
| `void Translate(float dx, float dy)` | Translates the current transform by `(dx, dy)`. |
| `void Scale(float sx, float sy)` | Scales the current transform by the X and Y factors. |
| `void Skew(float sx, float sy)` | Skews the current transform by the X and Y skew factors. |
| `void RotateDegrees(float degrees)` | Rotates the current transform around the origin, in degrees. |
| `void RotateDegrees(float degrees, float px, float py)` | Rotates the current transform around `(px, py)`, in degrees. |
| `void Concat(Matrix4 matrix)` | Pre-concatenates a 4x4 matrix into the current transform. |
| `void SetMatrix(Matrix4 matrix)` | Replaces the current transform with the supplied matrix. |
| `void ResetMatrix()` | Resets the current transform to identity. |
| `Matrix3 GetTotalMatrix()` | Gets the current cumulative transform as a 3x3 matrix. |

## Save, Restore, and Clear

| API | Description |
|---|---|
| `int Save()` | Pushes the current transform, clip, and paint state, then returns the save count for `RestoreToCount`. |
| `int SaveLayer(IPaint? paint = null, Rect? bounds = null)` | Pushes an offscreen layer. The optional paint can apply layer effects such as color, opacity, filters, or blend mode; the optional bounds restrict the layer. Returns the save count for `RestoreToCount`. |
| `void Restore()` | Pops the most recent saved state or layer. |
| `void RestoreToCount(int count)` | Pops states until the given save count is reached. Pair it with the value returned by `Save` or `SaveLayer`. |
| `void Clear()` | Clears the canvas with `Color.Empty`. |
| `void Clear(Color color)` | Clears the canvas with the specified color. |

## Related Types

| Type | Role in canvas drawing |
|---|---|
| `IPaint` | Fill/stroke style, color, stroke width, antialiasing, shader, filters, and blend mode. |
| `IPath` | Arbitrary geometry created with `Path.Create()` or parsed from SVG path data. |
| `IFont` | Font metrics and glyph lookup for text and glyph drawing. |
| `ITextBlob` | Prebuilt glyph run created with `TextBlob.Create(...)`. |
| `IParagraph` | Laid-out multi-line text created with `ParagraphBuilder`. |
| `IImage` | Raster image created with `Image.FromEncodedData(...)` or rasterized from a picture. |
| `IPicture` | Recorded vector drawing produced by `PictureRecorder`. |
| `ISurface` | Drawing target that exposes a canvas and can produce image snapshots. |
| `Rect`, `RectI`, `RRect` | Floating-point, integer, and rounded-rectangle geometry. use `RRect.FromRectAndRadius(rect, radiusX, radiusY)` for uniform corners, or `RRect.FromRectAndCorner(rect, Radius.Circular(8), ...)` for per-corner radii.|
| `Matrix3`, `Matrix4` | Canvas transformations; `Matrix4` is used for concatenation/replacement and `Matrix3` for picture transforms and total-matrix queries. |
| `ClipOp` | `Intersect` or `Difference` clip operation. |

## Example

```csharp
protected override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
{
    var paint = PixUI.Paint.Shared(Colors.Blue);
    var saveCount = canvas.Save();

    canvas.Translate(10, 20);
    canvas.ClipRect(Rect.FromLTWH(0, 0, 100, 50), ClipOp.Intersect, false);
    canvas.DrawRect(Rect.FromLTWH(0, 0, 100, 50), paint);

    canvas.RestoreToCount(saveCount);
}
```
