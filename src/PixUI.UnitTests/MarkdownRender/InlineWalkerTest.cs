using System.Collections.Generic;
using System.Linq;
using Markdig;
using Markdig.Extensions.EmphasisExtras;
using Markdig.Parsers;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;
using NUnit.Framework;
using PixUI.MarkdownRender;

namespace PixUI.UnitTests.MarkdownRender;

/// <summary>
/// MarkdownInlineWalker 规则测试（纯函数，无渲染依赖）：
/// 格式识别 / 嵌套叠加 / 链接子级优先 / 代码段 / 换行合并 / 未知节点宽容
/// </summary>
public class InlineWalkerTest
{
    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder()
        .UseEmphasisExtras(EmphasisExtraOptions.Strikethrough)
        .Build();

    private static List<MarkdownSpan> Walk(string markdown)
    {
        var doc = MarkdownParser.Parse(markdown, Pipeline);
        var paragraph = (ParagraphBlock)doc[0];
        return MarkdownInlineWalker.Walk(paragraph.Inline!);
    }

    private static string Concat(IEnumerable<MarkdownSpan> spans) =>
        string.Concat(spans.Select(s => s.Text));

    [Test]
    public void PlainText_SingleMergedSpan()
    {
        var spans = Walk("hello world");
        Assert.That(spans, Has.Count.EqualTo(1));
        Assert.That(spans[0].Text, Is.EqualTo("hello world"));
        Assert.That(spans[0].Format, Is.EqualTo(MarkdownInlineFormat.None));
        Assert.That(spans[0].LinkUrl, Is.Null);
    }

    [Test]
    public void Emphasis_BoldItalicStrikeTriple()
    {
        Assert.That(Walk("**bold**")[0].Format, Is.EqualTo(MarkdownInlineFormat.Bold));
        Assert.That(Walk("*it*")[0].Format, Is.EqualTo(MarkdownInlineFormat.Italic));
        Assert.That(Walk("~~s~~")[0].Format, Is.EqualTo(MarkdownInlineFormat.Strike));
        Assert.That(Walk("***bi***")[0].Format,
            Is.EqualTo(MarkdownInlineFormat.Bold | MarkdownInlineFormat.Italic));
    }

    [Test]
    public void NestedEmphasis_InheritsAndComposes()
    {
        var spans = Walk("*a **b** c*");
        Assert.That(spans, Has.Count.GreaterThan(1));
        Assert.That(spans.Any(s =>
            s.Format == (MarkdownInlineFormat.Bold | MarkdownInlineFormat.Italic)), Is.True);
        Assert.That(spans.All(s => s.Format.HasFlag(MarkdownInlineFormat.Italic)), Is.True);
        Assert.That(Concat(spans), Is.EqualTo("a b c"));
    }

    [Test]
    public void CodeInline_CodeFormatOnly()
    {
        var spans = Walk("`code`");
        Assert.That(spans, Has.Count.EqualTo(1));
        Assert.That(spans[0].Format, Is.EqualTo(MarkdownInlineFormat.Code));
        Assert.That(spans[0].Text, Is.EqualTo("code"));
    }

    [Test]
    public void Link_ChildrenTextWithUrl()
    {
        var spans = Walk("[text](https://example.com)");
        Assert.That(spans, Has.Count.EqualTo(1));
        Assert.That(spans[0].Text, Is.EqualTo("text"));
        Assert.That(spans[0].LinkUrl, Is.EqualTo("https://example.com"));
    }

    [Test]
    public void LinkWithFormat_ChildFormatPreserved()
    {
        var spans = Walk("[**bold link**](https://example.com)");
        Assert.That(spans.Any(s => s.LinkUrl == "https://example.com"
                                   && s.Format == MarkdownInlineFormat.Bold), Is.True);
    }

    [Test]
    public void LineBreak_MergesWithAdjacentPlainText()
    {
        var spans = Walk("a  \nb");
        Assert.That(spans, Has.Count.EqualTo(1));
        Assert.That(spans[0].Text, Is.EqualTo("a\nb"));
    }

    [Test]
    public void HtmlInline_TagTextNoThrow()
    {
        var spans = Walk("a <b>x</b> c");
        Assert.That(Concat(spans), Does.Contain("<b>"));
    }

    [Test]
    public void HtmlEntity_TranscodedText()
    {
        var spans = Walk("AT&amp;T");
        Assert.That(Concat(spans), Is.EqualTo("AT&T"));
    }

    [Test]
    public void TaskList_SkippedWithoutThrow()
    {
        var pipeline = new MarkdownPipelineBuilder().UseTaskLists().Build();
        var doc = MarkdownParser.Parse("- [ ] task", pipeline);
        var list = (ListBlock)doc[0];
        var item = (ListItemBlock)list[0];
        var paragraph = (ParagraphBlock)item[0];
        var spans = MarkdownInlineWalker.Walk(paragraph.Inline!);
        Assert.That(spans, Has.Count.EqualTo(1));
        Assert.That(spans[0].Text.Trim(), Is.EqualTo("task"));
    }

    [Test]
    public void EmptyContainer_EmptyResult()
    {
        var spans = MarkdownInlineWalker.Walk(new ContainerInline());
        Assert.That(spans, Is.Empty);
    }

    [Test]
    public void MixedInline_FormatSequence()
    {
        var spans = Walk("plain **bold** tail");
        Assert.That(spans, Has.Count.EqualTo(3));
        Assert.That(spans[0].Format, Is.EqualTo(MarkdownInlineFormat.None));
        Assert.That(spans[1].Format, Is.EqualTo(MarkdownInlineFormat.Bold));
        Assert.That(spans[1].Text, Is.EqualTo("bold"));
        Assert.That(spans[2].Format, Is.EqualTo(MarkdownInlineFormat.None));
        Assert.That(Concat(spans), Is.EqualTo("plain bold tail"));
    }
}