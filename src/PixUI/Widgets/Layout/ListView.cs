using System.Collections.Specialized;

namespace PixUI;

public sealed class ListViewController<T> : WidgetController<ListViewBase<T>>
{
    internal readonly ScrollController ScrollController;

    public ListViewController(Axis axis = Axis.Vertical)
    {
        ScrollController = new ScrollController(axis == Axis.Vertical
            ? ScrollDirection.Vertical
            : ScrollDirection.Horizontal);
    }

    /// <summary>
    /// 数据源
    /// </summary>
    /// <remarks>
    /// 如果数据源实现了INotifyCollectionChanged接口，集合变更时会自动刷新
    /// </remarks>
    public IList<T>? DataSource
    {
        get;
        set
        {
            if (field is INotifyCollectionChanged oldCollection)
                oldCollection.CollectionChanged -= OnCollectionChanged;
            field = value;
            if (field is INotifyCollectionChanged newCollection)
                newCollection.CollectionChanged += OnCollectionChanged;
            ScrollController.Reset();
            OnCollectionChanged(NotifyCollectionChangedAction.Reset);
        }
    }
    
    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) 
        => OnCollectionChanged(e.Action);

    private void OnCollectionChanged(NotifyCollectionChangedAction _)
    {
        Refresh();
    }
    
    /// <summary>
    /// 添加元素并刷新
    /// </summary>
    /// <param name="item"></param>
    public void Add(T item)
    {
        DataSource ??= new List<T>();
        DataSource.Add(item);
        if (DataSource is not INotifyCollectionChanged)
            OnCollectionChanged(NotifyCollectionChangedAction.Add);
    }
    
    /// <summary>
    /// 删除元素并刷新
    /// </summary>
    public void Remove(T item)
    {
        if (DataSource == null) return;
        var indexInDataView = DataSource.IndexOf(item);
        if (indexInDataView < 0)
            throw new Exception("The specified item does not exist in the data source.");
        RemoveAt(indexInDataView);
    }
    
    /// <summary>
    /// 删除元素并刷新
    /// </summary>
    public void RemoveAt(int index)
    {
        if (DataSource == null) throw new Exception("DataSource is empty.");
        if (index < 0 || index >= DataSource.Count)
            throw new ArgumentOutOfRangeException(nameof(index));
        
        DataSource.RemoveAt(index);
        if (DataSource is not INotifyCollectionChanged)
            OnCollectionChanged(NotifyCollectionChangedAction.Remove);
    }

    /// <summary>
    /// 如果数据源非INotifyCollectionChanged，外部添加移除元素后调此刷新
    /// </summary>
    public void Refresh()
    {
        if (Widget != null!)
            Widget.OnDataSourceChanged();
    }

    /// <summary>
    /// 滚动指定索引的子组件至可视区域
    /// </summary>
    public void ScrollTo(int index)
    {
        var toChild = Widget.GetChildAt(index);

        if (ScrollController.Direction == ScrollDirection.Vertical)
        {
            //判断是否可见
            var offsetY = ScrollController.OffsetY;
            if (toChild.Y >= offsetY && toChild.Y + toChild.H <= Widget.H + offsetY)
                return;

            var deltaY = toChild.Y >= offsetY
                ? toChild.Y + toChild.H - Widget.H - offsetY
                : toChild.Y - offsetY;
            var offset = ((IScrollable)Widget).OnScroll(0, deltaY);
            if (!offset.IsEmpty)
                Widget.Root!.Window.AfterScrollDone(Widget, offset);
        }
        else
        {
            //判断是否可见
            var offsetX = ScrollController.OffsetX;
            if (toChild.X >= offsetX && toChild.X + toChild.W <= Widget.W + offsetX)
                return;

            var deltaX = toChild.X >= offsetX
                ? toChild.X + toChild.W - Widget.W - offsetX
                : toChild.X - offsetX;
            var offset = ((IScrollable)Widget).OnScroll(deltaX, 0);
            if (!offset.IsEmpty)
                Widget.Root!.Window.AfterScrollDone(Widget, offset);
        }
    }

    /// <summary>
    /// 重置滚动位置
    /// </summary>
    public void ResetScroll() //TODO: use ScrollController.Reset() ?
    {
        if (ScrollController is { OffsetX: 0, OffsetY: 0 })
            return;

        var offset = ((IScrollable)Widget).OnScroll(-ScrollController.OffsetX, -ScrollController.OffsetY);
        if (!offset.IsEmpty)
            Widget.Root!.Window.AfterScrollDone(Widget, offset);
    }
}

public abstract class ListViewBase<T> : MultiChildWidget<Widget>, IScrollable
{
    protected ListViewBase(Func<T, int, Widget> itemBuilder, IList<T>? dataSource = null,
        ListViewController<T>? controller = null)
    {
        _itemBuilder = itemBuilder;
        Controller = controller ?? new ListViewController<T>();
        Controller.AttachWidget(this);
        if (dataSource != null)
            Controller.DataSource = dataSource;
    }

    private readonly Func<T, int, Widget> _itemBuilder;
    public readonly ListViewController<T> Controller;

    internal void OnDataSourceChanged()
    {
        _children.Clear();
        if (Controller.DataSource != null)
        {
            for (var i = 0; i < Controller.DataSource.Count; i++)
            {
                _children.Add(_itemBuilder(Controller.DataSource[i], i));
            }
        }

        Relayout();
    }

    protected override void OnLayout(Size maxSize)
    {
        if (Controller.ScrollController.Direction == ScrollDirection.Vertical)
        {
            float y = 0;
            foreach (var child in _children)
            {
                child.PerformLayout(new(maxSize.Width, float.PositiveInfinity));
                child.SetLayoutLocation(0, y);
                y += child.H;
            }
        }
        else
        {
            float x = 0;
            foreach (var child in _children)
            {
                child.PerformLayout(new(float.PositiveInfinity, maxSize.Height));
                child.SetLayoutLocation(x, 0);
                x += child.W;
            }
        }

        SetLayoutSize(maxSize.Width, maxSize.Height);

        var maxOffsetX = 0f;
        var maxOffsetY = 0f;
        if (_children.Count > 0)
        {
            var lastChild = _children[^1];
            if (Controller.ScrollController.Direction == ScrollDirection.Vertical)
                maxOffsetY = Math.Max(0, lastChild.Y + lastChild.H - maxSize.Height);
            else
                maxOffsetX = Math.Max(0, lastChild.X + lastChild.W - maxSize.Width);
        }

        Controller.ScrollController.Clamp(maxOffsetX, maxOffsetY);
    }

    protected internal override void OnChildSizeChanged(Widget child, float dx, float dy, AffectsByRelayout affects)
    {
        //TODO:暂全部重新布局并设脏区域为全部重绘，可优化
        PerformLayout(AvailableSize);
        affects.Widget = this;
        affects.OldX = 0;
        affects.OldY = 0;
        affects.OldW = W;
        affects.OldH = H;
        //不需要再通知上级了
    }

    protected internal override void BeforePaint(ICanvas canvas, bool onlyTransform = false,
        IDirtyArea? dirtyArea = null)
    {
        canvas.Translate(X, Y);
        if (!onlyTransform)
        {
            canvas.Save();
            var selfBounds = Rect.FromLTWH(0, 0, W, H);
            var clipRect = dirtyArea != null ? Rect.Intersect(dirtyArea.GetRect(), selfBounds) : selfBounds;
            canvas.ClipRect(clipRect, ClipOp.Intersect, false);
        }

        if (Controller.ScrollController.Direction == ScrollDirection.Vertical)
            canvas.Translate(0, -Controller.ScrollController.OffsetY);
        else
            canvas.Translate(-Controller.ScrollController.OffsetX, 0);
    }

    protected internal override void AfterPaint(ICanvas canvas)
    {
        canvas.Restore();
        canvas.Translate(-X, -Y);
    }

    public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
    {
        if (Controller.ScrollController.Direction == ScrollDirection.Vertical)
        {
            var scrollOffsetY = Controller.ScrollController.OffsetY;
            foreach (var child in _children)
            {
                if (child.Y + child.H <= scrollOffsetY) continue; //小于上边界
                if (child.Y >= scrollOffsetY + H) break; //大于下边界

                child.BeforePaint(canvas);
                child.OnPaint(canvas);
                child.AfterPaint(canvas);
            }
        }
        else
        {
            var scrollOffsetX = Controller.ScrollController.OffsetX;
            foreach (var child in _children)
            {
                if (child.X + child.W <= scrollOffsetX) continue; //小于左边界
                if (child.X >= scrollOffsetX + W) break; //大于右边界

                child.BeforePaint(canvas);
                child.OnPaint(canvas);
                child.AfterPaint(canvas);
            }
        }
    }

    #region ====IScrollable====

    float IScrollable.ScrollOffsetX => Controller.ScrollController.OffsetX;
    float IScrollable.ScrollOffsetY => Controller.ScrollController.OffsetY;
    ScrollDirection IScrollable.ScrollDirection => Controller.ScrollController.Direction;
    ScrollBarVisibility IScrollable.ShowScrollBar => ScrollBarVisibility.Never;

    Offset IScrollable.OnScroll(float dx, float dy)
    {
        if (_children.Count == 0) return Offset.Empty;

        var lastChild = _children[_children.Count - 1];
        float maxOffsetX;
        float maxOffsetY;
        if (Controller.ScrollController.Direction == ScrollDirection.Vertical)
        {
            if (lastChild.Y + lastChild.H <= H) return Offset.Empty;

            maxOffsetX = 0f;
            maxOffsetY = lastChild.Y + lastChild.H - H;
        }
        else
        {
            if (lastChild.X + lastChild.W <= W) return Offset.Empty;

            maxOffsetX = lastChild.X + lastChild.W - W;
            maxOffsetY = 0f;
        }

        var offset = Controller.ScrollController.OnScroll(dx, dy, maxOffsetX, maxOffsetY);
        if (!offset.IsEmpty)
            Repaint();
        return offset;
    }

    #endregion
}

public sealed class ListView<T> : ListViewBase<T>
{
    public ListView(Func<T, int, Widget> itemBuilder, IList<T>? dataSource = null,
        ListViewController<T>? controller = null) : base(itemBuilder, dataSource, controller)
    {
    }
}

public sealed class ListView : ListViewBase<Widget>
{
    public ListView(Axis axis = Axis.Vertical) :
        base(static (w, _) => w, null, new ListViewController<Widget>(axis))
    {
    }
}
