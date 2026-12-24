using System.Diagnostics;

namespace PixUI;

public abstract partial class Widget : IDisposable
{
    #region ====Fields & Properties====

    private int _flag;
    private Widget? _parent;

    private Point _layoutLocation = Point.Empty;
    private Size _layoutSize = Size.Empty;
    private Size _availableSize = Size.Empty;

    #region ----Tree----

    public Widget? Parent
    {
        get => _parent;
        set
        {
            if (value == null && _parent == null) return;
            if (this is IRootWidget && value != null)
                throw new InvalidOperationException("Can't set parent for IRootWidget");
            if (_parent != null && value != null && !SuspendingMount)
                throw new InvalidOperationException("Widget already has parent");
            if (SuspendingMount && value == null) return; //忽略移动过程中设上级为空

            var toolTipService = value == null ? Window?.ToolTipService : null;

            _parent = value;

            // 自动挂载或取消挂载至WidgetTree
            if (_parent == null)
            {
                Unmount(toolTipService);
            }
            else
            {
                if (_parent.IsMounted) Mount();
            }
        }
    }

    /// <summary>
    /// 根节点，null意味尚未挂载至WidgetTree
    /// </summary>
    public IRootWidget? Root
    {
        get
        {
            if (_parent != null)
                return _parent.Root;
            if (this is IRootWidget root)
                return root;
            return null;
        }
    }

    /// <summary>
    /// 所属窗口；未挂载时为 null
    /// </summary>
    public UIWindow? Window => Root?.Owner;

    /// <summary>
    /// 获取当前的路由导航
    /// </summary>
    public Navigator? CurrentNavigator
    {
        get
        {
            var routeView = FindParent(w => w is RouteView);
            if (routeView == null) return null;
            return ((RouteView)routeView).Navigator;
        }
    }

    #endregion

    #region ----Layout----

    /// <summary>
    /// 上级允许的可用尺寸
    /// </summary>
    protected internal Size AvailableSize => _availableSize;

    /// <summary>
    /// 是否布局计算出来的大小，即非同时指定宽高
    /// </summary>
    protected bool AutoSize => GetWidth() == null || GetHeight() == null;

    /// <summary>
    /// 布局计算后相对于上级的位置，允许覆写以支持动态计算
    /// </summary>
    protected internal virtual Point LayoutLocation => _layoutLocation;

    /// <summary>
    /// 布局计算后的可视尺寸,允许覆写以支持动态计算
    /// </summary>
    protected internal virtual Size LayoutSize => _layoutSize;

    protected internal float X => LayoutLocation.X;
    protected internal float Y => LayoutLocation.Y;
    protected internal float W => LayoutSize.Width;
    protected internal float H => LayoutSize.Height;

    public Rect LayoutBounds => Rect.FromLS(LayoutLocation, LayoutSize);

    #endregion

    /// <summary>
    /// 调试标签
    /// </summary>
    public string? DebugLabel { get; set; }

    //TODO: IsOverflow判断是否超出可视范围

    /// <summary>
    /// 是否不透明的
    /// </summary>
    public virtual bool IsOpaque => false;

    #endregion

    #region ====Tree Methods====

    protected virtual void OnMounted() { }

    protected virtual void OnUnmounted() { }

    private void Mount()
    {
        if (SuspendingMount) return;
        if (IsMounted) return;

        IsMounted = true;
        if (this is ITooltipProvider)
            Window?.ToolTipService.RegisterToolTipProvider(this);

        var visitor = new MountChildrenVisitor();
        VisitChildren(ref visitor);
        OnMounted();
    }

    private void Unmount(ToolTipService? toolTipService)
    {
        if (SuspendingMount) return;
        if (!IsMounted) return;

        IsMounted = false;
        if (this is IMouseRegion)
            toolTipService?.UnregisterToolTipOwner(this);

        var visitor = new UnmountChildrenVisitor(toolTipService);
        VisitChildren(ref visitor);
        OnUnmounted();
    }

    /// <summary>
    /// 遍历访问每个子组件
    /// </summary>
    public virtual void VisitChildren<TVisitor>(ref TVisitor visitor) where TVisitor : struct, IChildrenVisitor { }

    protected internal virtual int IndexOfChild(Widget child)
    {
        var visitor = new IndexOfChildrenVisitor(child);
        VisitChildren(ref visitor);
        return visitor.Index;
    }

    /// <summary>
    /// 根据条件向上(包括自己)查找
    /// </summary>
    public Widget? FindParent(Predicate<Widget> predicate)
        => predicate(this) ? this : _parent?.FindParent(predicate);

    /// <summary>
    /// 当前Widget是否指定Widget的任意上级
    /// </summary>
    internal bool IsAnyParentOf(Widget? child)
    {
        if (child?.Parent == null) return false;
        return ReferenceEquals(child.Parent, this) || IsAnyParentOf(child.Parent);
    }

    #endregion

    #region ====HitTest====

    public virtual bool ContainsPoint(float x, float y) => x >= 0 && x < W && y >= 0 && y < H;

    /// <summary>
    /// 检测命中的MouseRegion
    /// </summary>
    protected internal virtual bool HitTest(float x, float y, HitTestResult result)
    {
        if (!ContainsPoint(x, y)) return false;

        //Console.WriteLine($"{this} HitTest: {x} {y}");

        if (result.Add(this))
            return true; //不再检测嵌套的子级

        var visitor = new HitTestChildrenVisitor(this, x, y, result);
        VisitChildren(ref visitor);

        return true;
    }

    protected bool HitTestChild(Widget child, float x, float y, HitTestResult result)
    {
        var scrollOffsetX = 0f;
        var scrollOffsetY = 0f;
        if (this is IScrollable scrollable)
        {
            scrollOffsetX = scrollable.ScrollOffsetX;
            scrollOffsetY = scrollable.ScrollOffsetY;
        }

        return child.HitTest(x - child.X + scrollOffsetX, y - child.Y + scrollOffsetY, result);
    }

    #endregion

    #region ====Layout Methods====

    /// <summary>
    /// 获取期望的布局宽度
    /// </summary>
    /// <returns>null=没有指定</returns>
    protected virtual float? GetWidth() => null;

    /// <summary>
    /// 获取期望的布局高度
    /// </summary>
    /// <returns>null=没有指定</returns>
    protected virtual float? GetHeight() => null;

    /// <summary>
    /// 用于布局计算完后设置相对于上级的位置
    /// </summary>
    protected internal void SetLayoutLocation(float x, float y) => _layoutLocation = new Point(x, y);

    /// <summary>
    /// 用于布局计算完后设置尺寸
    /// </summary>
    protected void SetLayoutSize(float w, float h) => _layoutSize = new Size(w, h);

    /// <summary>
    /// 用于布局计算完后设置尺寸
    /// </summary>
    protected void SetLayoutSize(Size size) => _layoutSize = size;

    /// <summary>
    /// 仅用于Root widget
    /// </summary>
    internal void ResetAvailableSize(Size availableSize)
    {
        Debug.Assert(this is Root);
        _availableSize = availableSize;
    }

    /// <summary>
    /// 执行布局计算
    /// </summary>
    public void PerformLayout(float availableWidth, float availableHeight) =>
        PerformLayout(new(availableWidth, availableHeight));

    /// <summary>
    /// 执行布局计算
    /// </summary>
    /// <param name="availableSize">上级布局计算后留给当前组件的允许的最大尺寸</param>
    public void PerformLayout(Size availableSize)
    {
        //TODO: 1.判断availableSize==AvailableSize且HasLayout==true时忽略，Relayout时设置HasLayout=false;
        //      2.结束时设置HasLayout=true

        //缓存可用大小，并根据是否指定宽度高度取指定值与可用值的小值
        _availableSize = new Size(Math.Max(0, availableSize.Width), Math.Max(0, availableSize.Height));
        var width = GetWidth();
        var height = GetHeight();
        var maxW = width == null
            ? _availableSize.Width
            : Math.Min(Math.Max(0, width.Value), _availableSize.Width);

        var maxH = height == null
            ? _availableSize.Height
            : Math.Min(Math.Max(0, height.Value), _availableSize.Height);

        OnLayout(new Size(maxW, maxH));
    }

    /// <summary>
    /// 布局计算
    /// </summary>
    /// <param name="maxSize">允许的尺寸与期望的小值</param>
    protected virtual void OnLayout(Size maxSize)
    {
        SetLayoutSize(0, 0);
        var visitor = new LayoutChildrenVisitor(this, maxSize);
        VisitChildren(ref visitor);

        if (!visitor.HasChildren)
            SetLayoutSize(maxSize.Width, maxSize.Height);
    }

    /// <summary>
    /// 子组件尺寸变更后通知父项更新布局, 子类重写更新布局以减少布局计算
    /// </summary>
    protected internal virtual void OnChildSizeChanged(Widget child, float dx, float dy, AffectsByRelayout affects)
    {
        Debug.Assert(AutoSize);

        var oldWidth = W;
        var oldHeight = H;

        //TODO:考虑避免重复layout，在这里传入参数表明由子级触发，无需再layout子级?
        PerformLayout(_availableSize);
        TryNotifyParentIfSizeChanged(oldWidth, oldHeight, affects);
    }

    /// <summary>
    /// 如果自己的尺寸发生变更且上级是AutoSize的则通知上级
    /// </summary>
    protected internal void TryNotifyParentIfSizeChanged(float oldWidth, float oldHeight, AffectsByRelayout affects)
    {
        var dx = W - oldWidth;
        var dy = H - oldHeight;
        if (dx != 0 || dy != 0)
        {
            affects.Widget = this;
            affects.OldX = X;
            affects.OldY = Y;
            affects.OldW = oldWidth;
            affects.OldH = oldHeight;
            if (Parent != null && Parent.AutoSize)
                Parent.OnChildSizeChanged(this, dx, dy, affects);
        }
    }

    /// <summary>
    /// 映射组件的本地坐标至窗体坐标
    /// </summary>
    public Point LocalToWindow(float x, float y)
    {
        //TODO: use GetTotalTransform()
        Widget? temp = this;
        while (temp != null)
        {
            x += temp.X;
            y += temp.Y;
            //判断上级是否IScrollable,是则处理偏移量
            if (temp.Parent is IScrollable scrollable)
            {
                x -= scrollable.ScrollOffsetX;
                y -= scrollable.ScrollOffsetY;
            }
            //判断上级是否Transform,是则变换坐标
            else if (temp.Parent is Transform transform)
            {
                var transformed = MatrixUtils.TransformPoint(transform.EffectiveTransform, x, y);
                x = transformed.Dx;
                y = transformed.Dy;
            }

            temp = temp.Parent;
        }

        // Debug.Assert(this is IRootWidget);
        return new Point(x, y);
    }

    // TODO: ****
    // public Matrix4 GetTotalTransform() { }

    #endregion

    #region ====State & Style Methods====

    /// <summary>
    /// 设置状态属性
    /// </summary>
    protected void SetStateProperty<TValue>(ref State<TValue>? field,
        State<TValue>? newValue, Action<object, State?> action)
    {
        if (ReferenceEquals(field, newValue)) return;
        var changed = field == null || newValue == null || newValue is UnsetState<TValue> ||
                      !EqualityComparer<TValue>.Default.Equals(field.Value, newValue.Value);
        field?.RemoveListener(this, action);
        field = newValue;
        field?.AddListener(this, action);
        if (changed) action(this, field);
    }

    /// <summary>
    /// 设置样式属性
    /// </summary>
    protected void SetStyleProperty<TValue>(ref StylePropertyStore? store, StylePropertyId id,
        StyleProperty<TValue> newValue, TValue oldValue, Action<object, State?> action)
    {
        var changed = !EqualityComparer<TValue>.Default.Equals(oldValue, newValue.Value);
        store ??= new StylePropertyStore();
        if (newValue.State is UnsetState<TValue>)
        {
            if (store.RemoveValue(id, out var old))
                old.RemoveListener(this, action);
        }
        else
        {
            var oldLocal = store.SetValue(id, newValue.State);
            oldLocal?.RemoveListener(this, action);
            newValue.State.AddListener(this, action);
        }

        if (changed) action(this, newValue.State);
    }

    // protected State<TValue> GetStyleProperty<TStyle,TValue>(StylePropertyStore? store, StylePropertyId id,
    //     Func<TStyle, State<TValue>> getter)
    //     where TStyle : Style, IStyle<TStyle>, new()
    // {
    //     if (store != null && store.TryGetValue<TValue>(id, out var exists))
    //         return exists;
    //     return getter(GetStyle<TStyle>());
    // }

    /// <summary>
    /// 设置可绑定属性
    /// </summary>
    protected void SetBindableProperty<T>(ref BindableProperty<T> property, in BindableProperty<T> newValue,
        Action<object, State?> action)
    {
        if (property.State != null && newValue.State == null)
        {
            //已经绑定且新值非状态,直接修改当前绑定状态的值
            property.State.Value = newValue.Value;
        }
        else
        {
            if (property.State != null && newValue.State != null && ReferenceEquals(property.State, newValue.State))
                return;

            var changed = !EqualityComparer<T>.Default.Equals(property.Value, newValue.Value);
            property.State?.RemoveListener(this, action);
            property = newValue.State is UnsetState<T> ? newValue.Value : newValue;
            property.State?.AddListener(this, action);
            if (changed) action(this, property.State);
        }
    }

    /// <summary>
    /// 供没有本地样式值时向上查找直至Theme默认样式
    /// </summary>
    protected internal TStyle GetStyle<TStyle>() where TStyle : Style, IStyle<TStyle>, new()
    {
        //TODO: 沿树向上查找样式表(StyleSheet)，都没有返回主题默认
        return Theme.GetDefaultStyle<TStyle>();
    }
    
    protected static void Repaint(object widget, State? state) => ((Widget)widget).Repaint();

    protected static void Relayout(object widget, State? state) => ((Widget)widget).Relayout();

    #endregion

    #region ====Paint====

    /// <summary>
    /// 开始绘制前转换画布坐标为本地坐标，并且根所需要转换矩阵或裁剪绘制区域
    /// </summary>
    /// <param name="canvas"></param>
    /// <param name="onlyTransform">用于脏区域绘制时仅转换坐标矩阵，不需要重复裁剪</param>
    /// <param name="dirtyArea">用于脏区域绘制时裁剪区域</param>
    protected internal virtual void BeforePaint(ICanvas canvas, bool onlyTransform = false,
        IDirtyArea? dirtyArea = null)
    {
        canvas.Translate(X, Y);
        if (dirtyArea != null)
        {
            Debug.Assert(!onlyTransform);
            //这里不需要保存画布状态,InvalidQueue会恢复
            dirtyArea.ApplyClip(canvas);
        }
    }

    /// <summary>
    /// 绘制完成后恢复坐标，并且根据需要恢复矩阵转换或裁剪区域
    /// </summary>
    protected internal virtual void AfterPaint(ICanvas canvas)
    {
        canvas.Translate(-X, -Y);
    }

    public virtual void OnPaint(ICanvas canvas, IDirtyArea? area = null)
    {
        if (W == 0 || H == 0 || canvas.IsClipEmpty)
            return;

        PaintChildren(canvas, area);
    }

    protected void PaintChildren(ICanvas canvas, IDirtyArea? area = null)
    {
        if (area is RepaintChild repaintChild)
        {
            repaintChild.Repaint(canvas);
            return;
        }

        var visitor = new PaintChildrenVisitor(canvas, area);
        VisitChildren(ref visitor);
    }

    protected static void PaintChild(Widget child, ICanvas canvas, IDirtyArea? area = null)
    {
        if (child.W <= 0 || child.H <= 0)
            return;
        if (area != null && !area.IntersectsWith(child))
            return; //脏区域与子组件没有相交部分，不用绘制

        child.BeforePaint(canvas);
        child.OnPaint(canvas, area?.ToChild(child));
        child.AfterPaint(canvas);
    }

    #endregion

    #region ====Invalidate====

    /// <summary>
    /// 重新绘制
    /// </summary>
    public void Repaint(IDirtyArea? dirtyArea = null) => InvalidQueue.Add(this, InvalidAction.Repaint, dirtyArea);

    /// <summary>
    /// 重新布局并重绘
    /// </summary>
    public void Relayout() => InvalidQueue.Add(this, InvalidAction.Relayout, null);

    #endregion

    #region ====IDisposable====

    protected virtual void DisposeStates() { }
    protected virtual void DisposeInternal() { }

    public void Dispose()
    {
        GC.SuppressFinalize(this);
        DisposeStates();
        DisposeInternal();
        Parent = null;
    }

    #endregion

    public override string ToString() => string.IsNullOrEmpty(DebugLabel)
        ? $"{GetType().Name}"
        : $"{GetType().Name}[\"{DebugLabel}\"]";
}

public static class WidgetExtensions
{
    public static TWidget RefBy<TWidget>(this TWidget widget, ref TWidget by) where TWidget : Widget
    {
        by = widget;
        return widget;
    }
}