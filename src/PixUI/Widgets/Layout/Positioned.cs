namespace PixUI;

/// <summary>
/// 仅用于作为Stack组件的子组件在Stack内定位
/// </summary>
[BindableWidget]
public sealed partial class Positioned : Widget, ISizable
{
    private Widget? _child;

    public Widget? Child
    {
        get => _child;
        set
        {
            if (_child != null)
                _child.Parent = null;

            _child = value;

            if (_child != null)
                _child.Parent = this;
        }
    }

    [BindableProperty(validator: "{0} >= 0", listener: "OnLayoutChanged")]
    public partial BindableProperty<float?> Width { get; set; }

    [BindableProperty(validator: "{0} >= 0", listener: "OnLayoutChanged")]
    public partial BindableProperty<float?> Height { get; set; }

    [BindableProperty(listener: "OnLayoutChanged")]
    public partial BindableProperty<float?> Left { get; set; }

    [BindableProperty(listener: "OnLayoutChanged")]
    public partial BindableProperty<float?> Right { get; set; }

    [BindableProperty(listener: "OnLayoutChanged")]
    public partial BindableProperty<float?> Top { get; set; }

    [BindableProperty(listener: "OnLayoutChanged")]
    public partial BindableProperty<float?> Bottom { get; set; }

    private void OnLayoutChanged(State? _)
    {
        Relayout();
        Parent?.Repaint(); //TODO: remove when impl OnChildBoundsChanged
    }

    public override void VisitChildren<TVisitor>(ref TVisitor visitor)
    {
        if (_child != null) visitor.Visit(_child);
    }

    protected override float? GetWidth() => Width.Value;

    protected override float? GetHeight() => Height.Value;

    protected override void OnLayout(Size maxSize)
    {
        maxSize = AvailableSize;
        if (_child == null)
        {
            SetLayoutSize(0, 0);
            return;
        }

        var x = 0f;
        var y = 0f;
        var w = Width.Value;
        var h = Height.Value;
        var calcXAfterLayoutChild = false;
        var calcYAfterLayoutChild = false;

        if (Left.Value != null && Right.Value != null)
        {
            x = Left.Value.Value;
            w = maxSize.Width - x - Right.Value.Value;
        }
        else
        {
            if (Left.Value != null)
                x = Left.Value.Value;
            else if (Right.Value != null)
            {
                if (w.HasValue)
                    x = maxSize.Width - w.Value - Right.Value.Value;
                else
                    calcXAfterLayoutChild = true;
            }
        }

        if (Top.Value != null && Bottom.Value != null)
        {
            y = Top.Value.Value;
            h = maxSize.Height - y - Bottom.Value.Value;
        }
        else
        {
            if (Top.Value != null)
                y = Top.Value.Value;
            else if (Bottom.Value != null)
            {
                if (h.HasValue)
                    y = maxSize.Height - h.Value - Bottom.Value.Value;
                else
                    calcYAfterLayoutChild = true;
            }
        }

        if (w is <= 0 || h is <= 0) //eg: availableWidth - left - right <= 0
        {
            SetLayoutSize(0, 0);
            return;
        }

        //注意优先顺序 (_child.Width, _child.Height) > (w,h) > (availableWidth, availableHeight)
        var childSizable = _child as ISizable;
        var childWidth = childSizable?.Width.Value;
        var childHeight = childSizable?.Height.Value;
        _child.PerformLayout(new(childWidth ?? (w ?? maxSize.Width), childHeight ?? (h ?? maxSize.Height)));
        _child.SetLayoutLocation(0, 0);

        w ??= _child.W;
        h ??= _child.H;

        if (calcXAfterLayoutChild)
            x = maxSize.Width - w.Value - Right.Value!.Value;
        if (calcYAfterLayoutChild)
            y = maxSize.Height - h.Value - Bottom.Value!.Value;

        SetLayoutLocation(x, y);
        SetLayoutSize(w.Value, h.Value);
    }
}