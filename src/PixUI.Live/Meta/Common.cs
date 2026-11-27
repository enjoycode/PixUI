namespace PixUI.Live;

partial class LiveWidgetManager
{
    private const string CatalogCommon = "Common";

    private static LiveWidgetMeta MakeButtonMeta() => LiveWidgetMeta.Make<Button>(
        MaterialIcons.SmartButton,
        catalog: CatalogCommon,
        properties:
        [
            new(nameof(Button.Text), typeof(State<string>), true, true, "Button"),
            new(nameof(Button.Icon), typeof(State<IconData>), true, true),
            // new(nameof(Button.TextColor), typeof(State<Color>), true),
            // new(nameof(Button.FillColor), typeof(State<Color>), true)
        ],
        events:
        [
            new(nameof(Button.OnTap))
        ]
    );

    private static LiveWidgetMeta MakeTextMeta() => LiveWidgetMeta.Make<Text>(
        MaterialIcons.Translate,
        catalog: CatalogCommon,
        properties: new LivePropertyMeta[]
        {
            new(nameof(Text.Text), typeof(State<string>), false, true, "Hello World"),
            // new(nameof(Text.FontSize), typeof(State<float>), true),
            // new(nameof(Text.TextColor), typeof(State<Color>), true),
        }
    );
}