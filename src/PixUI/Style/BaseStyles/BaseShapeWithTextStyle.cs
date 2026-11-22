namespace PixUI;

public abstract class BaseShapeWithTextStyle<TWidget, TStyle> : BaseTextStyle<TWidget, TStyle>
    where TWidget : Widget where TStyle : BaseShapeWithTextStyle<TWidget, TStyle>, IStyle<TStyle>, new()
{
    //TODO: FillColor, BorderWidth, BorderColor...
}