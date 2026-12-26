using System;
using System.Collections.Generic;
using NUnit.Framework;
using PixUI.AIChatBox;

namespace PixUI.UnitTests.AIChatBox;

/// <summary>
/// 流式追加高度一致性回归：AIMessage.AppendContent 的增量 H 更新必须与 OnLayout 重算一致
/// （旧版按块高累加 heightDiff、漏顶层块间距，流式 H 偏矮导致后续气泡压住上一条消息末行）。
/// </summary>
public sealed class ChatBoxMessageHeightTest
{
    private const string Doc = "para one\n\npara two\n\n- item a\n- item b\n\ntail paragraph";

    [Test]
    public void IncrementalHeightMatchesRelayoutAfterStreaming()
    {
        var controller = new ChatBoxController { Width = 400f };

        var streamed = new AIMessage();
        foreach (var chunk in Chunk(Doc, 7))
            streamed.AppendContent(chunk, controller);
        var streamedHeight = streamed.H;

        var relaid = new AIMessage();
        relaid.AppendContent(Doc, controller);
        relaid.OnLayout(controller.Width);

        Assert.That(streamedHeight, Is.EqualTo(relaid.H).Within(0.01f),
            "流式增量 H 必须与 OnLayout 重算一致（含顶层块间距）");
    }

    private static IEnumerable<string> Chunk(string doc, int size)
    {
        for (var i = 0; i < doc.Length; i += size)
            yield return doc.Substring(i, Math.Min(size, doc.Length - i));
    }
}