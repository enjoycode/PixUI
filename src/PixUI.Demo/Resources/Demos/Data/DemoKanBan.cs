using PixUI.KanBan;

public sealed class DemoKanBan : View
{
    private readonly KanBanController<TaskItem> _controller;

    public DemoKanBan()
    {
        _controller = new KanBanController<TaskItem>();
        _controller.Columns.Add(new KanBanColumn<TaskItem>("待办", new List<TaskItem>
        {
            new() { Title = "调研 PixUI 布局机制", Description = "阅读 Widget 布局与渲染流程文档" },
            new() { Title = "实现看板组件", Description = "支持卡片拖动与插入位置提示" },
            new() { Title = "编写单元测试", Description = "覆盖 MoveCard 索引语义" },
        }));
        _controller.Columns.Add(new KanBanColumn<TaskItem>("进行中", new List<TaskItem>
        {
            new() { Title = "拖拽提示图优化", Description = "考虑缓存 DragHintImage" },
        }));
        _controller.Columns.Add(new KanBanColumn<TaskItem>("已完成", new List<TaskItem>
        {
            new() { Title = "DragDropManager 调研", Description = "确认 IDraggable/IDroppable 生命周期" },
            new() { Title = "工程骨架搭建", Description = "PixUI.KanBan 项目入 solution" },
        }));
        _controller.CardMoved += OnCardMoved;

        Child = new Container
        {
            Padding = EdgeInsets.All(10),
            FillColor = new Color(0xFFEEEEEE),
            Child = new KanBanView<TaskItem>(_controller, BuildCard),
        };
    }

    private Widget BuildCard(TaskItem item)
    {
        var column = new Column(HorizontalAlignment.Left, 4);
        column.Children.Add(new Text(item.Title) { FontSize = 14f });
        if (!string.IsNullOrEmpty(item.Description))
            column.Children.Add(
                new Text(item.Description) { FontSize = 12f, TextColor = Colors.Gray, MaxLines = 2 });
        return column;
    }

    private void OnCardMoved(KanBanColumn<TaskItem> source, int sourceIndex, KanBanColumn<TaskItem> target,
        int targetIndex)
        => Window.NotifyInfo( $"卡片已移动：{source.Title} → {target.Title}");
}

internal sealed class TaskItem
{
    public string Title { get; set; } = "";
    public string? Description { get; set; }
}