# Checkbox

Bind `Checkbox` to `State<bool>`, or use `Checkbox.Tristate` for nullable state.

```csharp
State<bool> enabled = false;

new Checkbox(enabled);

State<bool?> triState = null;
Checkbox.Tristate(triState);
```

Changing the checkbox updates the bound state.
