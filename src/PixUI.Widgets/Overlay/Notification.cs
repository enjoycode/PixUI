using System.Collections.Generic;
using System.Threading.Tasks;

namespace PixUI;

internal sealed class NotificationEntry : SingleChildWidget
{
    private readonly AnimationController _controller = new(100);

    public NotificationEntry(Icon icon, Text text, Color bgColor)
    {
        _controller.ValueChanged += OnAnimationValueChanged;
        _controller.StatusChanged += OnAnimationStateChanged;

        Child = new Card
        {
            Width = 280,
            Color = bgColor,
            Child = new Row(VerticalAlignment.Middle, 5)
            {
                Children =
                {
                    icon,
                    new Expanded() { Child = text },
                    new Button(null, MaterialIcons.Close)
                    {
                        Fill = ButtonFill.Transparent, Shape = ButtonShape.Pills,
                        OnTap = _ => _controller.Reverse()
                    }
                }
            }
        };
    }

    private void OnAnimationValueChanged()
    {
        var offsetX = Window!.Width - W * _controller.Value;
        SetLayoutLocation((float)offsetX, Y);
        Repaint();
    }

    private void OnAnimationStateChanged(AnimationStatus status)
    {
        if (status == AnimationStatus.Completed)
            StartHide();
        else if (status == AnimationStatus.Dismissed)
            ((Notification)Parent!).RemoveEntry(this);
    }

    private async void StartHide()
    {
        await Task.Delay(3000);
        _controller.Reverse();
    }

    internal void StartShow()
    {
        _controller.Forward();
    }

    protected override void DisposeInternal()
    {
        _controller.Dispose();
        base.DisposeInternal();
    }
}

public sealed class Notification : Popup
{
    private const float _firstOffset = 10f;
    private const float _sepSpace = 2f;

    private Notification(Overlay overlay) : base(overlay) { }

    private readonly List<NotificationEntry> _children = [];

    internal void RemoveEntry(NotificationEntry entry)
    {
        var index = _children.IndexOf(entry);
        var entryHeight = entry.H;
        for (var i = index + 1; i < _children.Count; i++)
        {
            _children[i].SetLayoutLocation(_children[i].X, _children[i].Y - entryHeight);
        }

        _children.RemoveAt(index);
        Repaint();
    }

    #region ====Overrides====

    public override void VisitChildren<TVisitor>(ref TVisitor visitor)
    {
        foreach (var child in _children)
        {
            if (visitor.Visit(child)) break;
        }
    }

    protected internal override bool HitTest(float x, float y, HitTestResult result)
    {
        foreach (var child in _children)
        {
            if (HitTestChild(child, x, y, result)) return true;
        }

        return false;
    }

    protected override void OnLayout(Size maxSize)
    {
        //do nothing,加入前已经手动布局过
    }

    public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
    {
        foreach (var child in _children)
        {
            canvas.Translate(child.X, child.Y);
            child.OnPaint(canvas, area);
            canvas.Translate(-child.X, -child.Y);
        }
    }

    #endregion

    #region ====Static Show Methods====

    internal static void Show(UIWindow? window, IconData icon, string text, Color textColor, Color bgColor)
    {
        //无窗口锚点时优雅跳过；跳过先于图标资产求值，此路径绝不抛
        if (window is null) return;

        var iconWidget = new Icon(icon) { Size = 18, Color = textColor };
        var textWidget = new Text(text) { TextColor = textColor, MaxLines = 5 };

        var notification = GetOrCreate(window);
        var entry = new NotificationEntry(iconWidget, textWidget, bgColor);
        entry.Parent = notification;
        //布局并设置位置
        entry.PerformLayout(float.PositiveInfinity, float.PositiveInfinity);
        var childrenCount = notification._children.Count;
        var yPos = childrenCount == 0
            ? _firstOffset
            : notification._children[childrenCount - 1].Y +
              notification._children[childrenCount - 1].H + _sepSpace;
        entry.SetLayoutLocation(window.Width, yPos);
        notification._children.Add(entry);

        entry.StartShow();
    }

    /// <summary>
    /// 复用窗口 Overlay 中已有的 Notification 部件；没有则新建。
    /// </summary>
    internal static Notification GetOrCreate(UIWindow window)
    {
        if (window.Overlay.FindEntry(e => e is Notification) is Notification notification)
            return notification;
        notification = new Notification(window.Overlay);
        notification.Show();
        return notification;
    }

    #endregion
}

/// <summary>
/// Notification 展示入口——UIWindow 接收者；widget 调用点经 Widget.Window（未挂载为 null）。
/// 窗口为 null/未挂载时优雅跳过（跳过先于图标资产求值，跳过路径绝不抛）。
/// </summary>
public static class NotificationExtensions
{
    #region ====UIWindow? 接收者（显式窗口）====

    /// <summary>通知挂入指定窗口的 Overlay；window 为 null 时优雅跳过。</summary>
    public static void NotifyInfo(this UIWindow? window, string message)
    {
        if (window is null) return;
        Notification.Show(window, MaterialIcons.Info, message, Theme.BackgroundColor, Theme.InfoColor);
    }

    public static void NotifySuccess(this UIWindow? window, string message)
    {
        if (window is null) return;
        Notification.Show(window, MaterialIcons.CheckCircle, message, Theme.BackgroundColor, Theme.SuccessColor);
    }

    public static void NotifyWarn(this UIWindow? window, string message)
    {
        if (window is null) return;
        Notification.Show(window, MaterialIcons.Warning, message, Theme.BackgroundColor, Theme.WarnColor);
    }

    public static void NotifyError(this UIWindow? window, string message)
    {
        if (window is null) return;
        Notification.Show(window, MaterialIcons.Error, message, Theme.BackgroundColor, Theme.ErrorColor);
    }

    #endregion
}