using PixUI;

namespace PixUI.CodeEditor;

public sealed class CodeEditorWidget : Widget, IMouseRegion, IFocusable, IScrollable
{
    public CodeEditorWidget(CodeEditorController controller, bool overlayOnlyWhenFocused = false)
    {
        MouseRegion = new MouseRegion();
        FocusNode = new FocusNode(true);

        Controller = controller;
        Controller.AttachWidget(this);
        _decoration = new EditorDecorator(this);
        _overlayOnlyWhenFocused = overlayOnlyWhenFocused;

        MouseRegion.PointerDown += Controller.OnPointerDown;
        MouseRegion.PointerUp += Controller.OnPointerUp;
        MouseRegion.PointerMove += Controller.OnPointerMove;
        FocusNode.FocusChanged += _OnFocusChanged;
        FocusNode.KeyDown += Controller.OnKeyDown;
        FocusNode.TextInput += Controller.OnTextInput;
    }

    internal readonly CodeEditorController Controller;
    private readonly EditorDecorator _decoration;
    private readonly bool _overlayOnlyWhenFocused;
    private bool _hasFocus;

    public MouseRegion MouseRegion { get; }
    public FocusNode FocusNode { get; }

    #region ====IScrollable====

    public float ScrollOffsetX => Controller.TextEditor.VirtualTop.X;
    public float ScrollOffsetY => Controller.TextEditor.VirtualTop.Y;
    public ScrollDirection ScrollDirection => ScrollDirection.Both;
    public ScrollBarVisibility ShowScrollBar => ScrollBarVisibility.Never;
    public Offset OnScroll(float dx, float dy) => Controller.OnScroll(dx, dy);

    #endregion

    #region ====EventHandles====

    internal void RequestInvalidate(bool all, IDirtyArea? dirtyArea)
    {
        if (all)
            Repaint(dirtyArea);
        else
            _decoration.Repaint();
    }

    private void _OnFocusChanged(FocusChangedEvent e)
    {
        _hasFocus = e.IsFocused;
        if (_overlayOnlyWhenFocused && IsMounted)
        {
            if (_hasFocus)
                Window!.Overlay.Show(_decoration);
            else if (_decoration.Parent is Overlay overlay)
                overlay.Remove(_decoration);
        }

        // Focused.Value = focused;
        if (e.IsFocused)
            Window?.StartTextInput();
        else
            Window?.StopTextInput();
    }

    protected override void OnMounted()
    {
        if (!_overlayOnlyWhenFocused || _hasFocus)
            Window!.Overlay.Show(_decoration);
        base.OnMounted();
    }

    protected override void OnUnmounted()
    {
        if (_decoration.Parent != null)
            ((Overlay)_decoration.Parent).Remove(_decoration);
        base.OnUnmounted();
    }

    #endregion

    #region ====Overrides====

    public override bool IsOpaque => true;

    protected override void OnLayout(Size maxSize)
    {
        SetLayoutSize(maxSize);

        //布局各个EditorArea
        Controller.TextEditor.Layout(maxSize.Width, maxSize.Height);
    }

    public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
    {
        var clipRect = Rect.FromLTWH(0, 0, W, H);
        canvas.Save();
        canvas.ClipRect(clipRect, ClipOp.Intersect, false);
        Controller.TextEditor.Paint(canvas, new Size(W, H), area);
        canvas.Restore();
    }

    #endregion
}