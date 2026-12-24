namespace PixUI;

public delegate Widget PopupTransitionBuilder(Animation<double> animation, Widget child, Offset? origin);

[BindableWidget]
public abstract partial class Popup : Widget, IEventHook, ISizable
{
    protected Popup(Overlay overlay)
    {
        Overlay = overlay;
    }

    internal readonly Overlay Overlay;
    protected internal readonly FocusManager FocusManager = new();
    protected virtual bool IsDialog => false;
    private PopupTransitionWrap? _transition;
    private PopupProxy? _proxy;
    internal AnimationController? AnimationController => _transition?.AnimationController;

    /// <summary>
    /// 弹出纠正X坐标适配窗体宽度
    /// </summary>
    public bool AutoFitInWindowWidth { get; set; }
    
    [BindableProperty(validator: "{0} >= 0", listener: "Relayout")]
    public partial BindableProperty<float?> Width { get; set; }

    [BindableProperty(validator: "{0} >= 0", listener: "Relayout")]
    public partial BindableProperty<float?> Height { get; set; }
    
    protected override float? GetWidth() => Width.Value;
    
    protected override float? GetHeight() => Height.Value;

    /// <summary>
    /// 默认的沿Y缩放的打开动画
    /// </summary>
    public static readonly PopupTransitionBuilder DefaultTransitionBuilder =
        (animation, child, origin) => new ScaleYTransition(animation, origin)
        {
            Child = child
        };

    /// <summary>
    /// 默认的对话框打开关闭动画
    /// </summary>
    public static readonly PopupTransitionBuilder DialogTransitionBuilder = (animation, child, origin) =>
    {
        var curve = new CurvedAnimation(animation, Curves.EaseInOutCubic);
        var offsetAnimation = new OffsetTween(new Offset(0, -0.1f), new Offset(0, 0)).Animate(curve);
        return new SlideTransition(offsetAnimation)
        {
            Child = child //new FadeTransition(curve) { Child = child }
        };
    };

    public void UpdatePosition(float x, float y)
    {
        SetLayoutLocation(x, y);
        Repaint();
    }

    /// <summary>
    /// 简化方法显示Popup
    /// </summary>
    public static Popup Show(Widget child, Widget relativeTo,
        Offset? relativeOffset = null, PopupTransitionBuilder? transitionBuilder = null)
    {
        //定位 Overlay；锚点未挂载时抛带说明异常
        var overlay = relativeTo.Window?.Overlay ?? throw new InvalidOperationException(
            "Popup.Show requires a mounted anchor widget (explicit window anchor)");
        var popup = new SingleChildPopup(child, overlay);
        popup.Show(relativeTo, relativeOffset, transitionBuilder);
        return popup;
    }

    public void Show(Widget? relativeTo = null,
        Offset? relativeOffset = null, PopupTransitionBuilder? transitionBuilder = null)
    {
        Widget target = this;

        //先计算显示位置
        Offset? origin = null;
        var winX = 0f;
        var winY = 0f;
        var winWidth = Overlay.Owner.Width;
        var winHeight = Overlay.Owner.Height;

        if (relativeTo != null)
        {
            var winPt = relativeTo.LocalToWindow(0, 0);
            var offsetX = relativeOffset?.Dx ?? 0;
            var offsetY = relativeOffset?.Dy ?? 0;

            _proxy = new PopupProxy(this); //构建占位并计算布局
            target = _proxy;
            //纠正X+W超出屏幕宽度
            if (AutoFitInWindowWidth && winPt.X + offsetX + W > winWidth)
                offsetX -= winPt.X + offsetX + W - winWidth;

            var popupHeight = H;
            //暂简单支持向下或向上弹出
            if (winPt.Y + relativeTo.H + offsetY + popupHeight > winHeight)
            {
                //向上弹出
                winX = winPt.X + offsetX;
                winY = winPt.Y - offsetY - popupHeight;
                origin = new Offset(0, popupHeight);
            }
            else
            {
                //向下弹出
                winX = winPt.X + offsetX;
                winY = winPt.Y + relativeTo.H + offsetY;
                //origin = new Offset(0, 0);
            }
        }

        if (transitionBuilder != null)
        {
            _proxy ??= new PopupProxy(this);
            _transition = new PopupTransitionWrap(Overlay, IsDialog, _proxy, origin, transitionBuilder);
            _transition.Forward();
            target = _transition;
        }

        if (relativeTo != null)
            target.SetLayoutLocation(winX, winY);
        else if (IsDialog)
            target.SetLayoutLocation((winWidth - W) / 2f, (winHeight - H) / 2f);

        Overlay.Owner.EventHookManager.Add(this);
        Overlay.Owner.FocusManagerStack.Push(FocusManager);
        Overlay.Show(target);
    }

    public void Hide( /*TODO:TransitionBuilder*/)
    {
        Overlay.Owner.EventHookManager.Remove(this);
        Overlay.Owner.FocusManagerStack.Remove(FocusManager);
        if (_transition != null)
        {
            _transition.Reverse();
        }
        else if (_proxy != null)
        {
            Overlay.Remove(_proxy);
            _proxy = null;
        }
        else
        {
            Overlay.Remove(this);
        }
    }

    public virtual EventPreviewResult PreviewEvent(EventType type, object? e)
    {
        return EventPreviewResult.NotProcessed;
    }
}

internal sealed class PopupTransitionWrap : SingleChildWidget
{
    internal PopupTransitionWrap(Overlay overlay, bool isDialog,
        PopupProxy proxy, Offset? origin,
        PopupTransitionBuilder transitionBuilder)
    {
        _overlay = overlay;
        _isDialog = isDialog;
        AnimationController = new AnimationController(100);
        AnimationController.StatusChanged += OnAnimationStateChanged;

        Child = transitionBuilder(AnimationController, proxy, origin);
    }

    internal readonly AnimationController AnimationController;
    private readonly Overlay _overlay;
    private readonly bool _isDialog;

    internal void Forward() => AnimationController.Forward();

    internal void Reverse() => AnimationController.Reverse();

    private void OnAnimationStateChanged(AnimationStatus status)
    {
        if (status == AnimationStatus.Completed)
        {
            _overlay.Owner.NewHitTestForPopup(); //打开后强制重新HitTest,考虑优化
        }
        else if (status == AnimationStatus.Dismissed)
        {
            _overlay.Remove(this);
            _overlay.Owner.NewHitTestForPopup(); //关闭后强制重新HitTest,考虑优化
        }
    }

    protected internal override bool HitTest(float x, float y, HitTestResult result)
    {
        if (_isDialog)
        {
            //always hit dialog
            result.Add(this);
            HitTestChild(Child!, x, y, result);
            return true;
        }

        return base.HitTest(x, y, result);
    }

    protected override void DisposeInternal()
    {
        AnimationController.Dispose();
        base.DisposeInternal();
    }
}

/// <summary>
/// 相当于Popup的占位，布局时不用再计算Popup
/// </summary>
internal sealed class PopupProxy : Widget
{
    internal PopupProxy(Popup popup)
    {
        _popup = popup;
        _popup.Parent = this;

        //直接布局方便计算显示位置，后续不用再计算
        popup.PerformLayout(new(popup.Overlay.Owner.Width, popup.Overlay.Owner.Height));
    }

    private readonly Popup _popup;

    public override void VisitChildren<TVisitor>(ref TVisitor visitor) => visitor.Visit(_popup);

    public override bool ContainsPoint(float x, float y) => _popup.ContainsPoint(x, y);

    protected internal override bool HitTest(float x, float y, HitTestResult result)
    {
        if (!ContainsPoint(x, y)) return false;

        result.Add(this); //需要，子级有IMouseRegion的OnTap判断错误
        _popup.HitTest(x - _popup.X, y - _popup.Y, result); //_popup可能移动过位置
        return true;
    }

    protected override void OnLayout(Size maxSize)
    {
        //popup已经布局过,只需要设置自身大小等于popup的大小
        SetLayoutSize(_popup.W, _popup.H);
    }

    protected override void OnUnmounted()
    {
        _popup.Parent = null;
        base.OnUnmounted();
    }
}

internal sealed class ScaleYTransition : Transform //TODO: 整合
{
    public ScaleYTransition(Animation<double> animation, Offset? origin = null)
        : base(Matrix4.CreateScale(1, (float)animation.Value, 1), origin, false)
    {
        _animation = animation;
        _animation.ValueChanged += OnAnimationValueChanged;
    }

    private readonly Animation<double> _animation;

    private void OnAnimationValueChanged() =>
        SetTransform(Matrix4.CreateScale(1, (float)_animation.Value, 1));
}