# Animation

Create an `AnimationController`, tween it, and subscribe to value changes.

```csharp
var controller = new AnimationController(1000);
var colorAnimation = new ColorTween(Colors.Black, Colors.Red).Animate(controller);
var offsetAnimation = new OffsetTween(
    new Offset(-1, 0),
    new Offset(1, 0)).Animate(controller);

controller.ValueChanged += () =>
{
    // Update State<T> values or reactive properties.
};

controller.Forward();
// controller.Reverse();
```

Use `SlideTransition`, `FadeTransition`, or `RotationTransition` for a widget animation wrapper. Always dispose the controller in `View.Dispose()`.
