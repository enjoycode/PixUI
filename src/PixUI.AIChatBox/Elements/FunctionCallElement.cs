using System.Text.Json;

namespace PixUI.AIChatBox;

internal sealed class FunctionCallElement : MessageElement
{
    public FunctionCallElement(string name, IDictionary<string, object?>? args)
    {
        using var pb = ParagraphBuilder.Create(ChatBoxTheme.ParagraphStyle);
        pb.PushStyle(ChatBoxTheme.ToolCallTextStyle);
        pb.AddText($"{name}(");

        if (args != null && args.Count > 0)
        {
            var isFirst = true;
            foreach (var arg in args)
            {
                if (!isFirst) pb.AddText(", ");
                else isFirst = false;

                pb.AddText($"{arg.Key}:");
                if (arg.Value is JsonElement { ValueKind: JsonValueKind.String } element)
                {
                    pb.AddText("\"");
                    var stringArg = element.GetString();
                    if (!string.IsNullOrEmpty(stringArg))
                    {
                        if (stringArg.Length <= 28)
                        {
                            pb.AddText(stringArg);
                        }
                        else
                        {
                            pb.AddText(stringArg.AsSpan(0, 26));
                            pb.AddText("...");
                        }
                    }

                    pb.AddText("\"");
                }
                else
                {
                    pb.AddText($"{arg.Value}");
                }
            }
        }

        pb.AddText(")");
        pb.Pop();
        _paragraph = pb.Build();
    }

    private readonly IParagraph? _paragraph;
    private const float PADDING = 5;
    private static readonly IconGlyph _toolIcon = new(MaterialIcons.Build, 15);

    internal override float Height => _paragraph?.Height + PADDING * 2 ?? 16 + PADDING * 2;

    internal override void OnLayout(float availableWidth)
    {
        _paragraph?.Layout(availableWidth - PADDING * 2);
    }

    internal override void OnPaint(ICanvas canvas, ChatBoxController controller)
    {
        var rect = Rect.FromLTWH(0, 0, controller.Width, Height);
        rect.Inflate(-1, -1);
        var round = RRect.FromRectAndRadius(rect, 3, 3);
        var bgPaint = Paint.Shared(ChatBoxTheme.ToolCallBackgroundColor);
        bgPaint.IsAntialias = true;
        canvas.DrawRRect(round, bgPaint);

        var accentRect = Rect.FromLTWH(rect.Left, rect.Top, 3, rect.Height);
        var accentPaint = Paint.Shared(ChatBoxTheme.ToolCallAccentColor);
        accentPaint.IsAntialias = true;
        var accentRRect = RRect.FromRectAndCorner(accentRect, Radius.Circular(3), Radius.Empty, Radius.Circular(3),
            Radius.Empty);
        canvas.DrawRRect(accentRRect, accentPaint);

        _toolIcon.Paint(canvas, ChatBoxTheme.ToolCallAccentColor, PADDING, PADDING);

        if (_paragraph != null)
            canvas.DrawParagraph(_paragraph, PADDING + 20, PADDING);
    }
}