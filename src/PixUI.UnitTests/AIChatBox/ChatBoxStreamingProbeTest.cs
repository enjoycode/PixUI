using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PixUI.AIChatBox;

namespace PixUI.UnitTests.AIChatBox;

/// <summary>
/// 流式回归：引用块及其子块（列表/围栏代码/表格/标题/嵌套引用）分块流式传入
/// MarkdownElement.Append 后，最终结构须与单次全量解析基线一致；
/// 流中途仅约束顶层计数不超基线（捕捉截断/重复解析），高度瞬态超调属前缀固有闪变不设限。
/// </summary>
public sealed class ChatBoxStreamingProbeTest
{
    private const float Width = 400f;

    private static readonly string[] Docs =
    [
        "Lead paragraph\n\n> quoted line\n> - item a\n> - item b\n>\n> ```text\n> code line\n> ```\n>\n> tail quote\n\nTrailing paragraph",
        "> | H1 | H2 |\n> | --- | --- |\n> | a | b |\n> after table in quote",
        "> outer\n> > inner quote\n> > - nested item",
        "Before\n\n> - one\n> - two",
        "> # Heading in quote\n> para after heading",
        "> quoted\n\n# After heading",
        "- list item\n\n> quote after list",
        "| L | C | R |\n|:---|:---:|---:|\n| a | b | c |\n| d | e | f |",
        "1. one\n2. two\n10. ten",
        "- [x] done\n- [ ] todo\n- [ ] later",
        "# Title\n\npara\n\n- a\n- b\n\n> quote\n\n---\n\n| H1 | H2 |\n| --- | --- |\n| a | b |",
    ];

    [Test]
    public void StreamingQuoteWithMixedChildrenMatchesSingleParseBaseline()
    {
        for (var docIndex = 0; docIndex < Docs.Length; docIndex++)
        {
            var doc = Docs[docIndex];
            foreach (var chunkSize in new[] { 1, 7, 23 })
            {
                var baseline = new MarkdownElement();
                baseline.Append(doc, NewController());
                var baselineSig = Signature(baseline);
                var baselineHeight = baseline.Height;

                var streamed = new MarkdownElement();
                var controller = NewController();
                for (var i = 0; i < doc.Length; i += chunkSize)
                {
                    var chunk = doc.Substring(i, Math.Min(chunkSize, doc.Length - i));
                    try
                    {
                        streamed.Append(chunk, controller);
                    }
                    catch (Exception ex)
                    {
                        Assert.Fail($"doc#{docIndex} chunk#{i}(size={chunkSize}) threw: {ex.Message}");
                    }

                    Assert.That(TopLevelCount(streamed), Is.LessThanOrEqualTo(TopLevelCount(baseline)),
                        $"doc#{docIndex} top-level count overflow at chunk#{i}: {TopLevelCount(streamed)} > {TopLevelCount(baseline)}");
                }

                Assert.That(streamed.Height, Is.EqualTo(baselineHeight).Within(0.01f),
                    $"doc#{docIndex} height mismatch chunk={chunkSize}\nbaseline: {baselineSig}\nstreamed: {Signature(streamed)}");
                Assert.That(Signature(streamed), Is.EqualTo(baselineSig),
                    $"doc#{docIndex} structure mismatch chunk={chunkSize}");
            }
        }
    }

    private static ChatBoxController NewController()
    {
        var controller = new ChatBoxController();
        controller.Width = Width;
        return controller;
    }

    private static int TopLevelCount(MarkdownElement element) => ChildBlocks(element).Count;

    private static List<object> ChildBlocks(object block)
    {
        var field = block.GetType().GetField("_blocks", BindingFlags.NonPublic | BindingFlags.Instance);
        if (field?.GetValue(block) is not System.Collections.IList list) return [];
        return list.Cast<object>().ToList();
    }

    private static string Signature(MarkdownElement element) =>
        string.Join(" | ", ChildBlocks(element).Select(BlockSignature));

    private static string BlockSignature(object block)
    {
        var height = block is MarkdownBlock markdownBlock ? markdownBlock.Height : -1f;
        var children = ChildBlocks(block);
        return children.Count == 0
            ? $"{block.GetType().Name}({height:F2})"
            : $"{block.GetType().Name}({height:F2})[{string.Join(",", children.Select(BlockSignature))}]";
    }
}
