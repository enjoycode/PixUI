namespace PixUI.Live;

partial class LiveWidgetManager
{
    private const string CatalogCommon = "Common";

    private static LiveWidgetMeta MakeButtonMeta() => LiveWidgetMeta.Make<Button>(
        MaterialIcons.SmartButton,
        catalog: CatalogCommon,
        properties:
        [
            (nameof(Button.Text), true, "Button", null),
            (nameof(Button.Icon), true, null, null),
            (nameof(Button.TextColor), false, null, null),
            (nameof(Button.FillColor), false, null, null),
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
            (nameof(Text.Text), false, "Hello World", null),
            (nameof(Text.FontSize), false, null, null),
            (nameof(Text.TextColor), false, null, null),
        ]
    );
}