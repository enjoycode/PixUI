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
            new(nameof(TextInput.Text), typeof(BindableProperty<string>), false, true, initValue: string.Empty),
            new(nameof(TextInput.HintText), typeof(string), true),
            // new(nameof(TextInput.TextColor), typeof(State<Color>), true),
            // new(nameof(TextInput.FillColor), typeof(State<Color>), true),
            // new(nameof(TextInput.Border), typeof(InputBorder), true)
            new(nameof(TextInput.Width), typeof(BindableProperty<float?>), false, initValue: 111f),
            new(nameof(TextInput.Height), typeof(BindableProperty<float?>), false),
        ]
    );

    private static LiveWidgetMeta MakeSelectMeta() => LiveWidgetMeta.Make<Select<string>>(
        MaterialIcons.EditAttributes,
        catalog: CatalogInput,
        name: "Select",
        properties:
        [
            new(nameof(Select<>.Options), typeof(string[]), false),
            new(nameof(Select<>.Value), typeof(State<string?>), false, true,
                initValue: string.Empty),
            new(nameof(Select<>.TextColor), typeof(State<Color>), true),
            // new(nameof(Select<>.FillColor), typeof(State<Color>), true),
            // new(nameof(Select<>.Border), typeof(InputBorder), true)
            new(nameof(TextInput.Width), typeof(BindableProperty<float?>), false, initValue: 111f),
            new(nameof(TextInput.Height), typeof(BindableProperty<float?>), false),
        ]
    );

    private static LiveWidgetMeta MakeDatePickerMeta() => LiveWidgetMeta.Make<DatePicker>(
        MaterialIcons.Today,
        catalog: CatalogInput,
        properties:
        [
            new(nameof(DatePicker.Date), typeof(State<DateTime?>), false, true,
                initValue: DateTime.Today, editorName: "DateEditor"),
            // new(nameof(DatePicker.TextColor), typeof(State<Color>), true),
            // new(nameof(DatePicker.FillColor), typeof(State<Color>), true),
            // new(nameof(DatePicker.Border), typeof(InputBorder), true)
            new(nameof(TextInput.Width), typeof(BindableProperty<float?>), false, initValue: 111f),
            new(nameof(TextInput.Height), typeof(BindableProperty<float?>), false),
        ]
    );
}