using System.Diagnostics;

namespace PixUI.Live;

partial class LiveWidgetManager
{
    private const string CatalogLayout = "Layout";

    private static LiveWidgetMeta MakeRow() => LiveWidgetMeta.Make<Row>(
        MaterialIcons.ViewArray,
        catalog: CatalogLayout,
        properties:
        [
            (nameof(Row.Alignment), false, null, null),
            (nameof(Row.Spacing), false, null, null),
        ],
        slots:
        [
            new(nameof(Row.Children), ContainerType.MultiChild, ChildrenLayoutAxis.Horizontal)
        ],
        onAddToCanvas: static (element) =>
        {
            //默认添加3个占位子级
            var defaultSlot = element.Meta!.DefaultSlot;
            for (var i = 0; i < 3; i++)
            {
                defaultSlot.TryAddChild(element.Target!,
                    element.CreatePlaceHolder(defaultSlot.PropertyName, new(100, 50), null, null));
            }
        }
    );

    private static LiveWidgetMeta MakeColumn() => LiveWidgetMeta.Make<Column>(
        MaterialIcons.ViewDay,
        catalog: CatalogLayout,
        properties:
        [
            (nameof(Column.Alignment), false, null, null),
            (nameof(Column.Spacing), false, null, null),
        ],
        slots:
        [
            new(nameof(Column.Children), ContainerType.MultiChild, ChildrenLayoutAxis.Vertical)
        ],
        onAddToCanvas: static (element) =>
        {
            //默认添加3个占位子级
            var defaultSlot = element.Meta!.DefaultSlot;
            for (var i = 0; i < 3; i++)
            {
                defaultSlot.TryAddChild(element.Target!,
                    element.CreatePlaceHolder(defaultSlot.PropertyName, new(100, 50), null, null));
            }
        }
    );

    private static LiveWidgetMeta MakeExpanded() => LiveWidgetMeta.Make<Expanded>(
        MaterialIcons.AspectRatio,
        catalog: CatalogLayout,
        properties:
        [
            (nameof(Expanded.Flex), false, null, null)
        ],
        slots:
        [
            new(nameof(Expanded.Child), ContainerType.SingleChildReversed)
        ]
    );

    private static LiveWidgetMeta MakeCenterMeta() => LiveWidgetMeta.Make<Center>(
        MaterialIcons.CenterFocusStrong,
        catalog: CatalogLayout,
        slots:
        [
            new(nameof(Center.Child), ContainerType.SingleChild)
        ]);

    private static LiveWidgetMeta MakeCardMeta() => LiveWidgetMeta.Make<Card>(
        MaterialIcons.FeaturedVideo,
        catalog: CatalogLayout,
        properties:
        [
            (nameof(Card.Margin), false, null, null),
            (nameof(Card.Padding), false, null, null),
            (nameof(Card.Color), false, null, null),
            (nameof(Card.ShadowColor), false, null, null),
            (nameof(Card.Elevation), false, null, null),
        ],
        slots:
        [
            new(nameof(Card.Child), ContainerType.SingleChild)
        ]);

    private static LiveWidgetMeta MakeStackMeta() => LiveWidgetMeta.Make<Stack>(
        MaterialIcons.Layers,
        catalog: CatalogLayout,
        slots:
        [
            new(nameof(Stack.Children), ContainerType.MultiChild, ChildrenLayoutAxis.Positioned)
        ]
    );

    private static LiveWidgetMeta MakePositionedMeta() => LiveWidgetMeta.Make<Positioned>(
        MaterialIcons.PictureInPicture,
        catalog: string.Empty,
        properties:
        [
            (nameof(Positioned.Left), false, null, null),
            (nameof(Positioned.Top), false, null, null),
            (nameof(Positioned.Right), false, null, null),
            (nameof(Positioned.Bottom), false, null, null),
        ],
        slots:
        [
            new(nameof(Positioned.Child), ContainerType.SingleChildReversed)
        ]
    );

    private static LiveWidgetMeta MakeFormMeta() => LiveWidgetMeta.Make<Form>(
        MaterialIcons.TableView,
        catalog: CatalogLayout,
        properties:
        [
            (nameof(Form.LabelWidth), false, null, null)
        ],
        slots:
        [
            new(nameof(Form.Children), ContainerType.MultiChild, ChildrenLayoutAxis.Vertical)
        ],
        onAddToCanvas: static (element) =>
        {
            var defaultSlot = element.Meta!.DefaultSlot;
            for (var i = 0; i < 3; i++)
            {
                var formItemMeta = GetByName(nameof(FormItem));
                var child = element.CreatePlaceHolder(nameof(FormItem.Child), new(100, 30), null, null);
                var formItem = new FormItem("Label:",
                    element.CreatePlaceHolder(defaultSlot.PropertyName, null, formItemMeta, child));

                defaultSlot.TryAddChild(element.Target!, formItem);
            }
        }
    );

    private static LiveWidgetMeta MakeFormItemMeta() => LiveWidgetMeta.Make<FormItem>(
        MaterialIcons.TableRows,
        catalog: CatalogLayout,
        properties:
        [
            (nameof(FormItem.Label), false, initValue: "Label:", null)
        ],
        slots:
        [
            new(nameof(FormItem.Child), ContainerType.SingleChildReversed)
        ],
        onAddToCanvas: static (element) =>
        {
            Debug.Assert(element.Child == null);
            element.Child = element.CreatePlaceHolder(nameof(FormItem.Child), new(100, 30), null, null);
        }
    );
}