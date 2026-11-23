namespace PixUI;

partial class ChainExtensions
{
    public static TWidget WithWidth<TWidget>(this TWidget widget, BindableProperty<float?> width)
        where TWidget : Widget, ISizable
    {
        widget.Width = width;
        return widget;
    }

    public static TWidget WithHeight<TWidget>(this TWidget widget, BindableProperty<float?> height)
        where TWidget : Widget, ISizable
    {
        widget.Height = height;
        return widget;
    }
}