using System;
using System.Collections.Generic;
using System.Linq;
using Markdig.Extensions.Tables;
using NUnit.Framework;
using PixUI.MarkdownRender;

namespace PixUI.UnitTests.MarkdownRender;

/// <summary>
/// MarkdownTableLayout.Compute 边界用例（设计稿 §7.5 T1–T12）：纯几何计算，
/// 使用伪单元格（固有宽恒定、高度按折行数推算：Lines = ceil(intrinsic / 上次布局宽) × 20）。
/// </summary>
public class TableLayoutTest
{
    private const float Padding = MarkdownTableRender.CellPadding; // 6
    private const float LineHeight = 20f;

    private sealed class FakeCell(float intrinsic) : MarkdownTableCell
    {
        public float LastLayoutWidth { get; private set; } = -1;

        public override float IntrinsicWidth => intrinsic;

        public override float Height =>
            Math.Max(1, (int)Math.Ceiling(intrinsic / Math.Max(1, LastLayoutWidth))) * LineHeight;

        public override void Layout(float width) => LastLayoutWidth = width;
    }

    private static List<List<MarkdownTableCell?>> Rows(params MarkdownTableCell[][] cellsPerRow)
    {
        var rows = new List<List<MarkdownTableCell?>>();
        foreach (var row in cellsPerRow)
            rows.Add(row.Select(c => (MarkdownTableCell?)c).ToList());
        return rows;
    }

    private static TableLayoutResult Compute(float availableWidth, params MarkdownTableCell[][] cellsPerRow) =>
        MarkdownTableLayout.Compute(Rows(cellsPerRow), 0, [], availableWidth);

    [Test]
    public void T1_NaturalWidth_WhenAllColumnsFit()
    {
        const float slack = MarkdownTableLayout.FixedColumnWidthSlack;
        var a = new FakeCell(20);
        var b = new FakeCell(30);
        var layout = Compute(500, new[] { a, b });

        Assert.That(layout.ColumnCount, Is.EqualTo(2));
        Assert.That(layout.ColumnWidths[0], Is.EqualTo(20 + slack));
        Assert.That(layout.ColumnWidths[1], Is.EqualTo(30 + slack));
        Assert.That(layout.Width, Is.EqualTo(20 + 30 + Padding * 2 * 2 + slack * 2).Within(0.01));

        // 固定列也按分配宽（固有 + 浮点松弛）重排：行高以放置宽为准
        Assert.That(a.LastLayoutWidth, Is.EqualTo(20 + slack).Within(0.01));
        Assert.That(b.LastLayoutWidth, Is.EqualTo(30 + slack).Within(0.01));
    }

    [Test]
    public void T2_FixedAndRemainder()
    {
        var a = new FakeCell(10);
        var b = new FakeCell(9999);
        var c = new FakeCell(10);
        var layout = Compute(300, new[] { a, b, c });

        const float slack = MarkdownTableLayout.FixedColumnWidthSlack;
        var totalWidth = 300 - Padding * 2 * 3; // 264
        Assert.That(totalWidth / 3, Is.EqualTo(88));
        Assert.That(layout.ColumnWidths[0], Is.EqualTo(10 + slack));
        Assert.That(layout.ColumnWidths[2], Is.EqualTo(10 + slack));
        var share = totalWidth - 20 - slack * 2; // 固定列含松弛，余下相应缩小
        Assert.That(layout.ColumnWidths[1], Is.EqualTo(share).Within(0.01));
        Assert.That(b.LastLayoutWidth, Is.EqualTo(share).Within(0.01)); // 非固定列重排
        Assert.That(layout.Width, Is.EqualTo(300).Within(0.01));
    }

    [Test]
    public void T3_AllWide_EqualSplit()
    {
        var layout = Compute(300,
            new[] { new FakeCell(9999), new FakeCell(9999), new FakeCell(9999) });

        var share = (300 - Padding * 2 * 3) / 3;
        foreach (var w in layout.ColumnWidths)
            Assert.That(w, Is.EqualTo(share).Within(0.01));
        Assert.That(layout.Width, Is.EqualTo(300).Within(0.01));
    }

    [Test]
    public void T4_NullCell_RowHeightFromOthers()
    {
        var layout = Compute(300, new[] { new FakeCell(40), null });

        // 行高 = 内容高 + 2×padding；FakeCell(40) 在测量宽 288 下为 1 行 → 20
        Assert.That(layout.RowHeights[0], Is.EqualTo(20 + Padding * 2).Within(0.01));
        Assert.That(layout.CellRects[0].Count, Is.EqualTo(2)); // 空单元格仍有网格矩形
        Assert.That(layout.CellRects[0][1].Width, Is.EqualTo(Padding * 2).Within(0.01));
    }

    [Test]
    public void T5_RaggedRows_PaddedToColumnCount()
    {
        var layout = Compute(300,
            new[] { new FakeCell(10) },
            new[] { new FakeCell(10), new FakeCell(10) });

        Assert.That(layout.ColumnCount, Is.EqualTo(2));
        Assert.That(layout.RowCount, Is.EqualTo(2));
        Assert.That(layout.CellRects[0].Count, Is.EqualTo(2)); // 首行补空

        // 列数也可由 alignments 决定
        var byAlignments = MarkdownTableLayout.Compute(Rows(new[] { new FakeCell(10) }), 0,
            new[] { (TableColumnAlign?)TableColumnAlign.Center, null }, 300);
        Assert.That(byAlignments.ColumnCount, Is.EqualTo(2));
    }

    [Test]
    public void T6_AllEmptyColumn_ZeroWidth()
    {
        var layout = Compute(300, new[] { new FakeCell(50), null });
        Assert.That(layout.ColumnWidths[1], Is.EqualTo(0));
    }

    [Test]
    public void T7_UnbreakableWord_NotFixed()
    {
        var wide = new FakeCell(5000);
        var layout = Compute(300, new[] { wide });

        // 单列：totalWidth = 288 < 5000 → 非固定 → 均分 288 并重排
        Assert.That(layout.ColumnWidths[0], Is.EqualTo(288).Within(0.01));
        Assert.That(wide.LastLayoutWidth, Is.EqualTo(288).Within(0.01));
    }

    [Test]
    public void T8_TinyAvailableWidth_NoNegativeOrCrash()
    {
        var layout = Compute(10, new[] { new FakeCell(50), new FakeCell(50) });

        Assert.That(layout.Width, Is.GreaterThanOrEqualTo(0));
        foreach (var w in layout.ColumnWidths)
            Assert.That(w, Is.GreaterThanOrEqualTo(0));

        // 空行 → 空结果
        var empty = MarkdownTableLayout.Compute([], 0, [], 300);
        Assert.That(empty.RowCount, Is.EqualTo(0));
        Assert.That(empty.Width, Is.EqualTo(0));
    }

    [Test]
    public void T9_AlignmentNormalized()
    {
        var layout = MarkdownTableLayout.Compute(Rows(new[] { new FakeCell(10) }), 0,
            new[] { (TableColumnAlign?)null, TableColumnAlign.Center, TableColumnAlign.Right }, 300);

        Assert.That(layout.ColumnAlignments[0], Is.EqualTo(TableColumnAlign.Left));
        Assert.That(layout.ColumnAlignments[1], Is.EqualTo(TableColumnAlign.Center));
        Assert.That(layout.ColumnAlignments[2], Is.EqualTo(TableColumnAlign.Right));
    }

    [Test]
    public void T10_HeaderRowCount_DoesNotAffectGeometry()
    {
        var rows = Rows(new[] { new FakeCell(10), new FakeCell(20) });
        var withHeader = MarkdownTableLayout.Compute(rows, 1, [], 300);
        var withoutHeader = MarkdownTableLayout.Compute(rows, 0, [], 300);

        Assert.That(withHeader.Height, Is.EqualTo(withoutHeader.Height).Within(0.01));
        Assert.That(withHeader.ColumnWidths.Count, Is.EqualTo(withoutHeader.ColumnWidths.Count));
    }

    [Test]
    public void T11_Idempotent()
    {
        var cell = new FakeCell(9999);
        var rows = Rows(new[] { cell });
        var first = MarkdownTableLayout.Compute(rows, 0, [], 300);
        var second = MarkdownTableLayout.Compute(rows, 0, [], 300);

        Assert.That(second.Width, Is.EqualTo(first.Width).Within(0.0001));
        Assert.That(second.Height, Is.EqualTo(first.Height).Within(0.0001));
        Assert.That(cell.LastLayoutWidth, Is.EqualTo(first.ColumnWidths[0]).Within(0.0001));
    }

    [Test]
    public void T12_FloatClosure()
    {
        var available = 333.33f;
        var layout = Compute(available,
            new[] { new FakeCell(9999), new FakeCell(9999), new FakeCell(9999) });

        var sum = 0f;
        foreach (var w in layout.ColumnWidths)
            sum += w;
        Assert.That(sum + Padding * 2 * layout.ColumnCount, Is.EqualTo(available).Within(0.01));
    }

    [Test]
    public void IntrinsicWidth_IsMaxAcrossRows()
    {
        var layout = Compute(300,
            new[] { new FakeCell(10), new FakeCell(50) },
            new[] { new FakeCell(20), new FakeCell(30) });

        // 列 0 固有 max(10,20)=20；列 1 max(50,30)=50；avg=(300−24)/2=138 → 均固定（含浮点松弛）
        const float slack = MarkdownTableLayout.FixedColumnWidthSlack;
        Assert.That(layout.ColumnWidths[0], Is.EqualTo(20 + slack));
        Assert.That(layout.ColumnWidths[1], Is.EqualTo(50 + slack));
        Assert.That(layout.Width, Is.EqualTo(20 + 50 + Padding * 2 * 2 + slack * 2).Within(0.01));
    }

    [Test]
    public void RowGeometry_ContentRectInsets()
    {
        var layout = Compute(300, new[] { new FakeCell(40) });
        var cellRect = layout.CellRects[0][0];
        var contentRect = layout.CellContentRects[0][0];

        Assert.That(cellRect.Height, Is.EqualTo(20 + Padding * 2).Within(0.01));
        Assert.That(contentRect.Top, Is.EqualTo(cellRect.Top + Padding).Within(0.01));
        Assert.That(contentRect.Height, Is.EqualTo(20).Within(0.01));
        Assert.That(layout.GetCellRect(0, 0, contentOnly: true).Top,
            Is.EqualTo(contentRect.Top).Within(0.0001));
    }

    [Test]
    public void WiderViewport_DoesNotShrinkColumn_WhenCrossingFixedThreshold()
    {
        // 三列固有宽 10 / 100 / 1000。可用宽 335 时均值为 99.67，第二列仍是弹性列；
        // 可用宽 336 时均值达到 100，第二列转为固定列。旧实现会让它从剩余宽份额突然缩回固有宽。
        var cells = new[] { new FakeCell(10), new FakeCell(100), new FakeCell(1000) };
        var narrow = Compute(335, cells);
        var wide = Compute(336, cells);

        Assert.That(wide.ColumnWidths[1],
            Is.GreaterThanOrEqualTo(narrow.ColumnWidths[1]));
    }

    [Test]
    public void ColumnWidths_AreMonotonic_AsAvailableWidthIncreases()
    {
        var cells = new[] { new FakeCell(10), new FakeCell(100), new FakeCell(1000) };
        var previous = Compute(200, cells);

        for (var availableWidth = 201f; availableWidth <= 900f; availableWidth += 1f)
        {
            var current = Compute(availableWidth, cells);
            Assert.That(current.Width, Is.GreaterThanOrEqualTo(previous.Width));
            for (var column = 0; column < current.ColumnCount; column++)
                Assert.That(current.ColumnWidths[column],
                    Is.GreaterThanOrEqualTo(previous.ColumnWidths[column]));
            previous = current;
        }
    }

    [Test]
    public void AllColumnsFit_UsesNaturalWidthWithoutExceedingAvailableWidth()
    {
        const float slack = MarkdownTableLayout.FixedColumnWidthSlack;
        var availableWidth = 20 + 30 + slack * 2 + Padding * 2 * 2;
        var layout = Compute(availableWidth, new[] { new FakeCell(20), new FakeCell(30) });

        Assert.That(layout.ColumnWidths[0], Is.EqualTo(20 + slack).Within(0.01));
        Assert.That(layout.ColumnWidths[1], Is.EqualTo(30 + slack).Within(0.01));
        Assert.That(layout.Width, Is.EqualTo(availableWidth).Within(0.01));
    }
}