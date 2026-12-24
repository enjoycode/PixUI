using System.Diagnostics.CodeAnalysis;

namespace PixUI;

public sealed class SplitterBar : Widget, IMouseRegion
{
    public SplitterBar(Action<Offset> onResize)
    {
        _onResize = onResize;
        MouseRegion = new MouseRegion(GetCursor);
        MouseRegion.PointerMove += OnPointerMove;
    }

    private readonly Action<Offset> _onResize;

    public MouseRegion MouseRegion { get; }

    public Axis Orientation { get; set; } = Axis.Horizontal;

    public Color Color { get; set; } = Colors.Gray;

    private Cursor GetCursor() => Orientation == Axis.Horizontal ? Window!.Cursors.ResizeLR : Window!.Cursors.ResizeUD;

    private void OnPointerMove(PointerEvent e)
    {
        if (e.Buttons != PointerButtons.Left) return;

        _onResize(new(e.DeltaX, e.DeltaY));
    }

    public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
    {
        //TODO:暂简单实现
        var paint = Paint.Shared(Color);
        canvas.DrawRect(Rect.FromLTWH(0, 0, W, H), paint);
    }
}

public sealed class Splitter : Widget
{
    public Splitter()
    {
        _bar = new SplitterBar(OnResize);
        _bar.Parent = this;
    }

    private readonly SplitterBar _bar;
    private readonly State<bool>? _panel1Collapsed;
    private readonly State<bool>? _panel2Collapsed;
    private float _barDistance = float.NaN;

    public Axis Orientation
    {
        get;
        init
        {
            field = value;
            _bar.Orientation = value;
        }
    } = Axis.Horizontal;

    public Widget? Panel1
    {
        get;
        init
        {
            field = value;
            if (field != null)
                field.Parent = this;
        }
    }

    public Widget? Panel2
    {
        get;
        init
        {
            field = value;
            if (field != null)
                field.Parent = this;
        }
    }

    /// <summary>
    /// 初始化面板大小，如果Fixed=Panel2指的是Panel2的大小
    /// </summary>
    public float Distance
    {
        get => _barDistance;
        init => _barDistance = value;
    }

    /// <summary>
    /// Panel1可拖动到的最小尺寸(沿布局轴)，默认0
    /// </summary>
    public float MinPanel1Size { get; init; } = 0f;

    /// <summary>
    /// Panel2可拖动到的最小尺寸(沿布局轴)，默认0
    /// </summary>
    public float MinPanel2Size { get; init; } = 0f;

    public float SplitterSize { get; init; } = 3f;

    public Color SplitterColor
    {
        get => _bar.Color;
        init => _bar.Color = value;
    }

    public State<bool>? Panel1Collapsed
    {
        get => _panel1Collapsed;
        init => SetStateProperty(ref _panel1Collapsed, value, Relayout);
    }

    private bool IsPanel1Collapsed => _panel1Collapsed is { Value: true };

    public State<bool>? Panel2Collapsed
    {
        get => _panel2Collapsed;
        init => SetStateProperty(ref _panel2Collapsed, value, Relayout);
    }

    private bool IsPanel2Collapsed => _panel2Collapsed is { Value: true };

    public FixedPanel Fixed { get; init; } = FixedPanel.None;

    public enum FixedPanel
    {
        None = 0,
        Panel1 = 1,
        Panel2 = 2
    }

    private void OnResize(Offset offset)
    {
        if (Orientation == Axis.Horizontal)
        {
            if (float.IsNaN(_barDistance))
                _barDistance = W / 2;
            if (Fixed == FixedPanel.Panel2)
                _barDistance -= offset.Dx;
            else
                _barDistance += offset.Dx;
        }
        else
        {
            if (float.IsNaN(_barDistance))
                _barDistance = H / 2;
            if (Fixed == FixedPanel.Panel2)
                _barDistance -= offset.Dy;
            else
                _barDistance += offset.Dy;
        }

        ClampBarDistance(Orientation == Axis.Horizontal ? W : H);
        Relayout();
    }

    /// <summary>
    /// 将_barDistance换算为分隔条位置(即Panel1沿布局轴的尺寸)，钳制到最小尺寸约束后回写，防止其超出合法范围
    /// </summary>
    private void ClampBarDistance(float total)
    {
        if (float.IsNaN(_barDistance) || total <= SplitterSize)
            return;
        var max = Math.Max(0f, total - SplitterSize); //分隔条位置上限
        var min = Math.Max(0f, Math.Min(Math.Min(MinPanel1Size, max), max - MinPanel2Size));
        var position = Fixed == FixedPanel.Panel2 ? total - _barDistance - SplitterSize : _barDistance;
        position = Math.Clamp(position, min, max);
        _barDistance = Fixed == FixedPanel.Panel2 ? total - position - SplitterSize : position;
    }

    public override void VisitChildren<TVisitor>(ref TVisitor visitor)
    {
        if (Panel1 != null && visitor.Visit(Panel1)) return;
        if (Panel2 != null && visitor.Visit(Panel2)) return;
        visitor.Visit(_bar);
    }

    [SuppressMessage("ReSharper", "CompareOfFloatsByEqualityOperator")]
    protected override void OnLayout(Size maxSize)
    {
        var oldW = Math.Max(W, 0);
        var oldH = Math.Max(H, 0);
        SetLayoutSize(maxSize.Width, maxSize.Height);

        if (IsPanel1Collapsed && IsPanel2Collapsed)
            return;

        if (IsPanel1Collapsed)
        {
            Panel2!.PerformLayout(new(W, H));
            Panel2.SetLayoutLocation(0, 0);
            return;
        }

        if (IsPanel2Collapsed)
        {
            Panel1!.PerformLayout(new(W, H));
            Panel1.SetLayoutLocation(0, 0);
            return;
        }

        if (Orientation == Axis.Horizontal)
        {
            var distance = _barDistance;
            if (float.IsNaN(distance))
                distance = W / 2;
            else if (Fixed == FixedPanel.Panel2)
                distance = W - distance - SplitterSize;

            if (oldW != 0 && Fixed == FixedPanel.None)
            {
                distance += (W - oldW) / 2;
                if (!float.IsNaN(_barDistance))
                    _barDistance += (W - oldW) / 2;
            }

            ClampBarDistance(W);
            if (!float.IsNaN(_barDistance))
                distance = Fixed == FixedPanel.Panel2 ? W - _barDistance - SplitterSize : _barDistance;

            if (Panel1!.AvailableSize.Width != distance || Panel1.AvailableSize.Height != H)
                Panel1.PerformLayout(new(distance, H));
            if (_bar.W != SplitterSize || _bar.H != H)
                _bar.PerformLayout(new(SplitterSize, H));
            if (Panel2!.AvailableSize.Width != W - distance - SplitterSize || Panel2.AvailableSize.Height != H)
                Panel2.PerformLayout(new(W - distance - SplitterSize, H));

            Panel1.SetLayoutLocation(0, 0);
            _bar.SetLayoutLocation(distance, 0);
            Panel2.SetLayoutLocation(distance + SplitterSize, 0);
        }
        else
        {
            var distance = _barDistance;
            if (float.IsNaN(distance))
                distance = H / 2;
            else if (Fixed == FixedPanel.Panel2)
                distance = H - distance - SplitterSize;

            if (oldH != 0 && Fixed == FixedPanel.None)
            {
                distance += (H - oldH) / 2;
                if (!float.IsNaN(_barDistance))
                    _barDistance += (H - oldH) / 2;
            }

            ClampBarDistance(H);
            if (!float.IsNaN(_barDistance))
                distance = Fixed == FixedPanel.Panel2 ? H - _barDistance - SplitterSize : _barDistance;

            if (Panel1!.AvailableSize.Width != W || Panel1.AvailableSize.Height != distance)
                Panel1.PerformLayout(new(W, distance));
            if (_bar.W != W || _bar.H != SplitterSize)
                _bar.PerformLayout(new(W, SplitterSize));
            if (Panel2!.AvailableSize.Width != W || Panel2.AvailableSize.Height != H - distance - SplitterSize)
                Panel2.PerformLayout(new(W, H - distance - SplitterSize));

            Panel1.SetLayoutLocation(0, 0);
            _bar.SetLayoutLocation(0, distance);
            Panel2.SetLayoutLocation(0, distance + SplitterSize);
        }
    }

    public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
    {
        if (IsPanel1Collapsed && IsPanel2Collapsed) return;

        if (area is RepaintChild repaintChild)
        {
            repaintChild.Repaint(canvas);
            return;
        }

        if (Panel1 != null && !IsPanel1Collapsed)
            PaintChild(Panel1, canvas, area);

        if (Panel2 != null && !IsPanel2Collapsed)
            PaintChild(Panel2, canvas, area);

        if (!IsPanel1Collapsed && !IsPanel2Collapsed)
            PaintChild(_bar, canvas, area);
    }
}