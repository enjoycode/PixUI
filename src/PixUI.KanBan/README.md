# PixUI.KanBan

可拖动的看板组件：卡片支持列内排序与跨列拖动，拖动时显示插入位置提示线；每列固定标题栏并支持卡片区域独立垂直滚动；看板整体支持水平滚动。

## 用法

```csharp
var controller = new KanBanController<TaskItem>();
controller.Columns.Add(new KanBanColumn<TaskItem>("待办", todoCards));
controller.Columns.Add(new KanBanColumn<TaskItem>("进行中", doingCards));
controller.Columns.Add(new KanBanColumn<TaskItem>("已完成", doneCards));
controller.CardMoved += (source, sourceIndex, target, targetIndex) => { /* 卡片移动完成后的回调 */ };

Child = new KanBanView<TaskItem>(controller, card => new Text(card.Title));
```

完整示例见 `PixUI.Demo/Resources/Demos/Data/DemoKanBan.cs`（Playground 的 Data → KanBan 页面）。

## 特性

- 卡片拖动：卡片实现 `IDraggable`/`IDroppable`，复用框架 `DragDropManager`，拖动时显示卡片快照提示图
- 列内排序：悬停目标卡片上/下半部分别显示插入提示线，落点插入到该卡片前/后
- 跨列移动：放置到目标卡片上按落点插入；放置到列空白处追加到列尾
- `AllowDrag`/`AllowDrop` 开关与 `OnAllowDrag`/`OnAllowDrop` 钩子控制拖动与放置行为
- 列头状态色点（`KanBanColumn.AccentColor`，可选）与拖拽悬停时的列高亮反馈
- `MoveCard`/`RemoveCard` 编程式操作数据；整体替换 `Columns` 后调用 `Refresh()` 重建