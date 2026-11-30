using System;

namespace PixUI.Live;

partial class LiveWidgetManager
{
    private const string CatalogInput = "Input";

    private static LiveWidgetMeta MakeTextInputMeta() => LiveWidgetMeta.Make<TextInput>(
        MaterialIcons.TextFields,
        catalog: CatalogInput,
        properties:
        [
            (nameof(TextInput.Text), true, string.Empty, null),
            (nameof(TextInput.HintText), false, null, null),
            // (nameof(TextInput.TextColor), false, null, null),
            (nameof(TextInput.FillColor), false, null, null),
            (nameof(TextInput.Border), false, null, null),
            (nameof(TextInput.Width), false, 111f, null),
            (nameof(TextInput.Height), false, null, null),
        ]
    );

    private static LiveWidgetMeta MakeSelectMeta() => LiveWidgetMeta.Make<Select<string>>(
        MaterialIcons.EditAttributes,
        catalog: CatalogInput,
        name: "Select",
        properties:
        [
            (nameof(Select<>.Options), false, null, null),
            (nameof(Select<>.Value), false, string.Empty, null),
            (nameof(Select<>.TextColor), false, null, null),
            (nameof(Select<>.FillColor), false, null, null),
            (nameof(Select<>.Border), false, null, null),
            (nameof(TextInput.Width), false, 111f, null),
            (nameof(TextInput.Height), false, null, null),
        ]
    );

    private static LiveWidgetMeta MakeDatePickerMeta() => LiveWidgetMeta.Make<DatePicker>(
        MaterialIcons.Today,
        catalog: CatalogInput,
        properties:
        [
            (nameof(DatePicker.Date), false, initValue: DateTime.Today, editorName: "DateEditor"),
            //(nameof(DatePicker.TextColor), false, null, null),
            (nameof(DatePicker.FillColor), false, null, null),
            (nameof(DatePicker.Border), false, null, null),
            (nameof(TextInput.Width), false, initValue: 111f, null),
            (nameof(TextInput.Height), false, null, null),
        ]
    );
}