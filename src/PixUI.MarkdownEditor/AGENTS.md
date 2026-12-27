# PixUI.MarkdownEditor — AGENTS.md

> 适用范围：`PixUI.MarkdownEditor/` 目录及其子目录。PixUI 框架通用机制（Widget 树、布局、渲染、失效队列、源生成）见上级 `AGENTS.md`，此处不重复。

用 PixUI 实现的 Markdown 所见即所得编辑器：Markdig 解析为 DOM → 块级元素自绘自命中（**不用 Widget**）→ 基于光标/选区的编辑并尽量局部更新。本文件描述设计要求、功能规格、实现机制与开发约定；行为规格以「功能规格」一节为准。

## 项目速览

- 工程 `PixUI.MarkdownEditor.csproj`：net10.0，`RootNamespace=PixUI`，但**所有代码的命名空间统一为 `PixUI.Markdown`**（file-scoped；勿写成 `PixUI.MarkdownEditor`）
- 配色：绘制色集中于公开静态类 `MarkdownPalette`（**已迁至共享库 `PixUI.MarkdownRender`**，命名空间 `PixUI.MarkdownRender`，经 csproj global using 引入；宿主仍可覆写适配暗色主题）；文字颜色/字号仍走 `Theme`；代码高亮色由共享 `MarkdownCodeHighlighter`（TextMateSharp LightPlus 主题）决定
- 依赖：项目引用 `PixUI`、`PixUI.MarkdownRender`（共享渲染库：调色板/排版/行内 walker/高亮器/表格布局/代码块外壳/预览接口）；NuGet `Markdig 1.8.0`（解析/序列化，版本须与共享库同步）；代码高亮由共享库承载（TextMateSharp 依赖在共享库侧，编辑器已不直接使用）
- 使用方：`PixUI.Demo`（示例 `Resources/Demos/Other/DemoMarkdownEditor.cs`）、`PixUI.UnitTests`（`Markdown/` 主题测试 + `MarkdownRender/` 共享库测试，见「测试」；`Properties/AssemblyInfo.cs` 声明 `InternalsVisibleTo("PixUI.UnitTests")`，测试可直接访问 internal 成员）；已列入 `PixUI.sln`

## 功能规格

### 设计要求

- 使用Markdig解析文档为Dom树;
- 根据Dom树按Block级别转换为对应的元素布局并渲染；
- 根据光标位置及输入修改相应的Dom并尽量局部重布局及渲染；
- 自定义HitTest及HitTestResult, 包括命中块及内部的元素（如命中代码块的复制按钮);
- 鼠标拖动选择时高亮选择区域，支持复制粘贴（内容为原markdown文本）;
- 渲染统一在共享库 `PixUI.MarkdownRender`（调色板/排版/行内 walker/高亮器/表格布局/代码块外壳；宿主只负责布局时序、坐标与交互）；设计与实现对照见仓库根 `doc/Markdown渲染库.md`

### 块级元素

使用块级元素封装 Markdig 原始的Node, 自定义绘制，自定义HitTest, **不要用Widget来实现** 太重量不利于大文档。命中结果 MarkdownHitTestResult 携带顶层属主 Owner（默认命中元素自身，容器元素回传嵌套命中时盖章），基类以 Left/Top 提供编辑器坐标系的绘制/命中换算助手。

- [x] MarkdownParagraphElement（标题块 HeadingBlock 同样复用，按级别放大字号并加粗渲染）
- [x] MarkdownTableBlockElement（单元格中的段落复用 MarkdownParagraphElement；列宽走共享 `MarkdownTableLayout.Compute` **content-fit**——稳定固有宽取 `IParagraph.MaxIntrinsicWidth`，固定列加浮点松弛 `FixedColumnWidthSlack`，不足时由弹性列迭代均分剩余宽度（water-filling，临界点连续）；全列可容纳时保持自然宽度，声明宽 `ColumnDefinitions.Width` 不参与布局；对齐按列 `ColumnDefinitions.Alignment`（`:---`/`:---:`/`---:`）归一化后写入段落 `TextAlign`，对齐偏移在段落排版内部生效，不改段落 `Left`；行高含 2×`CellPadding`、行堆叠不重叠；网格/表头底色走共享 `MarkdownTableRender.PaintGrid`）
- [x] MarkdownListBlockElement（列表项与嵌套子列表中的段落复用 MarkdownParagraphElement；标记/复选框绘制走共享 `MarkdownListRender`（`MarkerWidth=20`，勾选框命中矩形经 `GetTaskCheckboxRect`）；项内仅支持段落/嵌套子列表子块，含不支持子块时由工厂整体降级为占位）
- [x] MarkdownQuoteBlockElement（引用块：**底色**（`MarkdownPalette.QuoteBackground`，默认 `0xFFF5F7FA`，置 null 关闭）+ 左竖条（宽 3）+ 缩进内容区，度量/竖条/底色走共享 `MarkdownQuoteRender`；子块经块工厂组合复用——段落/标题/列表/表格/围栏代码块/分隔线/未支持占位/嵌套引用各自复用对应元素，布局/命中/容器操作按子元素委托并回盖顶层属主 Owner；嵌套引用附加缩进使竖条不贴上级文字）
- [x] MarkdownCodeBlockElement（围栏代码块：内嵌 CodeEditSession 行内编辑，提供 Copy 按钮与 mermaid 预览切换；点击左上语言标签弹出语言选择菜单，选择后同步围栏语言并重建高亮；外壳/语言标签/预览摆放走共享 `MarkdownCodeRender`：`HeaderHeight=32`/`Padding=8`、内容内下边距 `ContentBottomPadding=8`（聊天侧在块高中预留，防末行贴边框），外框 `PaintBorder` 在内容之后绘制；预览渲染器走共享 `IMarkdownCodePreviewRenderer`：构造注入，结果含 Picture/Error/Text 三态）
- [x] MarkdownThematicBreakElement（分隔线：自绘水平线，无可编辑段落，按整块选择与删除）
- [x] MarkdownUnsupportedBlockElement（未支持块占位：工厂对未知顶层块类型与含不支持子块的容器块（引用/列表/表格）的兜底，渲染「[块类型]暂未支持」警示底色占位，不再抛异常；文档内容与序列化保留）

### 当前功能行为

只读模式：`MarkdownEditor.Readonly` 为 true 时阻断一切修改文档的用户输入路径——文本输入、前进/后退删除、回车拆段、剪切/粘贴、撤销重做（`RunTrackedEdit` 统一空操作兜底）、任务复选框点击、代码块内容编辑（`IsModifyingCodeKey` 吞掉退格/删除/回车/Tab 与剪切/粘贴/撤销重做组合键，全选/复制/移动/选择键放行，仍可进入编辑态选中部分代码复制）、代码块语言菜单与表格右键菜单不弹出、工具栏命令 `CanExecute` 恒为 false；保留光标定位、拖动选择、滚动、mermaid 预览切换与全部复制能力（选区 `Ctrl+C`、代码块内选择复制、Copy 按钮）；获焦不启动 IME；`Markdown` setter 不受影响；切为只读时自动退出代码块编辑态并关闭弹出菜单。

选区支持复制/剪切/粘贴（`Ctrl+C`/`Ctrl+X`/`Ctrl+V`，macOS 为 `Cmd` 组合键）：复制将选区按原 markdown 文本写入剪贴板——整块与部分选区均按 Markdown 序列化，保留加粗/斜体/删除线/代码/链接等行内格式与标题/表格/列表/代码围栏等块级结构（格式被选区边界截断时对选中部分独立包裹）；粘贴将剪贴板文本按 markdown 解析后分档插入——解析为单个纯段落时在光标处内联合并并保留行内格式，含块级语法时在顶层段落的光标处拆分为两段并插入块序列（光标在段首或段尾时分别插在前面/后面），光标位于表格单元格或列表项内时插在所属顶层块之后、不破坏容器结构，无活动段落时按插入锚点定位；剪切为复制加删除选区；三者均记录为单个撤销事务，粘贴遇到不支持的块类型（如 HTML 块）时为空操作。

`MarkdownEditor` 组件用于验证块级 Markdown 的所见即所得编辑：普通段落及表格单元格中的段落均支持点击定位、拖动选择、文本输入/删除、加粗/斜体/删除线；段落之间支持跨块拖动选择，其他块类型按整块选择，删除时移除选中的块并合并相邻段落。在段落任意位置按回车会拆分为两个段落块，并在相同容器中将光标定位到后半段开头。在段落开头按回退键会与前一段合并（表格中仅限同一单元格）。左右键可在相邻可编辑段落边界间移动，上下键可在段落行间移动并跨越块边界进入相邻段落或表格单元格。表格第一单元格左移和最后单元格右移时，会停在表格头/尾边界，并显示贯穿表格高度的光标；在表格头/尾边界按回车会在表格外侧新建段落块，再次移动可进入相邻段落。`Ctrl+Home`/`Ctrl+End`（macOS 为 `Meta+Home`/`Meta+End`）可跳转到当前单元格段落内容的开头/结尾。独立的 `MarkdownSelectionManager` 管理当前段落、焦点和 Overlay 光标/选区。IME 候选框随光标定位：获焦及光标/选区/文本变化后，将光标矩形换算为窗口坐标传给 `Window.SetTextInputRect`，候选框与原生光标随之跟随（表格边界光标则定位到表格头/尾边缘）。工具栏由调用方按需组合：创建 `MarkdownEditorController` 注入 `MarkdownEditor`（`new MarkdownEditor(controller, ...)`），再以 `new MarkdownEditorToolbar(controller)` 创建工具栏并自行布局；工具栏最左侧为标题级别下拉按钮（正文/H1-H6），下拉选择后将当前顶层段落块转换为相应的标题块，选“正文”转回普通段落、重选相同级别无操作、表格单元格与列表项内的块不可转换，按钮标签随活动段落实时联动；按钮均为图标按钮，文本格式化（加粗、斜体、删除线）与插入（表格、代码块、任务列表、段落）两组之间以竖线分隔；点击按钮后编辑器自动恢复焦点。块级元素不继承 Widget；`MarkdownEditor` 作为输入与绘制宿主。

右键表格单元格段落会把光标定位到点击处并弹出表格上下文菜单（`MarkdownTableContextMenu`，Overlay Popup 锚定右键位置、底部放不下向上翻转、右缘超宽向左夹紧，点击菜单外或右键菜单内关闭）：在左/右侧插入列、在上方/下方插入行。插入列对每一行（含表头行）同步插入空单元格并插入列定义（复制相邻列的对齐——列宽已改内容自适应，`ColumnDefinitions.Width` 不再参与布局，不复制宽度）；插入行新建非表头行；GFM 要求表头为第一行，光标在表头行时「在上方插入行」置灰。四项操作均为单个撤销事务（`RunTrackedEdit`）：AST 手术后重建表格块元素，光标还原到原单元格段落（以 `ParagraphBlock` 引用定位）；右键非表格目标不弹菜单。

目前块工厂支持段落、标题、表格、围栏代码块、列表/任务列表、引用块和分隔线（thematic break），其余顶层块类型（如 HTML 块）回退为 `MarkdownUnsupportedBlockElement` 占位渲染「[块类型]暂未支持」（不抛异常，文档内容与序列化保留）；含不支持子块的列表/表格同样整块降级为占位，引用内的不支持子块则在引用内渲染占位；表格单元格与列表项中的段落均复用 `MarkdownParagraphElement`，标题块（`HeadingBlock`）也复用段落元素并按级别放大字号加粗渲染。围栏代码块内嵌自包含的 `CodeEditSession` 进行编辑（行模型、虚拟滚动、自带独立撤销栈，不依赖 `PixUI.CodeEditor`），编辑内容会同步回 Markdig 文档；语法高亮由 TextMateSharp 提供（目前配置了 C#、JSON、JavaScript/TypeScript、Python、HTML、CSS 和 YAML）。代码块提供复制按钮；点击左上语言标签（未指定语言时显示 `text` 占位，带下拉箭头提示）弹出语言选择菜单（text/csharp/json/javascript/typescript/python/html/css/yaml/shell/mermaid），选择后写回围栏 Info 并重建语法高亮与语言标签，离开 mermaid 预览态时回退代码视图；再次点击语言标签或点击空白处关闭菜单；`mermaid` 代码块还提供预览切换，可通过 `IMarkdownCodePreviewRenderer` 注入独立渲染器。未提供渲染器或渲染失败时会显示错误说明。列表项支持所见即所得编辑：点击定位光标、拖动选择、文本输入/删除与跨块选择均可用；在列表项中按回车会拆分为新的列表项（任务列表项复制勾选框状态），Shift+回车则在同一列表项内追加第二个段落；在列表项开头按回退键与前一个列表项合并（空项直接删除；嵌套子列表的首项并入父项；列表仅剩一个空项时删除整个列表，光标移至前一顶层块最后一个可编辑段落末尾；其余情况下顶层列表首项按回退无效果）。任务列表项的勾选框支持点击切换完成状态（点击勾选框或列表项首行左侧的标记区域即可），状态即时写回 Markdown 文档；有序列表按项顺序显示编号。列表项内仅支持段落与嵌套子列表，含其他子块时由工厂整体降级为占位。引用块子块经工厂组合复用：段落/标题/列表/表格/围栏代码块/分隔线/嵌套引用均可在引用内渲染并编辑（列表项拆并与勾选框、代码块行内编辑与语言切换、表格单元格编辑、引用内表格的行/列右键菜单与边界光标插入段落、引用内标题转换、嵌套原子块经跨块选区单独选中删除均可用），不支持的子块在引用内渲染占位：引用内按回车在同一引用中拆出新段落或拆出列表项，段首回退与容器内前一 paragraph 合并或合并列表项，前一批量子级为列表/嵌套引用时把段落抽出并入其末段（清空的容器级联移除；不跨表格合并，表格单元格内段落暂不支持抽出；无可合并前驱时无效果），引用内跨容器的选区删除复用同一合并循环（列表项按序抽出并入锚点段落），尾部空列表项退出保持在引用内，Ctrl+Home/End 跳到引用容器首/尾段落，点击左侧竖条与空白区按整块选择；空的非任务列表项不参与序列化（顶层与引用内一致的既有行为）。悬停时光标外观随命中目标变化：命中任务列表勾选框或代码块 Copy/Preview/语言标签时显示手形，文本区域及其余空白处保持 IBeam，移出编辑器后恢复箭头光标。

Undo/Redo 参考 `PixUI.CodeEditor` 的 UndoStack 机制：每次编辑事务（文本输入、前进/后退删除、段落拆分/合并、块插入、格式切换、任务列表勾选、跨块删除）记录一个复合快照操作（顶层块结构、容器子块、段落 runs、光标），`Ctrl+Z`/`Ctrl+Y`（macOS 为 `Cmd+Z`/`Cmd+Y`）触发撤销/重做，重做另支持 `Ctrl/Cmd+Shift+Z`；代码块内的文字编辑由 `CodeEditSession` 自带的撤销栈处理，不纳入外层历史；设置 `Markdown` 属性整体替换文档会清空撤销历史。

内容超出视口时编辑器自带**垂直视口滚动**（块 `Top` 保持内容坐标不变）：`OnScroll` 按三级链式消费——指针位于编辑器内且命中代码块编辑区时先由代码块内部滚动 → 本编辑器视口滚动（夹紧到 `[0, 内容总高 - 视口高]`）→ 余量转发外层 `IScrollable`；光标跟随滚动：活动光标（段落光标/表格边界光标）离开视口时 `EnsureCaretVisible` 最小滚动使其可见（新建段落尚未布局时跳过，待 `OnLayout` 完成后跟随；代码块内光标由会话自身滚动处理）；`SetMarkdown` 整体换文档时偏移归零；滚动条为 `ShowScrollBar.Hover` + `ScrollDirection.Vertical`，复用 `ScrollBarDecorator<MarkdownEditor>`，悬停且内容可滚动时显示、离开隐藏、内容变短时移除、卸载时强制移除；拖动外层滚动条时指针已离开编辑器（`_lastPointer` 已清空），只滚编辑器视口，不被代码块内部滚动截胡。

### 使用示例

```csharp
using PixUI.Markdown;

var controller = new MarkdownEditorController();
var editor = new MarkdownEditor(controller, "编辑 **格式化段落**，然后在末尾按回车。");
var toolbar = new MarkdownEditorToolbar(controller);
```

## 目录结构

```
PixUI.MarkdownEditor/
├── MarkdownEditor.cs               # 编辑宿主 Widget（partial 主体）：字段/构造/布局绘制/块查询与属主缓存
├── MarkdownEditor.Input.cs         # partial：指针/悬停/焦点/键盘事件分发（剪贴板键、撤销重做键）
├── MarkdownEditor.Editing.cs       # partial：段落拆分合并、跨块删除、公共命令（Toggle*/Insert*/SetHeading）
├── MarkdownEditor.Clipboard.cs     # partial：复制/剪切/粘贴分档与插入定位
├── MarkdownEditor.Document.cs      # partial：SetMarkdown/序列化/块元素增量同步/代码块回调装配
├── MarkdownEditor.Undo.cs          # partial：RunTrackedEdit 作用域与 ApplyMarkdownEdit/光标快照
├── MarkdownEditorController.cs     # WidgetController<MarkdownEditor>：调用方注入编辑器，惰性聚合命令集
├── MarkdownEditorDecorator.cs      # FlowDecorator 覆盖层：绘制光标/选区，OnMounted 时挂到 Window.Overlay
├── MarkdownSelectionManager.cs     # 活动段落/焦点/段内选区/跨块选区/表格边界光标；IME 矩形换算
├── MarkdownClipboard.cs            # 剪贴板异步包装：await 后回 UI 线程重校验，失败仅记调试日志
├── Blocks/
│   ├── MarkdownBlockElement.cs     # 块元素抽象基类 + MarkdownHitTestResult + MarkdownBlockElementFactory
│   ├── MarkdownParagraphElement.cs # 段落/标题元素：TextRun 模型（与共享 MarkdownSpan 同构，BuildSpans 桥接排版）、格式切换、选区/光标、拆分合并
│   ├── MarkdownTableBlockElement.cs# 表格：行/单元格布局（共享 Compute content-fit），单元格段落复用段落元素
│   ├── MarkdownListBlockElement.cs # 列表/任务列表：嵌套布局、勾选框命中、列表项拆分合并
│   ├── MarkdownCodeBlockElement.cs # 围栏代码块：语言标签、Copy/Preview 按钮、编辑区托管（外壳走共享 MarkdownCodeRender）
│   └── CodeEditSession.cs          # 代码块内嵌编辑会话：行模型、独立撤销栈、滚动、写回 Markdig
├── Commands/                       # 命令模式：MarkdownCommand 基类 + 8 个命令 + MarkdownCommandSet
├── Toolbar/                        # 可选工具栏：ToolbarItemWidget 基类/按钮/分隔线/标题级别下拉
└── Undo/                           # 外层撤销：MarkdownUndoStack/MarkdownEditRecorder/MarkdownEditOperation
```

## 核心机制

### 1. 块级元素体系（非 Widget）

- 设计要求（见「功能规格」）：块级元素封装 Markdig `Block`，自绘 + 自命中，**不继承 Widget**（大文档性能）
- `MarkdownEditor.VisitChildren` 为空实现；块由 `_blocks`（`List<MarkdownBlockElement>`）手工管理，与 `_document`（Markdig `MarkdownDocument`）的顶层块按引用一一对应
- 基类 `MarkdownBlockElement`：`Block/Width/Height/Top` + 抽象 `Layout/Paint/HitTest/Dispose`；虚方法为容器协作钩子——`GetEditableParagraphs`、`PaintOverlay`、`InsertParagraphAfter/InsertParagraphInContainer`、`MergeParagraphIntoPrevious`、`IsTrailingEmptyItem`、`RemoveTrailingEmptyItem`、`GetParagraphsInContainer`（新增钩子必须保留基类默认实现）
- 工厂 `MarkdownBlockElementFactory.Create`：`ParagraphBlock`/`HeadingBlock` → `MarkdownParagraphElement`（标题带 `headingLevel` 参数复用段落渲染）、`FencedCodeBlock` → 代码、`Table` → 表格、`ListBlock` → 列表、`QuoteBlock` → 引用（`IsSupported` 递归校验子树全为段落/标题/嵌套引用，否则整块降级为占位）；未知顶层块类型回退 `MarkdownUnsupportedBlockElement` 占位（不抛异常；列表项内容校验仍抛 `NotSupportedException`，粘贴空操作依赖它）
- `MarkdownHitTestResult`（struct）：块 + 块内局部坐标 + `Target`（段落元素 / `MarkdownTaskCheckboxTarget` / `MarkdownCodeBlockAction`）；`HoverCursor` 按 Target 映射（勾选框与 Copy/Preview 按钮 → 手形，其余 → null，编辑器默认 IBeam）
- `MarkdownEditor.HitTestBlock(x, y)`：逆序遍历块，`block.HitTest(x, y - block.Top)`
- `FindTopLevelBlock` 走段落→顶层块属主缓存（`_paragraphOwners`；顶层块增删/重建时整体失效，未命中回退线性查找并回填，容器内新建段落无需失效）

### 2. 文档同步与序列化

- `Markdown` 属性：get = `SerializeDocument()`，set = 整体替换（**清空撤销历史**）
- `SetMarkdown`：Markdig 解析（pipeline：`UseEmphasisExtras(EmphasisExtraOptions.Strikethrough)` + `UsePipeTables` + `UseTaskLists`；强调扩展仅开删除线，`^sup^`/`{{mark}}`/`++ins++` 保持字面文本以避免编辑往返丢格式）→ 建块元素（空文档补一个空段落）→ 建失败回滚 Dispose → 重置选区与插入锚点
- 序列化一律用 `NormalizeRenderer`（规范化输出）：`SerializeDocument`（全文）/ `SerializeBlock`（单块，复制用）/ `SerializeInline`（行内容器）
- 增量同步：`SyncBlockElements`（按 Block 引用增删元素）、`RecreateBlockElementAt`（重建单个元素，undo/redo 用）；代码块元素创建后经 `InitializeCodeBlock` 注入变更回调与预览渲染器

### 3. 布局、绘制与 Overlay 光标

- `OnLayout`：块纵向堆叠（间距 `ParagraphSpacing = 8`），`block.Top = y`（内容坐标）→ `block.Layout(maxSize.Width)`；记录夹断前内容总高 `_contentHeight`（`internal ContentHeight` 供测试），自身高度取 `min(maxSize.Height, 内容总高)`；随后夹紧滚动偏移（内容变短时收回）并执行光标跟随 `EnsureCaretVisible`、刷新 IME 矩形；`MarkdownParagraphElement.Layout` 在宽度未变且内容未变时复用既有 `IParagraph`（击键仅重排被编辑段本身）
- `OnPaint`：逐块 `Translate(0, block.Top - ScrollOffsetY)` + `block.Paint`，完全滚出视口的块跳过（剔除同样按视口坐标）；文本绘制统一走 `ParagraphBuilder`/`IParagraph`（与 PixUI.AIChatBox 共用共享库 `MarkdownTypography` 排版、同源），样式取自 `Theme`（`Theme.FontSize`/`Theme.TextColor` 等）
- 光标/选区/表格边界光标画在 **Overlay**：`MarkdownEditorDecorator : FlowDecorator<MarkdownEditor>` 在 `OnMounted` 挂到 `Window.Overlay`、`OnUnmounted` 移除，`PaintCore` 先按视口坐标裁剪到 `Target.LayoutBounds` 再平移 `-ScrollOffsetY` 转内容坐标绘制（光标/选区/跨块选择/表格边界光标单点跟随滚动）；`RepaintSelectionOverlay()` = `EnsureCaretVisible` + decorator.Repaint + `UpdateTextInputRect()`
- IME：`UpdateTextInputRect`/`TryBuildWindowRect` 将内容坐标显式减去 `ScrollOffsetY` 后经 `LocalToWindow` 换算交 `Window.SetTextInputRect`——`LocalToWindow` 只处理**父级**滚动偏移、不含自身 `IScrollable` 偏移，必须手动扣除（活动代码块会话优先；表格边界光标定位到表头/尾边缘）
- **坐标系统一约定**：所有 `MarkdownParagraphElement` 的 `Left/Top`（含表格单元格、列表项内段落）统一为**编辑器坐标系（内容坐标，不随滚动变化）**，由属主块 Layout 写入（含块偏移）；视口坐标 ↔ 内容坐标只在少数出入口换算——`HitTestBlock`（入口 `+ScrollOffsetY`）、指针分发中按内容坐标比较的调用（`BeginBlockSelection`/`UpdateSelectionOnBlock`/代码选区拖动 `+ScrollOffsetY`）、`OnPaint`/装饰器/IME（`-ScrollOffsetY`）；子类绘制/命中子段落一律经基类 `PaintParagraph`/`PaintParagraphOverlay`/`HitTestParagraph` 换算（内部完成 块坐标系平移 → 段落坐标 的 "- Top"），**禁止在子类内散落手写偏移运算**

### 4. 输入事件流

- 宿主实现 `IMouseRegion`（`MouseRegion(opaque: false)` + `GetHoverCursor` 回调）、`IFocusable`（`FocusNode`）、`IScrollable`（`ShowScrollBar.Hover` + `ScrollDirection.Vertical`；`OnScroll` 消费链 = 指针位于编辑器内且命中代码块编辑区时的代码块内部滚动 → 本编辑器视口滚动 → 余量链式转发外层 `IScrollable`，滚轮后框架 `AfterScrollDone` 自动重做命中刷新 hover）
- PointerDown 分发顺序：代码块按钮（Copy/Preview）→ 任务勾选框 → 代码编辑区（`TryBeginEdit`，置 `_activeCodeBlock`）→ 段落（`SelectionManager.BeginSelection`）→ 其余块整块选择（`BeginBlockSelection`）；PointerMove 按命中目标更新选区或代码选区拖动，PointerUp 结束
- KeyDown 处理顺序：活动代码块（`HandleEditKeyDown`，Escape 退出代码块）→ 剪贴板键（Ctrl/Cmd+C/X/V）→ 撤销重做（Ctrl/Cmd+Z/Y，Ctrl/Cmd+Shift+Z 重做）→ 编辑键（Back/Delete/方向键/Home/End/Enter；Shift+Enter 先在容器内插段、失败再走普通插段）
- 获焦时若无活动段落则自动选中第一个可编辑段落，并 `StartTextInput`/`StopTextInput` 跟随焦点
- 平台修饰键统一模式：`UIApplication.Current.IsMacOS() ? Keys.Meta : Keys.Control`（见 `TryHandleClipboardKeys`/`TryHandleUndoRedo`），新增快捷键沿用
- 滚动：指针位于编辑器内且命中代码编辑区时先由 `CodeEditSession.ScrollBy` 消费，剩余量转发外层 `IScrollable`（`FindOuterScrollable`）；`ScrollBarDecorator` 拖动滚动条时编辑器 hover 已离开、`_lastPointer` 已清空，只滚编辑器视口，不被代码块截胡

### 5. 选区管理（MarkdownSelectionManager）

- 状态：`ActiveParagraph`（段内选区 `SelectionStart/End`）、`HasFocus`、跨块选区 `MarkdownCrossBlockSelection`（块索引区间 + 各段落 range）、表格边界光标（`_activeTableBoundary` + `IsTableTailBoundary`）、垂直移动的 preferred X
- 选区高亮清除按 `_selectionVisuals` 跟踪列表（当前实际持有段内选区的段落）执行，不再遍历全文段落；`GetCrossBlockTopLevelRange` 供撤销作用域取跨块区间
- 移动：`MoveCaret`（字素感知）、`MoveCaretVertical`（跨块，配合 `FindVerticalAdjacentEditableParagraph` 按纵/横距离选候选）、`MoveCaretToLineEdge` / `MoveCaretToCellEdge`（Ctrl/Cmd+Home/End）
- 删除：`DeleteSelection` / `DeleteBackward` / `DeleteForward`；跨块选区走 `Editor.DeleteCrossBlockSelection`（移除选中块并合并相邻段落）
- 复制：`GetSelectedMarkdown` —— 整块与部分选区都按 Markdown 序列化，格式被选区边界截断时对选中部分独立包裹
- `ActiveParagraphChanged` 事件供工具栏标题下拉联动按钮标签

### 6. 段落元素（MarkdownParagraphElement）

- 文本模型：`List<TextRun>`（`TextRun(text, format, linkUrl, linkTitle)`）+ `[Flags] InlineFormat`（None/Bold/Italic/Strike/Code）；`Text` 属性由各 run 拼接
- 双向映射：`ReadInline`（Markdig Inline → runs；`HtmlEntityInline` 按转译文本读取，如 `&amp;` → `&`；未知 inline 仍抛 `NotSupportedException`）、`BuildInlineTree`/`RebuildInlineTree`（runs → Inline 树写回 `ParagraphBlock`）；`WrapInline` 处理边界截断格式的独立包裹
- `Text` 属性与字素起点表内部缓存（`InvalidateTextCache` 随 runs 变更失效），避免逐字符操作重复拼接/全文扫描
- 编辑：`InsertText` / `ReplaceText` / `DeleteTextRange` / `SplitAtCaretInto`（光标拆分）/ `AppendParagraph`（合并）；`ToggleFormat` 切换加粗/斜体/删除线
- 命中/光标：`GetPositionAt(x, y)` 基于 `IParagraph` 布局行；字素边界用 `TextElementEnumerator`（`PreviousTextElementStart`/`NextTextElementStart`/`ClampToTextElement`）
- 标题复用：构造传 `headingLevel`，排版走共享 `MarkdownTypography.BuildParagraph`（字号按级别为乘法系 `HeadingFontScale` ×2.0/×1.6/×1.35/×1.2/×1.1/×1.0 + 加粗；`BuildSpans()` 将 `TextRun` 桥接为共享 `MarkdownSpan`）；表格单元格与列表项中的段落是同一类型的实例

### 7. 代码块（CodeEditSession + 高亮 + mermaid 预览）

- `MarkdownCodeBlockElement`：头部（语言标签 + Copy 按钮 + mermaid 时的 Preview 切换）+ 编辑区；编辑区高度**随代码行数自适应**：`Header + CodeEditSession.ContentHeight(clamp(行数, 1, Controller.CodeBlockMaxVisibleLines))`，最少 1 行、默认上限 15 行（可配置），超出上限的行由会话内部滚动
- `CodeEditSession`（**自包含**实现，不依赖 PixUI.CodeEditor）：`List<string>` 行模型、行段落缓存（`CachedLine`，`InvalidateCacheFrom` 失效）、虚拟滚动（首/末可见行）、字素感知移动（`StringInfo.ParseCombiningCharacters`）、**独立撤销栈**（`UndoSnapshot`，上限 200 步，连续输入按 `_undoGroupOpen` 合并）；`WriteBackToBlock` 以 `StringLineGroup` 写回 `FencedCodeBlock.Lines` 并触发回调 → 编辑器 `Relayout + Repaint`
- **代码块内编辑不进外层撤销历史**（不经 `RunTrackedEdit`），由会话自带撤销栈处理
- 共享 `MarkdownCodeHighlighter`（旧编辑器 `CodeHighlighter` 迁至 `PixUI.MarkdownRender`，语法/颜色/规则栈缓存两侧 static 共享）：TextMateSharp 逐行增量词法（`TokenizeRange` 续接 `RuleStack`，行级 token 缓存，100ms 超时防长行阻塞）；语言映射 csharp/cs/c#/json/javascript/js/typescript/ts/python/py/html/css/yaml/yml，其余语言无高亮
- 语言切换：点击左上语言标签弹出 `CodeLanguageMenu`（Overlay Popup，锚定标签下方定位、底部放不下向上翻转、右缘超宽向左夹紧，高亮当前语言，再次点击标签或空白处关闭）；选择后 `MarkdownCodeBlockElement.SetLanguage` 写回 `FencedCodeBlock.Info` 并调 `CodeEditSession.SetLanguage`（重建高亮器 + 失效行段落缓存），与代码内容编辑相同不进外层撤销历史
- mermaid 预览：共享 `IMarkdownCodePreviewRenderer`（结果 `MarkdownCodePreviewResult` 含 Picture/Error/Text 三态，Text 承载聊天侧 ascii 回退）由 `MarkdownEditor` 构造函数注入（可空）；`RenderPreviewIfNeeded` 按 source + 宽度缓存 `IPicture`；未注入渲染器或渲染失败时显示错误文本

### 8. 命令与工具栏

- `MarkdownCommand`（`Id`/`CanExecute`/`Execute`）→ 8 个命令（ToggleBold/Italic/Strikethrough、InsertTable/CodeBlock/TaskList/Paragraph、SetHeading）；`MarkdownCommandSet` 聚合并提供 `Find(id)`；命令只调编辑器公共方法（如 `Editor.SetHeading(level)`），带参命令经 `Select(level)` 入口（见 `SetHeadingCommand`）
- `MarkdownEditorController : WidgetController<MarkdownEditor>`：由调用方创建并注入（编辑器构造函数里 `AttachWidget`），`Commands` 惰性创建；配置项 `CodeBlockMaxVisibleLines`（默认 `DefaultMaxVisibleLines=15`，setter 夹紧 ≥1，已挂接编辑器时变化立即 Relayout+Repaint）
- `MarkdownEditorToolbar : MultiChildWidget<ToolbarItemWidget>`：标题级别下拉 + 格式按钮组 + 分隔线 + 插入按钮组；`ToolbarItemWidget.FocusNode => controller.Editor.FocusNode`（**共享编辑器焦点节点**，点击工具栏后焦点自动回编辑区）
- 工具栏是否创建、如何布局完全由调用方决定（参考 `DemoMarkdownEditor`）

### 9. 撤销/重做（Undo/）

- 机制参考 PixUI.CodeEditor 的 UndoStack：双栈 `MarkdownUndoStack`（深度上限 `MaxUndoDepth = 200`，超限丢最旧）+ `AcceptChanges` 开关（应用 undo/redo 期间置 false 防重入记录）
- 所有文档编辑走 `MarkdownEditor.RunTrackedEdit(Func<bool>[, scopeTopLevelBlocks])`：`MarkdownEditRecorder.Capture`（编辑前快照：顶层块引用全列表 + **作用域内**的容器子块/表格列定义/段 runs/任务勾选 + 光标）→ 执行编辑 → `Commit`（diff 生成 `MarkdownEditOperation` 压栈；**无变化不记录**）
- 快照作用域：默认 = 跨块选区的顶层块区间，或活动段落顶层块 ±1 邻块（覆盖退格并段）；Commit 时 after 自动并上活动段落当前顶层块；**会修改多个/非相邻顶层块的入口必须显式传 scope**（如任务勾选传命中列表块），否则撤销还原不完整
- `MarkdownEditOperation` 复合快照：顶层块前后序列（null = 未变）、容器子块变化、表格列定义变化（`ColumnDefinitions` 不属于 `ContainerBlock` 子块，需单独快照/还原，插入列会同步增删）、runs 变化、任务勾选变化、光标前后快照；`Undo`/`Redo` → `Editor.ApplyMarkdownEdit(toBefore)`
- **快照不得持有块元素引用**（undo 期间元素可能经 `RecreateBlockElementAt` 重建）：runs/任务变化以 Markdig `Block` 引用定位，光标用 `MarkdownCaretSnapshot`（顶层块 + 块内段落序号，还原时夹紧到文本长度）
- `ApplyMarkdownEdit` 顺序：还原容器子块 → 还原表格列定义 → 还原顶层（`ReplaceTopLevelBlocks` + `SyncBlockElements`）→ 重建受影响的容器属主元素 → 还原 runs/勾选 → 还原光标 → `UpdateInsertAnchorBlock` → Relayout/Repaint/overlay
- `SetMarkdown` / 整体替换文档清空历史

### 10. 剪贴板与粘贴分档

- 复制/剪切：`GetSelectedMarkdown` → `MarkdownClipboard.WriteText`；剪切 = 复制 + `RunTrackedEdit(DeleteSelection)`
- 剪贴板读写一律走 `MarkdownClipboard`（禁止 `async void` 直写）：`ReadTextThen` 在 await 后经 `UIApplication.Current.BeginInvoke` 回 UI 线程并重跑 `isValid`（编辑器 `IsMounted` / 会话 `!_disposed && IsActive`）再回调，异常仅写调试日志
- 粘贴 `PasteText` 分档：解析为单个纯段落且无表格边界/跨块选区 → `InsertParsedInlines` 光标处内联合并（保留行内格式）；否则 `PasteBlocksAsTopLevel`（遇 `NotSupportedException` 清理已建元素并返回 false → 空操作）
- 插入位置 `ComputePasteInsertIndex`：表格边界 → 表前/表后；单元格/列表项内 → 所属顶层块之后（不破坏容器结构）；顶层段落 → 段首插前/段尾插后/否则光标处拆成两段插入；无活动段落 → `_insertAnchorBlock` 锚点
- 粘贴后 `FocusPastedResult`：末元素是段落则聚焦并移到段尾

## 测试

- 位置：`PixUI.UnitTests/Markdown/`（NUnit）：核心 `MarkdownEditorTest.cs` + `Toolbar`/`Heading`/`CodeBlock`/`Clipboard`/`List`/`Table`/`Quote`/`UndoRedo`/`TextInputRect`/`Scroll` 十个主题文件，另有 `MarkdownTest`（解析/序列化）与 `MermaidTest`；共享库测试在 `MarkdownRender/`（`TableLayoutTest`/`InlineWalkerTest`），聊天侧流式探针在 `AIChatBox/ChatBoxStreamingProbeTest`；新增测试按主题归入对应文件
- 模式：`HeadlessApplication.Run(() => editor, width, height)` 建无头窗口 → `app.Pump()` 驱动帧 → `app.Window.PointerDown/MovePointer/KeyDown/InputText` 模拟输入 → 断言 `editor.Markdown`/`Blocks`/`SelectionManager` → `app.Window.CapturePicture()` 渲染冒烟 → `app.Window.LastTextInputRect` 验证 IME 矩形
- 快捷键修饰键一律用 `MarkdownTestKeys.Modify`（macOS=Meta、其余=Control，与编辑器 `IsMacOS()` 判定一致）：硬编码 `Keys.Control` 会导致编辑器在 macOS 上忽略剪贴板/撤销重做/全选快捷键
- `SetUp` 中 `Render.Init(new SkiaRender())`（Backend 为空时）；每个用例 `finally { app.Dispose(); }`
- 运行（**只跑相关测试验证**，不要全量跑）：IDE `test_run_start --paths`（改过的测试文件必须加进，否则可能跑旧构建）或 `--fullyQualifiedNames` 指定 → `test_run_state --sessionId` 取结果（`summary.allPassed`，失败用例含异常堆栈）；命令行兜底 `dotnet test PixUI.UnitTests\PixUI.UnitTests.csproj --filter "FullyQualifiedName~PixUI.UnitTests.Markdown.MarkdownEditor"`
- 不要全量跑套件/全解决方案构建：全量套件有与改动无关的既有失败（`FontTest` 硬编码他人机器路径、`PathTest`/`JsonTest` 缺资源文件）；整解决方案构建 `PixUI.Demo.Mac`（缺 libskia.dylib）/`PixUI.Demo.Wasm`（源生成器异常）必然失败
- 测试宿主依赖输出目录的原生 `tree-sitter.dll`/`tree-sitter-csharp.dll`（`PixUI.UnitTests.csproj` 未像 `PixUI.Demo.Win.csproj` 那样自动复制），缺失会直接崩溃；临时办法：从 `PixUI.CodeEditor.TreeSitter\libs\win-x64\` 复制到 `PixUI.UnitTests\bin\Debug\net11.0\`
- 重构后测试数与预期不符：先查 csproj 是否残留 `<Compile Remove="...">` 把测试文件排除出编译，再 `--no-incremental` 强制重编

## 构建

- 只构建受影响的项目（如 `dotnet build PixUI.MarkdownEditor\PixUI.MarkdownEditor.csproj`），**不要构建整个解决方案**（`Demo.Mac`/`Demo.Wasm` 必失败，见「测试」节）
- IDE `build_solution_start`（构建整个解决方案，返回 `sessionId`）→ `build_solution_state --sessionId` 查状态与 `problems`；失败时先甄别是否 Demo.Mac/Wasm 既有问题

## 开发约定与易错点

1. **不要用 Widget 实现块级元素**（设计要求，见「功能规格」）；新增块类型：建 `MarkdownBlockElement` 子类 → 注册工厂 → 实现 `GetEditableParagraphs` 等钩子
2. 修改文档的编辑操作**必须**包在 `RunTrackedEdit` 里才会进撤销栈；`ApplyMarkdownEdit` 内部已用 `AcceptChanges = false` 防重入，外层不要再包；入口若会修改多个/非相邻顶层块，**必须**显式传 `scopeTopLevelBlocks`（撤销快照按作用域捕获）
3. 撤销快照/差异 diff 一律以 Markdig `Block` 引用为键，**不要持有 `Markdown*Element` 引用**（元素会被重建）
4. 失效粒度：内容/结构变化 → `InvalidateTextAndOverlay()`（Relayout + Repaint + overlay）；仅光标/选区/焦点变化 → `RepaintSelectionOverlay()`；不要用全量重布局代替局部重绘
5. 段落 `Left/Top` 统一为编辑器坐标系（见上文坐标系约定）；容器块绘制/命中子段落只经基类 helper，勿手写 `- Top`
6. `IParagraph` 均需 Dispose（`BuildLabel`/`BuildTextParagraph`/行缓存/预览图片）；新增绘制缓存时同步处理失效与释放
7. 顶层不支持的块类型由工厂回退为 `MarkdownUnsupportedBlockElement` 占位渲染（不抛异常）；粘贴路径显式识别占位元素并整体空操作，列表项内容校验（`MarkdownListBlockElement`）仍对不支持的子块抛 `NotSupportedException`，不要吞掉
8. 「功能规格」一节为行为规格，改行为后同步更新该节
9. 本目录文件命名空间一律 `PixUI.Markdown`，新文件用 file-scoped namespace，与现有文件保持一致
10. 渲染归一：调色板/排版/行内 walker/高亮器/表格布局/代码块外壳与度量都在共享库 `PixUI.MarkdownRender`（csproj global using 引入，命名空间 `PixUI.MarkdownRender`），本目录不要再造本地副本；共享库公开 API 暴露 Markdig 类型（`TableColumnAlign` 等），Markdig 版本须两侧与共享库同步（现 1.8.0）
