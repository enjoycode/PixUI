using System;

namespace PixUI;

public sealed class ExpandIcon : SingleChildWidget, IMouseRegion
{
    public MouseRegion MouseRegion { get; }

    public Action<PointerEvent> OnPointerDown
    {
        set => MouseRegion.PointerDown += value;
    }

    public ExpandIcon(Animation<float> turns, BindableProperty<float>? size = null,
        BindableProperty<Color>? color = null)
    {
        MouseRegion = new MouseRegion();

        var icon = new Icon(MaterialIcons.ExpandMore); //TODO: use path
        if (size != null) icon.Size = size.Value;
        if (color != null) icon.Color = color.Value;

        Child = new RotationTransition(turns)
        {
            Child = icon
        };
    }
}