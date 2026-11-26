namespace PixUI;

public enum Visibility
{
    /// <summary>
    /// 显示子组件
    /// </summary>
    Visible,

    /// <summary>
    /// 不显示子组件，但保留其布局
    /// </summary>
    Hidden,

    /// <summary>
    /// 不显示子组件，不保留其布局
    /// </summary>
    Collapsed
}

/// <summary>
/// 通过状态控制包含的子组件是否显示
/// </summary>
public sealed class Visible : SingleChildWidget
{
    public Visible(State<Visibility>? visibility = null)
    {
        _visibility = visibility ?? PixUI.Visibility.Visible;
    }

    private Visibility _oldVisibility = PixUI.Visibility.Visible;
    private readonly State<Visibility> _visibility;

    public required State<Visibility> Visibility
    {
        get => _visibility;
        init
        {
            _visibility = value;
            _oldVisibility = _visibility.Value;
            SetStateProperty(ref _visibility!, value, static (w, s) => ((Visible)w).OnVisibilityChanged(s));
        }
    }

    private void OnVisibilityChanged(State? state)
    {
        var currentVisibility = _visibility.Value;
        switch (currentVisibility)
        {
            case PixUI.Visibility.Collapsed:
                Relayout();
                break;
            case PixUI.Visibility.Visible:
            {
                if (_oldVisibility == PixUI.Visibility.Hidden)
                    Repaint();
                else
                    Relayout();
                break;
            }
            case PixUI.Visibility.Hidden:
            {
                if (_oldVisibility == PixUI.Visibility.Visible)
                    Repaint();
                else
                    Relayout();
                break;
            }
        }

        _oldVisibility = currentVisibility;
    }

    public override void VisitChildren<TVisitor>(ref TVisitor visitor)
    {
        if (Child != null && _visibility.Value == PixUI.Visibility.Visible)
            visitor.Visit(Child);
    }

    protected override void OnLayout(Size maxSize)
    {
        if (Child == null || _visibility.Value == PixUI.Visibility.Collapsed)
        {
            SetLayoutSize(0, 0);
            return;
        }

        //暂不考虑Padding
        var padding = EdgeInsets.All(0);
        Child.PerformLayout(new(maxSize.Width - padding.Left - padding.Right,
            maxSize.Height - padding.Top - padding.Bottom));
        Child.SetLayoutLocation(padding.Left, padding.Top);

        SetLayoutSize(Child.W + padding.Left + padding.Right, Child.H + padding.Top + padding.Bottom);
    }

    public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
    {
        if (_visibility.Value != PixUI.Visibility.Visible || W == 0 || H == 0 || canvas.IsClipEmpty)
            return;

        PaintChildren(canvas, area);
    }
}