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
            OnCollectionChanged(NotifyCollectionChangedAction.Reset, 0, 0);
        }
    }
    
    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.Action is NotifyCollectionChangedAction.Replace)
        {
            OnItemsReplaced(e.NewStartingIndex, e.NewItems?.Count ?? 0);
            return;
        }

        if (e.Action is NotifyCollectionChangedAction.Move)
        {
            OnItemsMoved(e.OldStartingIndex, e.NewStartingIndex, e.OldItems?.Count ?? 0);
            return;
        }

        var (changedIndex, changedCount) = e.Action switch
        {
            NotifyCollectionChangedAction.Add => (e.NewStartingIndex, e.NewItems?.Count ?? 0),
            NotifyCollectionChangedAction.Remove => (e.OldStartingIndex, e.OldItems?.Count ?? 0),
            _ => (0, 0)
        };
        OnCollectionChanged(e.Action, changedIndex, changedCount);
    }

    private void OnItemsReplaced(int startingIndex, int count)
    {
        if (Widget == null!) return;
        Widget.OnItemsReplaced(startingIndex, count);
    }

    private void OnItemsMoved(int oldStartingIndex, int newStartingIndex, int count)
    {
        if (Widget == null!) return;
        Widget.OnItemsMoved(oldStartingIndex, newStartingIndex, count);
    }

    private void OnCollectionChanged(NotifyCollectionChangedAction action, int changedIndex, int changedCount)
    {
        if (Widget == null!) return;

        switch (action)
        {
            case NotifyCollectionChangedAction.Add when changedCount > 0:
                Widget.OnItemsAdded(changedIndex, changedCount);
                break;
            case NotifyCollectionChangedAction.Remove when changedCount > 0:
                Widget.OnItemsRemoved(changedIndex, changedCount);
                break;
            default:
                Widget.OnDataSourceChanged();
                break;
        }
    }
    
    /// <summary>
    /// 添加元素并局部刷新：仅构建新增的子组件
    /// </summary>
    /// <param name="item"></param>
    public void Add(T item)
    {
        DataSource ??= new List<T>();
        DataSource.Add(item);
        if (DataSource is not INotifyCollectionChanged)
            OnCollectionChanged(NotifyCollectionChangedAction.Add, DataSource.Count - 1, 1);
    }
    
    /// <summary>
    /// 删除元素并局部刷新：移除指定元素对应的子组件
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
    /// 删除元素并局部刷新：仅移除对应索引的子组件
    /// </summary>
    public void RemoveAt(int index)
    {
        if (DataSource == null) throw new Exception("DataSource is empty.");
        if (index < 0 || index >= DataSource.Count)
            throw new ArgumentOutOfRangeException(nameof(index));
        
        DataSource.RemoveAt(index);
        if (DataSource is not INotifyCollectionChanged)
            OnCollectionChanged(NotifyCollectionChangedAction.Remove, index, 1);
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

    /// <summary>
    /// 局部更新：仅构建新增的子组件并插入到对应位置，然后重新计算子组件位置并重绘
    /// </summary>
    /// <remarks>
    /// 子组件与数据源不同步时回退为全量重建；
    /// itemBuilder的index参数仅在构建时传入，已存在的子组件不会因索引变化而重建。
    /// </remarks>
    internal void OnItemsAdded(int startingIndex, int count)
    {
        var dataSource = Controller.DataSource;
        if (dataSource == null || count <= 0 || startingIndex < 0
            || _children.Count != dataSource.Count - count
            || startingIndex + count > dataSource.Count)
        {
            OnDataSourceChanged();
            return;
        }

        for (var i = 0; i < count; i++)
        {
            var index = startingIndex + i;
            var child = _itemBuilder(dataSource[index], index);
            LayoutNewItem(child);
            _children.Insert(index, child);
        }

        RecalcChildrenLocation();
        Repaint();
    }

    /// <summary>
    /// 局部更新：仅移除被删除的子组件，然后重新计算子组件位置并重绘
    /// </summary>
    /// <remarks>子组件与数据源不同步时回退为全量重建。</remarks>
    internal void OnItemsRemoved(int startingIndex, int count)
    {
        var dataSource = Controller.DataSource;
        if (dataSource == null || count <= 0 || startingIndex < 0
            || _children.Count != dataSource.Count + count
            || startingIndex + count > _children.Count)
        {
            OnDataSourceChanged();
            return;
        }

        for (var i = startingIndex + count - 1; i >= startingIndex; i--)
            _children.RemoveAt(i);

        RecalcChildrenLocation();
        Repaint();
    }

    /// <summary>
    /// 局部更新：仅重新构建被替换范围内的子组件，然后重新计算子组件位置并重绘
    /// </summary>
    /// <remarks>
    /// 子组件与数据源不同步时回退为全量重建；
    /// itemBuilder的index参数仅在构建时传入，未受影响的子组件不会重建。
    /// </remarks>
    internal void OnItemsReplaced(int startingIndex, int count)
    {
        var dataSource = Controller.DataSource;
        if (dataSource == null || count <= 0 || startingIndex < 0
            || _children.Count != dataSource.Count
            || startingIndex + count > dataSource.Count)
        {
            OnDataSourceChanged();
            return;
        }

        for (var i = 0; i < count; i++)
        {
            var index = startingIndex + i;
            var child = _itemBuilder(dataSource[index], index);
            LayoutNewItem(child);
            _children[index] = child;
        }

        RecalcChildrenLocation();
        Repaint();
    }

    /// <summary>
    /// 局部更新：仅移动子组件位置而不重新构建，然后重新计算子组件位置并重绘
    /// </summary>
    /// <remarks>子组件与数据源不同步时回退为全量重建。</remarks>
    internal void OnItemsMoved(int oldStartingIndex, int newStartingIndex, int count)
    {
        var dataSource = Controller.DataSource;
        if (dataSource == null || count <= 0
            || oldStartingIndex < 0 || newStartingIndex < 0
            || _children.Count != dataSource.Count
            || oldStartingIndex + count > _children.Count
            || newStartingIndex + count > dataSource.Count)
        {
            OnDataSourceChanged();
            return;
        }

        if (oldStartingIndex != newStartingIndex)
            _children.MoveItems(oldStartingIndex, newStartingIndex, count);

        RecalcChildrenLocation();
        Repaint();
    }

    /// <summary>
    /// 按当前滚动方向为新增的子组件执行布局计算
    /// </summary>
    private void LayoutNewItem(Widget child)
    {
        if (Controller.ScrollController.Direction == ScrollDirection.Vertical)
            child.PerformLayout(new(W, float.PositiveInfinity));
        else
            child.PerformLayout(new(float.PositiveInfinity, H));
    }

    /// <summary>
    /// 子组件增删改移或尺寸变化后重新计算各子组件的布局位置，并夹紧滚动偏移
    /// </summary>
    private void RecalcChildrenLocation()
    {
        if (Controller.ScrollController.Direction == ScrollDirection.Vertical)
        {
            float y = 0;
            foreach (var child in _children)
            {
                child.SetLayoutLocation(0, y);
                y += child.H;
            }

            var maxOffsetY = 0f;
            if (_children.Count > 0)
            {
                var lastChild = _children[^1];
                maxOffsetY = Math.Max(0, lastChild.Y + lastChild.H - H);
            }

            Controller.ScrollController.Clamp(0, maxOffsetY);
        }
        else
        {
            float x = 0;
            foreach (var child in _children)
            {
                child.SetLayoutLocation(x, 0);
                x += child.W;
            }

            var maxOffsetX = 0f;
            if (_children.Count > 0)
            {
                var lastChild = _children[^1];
                maxOffsetX = Math.Max(0, lastChild.X + lastChild.W - W);
            }

            Controller.ScrollController.Clamp(maxOffsetX, 0);
        }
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
        //子组件的新尺寸已由自身布局计算完成，此处只需重新计算各子组件位置并夹紧滚动偏移
        RecalcChildrenLocation();
        //TODO:脏区域可缩小为受影响区域，暂用全部区域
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
