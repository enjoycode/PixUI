# DropFileInput

`DropFileInput` accepts platform drag/drop data.

```csharp
new DropFileInput
{
    OnDrop = data =>
        Notification.Info($"Drop File: {data}")
};
```

Use `FileDialog` when a native open/save picker is required instead of drag/drop.
