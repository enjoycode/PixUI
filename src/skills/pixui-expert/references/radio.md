# Radio

`Radio` is a boolean toggle bound to state.

```csharp
State<bool> selected = false;
new Radio(selected);
```

Compose radio controls in a `Row` or form and update the state intentionally; no separate radio group object is required by the demo pattern.
