# Notification

Show transient popup notifications anchored to a window. The public API is a set of extension methods on
`UIWindow?`; from inside a widget call them through `Window` (null when the widget is unmounted):

```csharp
Window.NotifyInfo("Saved");
Window.NotifySuccess("Operation completed");
Window.NotifyWarn("Storage almost full");
Window.NotifyError("Operation failed");
```

Signatures (all `void`, fire-and-forget):

```csharp
void NotifyInfo(this UIWindow? window, string message);
void NotifySuccess(this UIWindow? window, string message);
void NotifyWarn(this UIWindow? window, string message);
void NotifyError(this UIWindow? window, string message);
```

Behavior: each notification slides in from the right edge of the window as a 280-wide themed card with an icon,
up to 5 lines of text, and a close button; it auto-dismisses after about 3 seconds; several notifications stack
vertically. A null or unmounted window is skipped silently. The `Notification` widget type itself is sealed with
a private constructor, so always use the extension methods.

Use notifications for transient status, not for required confirmation or complex data entry (use `Dialog` instead).
