# NumberInput

`NumberInput<T>` binds an editable numeric state.

```csharp
State<float> value = 3f;

new NumberInput<float>(value)
{
    Width = 250
};
```

Keep the state type consistent with the generic parameter.
