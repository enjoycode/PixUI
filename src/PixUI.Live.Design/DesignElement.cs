using System;
using System.Diagnostics;
using System.Linq;

namespace PixUI.Live.Design;

/// <summary>
/// 设计时包装目标Widget
/// </summary>
[BindableWidget]
public sealed partial class DesignElement : Widget, IDroppable, IDesignElement, ISizable
{
    /// <summary>
    /// Ctor for Root DesignElement or Deserialize
    /// </summary>
    public DesignElement(DesignController controller, string slotName)
    {
        Controller = controller;
        SlotName = slotName;
        MouseRegion = new MouseRegion(opaque: false);
        MouseRegion.PointerTap += OnPointerTap;
        MouseRegion.PointerDown += OnPointerDown;
        MouseRegion.PointerMove += OnPointerMove;
        MouseRegion.HoverChanged += OnHoverChanged;

        if (SlotName == string.Empty)
        {
            Controller.RootElement = this;
            DebugLabel = "Root";
        }
    }

    /// <summary>
    /// Ctor for design time
    /// </summary>
    public DesignElement(DesignController controller, LiveWidgetMeta meta, string slotName)
        : this(controller, slotName)
    {
        if (slotName == string.Empty)
            throw new ArgumentNullException(nameof(slotName));

        ChangeMeta(meta, !meta.IsReversedWrapElement);
    }

    // private static readonly Lazy<Paragraph> _hint = new(() =>
    //     TextPainter.BuildParagraph("Drop Here", float.PositiveInfinity, 16, Colors.Gray));

    public readonly DesignController Controller;
    private bool _isSelected;
    private Widget? _child;
    private SelectedDecorator? _selectedDecorator;
    private AnchorPosition? _hoverAnchor;

    /// <summary>
    /// 当前针对上级的Slot属性名
    /// </summary>
    public string SlotName { get; }

    public LiveWidgetMeta? Meta { get; private set; }

    public LiveWidgetData Data { get; } = new();

    /// <summary>
    /// 包装的目标组件
    /// </summary>
    /// <remarks>如果是反向包装，返回的是上级</remarks>
    public Widget? Target => Meta is { IsReversedWrapElement: true } ? Parent : Child;

    public Widget? Child
    {
        get => _child;
        set
        {
            if (_child != null)
                _child.Parent = null;

            _child = value;

            if (_child != null)
            {
                _child.Parent = this;
#if DEBUG
                DebugLabel = Target?.GetType().Name;
#endif
            }

            Relayout();
        }
    }

    public MouseRegion MouseRegion { get; }

    public bool IsSelected
    {
        get => _isSelected;
        internal set
        {
            if (_isSelected == value) return;

            _isSelected = value;

            if (_isSelected)
                ShowSelectedDecorator();
            else
                HideSelectedDecorator();
        }
    }

    internal bool IsRoot => ReferenceEquals(this, Controller.RootElement);

    public bool IsContainer => Meta == null /*Root*/ || Meta.IsContainer;

    private DesignElement? ParentElement
    {
        get
        {
            if (Parent == null) return null;
            if (Parent is DesignElement parentElement)
                return parentElement;
            return Parent.Parent as DesignElement;
        }
    }

    [BindableProperty(validator: "{0} == null || {0} >= 0", listener: "Relayout")]
    public partial BindableProperty<float?> Width { get; set; }

    [BindableProperty(validator: "{0} == null || {0} >= 0", listener: "Relayout")]
    public partial BindableProperty<float?> Height { get; set; }

    protected override float? GetWidth() => Width.Value;

    protected override float? GetHeight() => Height.Value;

    #region ====Meta & Property Value====

    /// <summary>
    /// 用于删除时清除
    /// </summary>
    internal void ClearMeta()
    {
        Meta = null;
        Child = null;
        Data.Properties?.Clear();
        MouseRegion.Opaque = !IsContainer;
    }

    public void ChangeMeta(LiveWidgetMeta meta, bool makeDefaultTarget)
    {
        Meta = meta;
        Data.Properties?.Clear();
        MouseRegion.Opaque = !IsContainer;
        if (makeDefaultTarget)
        {
            var child = Meta.CreateInstance();
            if (Meta.Properties != null) //设置设计时初始化属性值
            {
                var initProps = Meta.Properties.Where(p => p.InitValue != null);
                foreach (var prop in initProps)
                {
                    var propValue = Data.SetPropertyValue(prop.Name, prop.InitValue!.Value);
                    SetPropertyValue(propValue, child);
                }
            }

            Child = child; //注意设置初始化值后再设置Child
        }
    }

    Widget IDesignElement.CreatePlaceHolder(string slotName, Size? size, LiveWidgetMeta? meta, Widget? child)
    {
        BindableProperty<float?> width = size?.Width;
        BindableProperty<float?> height = size?.Height;

        var placeHolder = meta == null
            ? new DesignElement(Controller, slotName) { Width = width, Height = height }
            : new DesignElement(Controller, meta, slotName) { Width = width, Height = height };

        if (child != null)
            placeHolder.Child = child;

        return placeHolder;
    }

    /// <summary>
    /// 初始化属性的值改变后重新创建实例
    /// </summary>
    internal void OnInitPropertyValueChanged()
    {
        if (Meta == null) throw new Exception();

        var newTarget = Meta.CreateInstance();
        //重设属性值
        if (Data.Properties != null)
        {
            foreach (var propertyValue in Data.Properties)
            {
                SetPropertyValue(propertyValue, newTarget);
            }
        }

        //必须在设置属性值后设置Child, 否则某些组件的required属性尚未初始化
        Child = newTarget;
    }

    /// <summary>
    /// 设置目标组件的运行时属性值
    /// </summary>
    public void SetPropertyValue(PropertyValue propertyValue, Widget? target = null)
    {
        target ??= Target;
        if (Meta == null || target == null) throw new Exception();

        var propMeta = Meta.GetPropertyMeta(propertyValue.Name);
        propMeta.SetRuntimeValue(Meta, target, propertyValue.Value, Controller.DesignCanvas);
    }

    /// <summary>
    /// 移除目标组件的运行时属性值（如果可以为空）
    /// </summary>
    public void RemovePropertyValue(string name)
    {
        if (Meta == null || Target == null) throw new Exception();

        //TODO: emit 优化，暂用反射
        // var propMeta = Meta.GetPropertyMeta(name);
        var propInfo = Meta.WidgetType.GetProperty(name);
        propInfo!.SetValue(Target, null);
    }

    internal void ChangeLayoutPropertyValue(string propName, float value)
    {
        SetPropertyValue(Data.SetPropertyValue(propName, value));
        Controller.NotifyLayoutPropertyChanged?.Invoke(propName);
    }

    #endregion

    #region ====Event Handler====

    private void ShowSelectedDecorator()
    {
        _selectedDecorator = new SelectedDecorator(this);
        Window?.Overlay?.Show(_selectedDecorator);
    }

    private void HideSelectedDecorator()
    {
        if (_selectedDecorator == null) return;

        (_selectedDecorator.Parent as Overlay)?.Remove(_selectedDecorator);
        _selectedDecorator.Dispose();
        _selectedDecorator = null;
    }

    private void OnHoverChanged(bool isHover)
    {
        if (!isHover && IsSelected)
            if (Window?.Cursors is { } cursors) cursors.SetCursor(cursors.Arrow); //reset cursor for anchor
    }

    private void OnPointerTap(PointerEvent e)
    {
        e.IsHandled = true;
        Controller.Select(this);
    }

    private void OnPointerDown(PointerEvent e)
    {
        e.IsHandled = true;
        if (e.Buttons == PointerButtons.Right)
            Controller.ShowContextMenu(this);
    }

    private void OnPointerMove(PointerEvent e)
    {
        if (e.Buttons == PointerButtons.None)
        {
            if (IsSelected)
            {
                var cursors = Window?.Cursors;
                cursors?.SetCursor(cursors.Arrow);
                _hoverAnchor = null;
                foreach (var pos in Enum.GetValues<AnchorPosition>())
                {
                    if (GetAnchorRect(pos).Contains(e.X, e.Y))
                    {
                        _hoverAnchor = pos;
                        if (pos == AnchorPosition.MiddleLeft || pos == AnchorPosition.MiddleRight)
                            cursors?.SetCursor(cursors.ResizeLR);
                        else
                            cursors?.SetCursor(cursors.ResizeUD);
                        break;
                    }
                }
            }
        }
        else if (e.Buttons == PointerButtons.Left)
        {
            //先判断是否移动Anchor
            if (_hoverAnchor.HasValue)
            {
                Resize(_hoverAnchor.Value, e.DeltaX, e.DeltaY);
            }
            else
            {
                //再移动元素
                var cmd = new MoveElementsCommand(e.DeltaX, e.DeltaY);
                cmd.Run(Controller);
            }

            e.IsHandled = true;
        }
    }

    #endregion

    #region ====Add Element====

    public void AddElement(LiveWidgetMeta meta, Point local)
    {
        //是否根节点或用于占位的Slot
        if (Meta == null)
        {
            AddToPlaceholder(meta);
            return;
        }

        //非容器退出
        if (!Meta.IsContainer) return;

        //获取默认的Slot
        var defaultSlot = Meta.DefaultSlot;
        switch (defaultSlot.ContainerType)
        {
            case ContainerType.MultiChild:
                AddToMultiSlot(defaultSlot, meta, local);
                break;
            case ContainerType.SingleChild:
                AddToSingleSlot(defaultSlot, meta);
                break;
            default:
                AddToReversedSlot(defaultSlot, meta);
                break;
        }
    }

    private void AddToPlaceholder(LiveWidgetMeta meta)
    {
        if (meta.IsReversedWrapElement) //eg: add Expanded to Row's placeholder
        {
            var parentElement = Parent?.Parent as DesignElement;
            if (parentElement == null || !parentElement.Meta!.IsContainer) return;
            var parentDefaultSlot = parentElement.Meta.DefaultSlot;
            if (parentDefaultSlot.ContainerType != ContainerType.MultiChild) return;

            var childWidget = meta.CreateInstance();
            var childElement = new DesignElement(Controller, meta, parentDefaultSlot.PropertyName);
            var childDefaultSlot = meta.DefaultSlot;
            childDefaultSlot.TrySetChild(childWidget, childElement);

            parentDefaultSlot.TryReplaceChild(parentElement.Target!, this, childWidget);
            meta.OnAddToCanvas?.Invoke(childElement);
            parentElement.Relayout();
            Controller.Select(childElement);
        }
        else
        {
            Width = Height = new BindableProperty<float?>(null); //需要清除占位大小
            ChangeMeta(meta, !meta.IsReversedWrapElement);
            meta.OnAddToCanvas?.Invoke(this);
            Controller.OnSelectionChanged(); //强制刷新属性面板
        }

        Controller.RaiseOutlineChanged();
    }

    private void AddToMultiSlot(ContainerSlot defaultSlot, LiveWidgetMeta meta, Point local, int? insertIndex = null)
    {
        Widget childToBeAdded;
        DesignElement childElement;

        //TODO:暂简单特殊处理添加非Positioned至Stack内
        if (Meta!.WidgetType == typeof(Stack) && meta.WidgetType != typeof(Positioned))
        {
            childElement = new DesignElement(Controller, meta, nameof(Positioned.Child));
            var positionedMeta = LiveWidgetManager.GetByName(nameof(Positioned));
            var positionedElement = new DesignElement(Controller, positionedMeta, defaultSlot.PropertyName)
                { Child = childElement };
            childToBeAdded = new Positioned { Child = positionedElement, Left = local.X, Top = local.Y };
        }
        else if (meta.IsReversedWrapElement)
        {
            // eg: add Expanded to Row
            childToBeAdded = meta.CreateInstance();
            childElement = new DesignElement(Controller, meta, defaultSlot.PropertyName);
            meta.DefaultSlot.SetChild(childToBeAdded, childElement);
        }
        else
        {
            childToBeAdded = childElement = new DesignElement(Controller, meta, defaultSlot.PropertyName);
        }

        var ok = insertIndex.HasValue
            ? defaultSlot.TryInsertChild(Target!, childToBeAdded, insertIndex.Value)
            : defaultSlot.TryAddChild(Target!, childToBeAdded);
        meta.OnAddToCanvas?.Invoke(childElement);

        if (ok)
        {
            Relayout();
            Controller.Select(childElement);
            Controller.RaiseOutlineChanged();
        }
    }

    private void AddToSingleSlot(ContainerSlot defaultSlot, LiveWidgetMeta meta)
    {
        var newChild = new DesignElement(Controller, meta, defaultSlot.PropertyName);
        var ok = defaultSlot.TrySetChild(Target!, newChild);
        meta.OnAddToCanvas?.Invoke(newChild);
        if (ok)
        {
            Relayout();
            Controller.Select(newChild);
            Controller.RaiseOutlineChanged();
        }
    }

    private void AddToReversedSlot(ContainerSlot defaultSlot, LiveWidgetMeta meta)
    {
        //eg: add a widget to Expanded in Row
        var newChild = new DesignElement(Controller, meta, defaultSlot.PropertyName);
        Child = newChild;
        meta.OnAddToCanvas?.Invoke(newChild);
        Parent?.Parent?.Relayout(); //暂强制重布局上级的上级
        Controller.Select(newChild);
        Controller.OnSelectionChanged();
    }

    #endregion

    #region ====Resize====

    private const string LEFT = "Left";
    private const string TOP = "Top";
    private const string RIGHT = "Right";
    private const string BOTTOM = "Bottom";
    private const string WIDTH = "Width";
    private const string HEIGHT = "Height";

    private void Resize(AnchorPosition pos, float dx, float dy)
    {
        if (Target == null) return; //不允许Resize占位用的组件
        if (Meta is { IsReversedWrapElement: true }) return; //暂不允许
        if (Meta is { IsSizable: false }) return;

        DesignElement? parentPositioned = null;
        if (Parent is DesignElement { Target: Positioned } parent)
            parentPositioned = parent;

        switch (pos)
        {
            case AnchorPosition.MiddleLeft:
                ResizeLeft(parentPositioned, dx);
                break;
            case AnchorPosition.MiddleRight:
                ResizeRight(parentPositioned, dx);
                break;
            case AnchorPosition.TopMiddle:
                ResizeTop(parentPositioned, dy);
                break;
            case AnchorPosition.BottomMiddle:
                ResizeBottom(parentPositioned, dy);
                break;
        }
    }

    private void ResizeLeft(DesignElement? parentPositioned, float dx)
    {
        if (dx == 0) return;

        var oldWidth = Data.TryGetPropertyValue(WIDTH, out var width)
            ? (float)width!.Value.Value!
            : Target!.W;
        var newWidth = oldWidth - dx;
        if (parentPositioned == null)
        {
            ChangeLayoutPropertyValue(WIDTH, newWidth); //设置自身的宽度
        }
        else
        {
            var hasLeft = parentPositioned.Data.TryGetPropertyValue(LEFT, out var left);
            var hasRight = parentPositioned.Data.TryGetPropertyValue(RIGHT, out _);
            if (hasLeft && hasRight)
            {
                //Left与Right都有值仅调整Left
                parentPositioned.ChangeLayoutPropertyValue(LEFT, ((float)left!.Value.Value!) + dx);
            }
            else if (hasLeft)
            {
                //仅Left有值调整Left并修改宽度
                ChangeLayoutPropertyValue(WIDTH, newWidth);
                parentPositioned.ChangeLayoutPropertyValue(LEFT, ((float)left!.Value.Value!) + dx);
            }
            else
            {
                //仅Right有值修改宽度
                ChangeLayoutPropertyValue(WIDTH, newWidth);
            }
        }
    }

    private void ResizeRight(DesignElement? parentPositioned, float dx)
    {
        if (dx == 0) return;

        var oldWidth = Data.TryGetPropertyValue(WIDTH, out var width)
            ? (float)width!.Value.Value!
            : Target!.W;
        var newWidth = oldWidth + dx;
        if (parentPositioned == null)
        {
            ChangeLayoutPropertyValue(WIDTH, newWidth); //设置自身的宽度
        }
        else
        {
            var hasLeft = parentPositioned.Data.TryGetPropertyValue(LEFT, out _);
            var hasRight = parentPositioned.Data.TryGetPropertyValue(RIGHT, out var right);
            if (hasLeft && hasRight)
            {
                //Left与Right都有值仅调整Right
                parentPositioned.ChangeLayoutPropertyValue(RIGHT, ((float)right!.Value.Value!) - dx);
            }
            else if (hasRight)
            {
                //仅Right有值调整Right并修改宽度
                ChangeLayoutPropertyValue(WIDTH, newWidth);
                parentPositioned.ChangeLayoutPropertyValue(RIGHT, ((float)right!.Value.Value!) - dx);
            }
            else
            {
                //仅Left有值修改宽度
                ChangeLayoutPropertyValue(WIDTH, newWidth);
            }
        }
    }

    private void ResizeTop(DesignElement? parentPositioned, float dy)
    {
        if (dy == 0) return;

        var oldHeight = Data.TryGetPropertyValue(HEIGHT, out var height)
            ? (float)height!.Value.Value!
            : Target!.H;
        var newHeight = oldHeight - dy;
        if (parentPositioned == null)
        {
            ChangeLayoutPropertyValue(HEIGHT, newHeight); //设置自身的高度
        }
        else
        {
            var hasTop = parentPositioned.Data.TryGetPropertyValue(TOP, out var top);
            var hasBottom = parentPositioned.Data.TryGetPropertyValue(BOTTOM, out _);
            if (hasTop && hasBottom)
            {
                parentPositioned.ChangeLayoutPropertyValue(TOP, ((float)top!.Value.Value!) + dy);
            }
            else if (hasTop)
            {
                ChangeLayoutPropertyValue(HEIGHT, newHeight);
                parentPositioned.ChangeLayoutPropertyValue(TOP, ((float)top!.Value.Value!) + dy);
            }
            else
            {
                ChangeLayoutPropertyValue(HEIGHT, newHeight);
            }
        }
    }

    private void ResizeBottom(DesignElement? parentPositioned, float dy)
    {
        if (dy == 0) return;

        var oldHeight = Data.TryGetPropertyValue(HEIGHT, out var height)
            ? (float)height!.Value.Value!
            : Target!.H;
        var newHeight = oldHeight + dy;
        if (parentPositioned == null)
        {
            ChangeLayoutPropertyValue(HEIGHT, newHeight);
        }
        else
        {
            var hasTop = parentPositioned.Data.TryGetPropertyValue(TOP, out _);
            var hasBottom = parentPositioned.Data.TryGetPropertyValue(BOTTOM, out var bottom);
            if (hasTop && hasBottom)
            {
                parentPositioned.ChangeLayoutPropertyValue(BOTTOM, ((float)bottom!.Value.Value!) - dy);
            }
            else if (hasBottom)
            {
                ChangeLayoutPropertyValue(HEIGHT, newHeight);
                parentPositioned.ChangeLayoutPropertyValue(BOTTOM, ((float)bottom!.Value.Value!) - dy);
            }
            else
            {
                ChangeLayoutPropertyValue(HEIGHT, newHeight);
            }
        }
    }

    #endregion

    #region ====DragDrop====

    public bool AllowDrop(DragEvent dragEvent)
    {
        if (Meta == null) // is a placeholder
        {
            dragEvent.DropPosition = DropPosition.In;
            return true;
        }

        if (Meta is { IsContainer: true })
        {
            dragEvent.DropEffect = DropEffect.Copy;
            return true;
        }

        var parentElement = ParentElement;
        if (parentElement != null && parentElement.Meta!.DefaultSlot.ContainerType == ContainerType.MultiChild)
        {
            dragEvent.DropEffect = DropEffect.Copy;
            return true;
        }

        return false;
    }

    public void OnDragOver(DragEvent dragEvent, Point local)
    {
        dragEvent.DropEffect = DropEffect.Copy;

        if (Meta == null)
        {
            dragEvent.DropPosition = DropPosition.In;
            return;
        }

        if (Meta.IsContainer)
        {
            dragEvent.DropPosition = DropPosition.In;
            // var layoutAxis = Meta.DefaultSlot.LayoutAxis;
            // if (layoutAxis is ChildrenLayoutAxis.None or ChildrenLayoutAxis.Positioned)
            // {
            //     dragEvent.DropPosition = DropPosition.In;
            // }
        }
        else
        {
            var parentMeta = ParentElement!.Meta!;
            var layoutAxis = parentMeta.DefaultSlot.LayoutAxis;
            if (layoutAxis == ChildrenLayoutAxis.Horizontal)
            {
                var posOffset = W / 4;
                if (local.X < posOffset)
                    dragEvent.DropPosition = DropPosition.Left;
                else if (local.X > W - posOffset)
                    dragEvent.DropPosition = DropPosition.Right;
                else
                    dragEvent.DropEffect = DropEffect.None;
            }
            else if (layoutAxis == ChildrenLayoutAxis.Vertical)
            {
                var posOffset = H / 4;
                if (local.Y < posOffset)
                    dragEvent.DropPosition = DropPosition.Upper;
                else if (local.Y > H - posOffset)
                    dragEvent.DropPosition = DropPosition.Under;
                else
                    dragEvent.DropEffect = DropEffect.None;
            }
            else
            {
                dragEvent.DropEffect = DropEffect.None;
            }
        }
    }

    public void OnDragLeave(DragEvent dragEvent) { }

    public void OnDrop(DragEvent dragEvent, Point local)
    {
        if (dragEvent.DropEffect == DropEffect.None)
            return;
        if (dragEvent.TransferItem is not TreeNode<ToolboxNode> toolboxItem)
            return;

        var widgetMeta = toolboxItem.Data.LiveWidgetMeta!;
        if (dragEvent.DropPosition == DropPosition.In)
        {
            AddElement(widgetMeta, local);
        }
        else if (dragEvent.DropPosition is DropPosition.Left or DropPosition.Upper)
        {
            var insertIndex = Parent!.IndexOfChild(this);
            ParentElement!.AddToMultiSlot(ParentElement.Meta!.DefaultSlot, widgetMeta, local, insertIndex);
        }
        else if (dragEvent.DropPosition is DropPosition.Right or DropPosition.Under)
        {
            var insertIndex = Parent!.IndexOfChild(this) + 1;
            ParentElement!.AddToMultiSlot(ParentElement.Meta!.DefaultSlot, widgetMeta, local, insertIndex);
        }
    }

    #endregion

    #region ====Widget Overrides====

    protected override void OnMounted()
    {
        base.OnMounted();
        if (_isSelected)
            ShowSelectedDecorator();
    }

    protected override void OnUnmounted()
    {
        HideSelectedDecorator();
        base.OnUnmounted();
    }

    public override void VisitChildren<TVisitor>(ref TVisitor visitor)
    {
        if (Child != null) visitor.Visit(Child);
    }

    protected internal override bool HitTest(float x, float y, HitTestResult result)
    {
        if (!ContainsPoint(x, y)) return false;

        result.Add(this);

        if (IsContainer) //如果非容器组件，不检测包装目标
        {
            var visitor = new HitTestChildrenVisitor(this, x, y, result);
            VisitChildren(ref visitor);
        }

        return true;
    }

    protected override void OnLayout(Size maxSize)
    {
        if (Child == null)
        {
            SetLayoutSize(maxSize.Width, maxSize.Height); //仅设置占位宽高
            return;
        }

        Child.PerformLayout(AvailableSize); //始终为允许的宽高
        SetLayoutSize(Child.W, Child.H);
    }

    protected internal override void OnChildSizeChanged(Widget child, float dx, float dy, AffectsByRelayout affects)
    {
        Debug.Assert(AutoSize);

        if (IsRoot) return;

        var oldWidth = W;
        var oldHeight = H;
        SetLayoutSize(child.W, child.H); //直接更新自己的大小

        TryNotifyParentIfSizeChanged(oldWidth, oldHeight, affects);
    }

    public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
    {
        DrawBackground(canvas);

        if (Child != null)
            base.OnPaint(canvas, area);
        else
            DrawPlaceholder(canvas);
    }

    private void DrawBackground(ICanvas canvas)
    {
        if (!IsRoot) return;

        if (Controller.BackgroundImage != null)
        {
            canvas.DrawImage(Controller.BackgroundImage, Rect.FromLTWH(0, 0, W, H)); //暂填满
        }
    }

    private void DrawPlaceholder(ICanvas canvas)
    {
        using var dash = PathEffect.CreateDash(new[] { 5f, 5f }, 10);
        var paint = PixUI.Paint.Shared(Colors.Gray, PaintStyle.Stroke);
        paint.IsAntialias = true;
        paint.PathEffect = dash;
        canvas.DrawRect(Rect.FromLTWH(0.5f, 0.5f, W - 1, H - 1), paint);
        canvas.DrawLine(0, 0, W, H, paint);
        canvas.DrawLine(W, 0, 0, H, paint);

        // var paragraph = _hint.Value;
        // canvas.DrawParagraph(paragraph, (W - paragraph.MaxIntrinsicWidth) / 2f, (H - paragraph.Height) / 2f);
    }

    internal Rect GetAnchorRect(AnchorPosition position)
    {
        //TopLeft
        //Rect.FromLTWH(0 - anchorSize / 2, 0 - anchorSize / 2, anchorSize, anchorSize)
        //TopRight
        //Rect.FromLTWH(W - anchorSize / 2, 0 - anchorSize / 2, anchorSize, anchorSize)
        //BottomLeft
        //Rect.FromLTWH(0 - anchorSize / 2, H - anchorSize / 2, anchorSize, anchorSize)
        //BottomRight
        //Rect.FromLTWH(W - anchorSize / 2, H - anchorSize / 2, anchorSize, anchorSize)

        var scaleRatio = Controller.Zoom.Value / 100f;
        var anchorSize = 10f * scaleRatio;

        return position switch
        {
            AnchorPosition.TopMiddle => Rect.FromLTWH(W / 2 - anchorSize / 2, 0 - anchorSize / 2, anchorSize,
                anchorSize),
            AnchorPosition.MiddleLeft => Rect.FromLTWH(0 - anchorSize / 2, H / 2 - anchorSize / 2, anchorSize,
                anchorSize),
            AnchorPosition.MiddleRight => Rect.FromLTWH(W - anchorSize / 2, H / 2 - anchorSize / 2, anchorSize,
                anchorSize),
            AnchorPosition.BottomMiddle => Rect.FromLTWH(W / 2 - anchorSize / 2, H - anchorSize / 2, anchorSize,
                anchorSize),
            _ => throw new ArgumentOutOfRangeException(nameof(position), position, null)
        };
    }

    #endregion
}