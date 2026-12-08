using System.Diagnostics;

namespace PixUI;

[BindableWidget]
public sealed partial class Row : MultiChildWidget<Widget>, ISizable
{
    public Row() { }

    public Row(VerticalAlignment alignment = VerticalAlignment.Middle, float spacing = 0)
    {
        if (spacing < 0) throw new ArgumentOutOfRangeException(nameof(spacing));
        _alignment = alignment;
        _spacing = spacing;
    }

    private VerticalAlignment _alignment = VerticalAlignment.Middle;
    private float _spacing;
    private float _totalFlex;

    public VerticalAlignment Alignment
    {
        get => _alignment;
        set
        {
            _alignment = value;
            if (IsMounted) Relayout();
        }
    }

    public float Spacing
    {
        get => _spacing;
        set
        {
            if (value < 0) throw new ArgumentOutOfRangeException();
            _spacing = value;
            if (IsMounted) Relayout();
        }
    }
    
    [BindableProperty(validator: "{0} >= 0", listener: "Relayout")]
    public partial BindableProperty<float?> Width { get; set; }

    [BindableProperty(validator: "{0} >= 0", listener: "Relayout")]
    public partial BindableProperty<float?> Height { get; set; }
    
    protected override float? GetWidth() => Width.Value;
    
    protected override float? GetHeight() => Height.Value;

    protected override void OnLayout(Size maxSize)
    {
        var remainWidth = maxSize.Width;
        float maxHeightOfChild = 0;

        //先计算非Expanded的子级
        _totalFlex = 0;
        for (var i = 0; i < _children.Count; i++)
        {
            if (i != 0 && remainWidth >= _spacing)
                remainWidth = Math.Max(0, remainWidth - _spacing);

            var child = _children[i];
            if (child is Expanded expanded)
            {
                _totalFlex += expanded.Flex;
                continue;
            }

            if (remainWidth <= 0)
            {
                child.PerformLayout(Size.Empty);
            }
            else
            {
                child.PerformLayout(new(remainWidth, maxSize.Height));
                maxHeightOfChild = Math.Max(maxHeightOfChild, child.H);
                remainWidth -= child.W;
            }
        }

        //再计算Expanded子级
        if (_totalFlex > 0)
        {
            foreach (var child in _children)
            {
                if (child is Expanded expanded)
                {
                    if (remainWidth <= 0)
                    {
                        child.PerformLayout(Size.Empty);
                    }
                    else
                    {
                        child.PerformLayout(new(remainWidth * (expanded.Flex / _totalFlex), maxSize.Height));
                        maxHeightOfChild = Math.Max(maxHeightOfChild, child.H);
                    }
                }
            }
        }

        //最后计算位置
        var totalWidth = 0.0f;
        for (var i = 0; i < _children.Count; i++)
        {
            if (i != 0) totalWidth += _spacing;
            if (totalWidth >= maxSize.Width) break;

            var child = _children[i];
            var childY = _alignment switch
            {
                VerticalAlignment.Bottom => maxHeightOfChild - child.H,
                VerticalAlignment.Middle => (maxHeightOfChild - child.H) / 2,
                _ => 0
            };
            child.SetLayoutLocation(totalWidth, childY);

            totalWidth += child.W;
        }

        // 最高的子级 and 所有子级的宽度
        SetLayoutSize(Math.Min(maxSize.Width, totalWidth), maxHeightOfChild);
    }

    protected internal override void OnChildSizeChanged(Widget child, float dx, float dy, AffectsByRelayout affects)
    {
        Debug.Assert(AutoSize);

        var oldWidth = W;
        var oldHeight = H;

        var width = Width.Value == null
            ? AvailableSize.Width
            : Math.Min(Width.Value.Value, AvailableSize.Width);
        var height = Height.Value == null
            ? AvailableSize.Height
            : Math.Min(Height.Value.Value, AvailableSize.Height);

        //TODO:可优化变窄或变高但不是原来最高的

        if (dy != 0)
        {
            //重新计算最高的
            var newHeight = 0f;
            foreach (var item in _children)
            {
                newHeight = Math.Min(Math.Max(item.H, newHeight), height);
            }

            SetLayoutSize(oldWidth, newHeight);

            //重设Y坐标
            foreach (var item in _children)
            {
                var childY = _alignment switch
                {
                    VerticalAlignment.Bottom => H - item.H,
                    VerticalAlignment.Middle => (H - item.H) / 2,
                    _ => 0
                };
                item.SetLayoutLocation(item.X, childY);
            }
        }

        if (dx != 0)
        {
            if (_totalFlex > 0)
            {
                //重新计算所有Expanded布局，这里只有可能是非Expanded改变宽度
                var remainWidth = W;
                for (var i = 0; i < _children.Count; i++)
                {
                    if (i != 0 && remainWidth >= _spacing)
                        remainWidth = Math.Max(0, remainWidth - _spacing);
                    if (_children[i] is Expanded) continue; //Expanded宽度由剩余空间决定，不参与扣除
                    if (remainWidth < _children[i].W) //eg: 子组件改变后宽度超出原总宽
                    {
                        _children[i].PerformLayout(new(remainWidth, height));
                        remainWidth -= _children[i].W;
                        break;
                    }

                    remainWidth -= _children[i].W;
                }

                var totalWidth = 0f;
                for (var i = 0; i < _children.Count; i++)
                {
                    if (i != 0) totalWidth += _spacing;

                    var c = _children[i];
                    if (totalWidth >= W)
                        c.PerformLayout(Size.Empty);
                    if (c is Expanded expanded)
                    {
                        c.PerformLayout(remainWidth <= 0
                            ? Size.Empty
                            : new(remainWidth * (expanded.Flex / _totalFlex), height));
                    }

                    c.SetLayoutLocation(totalWidth, c.Y);
                    totalWidth += c.W;
                }

                //不需要SetSize，不会超出原大小
            }
            else
            {
                var totalWidth = 0f;
                for (var i = 0; i < _children.Count; i++)
                {
                    if (i != 0) totalWidth += _spacing;
                    var remainWidth = width - totalWidth;
                    var c = _children[i];
                    if (remainWidth >= c.W)
                    {
                        c.SetLayoutLocation(totalWidth, c.Y);
                        totalWidth += c.W;
                    }
                    else
                    {
                        c.PerformLayout(new(Math.Max(0, remainWidth), height));
                        c.SetLayoutLocation(totalWidth, c.Y);
                        totalWidth += c.W;
                    }
                }

                SetLayoutSize(Math.Min(width, W + dx), H);
            }
        }

        TryNotifyParentIfSizeChanged(oldWidth, oldHeight, affects);
    }
}
