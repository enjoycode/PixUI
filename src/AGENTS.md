# AGENTS.md

本文档汇总 PixUI 框架核心机制（基于源码学习整理，2026-12），供每次会话直接加载，避免重复探索源码。
覆盖两个主题：**1) Widget Tree 构建流程；2) 布局与渲染流程（含状态变更后的增量重布局/重绘）**。

## 项目结构（solution 根 = 本目录）

| 工程 | 说明 |
|---|---|
| `PixUI/` | **主工程（框架核心）**，net10.0，依赖 `PixUI.Drawing`（ICanvas 抽象）与 `PixUI.SourceGenerator`（analyzer）。命名空间统一为 `PixUI` |
| `PixUI.Widgets/` | **次要工程（组件库）**：Button、DataGrid、Form、Input（含 Calendar/ColorPicker）、Menu、Overlay（Dialog/Notification/ListPopup）、TabView、TreeView、Layout/Collapse |
| `PixUI.Drawing/`、`PixUI.Drawing.Skia/` | 画布抽象 `ICanvas` 与 Skia 实现；运行前必须 `Render.Init(new SkiaRender())` |
| `PixUI.SourceGenerator/` | `[BindableWidget]` / `[BindableProperty]` / `[StylableWidget]` 源生成器 |
| `PixUI.Platform.Win/Mac/Wasm/Blazor/Wxmp/` | 各平台 `UIApplication` / `UIWindow` / 消息循环实现 |
| `PixUI.Demo*/`、`PixUI.UnitTests/` | 示例与测试 |

主工程内部目录：`Widgets/`（Widget 体系与内置控件）、`Platform/`（UIApplication、UIWindow、InvalidQueue、DirtyArea、NativeWindow）、`State/`（State/State<T>/RxValue/RxComputed/BindableProperty/StylePropertyStore）、`Input/`（HitTestResult、MouseRegion、FocusManager、IScrollable、ScrollController）、`Animation/`、`Style/`（Theme、Style）、`Route/`（Navigator、RouteView）。

---

# 一、Widget Tree 构建流程

## 1.1 核心类型（PixUI/Widgets/）

- **`Widget`**（抽象基类，分三个 partial 文件：`Widget.cs`、`Widget.Flags.cs`、`Widget.ChildrenVisitor.cs`）
  - 树成员：`Parent`（**赋值即自动挂载/卸载**）、`Root`（沿 Parent 上溯的 `IRootWidget`，null=未挂载）、`IsMounted`、`Overlay`（= Root.Window.Overlay）
  - 布局成员：`AvailableSize`（上级允许的最大尺寸）、`LayoutLocation`→`X/Y`、`LayoutSize`→`W/H`（均相对上级）、`AutoSize`（宽或高未显式指定）、`IsLayoutTight`（true=收缩包裹子级；SingleChildWidget 默认 true，Container 构造里设为 false 以充满可用空间）、`HasLayout`（一次性布局优化标记，TODO 未完善）
  - 失效入口：`Repaint(IDirtyArea?)` / `Relayout()`（见第三章）
- **`SingleChildWidget`**：`Child` 属性（setter 自动解除旧子级 Parent 并挂新子级）；默认 `OnLayout` 处理 padding + tight/fill 语义；`OnChildSizeChanged` 支持增量更新
- **`MultiChildWidget<T>`**：`Children` = `WidgetList<T>`（`PixUI/Widgets/WidgetList.cs`）
- **`WidgetList<T>`**：`InsertItem/RemoveItem/SetItem/ClearItems` 全部自动维护 `item.Parent`（插入时校验 item 无上级，否则抛异常）；`MoveItems/MoveItem` 只换顺序**不**变更挂载状态
- **`View`**：`SingleChildWidget` + 可选 `FillColor`，页面/自定义视图的常用基类
- **`Root`**（`PixUI/Widgets/Root.cs`）：每个窗口的根节点，`IRootWidget`，由 `UIWindow` 构造；`OnLayout` 固定为窗口宽高并布局 Child；`OnChildSizeChanged` 空实现（不再向上传播）；`OnPaint` 先 `canvas.Clear(Window.BackgroundColor)`
- **`Overlay`**（`PixUI/Widgets/Overlay/Overlay.cs`）：弹层根节点，也是 `IRootWidget`，构造即 `IsMounted = true`；`Show(entry)/Remove(entry)` 管理弹层子级；`OnPaint` 逐 entry 绘制；`HitTest` 倒序（后显示者优先）

## 1.2 建树的唯一入口：`Parent` 赋值

`Widget.Parent` setter（Widget.cs 开头）规则：
- `IRootWidget` 不允许有 Parent；一个 Widget 同时只能有一个 Parent（否则抛 `Widget already has parent`）
- 置 null → `Unmount()`；赋新值且 `parent.IsMounted` → `Mount()`（**父已挂载则子树立即递归挂载**，因此构建顺序无所谓：先建父后建子、或挂载后动态加子都会正确触发）
- `SuspendingMount`（Widget.Flags.cs）：批量移动子级时临时禁止 OnMount/OnUnmount 触发

## 1.3 挂载/卸载与访问者模式

- `Mount()`：置 `IsMounted=true` → `MountChildrenVisitor` 递归 → 最后回调 `OnMounted()` 钩子（此时子树已全部挂载，可安全操作子级）
- `Unmount()`：置 `IsMounted=false` → 递归 → `OnUnmounted()`
- **`VisitChildren<TVisitor>(ref TVisitor)` 是遍历唯一原语**（struct visitor，零堆分配），内置 visitor 都在 `Widget.ChildrenVisitor.cs`：Mount/Unmount/HitTest/Layout/Paint/IndexOf。自定义容器（如 Button、DataGrid）通过 override `VisitChildren` 暴露其手工管理的子级
- `Dispose()`：`DisposeStates()`（清理状态监听，源生成器自动生成实现）→ `DisposeInternal()` → `Parent = null`（触发卸载）

## 1.4 应用启动与首棵树（PixUI/Platform/）

```
WinApplication.Run(() => widget)                    // PixUI.Platform.Win/WinApplication.cs
 └ new WinWindow(child) : UIWindow                  // UIWindow 构造函数:
     ├ Overlay = new Overlay(this)                   // 立即可用, IsMounted=true
     └ RootWidget = new Root(this, child)            // IsMounted=false, 暂不挂载
 └ win.Attach(backend) → NativeWindow.OnBackendCreated()
     ├ Show()
     └ OnFirstShow()                                 // UIWindow.cs:108
         ├ RootWidget.PerformLayout(new(W, H))        // 先整体布局
         ├ Overlay.PerformLayout(new(W, H))
         ├ RootWidget.Mount()                        // 再递归挂载整棵树(触发 OnMounted)
         └ RootWidget.Repaint()                      // 入队首帧绘制
```

- 窗口缩放：`NativeWindow.OnResize` → `RootWidget.ResetAvailableSize(新尺寸)` + `InvalidQueue.Add(RootWidget, Relayout)` → 整树重布局
- 路由：`UIWindow.NavigateTo` / `RouteView` + `Navigator`（`PixUI/Route/`）在树内切换页面 Widget，遵循同样的 Parent 挂载机制

## 1.5 响应式属性与源生成（构建期"活"的树）

- **`State<T>`**（`PixUI/State/State.cs`）：监听者数组（`AddListener/RemoveListener/NotifyValueChanged`）。`RxValue<T>` setter 做 `EqualityComparer` 去重后通知；`RxComputed` 派生状态；`State.Unset(v)`/`UnsetState` 表示解绑；`DefaultStyle<T>` 主题默认值（不可监听）
- **`BindableProperty<T>`**（结构体）：可包裹 `State<T>` 或裸值；`.Value` 透传
- **源生成**（`PixUI.SourceGenerator/SourceGenerator.cs`）：类标 `[BindableWidget]`（+ 可选 `[StylableWidget]`）且为 `partial`，属性声明为 `partial` 并标注：
  ```csharp
  [BindableProperty(defaultValue: "...", validator: "{0} >= 0", listener: "Relayout")]
  public partial BindableProperty<float?> Width { get; set; }   // 或 StyleProperty<float?>
  ```
  生成内容：属性实现（setter 调 `Widget.SetBindableProperty/SetStyleProperty` → 自动增删状态监听、值变化时触发 listener）、`DisposeStates()` 清理、listener 静态转发方法；`[StylableWidget]` 还生成 `Styles.XxxStyle` 样式类
  - `listener` 约定：`"Repaint"` / `"Relayout"`（Widget 内置静态方法）或自定义 `void OnXxxChanged(State? state)` 实例方法
- 手写等价模式（无源生成时）：`SetStateProperty(ref _field, value, Repaint)`，或普通属性 `set { _x = value; if (IsMounted) Repaint(); }`
- 样式查找：`GetStyle<TStyle>()` 目前直接返回 `Theme.GetDefaultStyle<TStyle>()`（沿树上溯 StyleSheet 尚未实现，TODO）

---

# 二、布局流程

## 2.1 自上而下：`PerformLayout(availableSize)`

`Widget.PerformLayout`（Widget.cs）：
1. `_availableSize` = availableSize 按轴 clamp ≥ 0
2. `maxW = min(GetWidth() ?? availableW, availableW)`（高同理）——显式宽高只作**上限**裁剪
3. 调 `OnLayout(maxSize)` 由控件自行决定实际尺寸与子级位置

`OnLayout` 实现约定（**布局 = 父对子递归 PerformLayout + 自身 SetLayoutSize/SetLayoutLocation**）：
- 基类默认：`LayoutChildrenVisitor` 用 maxSize 布局每个子级，自身尺寸取子级并集；无子级则充满 maxSize
- `SingleChildWidget.OnLayout`：有子级时 `Child.PerformLayout(maxSize - padding)`、`Child.SetLayoutLocation(padding)`；`IsLayoutTight=true` 则包裹子级(+padding)，否则充满 maxSize；无子级 tight=0×0
- `Column.OnLayout`（`PixUI/Widgets/Layout/Column.cs`，两遍法典型）：① 非 Expanded 子级依次 `PerformLayout(maxSize.Width, remainHeight)` 并累计高度 → ② Expanded 子级按 `Flex/_totalFlex` 分配剩余高度 → ③ 统一计算各子级 X（按 Alignment）与 Y；最终 `SetLayoutSize(最宽子宽, min(maxH, 总高))`
- `Expanded`：仅在 `Row`/`Column` 直接子级有效，`OnLayout` 里通过 `Parent is Column/Row` 判断主轴
- `Stack`：子级全部按 maxSize 布局（绝对定位配合 `Positioned`）
- `Root.OnLayout`：固定 `Window.Width/Height`

坐标：`X/Y/W/H` 均**相对上级**；`LocalToWindow` 沿 Parent 链累加，并处理 `IScrollable` 父级滚动偏移与 `Transform` 矩阵。

## 2.2 自下而上：尺寸变化通知（AutoSize 链）

当子级尺寸变化（如文本变更、内容增减）需要影响祖先大小时：
- `OnChildSizeChanged(child, dx, dy, AffectsByRelayout affects)`：容器 override 做**增量更新**（如 Column 只重排受影响段，避免全量 PerformLayout；基类实现则是 `PerformLayout(_availableSize)` 全量重布）
- `TryNotifyParentIfSizeChanged(oldW, oldH, affects)`：仅当 `Parent != null && Parent.AutoSize` 才继续上抛；每层把 `affects.Widget` 更新为"自己"，最终 **affects.Widget = 最顶层尺寸发生变化的 Widget**，并携带旧 rect
- `AffectsByRelayout`（`PixUI/Platform/InvalidQueue.cs` 顶部）：`GetDirtyArea()` 计算新旧 rect 的 union（相对上级，扣除 IScrollable 父级偏移）作为重绘脏区
- `Root.OnChildSizeChanged` 空实现 = 传播终点；`ListViewBase`/`Stack` 等自撑满容器的 `OnChildSizeChanged` 只重算子级位置、**不再上抛**

## 2.3 滚动场景（`PixUI/Widgets/Layout/ListView.cs`）

- `ListViewBase<T> : MultiChildWidget<Widget>, IScrollable`；`ScrollController` 在 `PixUI/Input/IScrollable.cs`
- 子级沿滚动方向以**无限尺寸**布局：`child.PerformLayout(new(W, float.PositiveInfinity))`（纵向）
- `OnLayout`/`RecalcChildrenLocation`：顺序累加子级位置 + `ScrollController.Clamp` 夹紧偏移
- 数据变更分级：`OnDataSourceChanged`（全量重建）与 `OnItemsAdded/Removed/Replaced/Moved`（局部：仅构建/移除/移动受影响子级 → `RecalcChildrenLocation` → `Repaint`），子集与数据源不同步时自动回退全量
- 绘制剔除：`OnPaint` 按 `child.Y + H <= offsetY` / `>= offsetY + H` 跳过视口外子级；`BeforePaint` 做 `Translate(0, -offsetY)` + ClipRect
- 滚动本身只 `Repaint()`（不重布局），因为子级位置不变、仅画布平移

---

# 三、渲染流程

## 3.1 双画布与帧循环（PixUI/Platform/UIApplication.cs、UIWindow.cs）

每个 `UIWindow` 持有两个画布与两个失效队列：
- **Offscreen（WidgetsCanvas）**：主 Widget 树绘制目标，内容跨帧保留
- **Onscreen（OverlayCanvas）**：合成目标，最终上屏

`UIApplication.OnInvalidateRequest()`（平台循环收到 invalidate 事件后调用）：
1. `WidgetsInvalidQueue.RenderFrame(ctx)` → 返回 `hasRelayout`
2. `OverlayInvalidQueue.RelayoutAll()`（overlay 队列只有 Relayout 项）
3. `widgetsCanvas.Draw(overlayCanvas)` 合成 → `Overlay.OnPaint(overlayCanvas)`（**每帧全量重绘 overlay**）→ ScaleFactor 处理
4. `hasRelayout` 时 `NewHitTestForLayoutChanged()`（按最后鼠标位置重做命中）
5. `window.Present()`（Win = SwapBuffers）

平台唤醒：`InvalidQueue.Add` 末尾经 `HasPostInvalidateEvent` 去重后调 `UIApplication.PostInvalidateEvent()`；Win 实现 = `InvalidateRect` → `WM_PAINT` → `OnInvalidateRequest`（`WinWindow.cs:299`）。跨线程更新须 `UIApplication.Current.BeginInvoke`（Win 用 `WM_ASYNC_MESSAGE` PostMessage）。

## 3.2 失效队列 `InvalidQueue`（PixUI/Platform/InvalidQueue.cs）

入口（仅 UI 线程，DEBUG 断言）：
- `widget.Repaint(dirtyArea?)` → `Add(this, Repaint, area)`；`widget.Relayout()` → `Add(this, Relayout, null)`
- `Add` 静态校验：未挂载返回 false；沿 Parent 链遇 `IsVisible == false` 返回 false（**隐藏组件的失效被吞掉**）；必须上溯到 `IRootWidget`
- 路由：`widget.Root is Overlay` → `OverlayInvalidQueue` 且**只收 Relayout**（overlay 每帧全 repaint，Repaint 请求无需入队，但 `PostInvalidateEvent` 仍会触发合成帧）；否则 → `WidgetsInvalidQueue`

`AddInternal` 合并策略（队列保持 **level 升序 + 同级按子索引**，保证祖先先于子孙处理）：
- 同 Widget 已存在：action 取更重者（枚举序 Repaint < Relayout）；Repaint+Repaint 合并脏区（`item==null` 视为全量）
- 新项是队列某深项的**祖先**：可合并（新=Relayout 覆盖一切；或两者皆 Repaint）→ 直接用祖先替换队列项（整子树一次处理）；不可合并 → 旧深项标记 `RelayoutOnly`（重绘由祖先统一覆盖，深项只需重布局）
- 队列某项是新项的**祖先**：可合并 → 丢弃新项；否则新项标记 `RelayoutOnly`
- `IsSuspended`（消费期间）新增失效直接丢弃，防重入

`RenderFrame(ctx)`（仅 Widgets 队列）消费顺序：
1. 先处理所有 `RelayoutOnly` 项：只 `RelayoutWidget`，不绘制
2. 再处理其余项（跳过已卸载的）：
   - `Relayout` → `RelayoutWidget(item)`：`PerformLayout(item.AvailableSize)`（**用缓存的可用尺寸原位重布**）+ `TryNotifyParentIfSizeChanged` 上抛；然后对 `affects.Widget.Parent ?? affects.Widget` 以 `affects.GetDirtyArea()`（新旧 union）**重绘父级区域**（因为尺寸变化会挪动兄弟节点）
   - `Repaint` → `RepaintWidget(item.Widget, item.Area)`
3. 清空队列、解除 Suspended；返回 `hasRelayout`

`RelayoutAll()`（Overlay 队列专用）：只逐项 `RelayoutWidget`，不绘制（overlay 帧尾统一全绘）。

## 3.3 局部重绘 `RepaintWidget`（InvalidQueue.cs 尾部）

1. 从脏 widget 沿 Parent 上溯到 Root，途中**最近的 `IsOpaque` 祖先**记为起点 `opaque`（不透明节点以下无需重绘；找不到则从 Root 开始）
2. `canvas.Save()`；自 Root 向下逐层 `BeforePaint`（Translate 到本地坐标；最底层应用脏区 `ApplyClip` 裁剪，空裁剪则终止）
3. 设置 ScaleFactor 矩阵后，从 `opaque` 开始 `OnPaint`：
   - 脏 widget 即 opaque → 直接传 `dirtyArea`
   - 否则包装成 **`RepaintChild`** 脏区（`PixUI/Platform/DirtyArea.cs`）：记录 opaque→widget 的路径，`ToChild` 沿路径逐级下钻，`IntersectsWith` 只匹配路径节点
4. `RestoreToCount` 恢复画布

绘制协议：`BeforePaint`（Translate(X,Y)+可选 clip）→ `OnPaint` → `AfterPaint`（Translate(-X,-Y)）。基类 `OnPaint` = `W/H` 为 0 或 clip 为空则跳过，否则 `PaintChildren`（`PaintChildrenVisitor` → `PaintChild`：子级尺寸 ≤0 或与脏区不相交则跳过）。**自定义容器 override `OnPaint` 时必须处理 `area is RepaintChild` 分支或至少调用 `PaintChildren`**（参见 `Stack.OnPaint` 的 TODO 与 `RepaintChild.ToChild` 的日志告警）。

`IDirtyArea` 两个实现：`RepaintArea`（矩形，`ToChild` 平移为子级相对坐标）、`RepaintChild`（路径式，见上）。

## 3.4 状态变更 → 重布局/重绘 端到端链路

```
UI线程: state.Value = x
  → RxValue setter 去重 → State.NotifyValueChanged()
  → 触发 widget 注册的 listener（源生成绑定 或 SetStateProperty/AddListener）
      listener 三选一:
      a) Repaint            → InvalidQueue.Add(Repaint)          // 仅重绘(颜色/透明/光标类变化)
      b) Relayout           → InvalidQueue.Add(Relayout)         // 尺寸/位置类变化
      c) 自定义 OnXxxChanged → 通常先改内部子级/样式, 再调 Repaint() 或 Relayout()
  → (首个失效项) PostInvalidateEvent → 平台循环(Win: WM_PAINT)
  → UIApplication.OnInvalidateRequest → InvalidQueue.RenderFrame
  → Relayout: PerformLayout + 上抛 + 受影响父级区域重绘
    Repaint: 沿 opaque 祖先局部重绘(可带脏区裁剪)
  → 合成 Overlay → Present 上屏
```

典型控件例证：
- `Container.Width/Padding` → `listener: "Relayout"`；`FillColor` → `listener: "Repaint"`（`PixUI/Widgets/Layout/Container.cs`）
- `Button.OnTextChanged`：增删内部 `_textWidget/_iconWidget`（手动 `Parent = this`）后 `Relayout()`；按下/抬起 mask 变化仅 `Repaint()`（`PixUI.Widgets/Button/Button.cs`）
- `Visible`（Visibility 状态）：Collapsed→Relayout；Hidden↔Visible→Repaint（`PixUI/Widgets/Layout/Visible.cs`）
- `ListView` 滚动：`IScrollable.OnScroll` 更新 offset 后仅 `Repaint()`

## 3.5 输入命中（与重布局联动）

- `UIWindow.NewHitTest`：先 Overlay 后 RootWidget；`Widget.HitTest` = `ContainsPoint`（本地坐标）+ `HitTestChildrenVisitor` 递归；`HitTestChild` 处理子级坐标偏移与 IScrollable 滚动偏移
- PointerMove 优化：仍在旧命中区域内走 `OldHitTest`（增量），否则 `NewHitTest`；新旧 `HitTestResult` 对比激发 enter/exit（Hover）
- 事件载体是 `MouseRegion`（`PixUI/Input/MouseRegion.cs`，Widget 持有公开属性，事件 `PointerDown/Up/Move/Tap/HoverChanged`）；PointerDown 后 `FocusManagerStack.Focus`
- Relayout 后 `NewHitTestForLayoutChanged` 用最后鼠标坐标重算命中，保证布局变化后 hover/点击目标正确

---

# 四、PixUI.Widgets（次要工程）常见模式

- **组合式控件**（Button）：`[StylableWidget, BindableWidget]` + `partial`；内部子级（Text/Icon）手动管理 `Parent` 并 override `VisitChildren`；StyleProperty listener 级联更新子级属性（字号→TextColor 等）后 `Relayout/Repaint`
- **自绘大数据控件**（DataGrid）：`DataGrid<T>` 只挂 Header/Body/Footer 三个子 Widget；`DataGridBody.OnPaint` **不为单元格建 Widget**，直接按可见行/列用 `ICanvas` 绘制（`DataGridColumn.PaintCell` + `CellCache`），`DataGrid.OnPaint` 里先 `LayoutVisibleColumns` 再 `PaintChildren`——万行表格的性能模式（`PixUI.Widgets/DataGrid/`）
- **列表**（`ListViewBase<T>`）：见 2.3；`ListViewController<T>` 持有 DataSource/ScrollController
- **Controller 模式**：`WidgetController<T>.AttachWidget(widget)` 把数据与交互逻辑同 Widget 分离——`DataGridController`、`TabController`、`TreeController`、`MenuController`、`ListViewController`
- **弹层**：Dialog/Notification/ListPopup/DatePickerPopup 均通过 `window.Overlay.Show/Remove`（或 `SingleChildPopup`/`Popup` 封装）呈现于 Overlay 根

# 五、开发约定与易错点

1. 建树只通过 `Child =` / `Children` / `child.Parent =` 赋值；**不要**手动改 `IsMounted`
2. 未挂载 Widget 调 `Repaint/Relayout` 静默失败（`Add` 返回 false）；`InvalidQueue.Add` 只能在 UI 线程调用，跨线程用 `UIApplication.Current.BeginInvoke`
3. `IsVisible=false` 子树的失效请求被忽略（`Visible.Collapsed` 是直接不 VisitChildren + 布局为 0，两套机制并存）
4. override `OnPaint` 的容器必须兼容 `RepaintChild` 脏区或转调 `PaintChildren`，否则局部重绘断链
5. 新容器 `OnLayout` 必须调用 `SetLayoutSize`（并给子级 `PerformLayout` + `SetLayoutLocation`）；优先考虑继承 `SingleChildWidget`/`MultiChildWidget<T>` 复用挂载与访问者逻辑
6. `Expanded` 只能作 `Row`/`Column` 直接子级；`Width/Height` 不可赋值 NaN
7. 源生成属性：类与属性都必须 `partial`；`listener` 方法签名 `void Xxx(object, State?)` 由生成器桥接到实例方法 `void OnXxxChanged(State?)`；自定义 listener 记得在 `DisposeStates`（生成）外自行清监听
8. 增量布局优化点：容器尽量 override `OnChildSizeChanged` 而不是依赖基类全量 `PerformLayout`；不需要上抛时（自撑满容器）记得改写 affects 且不调 `TryNotifyParentIfSizeChanged`
9. 运行 Demo 前需 `Render.Init(new SkiaRender())`（见 `PixUI.Demo.Win/Program.cs`）；构建/测试用 `dotnet build PixUI.sln`，单测在 `PixUI.UnitTests`
10. 现成 API 使用指南见 `skills/pixui-expert/`（面向应用开发的组件参考，与本文的框架内部机制互补）
