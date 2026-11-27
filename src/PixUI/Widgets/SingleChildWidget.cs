using System.Diagnostics;

namespace PixUI;

/// <summary>
/// 具有单个子级的Widget
/// </summary>
public abstract class SingleChildWidget : Widget
{
    protected SingleChildWidget()
    {
        IsLayoutTight = true;
    }

    private Widget? _child;

    public Widget? Child
    {
        get => _child;
        set
        {
            _child?.Parent = null;
            _child = value;
            _child?.Parent = this;
        }
    }

    protected virtual EdgeInsets GetPadding() => EdgeInsets.All(0);

    public override void VisitChildren<TVisitor>(ref TVisitor visitor)
    {
        if (_child != null)
            visitor.Visit(_child);
    }

    /// <summary>
    /// 无子组件如果IsLayoutTight==true则设为空,否则充满可用空间;
    /// 有子组件如果IsLayoutTight==true则设为子组件大小,否则充满可用空间
    /// </summary>
    protected override void OnLayout(Size maxSize)
    {
        var padding = GetPadding();

        if (Child == null)
        {
            if (IsLayoutTight)
                SetLayoutSize(0, 0);
            else
                SetLayoutSize(maxSize.Width, maxSize.Height);
            return;
        }

        Child.PerformLayout(new(maxSize.Width - padding.Left - padding.Right,
            maxSize.Height - padding.Top - padding.Bottom));
        Child.SetLayoutLocation(padding.Left, padding.Top);

        if (IsLayoutTight)
            SetLayoutSize(Child.W + padding.Left + padding.Right, Child.H + padding.Top + padding.Bottom);
        else
            SetLayoutSize(maxSize.Width, maxSize.Height);
    }

    protected internal override void OnChildSizeChanged(Widget child, float dx, float dy, AffectsByRelayout affects)
    {
        Debug.Assert(AutoSize);

        if (!IsLayoutTight) return; //do nothing when not IsLayoutTight

        var oldWidth = W;
        var oldHeight = H;
        SetLayoutSize(oldWidth + dx, oldHeight + dy); //直接更新自己的大小

        TryNotifyParentIfSizeChanged(oldWidth, oldHeight, affects);
    }
}