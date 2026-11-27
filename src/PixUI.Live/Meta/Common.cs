namespace PixUI.Live;

partial class LiveWidgetManager
{
    private const string CatalogCommon = "Common";

    private static LiveWidgetMeta MakeButtonMeta() => LiveWidgetMeta.Make<Button>(
        MaterialIcons.SmartButton,
        catalog: CatalogCommon,
        properties:
        [
            new(nameof(Button.Text), typeof(BindableProperty<string>), true, true, "Button"),
            new(nameof(Button.Icon), typeof(BindableProperty<IconData>), true, true),
            new(nameof(Button.TextColor), typeof(StyleProperty<Color>), true),
            new(nameof(Button.FillColor), typeof(StyleProperty<Color>), true)
        ],
        events:
        [
            new(nameof(Button.OnTap))
        ]
    );

    private static LiveWidgetMeta MakeTextMeta() => LiveWidgetMeta.Make<Text>(
        MaterialIcons.Translate,
        catalog: CatalogCommon,
        properties:
        [
            new(nameof(Text.Text), typeof(BindableProperty<string>), false, true, "Hello World"),
            new(nameof(Text.FontSize), typeof(StyleProperty<float>), true),
            new(nameof(Text.TextColor), typeof(StyleProperty<Color>), true),
        ]
    );
}