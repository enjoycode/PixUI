# IPath and IPathBuilder

`IPath` represents vector geometry used by `ICanvas.DrawPath`, `ICanvas.ClipPath`, and `ICanvas.DrawShadow`. `IPathBuilder` incrementally constructs contours and produces an `IPath`.

Create a builder with `PathBuilder.Create()`, add geometry, then call `Detach()` to obtain and dispose the resulting path. `Detach()` resets the builder and transfers the path to the caller. Dispose both the builder and the returned path when finished.

## Creation

| API | Description |
|---|---|
| `IPath Path.Create()` | Creates a new empty path. |
| `IPath Path.ParseSvgPathData(string svgPath)` | Parses SVG path data. It can return `null` when parsing fails, so check the result. |
| `IPathBuilder PathBuilder.Create()` | Creates a new path builder. |

## IPath

| Member | Description |
|---|---|
| `PathFillType FillType { get; set; }` | Gets or sets the rule used to fill overlapping contours. |
| `Point[] Points { get; }` | Gets all points contained by the path. |
| `Rect Bounds { get; }` | Gets conservative path bounds; curve control points can expand these bounds. |
| `bool IsRect { get; }` | Indicates whether the path describes a rectangle. |
| `bool IsEmpty()` | Returns `true` when the path contains no contours. |
| `bool IsClosed()` | Indicates whether the last contour is closed. |
| `Rect GetRect()` | Gets the rectangle when `IsRect` is `true`; otherwise returns `Rect.Empty`. |
| `bool GetTightBounds(out Rect result)` | Tries to get tight bounds that fit the rendered geometry. |
| `bool TryGetLastPoint(out Point point)` | Tries to get the last point added to the path. |
| `bool Contains(float x, float y)` | Tests whether a point is inside the path under the current fill type. |
| `IPath? GetOutlinePath(float strokeWidth)` | Converts a stroke into a fillable outline. `strokeWidth` must be positive; the result uses butt caps and miter joins. Returns `null` on failure. |
| `bool Op(IPath other, PathOp op)` | Combines this path with another path in place and returns whether the operation succeeded. |
| `void Transform(Matrix3 matrix)` | Applies a transformation to the path in place. |
| `void Reset()` | Resets the path to its initial state. |

`SKPath` exposes additional Skia-specific members such as `Clone`, `Simplify`, `ToSvgPathData`, and iterators. They are not part of `IPath`; use them only when code intentionally depends on the Skia backend.

## IPathBuilder

| Member | Description |
|---|---|
| `PathFillType FillType { get; set; }` | Gets or sets the fill rule applied to the resulting path. |
| `bool TryGetLastPoint(out Point point)` | Tries to get the current last point. |
| `IPath Detach()` | Returns the constructed path and resets the builder. The caller owns and must dispose the returned path. |
| `void Reset()` | Discards all contours and resets the fill type. |
| `void MoveTo(float x, float y)` | Begins a new contour at the specified point. |
| `void LineTo(float x, float y)` | Appends a line from the current point to the specified point. |
| `void ArcTo(Rect oval, float startAngle, float sweepAngle, bool forceMoveTo)` | Appends an oval arc. Angles are degrees. When `forceMoveTo` is `true`, starts a new contour at the arc start; otherwise connects from the current point. |
| `void ArcTo(Point point1, Point point2, float radius)` | Appends a circular arc using two tangent points; `point2` is the arc end. |
| `void ArcTo(float rx, float ry, float xAxisRotate, PathArcSize largeArc, PathDirection sweep, float x, float y)` | Appends an SVG-style elliptical arc. `xAxisRotate` is degrees; `largeArc` and `sweep` select the arc; `(x, y)` is the end point. |
| `void CubicTo(float x0, float y0, float x1, float y1, float x2, float y2)` | Appends a cubic Bezier curve with two control points and an end point. |
| `void QuadTo(float x0, float y0, float x1, float y1)` | Appends a quadratic Bezier curve with one control point and an end point. |
| `void AddRect(Rect rect, PathDirection direction = PathDirection.Clockwise)` | Appends a rectangle contour. |
| `void AddOval(Rect rect, PathDirection direction = PathDirection.Clockwise)` | Appends an oval contour. |
| `void AddCircle(float x, float y, float radius, PathDirection dir = PathDirection.Clockwise)` | Appends a circle contour. |
| `void AddRoundRect(RRect rect, PathDirection direction = PathDirection.Clockwise)` | Appends a rounded-rectangle contour. |
| `void AddArc(Rect oval, float startAngle, float sweepAngle)` | Appends an oval arc as a new contour. Angles are degrees. |
| `void AddPath(IPath other, PathAddMode mode = PathAddMode.Append)` | Appends another path. `Append` adds its contours as new contours; `Extend` extends the builder's last contour with the first contour of `other`. |
| `void Close()` | Closes the current contour with a line back to its starting point. |

Path-builder arc angles are degrees. This differs from `ICanvas.DrawArc`, which uses radians.

## Related Enums

| Enum | Values and role |
|---|---|
| `PathFillType` | `Winding`, `EvenOdd`, `InverseWinding`, or `InverseEvenOdd` fill rule. |
| `PathOp` | `Difference`, `Intersect`, `Union`, `Xor`, or `ReverseDifference` path combination. |
| `PathDirection` | `Clockwise` or `CounterClockwise` contour winding. |
| `PathArcSize` | `Small` or `Large` SVG-style arc selection. |
| `PathAddMode` | `Append` or `Extend` behavior when adding another path. |

## Examples

```csharp
using var builder = PathBuilder.Create();
builder.MoveTo(0, 0);
builder.LineTo(100, 0);
builder.LineTo(50, 100);
builder.Close();

using var path = builder.Detach();
canvas.DrawPath(path, Paint.Shared(Colors.Blue));
```

```csharp
using var builder = PathBuilder.Create();
builder.AddCircle(50, 50, 25);

using var path = builder.Detach();
canvas.ClipPath(path, ClipOp.Intersect, true);
```
