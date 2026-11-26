using System;

namespace PixUI;

[Flags]
public enum SourceGenClassType
{
    None = 0,
    StylableWidget = 1,
    BindableWidget = 2,
}

public enum PropertyType
{
    BindableProperty = 0,
    StyleProperty = 1,
    StateProperty = 2,
}