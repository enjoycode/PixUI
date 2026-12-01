# Select

`Select<T>` presents popup options and writes the selection to state.

```csharp
State<string?> city = "";

new Select<string>(city)
{
    Width = 200,
    Options = ["Wuxi", "Shanghai", "Suzhou"]
};
```

For complex selection items or callbacks, use `ListPopup<T>` or a custom popup builder.
