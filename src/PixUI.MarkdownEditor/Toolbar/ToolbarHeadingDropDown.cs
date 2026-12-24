using Markdig.Syntax;

namespace PixUI.Markdown;

/// <summary>
/// 工具栏标题级别下拉按钮：显示当前块类型（正文/H1-H6），点击弹出级别选择菜单；
/// 活动段落变化时实时同步显示
/// </summary>
internal sealed class ToolbarHeadingDropDown : ToolbarItemWidget, IMouseRegion
{
    private const float HorizontalPadding = 10;
    private const float LabelChevronSpacing = 6;
    private const float ChevronSize = 8;
    private const float ChevronStrokeWidth = 1.5f;
    private const float CornerRadius = 4;

    internal static readonly string[] ItemLabels = ["正文", "H1", "H2", "H3", "H4", "H5", "H6"];

    private readonly MarkdownEditorController _controller;
    private readonly MouseRegion _mouseRegion;
    private readonly float _buttonWidth;
    private IParagraph? _label;
    private int _currentLevel;
    private bool _hovered;
    private ToolbarHeadingMenu? _menu;

    public ToolbarHeadingDropDown(MarkdownEditorController controller) : base(controller)
    {
        _controller = controller;
        _mouseRegion = new MouseRegion(() => Window!.Cursors.Hand);
        _mouseRegion.PointerDown += OnPointerDown;
        _mouseRegion.HoverChanged += OnHoverChanged;

        var maxLabelWidth = 0f;
        foreach (var label in ItemLabels)
        {
            using var paragraph = BuildLabel(label);
            maxLabelWidth = Math.Max(maxLabelWidth, paragraph.MaxIntrinsicWidth);
        }

        _buttonWidth = HorizontalPadding * 2 + maxLabelWidth + LabelChevronSpacing + ChevronSize;
        _currentLevel = GetActiveHeadingLevel();
        _label = BuildLabel(ItemLabels[_currentLevel]);
        _controller.Editor.SelectionManager.ActiveParagraphChanged += OnActiveParagraphChanged;
    }

    public MouseRegion MouseRegion => _mouseRegion;

    internal int CurrentLevel => _currentLevel;

    internal bool IsMenuOpen => _menu != null;

    protected override void OnLayout(Size maxSize) => SetLayoutSize(_buttonWidth, ToolbarButton.ButtonSize);

    public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
    {
        if (W <= 0 || H <= 0 || canvas.IsClipEmpty) return;

        if (_hovered || _menu != null)
            canvas.DrawRRect(
                RRect.FromRectAndRadius(Rect.FromLTWH(0, 0, W, H), CornerRadius, CornerRadius),
                global::PixUI.Paint.Shared(MarkdownPalette.ToolbarHover));

        var label = _label;
        if (label != null)
            canvas.DrawParagraph(label, HorizontalPadding, (H - label.Height) / 2);

        PaintChevron(canvas);
    }

    private void PaintChevron(ICanvas canvas)
    {
        var paint = global::PixUI.Paint.Shared(Theme.TextColor, PaintStyle.Stroke, ChevronStrokeWidth);
        var centerX = W - HorizontalPadding - ChevronSize / 2;
        var centerY = H / 2;
        canvas.DrawLine(centerX - ChevronSize / 2, centerY - 1.5f, centerX, centerY + 2f, paint);
        canvas.DrawLine(centerX, centerY + 2f, centerX + ChevronSize / 2, centerY - 1.5f, paint);
    }

    private void OnPointerDown(PointerEvent e)
    {
        if (e.Buttons != PointerButtons.Left) return;
        e.StopPropagate();
        ToggleMenu();
    }

    private void OnHoverChanged(bool hovered)
    {
        if (_hovered == hovered) return;
        _hovered = hovered;
        Repaint();
    }

    private void OnActiveParagraphChanged()
    {
        var level = GetActiveHeadingLevel();
        if (level == _currentLevel) return;
        _currentLevel = level;
        var oldLabel = _label;
        _label = BuildLabel(ItemLabels[level]);
        oldLabel?.Dispose();
        Repaint();
    }

    private int GetActiveHeadingLevel()
    {
        var paragraph = _controller.Editor.SelectionManager.ActiveParagraph;
        return paragraph?.Block is HeadingBlock heading ? heading.Level : 0;
    }

    private void ToggleMenu()
    {
        if (_menu != null)
        {
            CloseMenu();
            return;
        }

        var overlay = _controller.Editor.Window?.Overlay;
        if (overlay == null) return;

        _menu = new ToolbarHeadingMenu(overlay, this, _controller.Commands.SetHeading, CloseMenu);
        _menu.Show(this);
    }

    private void CloseMenu()
    {
        if (_menu == null) return;
        var menu = _menu;
        _menu = null;
        menu.Hide();
        menu.Dispose();
        Repaint();
    }

    internal bool ContainsWindowPoint(float x, float y)
    {
        var origin = LocalToWindow(0, 0);
        return x >= origin.X && x < origin.X + W && y >= origin.Y && y < origin.Y + H;
    }

    protected override void DisposeInternal()
    {
        _controller.Editor.SelectionManager.ActiveParagraphChanged -= OnActiveParagraphChanged;
        CloseMenu();
        _label?.Dispose();
        base.DisposeInternal();
    }

    private static IParagraph BuildLabel(string text) =>
        ToolbarButton.BuildLabel(text, FontWeight.Normal, FontSlant.Upright);
}
