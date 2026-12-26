using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PixUI.AIChatBox;

namespace PixUI.UnitTests.AIChatBox;

/// <summary>
/// 聊天侧代码块几何回归：块高必须包含内容内下边距（ContentBottomPadding），
/// 守护「末行紧贴背景边框」一类回归（绘制路径无像素断言，高度公式是唯一可测防线）。
/// </summary>
public sealed class ChatBoxCodeBlockGeometryTest
{
    [Test]
    public void CodeBlockHeightReservesContentBottomPadding()
    {
        var element = new MarkdownElement();
        var controller = new ChatBoxController { Width = 400f };
        element.Append("```csharp\nline one\nline two\n```\n", controller);

        var blocks = (List<MarkdownBlock>)GetField(element, "_blocks");
        Assert.That(blocks, Has.Count.EqualTo(1));
        var codeBlock = (MarkdownCodeBlock)blocks[0];

        var lines = (List<IParagraph?>)GetField(codeBlock, "_lines");
        var linesExtent = lines.Sum(l => l?.Height ?? MarkdownCodeRender.EmptyLineHeight);

        Assert.That(codeBlock.Height,
            Is.EqualTo(linesExtent + MarkdownCodeRender.HeaderHeight
                                   + MarkdownCodeRender.ContentBottomPadding
                                   + MarkdownCodeRender.Padding * 2).Within(0.01f),
            "块高 = 行累计 + 头部 + 内容内下边距 + 块与背景上下边距");
    }

    private static object GetField(object target, string name) =>
        target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)
            ?.GetValue(target)
        ?? throw new System.InvalidOperationException($"Field {name} not found.");
}