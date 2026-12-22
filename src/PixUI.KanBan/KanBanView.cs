namespace PixUI.KanBan;

/// <summary>
/// 看板视图：水平排列各列，支持水平滚动
/// </summary>
/// <typeparam name="TCard">卡片数据类型</typeparam>
public sealed class KanBanView<TCard> : Widget, IScrollable
{
    private readonly KanBanController<TCard> _controller;
    private readonly ScrollController _scrollController = new(ScrollDirection.Horizontal);
    private readonly List<KanBanColumnWidget<TCard>> _columnWidgets = new();

    private float _columnWidth = 280;
    private float _columnSpacing = 12;
    private float _padding = 10;

    public KanBanView(KanBanController<TCard> controller, Func<TCard, Widget> cardBuilder)
    {
        if (controller.View != null)
            throw new InvalidOperationException("Controller has already been attached to another KanBanView");

        _controller = controller;
        controller.CardBuilder = cardBuilder;
        controller.View = this;
        RebuildAllColumns();
    }

    internal KanBanController<TCard> Controller => _controller;

    internal IReadOnlyList<KanBanColumnWidget<TCard>> ColumnWidgets => _columnWidgets;

    /// <summary>
    /// 列宽
    /// </summary>
    public float ColumnWidth
    {
        get => _columnWidth;
        set
        {
            if (_columnWidth == value) return;
            _columnWidth = value;
            Relayout();
        }
    }

    /// <summary>
    /// 列间距
    /// </summary>
    public float ColumnSpacing
    {
        get => _columnSpacing;
        set
        {
            if (_columnSpacing == value) return;
            _columnSpacing = value;
            Relayout();
        }
    }

    /// <summary>
    /// 看板内边距
    /// </summary>
    public float Padding
    {
        get => _padding;
        set
        {
            if (_padding == value) return;
            _padding = value;
            Relayout();
        }
    }

    private float TotalWidth { get; set; }

    #region ====IScrollable====

    public float ScrollOffsetX => _scrollController.OffsetX;

    public float ScrollOffsetY => _scrollController.OffsetY;

    public ScrollDirection ScrollDirection => _scrollController.Direction;

    public ScrollBarVisibility ShowScrollBar => ScrollBarVisibility.Never;

    private float MaxScrollOffsetX => Math.Max(0, TotalWidth - W);

    public Offset OnScroll(float dx, float dy)
    {
        var offset = _scrollController.OnScroll(dx, dy, MaxScrollOffsetX, 0);
        if (!offset.IsEmpty)
            Repaint();
        return offset;
    }

    #endregion

    #region ====Column Management====

    internal void RebuildAllColumns()
    {
        foreach (var old in _columnWidgets)
            old.Parent = null;
        _columnWidgets.Clear();

        foreach (var column in _controller.Columns)
        {
            var widget = new KanBanColumnWidget<TCard>(this, column);
            widget.Parent = this;
            _columnWidgets.Add(widget);
        }

        Relayout();
    }

    internal void UpdateColumns(params KanBanColumn<TCard>[] columns)
    {
        foreach (var column in columns)
        {
            foreach (var widget in _columnWidgets)
            {
                if (!ReferenceEquals(widget.Column, column)) continue;
                widget.RebuildCards();
                break;
            }
        }
    }

    #endregion

    #region ====Overrides====

    public override void VisitChildren<TVisitor>(ref TVisitor visitor)
    {
        foreach (var widget in _columnWidgets)
        {
            if (visitor.Visit(widget)) break;
        }
    }

    protected override void OnLayout(Size maxSize)
    {
        SetLayoutSize(maxSize.Width, maxSize.Height);

        var x = Padding;
        foreach (var widget in _columnWidgets)
        {
            widget.PerformLayout(ColumnWidth, maxSize.Height - 2 * Padding);
            widget.SetLayoutLocation(x, Padding);
            x += ColumnWidth + ColumnSpacing;
        }

        var count = _columnWidgets.Count;
        TotalWidth = count == 0
            ? 0
            : Padding * 2 + count * ColumnWidth + (count - 1) * ColumnSpacing;
        _scrollController.Clamp(MaxScrollOffsetX, 0);
    }

    protected internal override void BeforePaint(ICanvas canvas, bool onlyTransform = false,
        IDirtyArea? dirtyArea = null)
    {
        if (!onlyTransform)
        {
            canvas.Save();
            canvas.Translate(X, Y);
            canvas.ClipRect(Rect.FromLTWH(0, 0, W, H), ClipOp.Intersect, false);
            dirtyArea?.ApplyClip(canvas);
            canvas.Translate(-ScrollOffsetX, 0);
        }
        else
        {
            canvas.Translate(X - ScrollOffsetX, Y);
        }
    }

    protected internal override void AfterPaint(ICanvas canvas) => canvas.Restore();

    public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
    {
        if (area is RepaintChild repaintChild)
        {
            repaintChild.Repaint(canvas);
            return;
        }

        //按视口坐标剔除可视区域外的列
        var dirtyRect = area?.GetRect() ?? Rect.FromLTWH(0, 0, W, H);
        foreach (var widget in _columnWidgets)
        {
            var vx = widget.X - ScrollOffsetX;
            if (vx >= dirtyRect.Right) break;
            if (vx + widget.W <= dirtyRect.Left) continue;

            widget.BeforePaint(canvas);
            widget.OnPaint(canvas);
            widget.AfterPaint(canvas);
        }
    }

    #endregion
}