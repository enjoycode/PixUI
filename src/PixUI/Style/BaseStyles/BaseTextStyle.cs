namespace PixUI;

[BaseStyleObject("TWidget", "TStyle")]
public abstract partial class BaseTextStyle<TWidget, TStyle> : Style<TWidget, TStyle>
    where TWidget : Widget where TStyle : BaseTextStyle<TWidget, TStyle>, IStyle<TStyle>, new()
{
    [BindableProperty(defaultValue: "Theme.FontSize", listener: "OnFontSizeChanged")]
    public partial BindableProperty<float> FontSize { get; set; }

    [BindableProperty(defaultValue: "PixUI.FontWeight.Normal", listener: "OnFontWeightChanged")]
    public partial BindableProperty<FontWeight> FontWeight { get; set; }

    [BindableProperty(defaultValue: "DefaultTextColor", listener: "OnTextColorChanged")]
    public partial BindableProperty<Color> TextColor { get; set; }

    protected virtual Color DefaultTextColor => Theme.TextColor;
    
    protected abstract void OnFontSizeChanged(TWidget widget);
    protected abstract void OnFontWeightChanged(TWidget widget);
    protected abstract void OnTextColorChanged(TWidget widget);
}