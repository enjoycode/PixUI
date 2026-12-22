namespace PixUI.KanBan;

/// <summary>
/// 看板卡片：承载用户卡片内容，支持拖动、插入位置提示与点击(经 controller.OnCardTap，hover 显示手型光标)
/// </summary>
internal sealed class KanBanCardWidget<TCard> : SingleChildWidget, IDraggable, IDroppable
{
    private const float InnerPadding = 10;
    private const float HintThickness = 3;

    private static readonly BorderRadius BackgroundRadius = BorderRadius.All(Radius.Circular(4));
    private static readonly Color BackgroundColor = Colors.White;
    private static readonly Color HoverBackgroundColor = new(0xFFE9F4FE);

    private readonly KanBanController<TCard> _controller;
    private readonly KanBanColumnWidget<TCard> _column;
    private bool _isHover;

    internal KanBanCardWidget(KanBanController<TCard> controller, KanBanColumnWidget<TCard> column, TCard card)
    {
        _controller = controller;
        _column = column;
        Card = card;

        MouseRegion = new MouseRegion(controller.OnCardTap == null ? null : () => Cursors.Hand, false);
        MouseRegion.HoverChanged += OnHoverChanged;
        if (controller.OnCardTap != null)
            MouseRegion.PointerTap += _ => controller.OnCardTap(Card);

        Child = controller.CardBuilder!(card);
    }

    public MouseRegion MouseRegion { get; }

    internal TCard Card { get; }

    internal KanBanColumnWidget<TCard> Column => _column;

    #region ====DragDrop====

    public bool AllowDrag()
    {
        if (!_controller.AllowDrag) return false;
        return _controller.OnAllowDrag == null || _controller.OnAllowDrag(Card);
    }

    public void OnDragStart(DragEvent dragEvent)
    {
        dragEvent.TransferItem = this;
        dragEvent.DragHintImage = BuildDragHintImage();
    }

    public void OnDragEnd(DragEvent dragEvent) { }

    public bool AllowDrop(DragEvent dragEvent) => _controller.AllowDrop;

    public void OnDragOver(DragEvent dragEvent, Point local)
    {
        if (dragEvent.TransferItem is not KanBanCardWidget<TCard> sourceWidget)
        {
            dragEvent.DropEffect = DropEffect.None;
            return;
        }

        var sourceColumn = _controller.FindColumn(sourceWidget.Card);
        if (sourceColumn == null)
        {
            dragEvent.DropEffect = DropEffect.None;
            return;
        }

        var cards = _column.Column.Cards;
        var myIndex = cards.IndexOf(Card);
        if (myIndex < 0)
        {
            dragEvent.DropEffect = DropEffect.None;
            return;
        }

        var sourceIndex = sourceColumn.Cards.IndexOf(sourceWidget.Card);
        if (sourceIndex < 0)
        {
            dragEvent.DropEffect = DropEffect.None;
            return;
        }

        //卡片上半部插入前、下半部插入后
        var targetIndex = local.Y < H / 2f ? myIndex : myIndex + 1;
        dragEvent.DropPosition = targetIndex == myIndex ? DropPosition.Upper : DropPosition.Under;

        //同列且落回原位：无需移动
        if (ReferenceEquals(sourceColumn, _column.Column)
            && (targetIndex == sourceIndex || targetIndex == sourceIndex + 1))
        {
            dragEvent.DropEffect = DropEffect.None;
            dragEvent.DropHintImage = null;
            return;
        }

        if (_controller.OnAllowDrop != null &&
            !_controller.OnAllowDrop(_column.Column, sourceWidget.Card, dragEvent))
        {
            dragEvent.DropEffect = DropEffect.None;
            dragEvent.DropHintImage = null;
            return;
        }

        dragEvent.DropEffect = DropEffect.Move;
        dragEvent.DropHintImage = BuildDropHintImage(dragEvent.DropPosition);
    }

    public void OnDragLeave(DragEvent dragEvent) { }

    public void OnDrop(DragEvent dragEvent, Point local)
    {
        if (dragEvent.TransferItem is not KanBanCardWidget<TCard> sourceWidget) return;

        var cards = _column.Column.Cards;
        var myIndex = cards.IndexOf(Card);
        if (myIndex < 0) return;

        var targetIndex = local.Y < H / 2f ? myIndex : myIndex + 1;
        _controller.MoveCard(sourceWidget.Card, _column.Column, targetIndex);
    }

    private IImage BuildDragHintImage()
    {
        var scale = Root!.Window.ScaleFactor;
        var rect = Rect.FromLTWH(0, 0, W * scale, H * scale);
        using var recorder = PictureRecorder.Create();
        using var canvas = recorder.BeginRecording(rect);
        canvas.Scale(scale, scale);

        var rrect = BackgroundRadius.ToRRect(Rect.FromLTWH(0, 0, W, H));
        canvas.DrawRRect(rrect, Paint.Shared(BackgroundColor));

        var child = Child;
        if (child != null)
        {
            canvas.Translate(child.X, child.Y);
            child.OnPaint(canvas);
            canvas.Translate(-child.X, -child.Y);
        }

        return Image.FromPicture(recorder.EndRecording(), new SizeI((int)(W * scale), (int)(H * scale)));
    }

    private IImage BuildDropHintImage(DropPosition position)
    {
        var scale = Root!.Window.ScaleFactor;
        var y = position == DropPosition.Upper ? 0 : H - HintThickness;
        var rect = Rect.FromLTWH(0, 0, W * scale, H * scale);
        using var recorder = PictureRecorder.Create();
        using var canvas = recorder.BeginRecording(rect);
        canvas.Scale(scale, scale);
        canvas.DrawRect(Rect.FromLTWH(0, y, W, HintThickness), Paint.Shared(Theme.FocusedColor));
        return Image.FromPicture(recorder.EndRecording(), new SizeI((int)(W * scale), (int)(H * scale)));
    }

    #endregion

    #region ====Event Handlers====

    private void OnHoverChanged(bool hover)
    {
        _isHover = hover;
        Repaint();
    }

    #endregion

    #region ====Overrides====

    public override bool IsOpaque => true;

    protected override EdgeInsets GetPadding() => EdgeInsets.All(InnerPadding);

    protected override void OnLayout(Size maxSize)
    {
        //卡片宽度充满上级列，高度包裹内容
        var padding = GetPadding();
        var child = Child;
        if (child == null)
        {
            SetLayoutSize(maxSize.Width, 0);
            return;
        }

        child.PerformLayout(new Size(maxSize.Width - padding.Left - padding.Right,
            maxSize.Height - padding.Top - padding.Bottom));
        child.SetLayoutLocation(padding.Left, padding.Top);
        SetLayoutSize(maxSize.Width, child.H + padding.Top + padding.Bottom);
    }

    protected internal override void OnChildSizeChanged(Widget child, float dx, float dy, AffectsByRelayout affects)
    {
        //宽度充满上级列，仅高度随子级变化
        var oldHeight = H;
        SetLayoutSize(W, oldHeight + dy);
        TryNotifyParentIfSizeChanged(W, oldHeight, affects);
    }

    public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
    {
        var roundRect = BackgroundRadius.ToRRect(Rect.FromLTWH(0, 0, W, H));

        //卡片背景（含 hover 高亮）
        canvas.DrawRRect(roundRect, Paint.Shared(_isHover ? HoverBackgroundColor : BackgroundColor));

        base.OnPaint(canvas, area);
    }

    #endregion
}