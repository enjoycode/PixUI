using PixUI;
using PixUI.Demo;
using PixUI.Drawing.Skia;
using PixUI.Platform.Win;

Render.Init(new SkiaRender());
WinApplication.Run(static () => new Playground());