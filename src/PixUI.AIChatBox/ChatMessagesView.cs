namespace PixUI.AIChatBox;

internal sealed class ChatMessagesView : Widget, IScrollable, IMouseRegion
{
    public ChatMessagesView(ChatBoxController controller)
    {
        MouseRegion = new MouseRegion();
        MouseRegion.HoverChanged += OnHoverChanged;
        _controller = controller;
        _controller.MaybeScrollToEnd = MaybeScrollToEnd;
        _controller.RepaintAction = () => Repaint();
        _scrollBars = new ScrollBarDecorator<ChatMessagesView>(this, this, GetMaxOffset);
    }

    private readonly ChatBoxController _controller;
    private readonly ScrollBarDecorator<ChatMessagesView> _scrollBars;

    public MouseRegion MouseRegion { get; }

    #region ====IScrollable====

    float IScrollable.ScrollOffsetX => _controller.ScrollController.OffsetX;
    float IScrollable.ScrollOffsetY => _controller.ScrollController.OffsetY;
    ScrollDirection IScrollable.ScrollDirection => _controller.ScrollController.Direction;
    ScrollBarVisibility IScrollable.ShowScrollBar => ScrollBarVisibility.Hover;

    Offset IScrollable.OnScroll(float dx, float dy)
    {
        var totalHeight = _controller.TotalHeight;
        if (totalHeight <= H) return Offset.Empty;

        var maxOffsetY = totalHeight - H;
        var offset = _controller.ScrollController.OnScroll(dx, dy, 0, maxOffsetY);
        if (!offset.IsEmpty)
            Repaint();
        return offset;
    }

    private Offset GetMaxOffset() => new(0, Math.Max(0, _controller.TotalHeight - H));

    private void MaybeScrollToEnd(float oldTotalHeight)
    {
        if (_controller.Messages.Count == 0) return;
        if (H <= 0) return; //未布局时不跟随滚动，避免布局完成后错位(如批量历史回放)

        var scrollController = _controller.ScrollController;
        var oldMaxOffsetY = Math.Max(0, oldTotalHeight - H);
        if (scrollController.OffsetY < oldMaxOffsetY) return;

        var newMaxOffsetY = _controller.TotalHeight - H;
        scrollController.OffsetY = Math.Max(0, newMaxOffsetY);
    }

    #endregion

    private void OnHoverChanged(bool isHovering)
    {
        if (isHovering)
            _scrollBars.Show();
        else
            _scrollBars.Hide(false);
    }

    protected override void OnLayout(Size maxSize)
    {
        SetLayoutSize(maxSize);

        // ReSharper disable once CompareOfFloatsByEqualityOperator
        if (_controller.Width != maxSize.Width)
        {
            _controller.Width = maxSize.Width;
            var offsetY = 0f;
            foreach (var child in _controller.Messages)
            {
                child.Y = offsetY;
                child.OnLayout(_controller.Width);
                offsetY += child.H;
            }

            //宽度变化后消息高度重排, TotalHeight随之改变, 需将滚动偏移收紧到新的最大偏移范围内
            var maxOffsetY = Math.Max(0, _controller.TotalHeight - H);
            _controller.ScrollController.Clamp(0, maxOffsetY);
        }
    }

    public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
    {
        canvas.Save();
        canvas.ClipRect(Rect.FromLTWH(0, 0, W, H));
        canvas.Translate(0, -_controller.ScrollController.OffsetY);

        var scrollOffsetY = _controller.ScrollController.OffsetY;
        foreach (var child in _controller.Messages)
        {
            if (child.Y + child.H <= scrollOffsetY) continue; //小于上边界
            if (child.Y >= scrollOffsetY + H) break; //大于下边界

            canvas.Translate(0, child.Y);
            child.OnPaint(canvas, _controller);
            canvas.Translate(0, -child.Y);
        }

        canvas.Restore();
    }
}