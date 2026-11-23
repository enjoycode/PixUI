using System;

namespace PixUI;

[BindableWidget]
public sealed partial class DropFileInput : SingleChildWidget, IDroppable, ISizable
{
    public DropFileInput()
    {
        Width = 150;
        Height = 60;
        MouseRegion = new MouseRegion(opaque: true);

        var color = Colors.Gray;
        Child = new Center
        {
            Child = new Column
            {
                Children =
                {
                    new Icon(MaterialIcons.SaveAlt) { Style = { Size = 30, Color = color } },
                    new Text("Drop file here") { Style = { TextColor = color } },
                }
            }
        };
    }

    public MouseRegion MouseRegion { get; }
    private readonly Action<IDataTransferItem>? _onDrop;

    [BindableProperty(validator: "{0} >= 0", listener: "Repaint")]
    public partial BindableProperty<float?> Width { get; set; }

    [BindableProperty(validator: "{0} >= 0", listener: "Repaint")]
    public partial BindableProperty<float?> Height { get; set; }

    public Action<IDataTransferItem> OnDrop
    {
        init => _onDrop = value;
    }

    private static readonly float[] Intervals = [5f, 5f];

    bool IDroppable.AllowDrop(DragEvent dragEvent)
    {
        //TODO: 检查类型及大小限制
        return dragEvent.TransferItem is FileDataTransferItem;
    }

    void IDroppable.OnDragOver(DragEvent dragEvent, Point local) { }

    void IDroppable.OnDragLeave(DragEvent dragEvent) { }

    void IDroppable.OnDrop(DragEvent dragEvent, Point local) => _onDrop?.Invoke(dragEvent.TransferItem);

    public override float? GetWidth() => Width.Value;
    public override float? GetHeight() => Height.Value;

    public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
    {
        //Draw background
        var rect = RRect.FromRectAndRadius(Rect.FromLTWH(0, 0, W, H), 5, 5);
        var paint = Paint.Shared(new Color(0xFFF2F2F2));
        canvas.DrawRRect(rect, paint);

        base.OnPaint(canvas, area);

        //Draw dash border
        paint = Paint.Shared(Colors.Gray, PaintStyle.Stroke, 2f);
        using var dash = PathEffect.CreateDash(Intervals, 10);
        paint.PathEffect = dash;
        canvas.DrawRRect(rect, paint);
    }
}