# Routing

PixUI has `Route`, `RouteView`, `Navigator`, and `RouteHistoryManager` abstractions.

```csharp
// Implement a route-backed View or RouteView according to the app shell.
var route = new Route();
```

The demo route category is currently a placeholder. For production routing, follow the app-specific `Navigator` and `RouteView` integration in the host project rather than inventing an ad hoc global screen replacement.
