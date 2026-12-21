# AGENT Instructions

引用的 `Mermaider` 项目原本用于解析 mermaid 语法并生成 svg, 我要改写其渲染输出为`IPickture`（等效于SkiaSharp的SKPicture）, 本目录内的 `PixMermaidRenderer.RenderPicture()` 根据mermaid图形类型将其直接渲染为IPicture。

在当前 `Rendering` 目录内我已实现了 FlowChart/StateChart通用的 `PixRenderer`, 以及用于 SequenceDiagram 的 `PixSequenceRenderer`。以上实现过程参考 项目`Mermaider/Rendering`目录内的 `XXXRenderer`，具体文件对应关系示例参考 **代码文件对应关系示例**

> 渲染为IPicture参考已实现的 `PixRenderer` or `PixSequenceRenderer`, 其中`ICanvas` 的绘制命令基本与SkiaSharp一致。

## 代码文件对应关系示例

| 本目录内待改造的 |  Mermaider项目内的 |
|---------------| ------------------|
|PixUI.AIChatBox/Mermaid/PixMermaidRenderer.cs |ext/mermaider/src/Mermaider/Rendering/MermaidRenderPipeline.cs|
|PixUI.AIChatBox/Mermaid/Rendering/PixSequenceRenderer.cs|ext/mermaider/src/Mermaider/Rendering/SequenceSvgRenderer.cs|

## 任务列表
- [x] PixRenderer
- [x] PixSequenceRenderer
- [x] PixClassRenderer
- [x] PixMindmapRenderer
- [x] PixTreeViewRenderer
- [x] PixPieRenderer
- [x] PixXyChartRenderer

## 限制说明
* 仅关注 `PixUI.AIChatBox/Mermaid` 及 `Mermaider` 目录内的文件。
* 仅允许修改 `PixUI.AIChatBox/Mermaid/` 目录下的文件。
