namespace PixUI;

public sealed class ColorPalette : View
{
    public ColorPalette(State<Color> color)
    {
        _color = color;
        State<double> hueState = color.Value.GetHue();
        _opacityState = color.Value.Alpha;
        _hslColor = color.Value.WithAlpha(255);

        _hslColor.AddListener(this, static (w, _) => ((ColorPalette)w).OnHslColorChanged());
        _opacityState.AddListener(this, static (w, _) => ((ColorPalette)w).OnOpacityChanged());

        Child = new Column()
        {
            Spacing = 5,
            Children =
            [
                new Expanded(new HslColorPanel(hueState, _hslColor)),
                new HueSlider(hueState),
                new OpacitySlider(_opacityState, _hslColor),
            ]
        };
    }

    private readonly State<Color> _color;
    private readonly State<Color> _hslColor;
    private readonly State<double> _opacityState;

    private void OnHslColorChanged() => _color.Value = _hslColor.Value.WithAlpha((byte)_opacityState.Value);

    private void OnOpacityChanged() => _color.Value = _color.Value.WithAlpha((byte)_opacityState.Value);
}