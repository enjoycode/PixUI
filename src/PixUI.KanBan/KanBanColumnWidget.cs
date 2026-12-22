namespace PixUI.KanBan;

/// <summary>
/// 看板列：固定标题头 + 可垂直滚动的卡片列表，接受卡片放置（追加到列尾）
/// </summary>
internal sealed class KanBanColumnWidget<TCard> : Widget, IDroppable, IScrollable
{
    internal const float HeaderHeight = 32;
    internal const float CardSpacing = 8;
    internal const float InnerPadding = 8;
    private const float HintThickness = 3;

    private static readonly BorderRadius BackgroundRadius = BorderRadius.All(Radius.Circular(8));

    //列比看板底暗一档，形成下沉层级(参照 Atlassian elevation 规范：看板列用 sunken 面)
    //internal: 卡片重绘自身时以此为铺底色(见 KanBanCardWidget.OnPaint)
    internal static readonly Color BackgroundColor = new(0xFFE4E7EA);

    //拖拽悬停时轻微提亮(交互反馈)，离开/落点即恢复
    private static readonly Color DragOverBackgroundColor =
        Color.Lerp(BackgroundColor, Colors.White, 0.4) ?? BackgroundColor;

    private const float CountBadgeHeight = 18;
    private const float CountBadgePaddingH = 6;
    private static readonly BorderRadius CountBadgeRadius = BorderRadius.All(Radius.Circular(CountBadgeHeight / 2));
    private static readonly Color CountBadgeColor = new(0xFFD9DEE3);
    private static readonly Color CountTextColor = new(0xFF495057);
    private static readonly Color EmptyTextColor = new(0xFF868E96);
    private const float AccentDotDiameter = 8;
    private const float AccentDotGap = 6;

    private readonly KanBanController<TCard> _controller;
    private readonly KanBanView<TCard> _board;
    private readonly ScrollController _scrollController = new(ScrollDirection.Vertical);
    private readonly Text _titleText;
    private readonly Text _countText;
    private readonly Text _emptyText;
    private readonly List<KanBanCardWidget<TCard>> _cardWidgets = new();
    private bool _dragOver;

    internal KanBanColumnWidget(KanBanView<TCard> board, KanBanColumn<TCard> column)
    {
        _board = board;
        _controller = board.Controller;
        Column = column;

        MouseRegion = new MouseRegion(null, false);

        _titleText = new Text(column.Title) { FontSize = 14, FontWeight = FontWeight.Medium };
        _titleText.Parent = this;
        _countText = new Text(column.Cards.Count.ToString()) { FontSize = 12, TextColor = CountTextColor };
        _countText.Parent = this;
        _emptyText = new Text("暂无卡片") { FontSize = 12, TextColor = EmptyTextColor };

        RebuildCards();
    }

    public MouseRegion MouseRegion { get; }

    internal KanBanColumn<TCard> Column { get; }

    internal IReadOnlyList<KanBanCardWidget<TCard>> CardWidgets => _cardWidgets;

    #region ====IScrollable====

    public float ScrollOffsetX => _scrollController.OffsetX;

    public float ScrollOffsetY => _scrollController.OffsetY;

    public ScrollDirection ScrollDirection => _scrollController.Direction;

    public ScrollBarVisibility ShowScrollBar => ScrollBarVisibility.Never;

    private float CardsContentHeight { get; set; }

    private float MaxScrollOffsetY => Math.Max(0, CardsContentHeight - (H - HeaderHeight));

    public Offset OnScroll(float dx, float dy)
    {
        var consumedX = 0f;
        var consumedY = 0f;

        //本列仅消费垂直滚动（卡片区）
        if (_cardWidgets.Count > 0)
        {
            var own = _scrollController.OnScroll(0, dy, 0, MaxScrollOffsetY);
            if (!own.IsEmpty)
                Repaint();
            consumedY = own.Dy;
            dy -= own.Dy;
        }

        //未消费的量（主要为水平方向）转发给看板，实现整体横向滚动
        if (dx != 0 || dy != 0)
        {
            var forwarded = _board.OnScroll(dx, dy);
            consumedX += forwarded.Dx;
            consumedY += forwarded.Dy;
        }

        return new Offset(consumedX, consumedY);
    }

    #endregion

    #region ====DragDrop====

    public bool AllowDrop(DragEvent dragEvent) => _controller.AllowDrop;

    /// <summary>
    /// 设置/清除拖拽悬停高亮(列内卡片悬停其上时也会调用；仅状态变化时 Repaint)
    /// </summary>
    internal void SetDragOver(bool value)
    {
        if (_dragOver == value) return;
        _dragOver = value;
        Repaint();
    }

    public void OnDragOver(DragEvent dragEvent, Point local)
    {
        SetDragOver(false); //本轮默认不高亮，成为合法落点才点亮
        if (dragEvent.TransferItem is not KanBanCardWidget<TCard> sourceWidget)
        {
            dragEvent.DropEffect = DropEffect.None;
            return;
        }

        //列级放置语义：追加到列尾
        dragEvent.DropPosition = DropPosition.In;
        if (_controller.OnAllowDrop != null &&
            !_controller.OnAllowDrop(Column, sourceWidget.Card, dragEvent))
        {
            dragEvent.DropEffect = DropEffect.None;
            dragEvent.DropHintImage = null;
            return;
        }

        dragEvent.DropEffect = DropEffect.Move;
        dragEvent.DropHintImage = BuildAppendHintImage();
        SetDragOver(true);
    }

    public void OnDragLeave(DragEvent dragEvent) => SetDragOver(false);

    public void OnDrop(DragEvent dragEvent, Point local)
    {
        SetDragOver(false); //DragDropManager 拖拽结束不调 OnDragLeave，需在此复位
        if (dragEvent.TransferItem is KanBanCardWidget<TCard> sourceWidget)
            _controller.MoveCard(sourceWidget.Card, Column, Column.Cards.Count);
    }

    private IImage BuildAppendHintImage()
    {
        var scale = Root!.Window.ScaleFactor;
        var y = _cardWidgets.Count == 0
            ? HeaderHeight
            : _cardWidgets[^1].Y + _cardWidgets[^1].H - ScrollOffsetY;
        y = Math.Clamp(y, HeaderHeight, H - HintThickness);

        var rect = Rect.FromLTWH(0, 0, W * scale, H * scale);
        using var recorder = PictureRecorder.Create();
        using var canvas = recorder.BeginRecording(rect);
        canvas.Scale(scale, scale);
        canvas.DrawRect(Rect.FromLTWH(0, y, W, HintThickness), Paint.Shared(Theme.FocusedColor));
        return Image.FromPicture(recorder.EndRecording(), new SizeI((int)(W * scale), (int)(H * scale)));
    }

    #endregion

    #region ====Card Management====

    internal void RebuildCards()
    {
        foreach (var old in _cardWidgets)
            old.Parent = null;
        _cardWidgets.Clear();

        foreach (var card in Column.Cards)
        {
            var widget = new KanBanCardWidget<TCard>(_controller, this, card);
            widget.Parent = this;
            _cardWidgets.Add(widget);
        }

        //空状态文字随列是否有卡片挂载/卸载
        if (_cardWidgets.Count == 0)
        {
            if (_emptyText.Parent == null)
                _emptyText.Parent = this;
        }
        else
            _emptyText.Parent = null;

        _countText.Text = Column.Cards.Count.ToString();
        Relayout();
        Repaint();
    }

    #endregion

    #region ====Overrides====

    public override bool IsOpaque => true;

    public override void VisitChildren<TVisitor>(ref TVisitor visitor)
    {
        if (visitor.Visit(_titleText)) return;
        if (visitor.Visit(_countText)) return;
        if (_cardWidgets.Count == 0 && visitor.Visit(_emptyText)) return;
        foreach (var widget in _cardWidgets)
        {
            if (visitor.Visit(widget)) break;
        }
    }

    protected override void OnLayout(Size maxSize)
    {
        SetLayoutSize(maxSize.Width, maxSize.Height);

        var innerWidth = maxSize.Width - 2 * InnerPadding;

        //标题头固定，不随卡片滚动
        //有状态色点时标题右移让位
        var dotSpace = Column.AccentColor != null ? AccentDotDiameter + AccentDotGap : 0f;
        _titleText.PerformLayout(innerWidth - dotSpace, HeaderHeight);
        _titleText.SetLayoutLocation(InnerPadding + dotSpace, (HeaderHeight - _titleText.H) / 2);

        _countText.PerformLayout(innerWidth, HeaderHeight);
        //计数文字置于徽章内：左右各让出 CountBadgePaddingH
        _countText.SetLayoutLocation(maxSize.Width - InnerPadding - CountBadgePaddingH - _countText.W,
            (HeaderHeight - _countText.H) / 2);

        //空状态提示：卡片区居中(固定坐标，不随卡片滚动)
        if (_cardWidgets.Count == 0)
        {
            var cardAreaHeight = maxSize.Height - HeaderHeight;
            _emptyText.PerformLayout(innerWidth, cardAreaHeight);
            _emptyText.SetLayoutLocation(InnerPadding + (innerWidth - _emptyText.W) / 2,
                HeaderHeight + (cardAreaHeight - _emptyText.H) / 2);
        }

        //卡片按内容坐标布局，卡片区独立滚动
        var y = HeaderHeight;
        foreach (var widget in _cardWidgets)
        {
            widget.PerformLayout(innerWidth, float.PositiveInfinity);
            widget.SetLayoutLocation(InnerPadding, y);
            y += widget.H + CardSpacing;
        }

        //内容高度含末卡之后的尾部间距：滚到底时最后一张卡片距列底留出 CardSpacing，
        //其阴影晕圈(约4px)有处安放，不被列底裁出硬边
        CardsContentHeight = _cardWidgets.Count == 0 ? 0 : y - HeaderHeight;
        _scrollController.Clamp(0, MaxScrollOffsetY);
    }

    protected internal override void BeforePaint(ICanvas canvas, bool onlyTransform = false,
        IDirtyArea? dirtyArea = null)
    {
        canvas.Save();
        canvas.Translate(X, Y);
        if (!onlyTransform)
        {
            //对齐ListView: 脏区与自身边界求交; RepaintChild.ApplyClip为no-op, 不能靠它承载脏裁剪
            var selfBounds = Rect.FromLTWH(0, 0, W, H);
            var clipRect = dirtyArea != null ? Rect.Intersect(dirtyArea.GetRect(), selfBounds) : selfBounds;
            canvas.ClipRect(clipRect, ClipOp.Intersect, false);
        }

        //滚动平移在两个模式都参与(同ListView.BeforePaint):
        //否则以卡片为opaque的重绘链(RepaintWidget的BeforePaint(onlyTransform))会漏掉-ScrollOffsetY,
        //卡片被按未滚动内容坐标重画, 叠到下方卡片上
        canvas.Translate(0, -ScrollOffsetY);
    }

    protected internal override void AfterPaint(ICanvas canvas) => canvas.Restore();

    public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
    {
        //背景与头部处于未滚动坐标: 先补偿回ScrollOffsetY, 卡片区稍后再减回
        canvas.Translate(0, ScrollOffsetY);

        //列背景
        var rrect = BackgroundRadius.ToRRect(Rect.FromLTWH(0, 0, W, H));
        //圆角绘制须显式开抗锯齿(Skia默认关闭): 否则背景弧线边缘像素不被逐帧刷新,
        //卡片阴影的AA裁剪带会在此累积出黑点
        var bgPaint = Paint.Shared(_dragOver ? DragOverBackgroundColor : BackgroundColor);
        bgPaint.IsAntialias = true;
        canvas.DrawRRect(rrect, bgPaint);

        //列头状态色点(可选)
        if (Column.AccentColor is { } accent)
        {
            var dotR = AccentDotDiameter / 2f;
            var dotPaint = Paint.Shared(accent);
            dotPaint.IsAntialias = true;
            canvas.DrawCircle(InnerPadding + dotR, HeaderHeight / 2f, dotR, dotPaint);
        }

        //计数徽章底(文字随后随标题头一起绘制)
        var badgeRect = Rect.FromLTWH(_countText.X - CountBadgePaddingH, (HeaderHeight - CountBadgeHeight) / 2,
            _countText.W + CountBadgePaddingH * 2, CountBadgeHeight);
        var badgePaint = Paint.Shared(CountBadgeColor);
        badgePaint.IsAntialias = true;
        canvas.DrawRRect(CountBadgeRadius.ToRRect(badgeRect), badgePaint);

        if (area is RepaintChild repaintChild)
        {
            repaintChild.Repaint(canvas);
            return;
        }

        //标题头（固定）
        PaintChild(_titleText, canvas, area);
        PaintChild(_countText, canvas, area);
        if (_cardWidgets.Count == 0)
            PaintChild(_emptyText, canvas, area);

        //卡片区（裁剪 + 垂直滚动）
        canvas.Save();
        //与列轮廓一致的圆角裁剪：防止卡片阴影画进背景圆角外的角缺口——
        //那里既不被列背景也不被卡片铺底清除，垂直滚动时会逐帧叠加成黑斑
        using var clipBuilder = PathBuilder.Create();
        clipBuilder.AddRoundRect(BackgroundRadius.ToRRect(Rect.FromLTWH(0, 0, W, H)));
        using var clipPath = clipBuilder.Detach();
        canvas.ClipPath(clipPath, ClipOp.Intersect, true);
        canvas.ClipRect(Rect.FromLTWH(0, HeaderHeight, W, H - HeaderHeight), ClipOp.Intersect, false);
        canvas.Translate(0, -ScrollOffsetY);

        var offsetY = ScrollOffsetY;
        var dirtyRect = area?.GetRect() ?? Rect.FromLTWH(0, 0, W, H);
        foreach (var widget in _cardWidgets)
        {
            var vy = widget.Y - offsetY;
            if (vy >= dirtyRect.Bottom) break;
            var vb = vy + widget.H;
            if (vb <= dirtyRect.Top) continue;

            widget.BeforePaint(canvas);
            widget.OnPaint(canvas);
            widget.AfterPaint(canvas);
        }

        canvas.Restore();
    }

    #endregion
}