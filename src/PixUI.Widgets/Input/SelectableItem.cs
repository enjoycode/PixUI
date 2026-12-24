namespace PixUI;

/// <summary>
/// 可点击选择的列表项组件
/// </summary>
[BindableWidget]
public sealed partial class SelectableItem : SingleChildWidget, IMouseRegion, ISizable
{
    public SelectableItem(int index, State<int> selectState)
    {
        _index = index;
        _selectState = selectState;
        _selectState.AddListener(this, static (w, s) => ((SelectableItem)w).OnSelectChanged(s));
        _isSelected = _selectState.Value == _index;

        MouseRegion = new MouseRegion(() => Window!.Cursors.Hand);
        MouseRegion.HoverChanged += OnHoverChanged;
        MouseRegion.PointerTap += _ => selectState.Value = _index;
    }

    private readonly State<int> _selectState;
    private readonly int _index;
    private bool _isHover;
    private bool _isSelected;

    public MouseRegion MouseRegion { get; }

    [BindableProperty(validator: "{0} >= 0", listener: "Relayout")]
    public partial BindableProperty<float?> Width { get; set; }

    [BindableProperty(validator: "{0} >= 0", listener: "Relayout")]
    public partial BindableProperty<float?> Height { get; set; }

    private void OnHoverChanged(bool isHover)
    {
        _isHover = isHover;
        Repaint();
    }

    private void OnSelectChanged(State? state)
    {
        if (_isSelected)
        {
            _isSelected = false;
            Repaint();
        }

        if (_selectState.Value == _index)
        {
            _isSelected = true;
            Repaint();
        }
    }

    protected override void OnLayout(Size maxSize)
    {
        var fixedWidth = Width.Value ?? AvailableSize.Width;
        var fixedHeight = Height.Value ?? 20;
        const float paddingX = 3f; //暂直接指定，考虑属性
        if (Child != null)
        {
            Child.PerformLayout(new(fixedWidth - paddingX * 2, fixedHeight));
            Child.SetLayoutLocation(paddingX, (fixedHeight - Child.H) / 2f); //暂上下居中
        }

        SetLayoutSize(fixedWidth, fixedHeight);
    }

    public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
    {
        //TODO: 根据样式属性绘制选择状态及Hover状态
        if (_isSelected)
            canvas.DrawRect(Rect.FromLTWH(0, 0, W, H), Paint.Shared(Theme.FocusedColor));
        else if (_isHover)
            canvas.DrawRect(Rect.FromLTWH(0, 0, W, H), Paint.Shared(Theme.AccentColor));

        base.OnPaint(canvas, area);
    }
}