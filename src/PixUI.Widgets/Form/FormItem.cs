using System;

namespace PixUI;

public sealed class FormItem : Widget
{
    public FormItem()
    {
        _label = "Label:";
        ColumnSpan = 1;
    }

    public FormItem(string label, Widget widget, int columnSpan = 1)
    {
        if (columnSpan < 1) throw new ArgumentException();

        _child = widget;
        _child.Parent = this;
        _label = label;
        ColumnSpan = columnSpan;
    }

    private HorizontalAlignment _labelHorizontalAlignment = HorizontalAlignment.Right;
    private VerticalAlignment _labelVerticalAlignment = VerticalAlignment.Middle;

    public Widget Child
    {
        get => _child;
        init
        {
            _child = value;
            _child.Parent = this;
            Relayout();
        }
    }

    public string Label
    {
        get => _label;
        set
        {
            _label = value;
            ClearCache();
            Repaint();
        }
    }

    public HorizontalAlignment LabelHorizontalAlignment
    {
        get => _labelHorizontalAlignment;
        set
        {
            if (_labelHorizontalAlignment == value) return;
            _labelHorizontalAlignment = value;
            Repaint();
        }
    }

    public VerticalAlignment LabelVerticalAlignment
    {
        get => _labelVerticalAlignment;
        set
        {
            if (_labelVerticalAlignment == value) return;
            _labelVerticalAlignment = value;
            Repaint();
        }
    }

    internal readonly int ColumnSpan;
    //TODO: tooltip property to show some tips

    private IParagraph? _cachedLabelParagraph;
    private readonly Widget _child = null!;
    private string _label;

    public Color? TextColor
    {
        get;
        set
        {
            field = value;
            ClearCache();
            Repaint();
        }
    }

    public float? FontSize
    {
        get;
        set
        {
            field = value;
            ClearCache();
            Repaint();
        }
    }

    public State<bool>? Visible
    {
        get;
        init => SetStateProperty(ref field, value, static (w,s) => ((FormItem)w).OnVisibleChanged((State<bool>?)s));
    } = null;

    internal void ClearCache() => _cachedLabelParagraph = null;

    #region ====Widget Overrides====

    private void OnVisibleChanged(State<bool>? state)
    {
        IsVisible = state?.Value ?? true;
        Parent?.Relayout();
    }

    public override void VisitChildren<TVisitor>(ref TVisitor visitor)
    {
        if (Child != null!) visitor.Visit(Child);
    }

    protected override void OnLayout(Size maxSize)
    {
        EnsureBuildLabelParagraph();

        var labelWidth = ((Form)Parent!).LabelWidth + 5;
        if (Child != null!)
        {
            Child.PerformLayout(new(AvailableSize.Width - labelWidth, AvailableSize.Height));
            Child.SetLayoutLocation(labelWidth, 0);
            SetLayoutSize(AvailableSize.Width, Math.Max(_cachedLabelParagraph!.Height, Child.H));
        }
        else
        {
            SetLayoutSize(AvailableSize.Width, _cachedLabelParagraph!.Height);
        }
    }

    private void EnsureBuildLabelParagraph()
    {
        if (_cachedLabelParagraph != null) return;

        var form = Parent as Form;
        var textColor = (TextColor ?? form?.TextColor) ?? Colors.Black;
        var fontSize = (FontSize ?? form?.FontSize) ?? Theme.FontSize;
        _cachedLabelParagraph = TextPainter.BuildParagraph(Label, float.PositiveInfinity, fontSize, textColor);
    }

    public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
    {
        //TODO: 考虑画边框

        EnsureBuildLabelParagraph();

        var parent = (Form)Parent!;
        var labelWidth = parent.LabelWidth;
        var hAlignment = _labelHorizontalAlignment;
        var vAlignment = _labelVerticalAlignment;
        //先画Label
        var x = 0f;
        if (hAlignment == HorizontalAlignment.Center)
            x = (labelWidth - _cachedLabelParagraph!.MaxIntrinsicWidth) / 2;
        else if (hAlignment == HorizontalAlignment.Right)
            x = labelWidth - _cachedLabelParagraph!.MaxIntrinsicWidth;
        var y = 0f;
        if (vAlignment == VerticalAlignment.Middle)
            y = (H - _cachedLabelParagraph!.Height) / 2f;
        else if (vAlignment == VerticalAlignment.Bottom)
            y = H - _cachedLabelParagraph!.Height;

        canvas.Save(); //TODO:优化不必要的Save and Clip
        canvas.ClipRect(Rect.FromLTWH(0, 0, labelWidth, H), ClipOp.Intersect, false);
        canvas.DrawParagraph(_cachedLabelParagraph!, x, y);
        canvas.Restore();

        //再画Widget
        PaintChildren(canvas, area);
    }

    public override string ToString() => $"{nameof(FormItem)}[\"{Label}\"]";

    #endregion
}