
本项目提供 PixUI 无头平台，用于测试与离线渲染。

无头模式使用 PixUI 的现有窗口、失效队列、布局、命中测试与绘制流程，不启动原生窗口或平台消息循环。调用方需要显式提供渲染后端。

```csharp
using PixUI;
using PixUI.Drawing.Skia;
using PixUI.Platform.Headless;

Render.Init(new SkiaRender());

var app = HeadlessApplication.Run(
    () => new Container { FillColor = Colors.Blue },
    width: 800,
    height: 600,
    scaleFactor: 1);

app.Pump();

app.Window.MovePointer(100, 100);
app.Window.PointerDown(100, 100);
app.Window.PointerUp(100, 100);
app.Window.InputText("hello");
app.Pump();

byte[] webp = app.Window.CaptureWebp();
using var stream = File.Create("screen.webp");
app.Window.CaptureWebp(stream);

using var picture = app.Window.CapturePicture();
// 将 picture 交给测试断言、绘制或序列化逻辑。

app.Window.Resize(1024, 768);
app.Pump();
app.Dispose();
```

`Run` 会立即布局并挂载根 Widget；首帧也会进入失效队列。外部调用 `Pump()` 后才执行一次确定性的帧刷新。跨线程可通过 `BeginInvoke(Action)` 入队，下一次 `Pump()` 会在 UI 上下文中执行。

