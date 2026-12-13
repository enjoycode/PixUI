using System.Collections.Generic;
using NUnit.Framework;
using PixUI.KanBan;

namespace PixUI.UnitTests;

public class KanBanControllerTest
{
    private KanBanController<string> _controller = null!;
    private KanBanColumn<string> _col1 = null!;
    private KanBanColumn<string> _col2 = null!;

    [SetUp]
    public void SetUp()
    {
        _controller = new KanBanController<string>();
        _col1 = new KanBanColumn<string>("列1", new List<string> { "a", "b", "c" });
        _col2 = new KanBanColumn<string>("列2", new List<string> { "x", "y" });
        _controller.Columns.Add(_col1);
        _controller.Columns.Add(_col2);
    }

    [Test]
    public void MoveCardForwardInSameColumn()
    {
        //索引基于包含被拖卡片的列表计算: 2 = 插入到 b 与 c 之间
        Assert.That(_controller.MoveCard("a", _col1, 2), Is.True);
        Assert.That(_col1.Cards, Is.EqualTo(new List<string> { "b", "a", "c" }));
    }

    [Test]
    public void MoveCardBackwardInSameColumn()
    {
        Assert.That(_controller.MoveCard("c", _col1, 0), Is.True);
        Assert.That(_col1.Cards, Is.EqualTo(new List<string> { "c", "a", "b" }));
    }

    [Test]
    public void MoveCardAcrossColumns()
    {
        Assert.That(_controller.MoveCard("b", _col2, 1), Is.True);
        Assert.That(_col1.Cards, Is.EqualTo(new List<string> { "a", "c" }));
        Assert.That(_col2.Cards, Is.EqualTo(new List<string> { "x", "b", "y" }));
    }

    [Test]
    public void MoveCardToSamePositionIsNoOp()
    {
        //b 原索引 1，插入到自身之前或之后均为空操作
        Assert.That(_controller.MoveCard("b", _col1, 1), Is.False);
        Assert.That(_controller.MoveCard("b", _col1, 2), Is.False);
        Assert.That(_col1.Cards, Is.EqualTo(new List<string> { "a", "b", "c" }));
    }

    [Test]
    public void MoveCardClampsOutOfRangeIndex()
    {
        Assert.That(_controller.MoveCard("a", _col1, 99), Is.True);
        Assert.That(_col1.Cards, Is.EqualTo(new List<string> { "b", "c", "a" }));
    }

    [Test]
    public void MoveUnknownCardReturnsFalse() { Assert.That(_controller.MoveCard("unknown", _col1, 0), Is.False); }

    [Test]
    public void RemoveCardTest()
    {
        Assert.That(_controller.RemoveCard("b"), Is.True);
        Assert.That(_col1.Cards, Is.EqualTo(new List<string> { "a", "c" }));
        Assert.That(_controller.RemoveCard("b"), Is.False);
        Assert.That(_controller.RemoveCard("unknown"), Is.False);
    }

    [Test]
    public void CardMovedEventTest()
    {
        KanBanColumn<string>? source = null;
        var sourceIndex = -1;
        KanBanColumn<string>? target = null;
        var targetIndex = -1;
        _controller.CardMoved += (s, si, t, ti) =>
        {
            source = s;
            sourceIndex = si;
            target = t;
            targetIndex = ti;
        };

        Assert.That(_controller.MoveCard("a", _col2, 1), Is.True);
        Assert.That(ReferenceEquals(source, _col1), Is.True);
        Assert.That(sourceIndex, Is.EqualTo(0));
        Assert.That(ReferenceEquals(target, _col2), Is.True);
        Assert.That(targetIndex, Is.EqualTo(1));
    }
}