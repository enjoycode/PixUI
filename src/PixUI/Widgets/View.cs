namespace PixUI;

public abstract class View : SingleChildWidget
{
    private State<Color>? _fillColor;

    public State<Color>? FillColor
    {
        get => _fillColor;
        set => SetStateProperty(ref _fillColor, value, Repaint);
    }

    public override bool IsOpaque => _fillColor is { Value.IsOpaque: true };

    public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
    {
        if (_fillColor != null)
            canvas.DrawRect(Rect.FromLTWH(0, 0, W, H), Paint.Shared(_fillColor.Value));

        PaintChildren(canvas, area);
    }
}