using NUnit.Framework;
using static PixUI.UnitTests.LayoutUtils;

namespace PixUI.UnitTests;

public class RowTest
{
    [Test]
    public void ChildHeightChangedTest()
    {
        var width1 = new RxValue<float?>(100f);
        var height1 = new RxValue<float?>(20f);
        var width2 = new RxValue<float?>(50f);
        var height2 = new RxValue<float?>(40f);
        var child1 = CreateChild(width1, height1);
        var child2 = CreateChild(width2, height2);
        var row = new Row(VerticalAlignment.Top, 10f);
        row.Children.Add(child1);
        row.Children.Add(child2);

        row.PerformLayout(300f, 100f);

        //初始布局: 总宽 100 + 10 + 50 = 160, 最高子级 40
        Assert.That(row.W, Is.EqualTo(160f));
        Assert.That(row.H, Is.EqualTo(40f));
        Assert.That(child1.W, Is.EqualTo(100f));
        Assert.That(child1.H, Is.EqualTo(20f));
        Assert.That(child1.X, Is.EqualTo(0f));
        Assert.That(child1.Y, Is.EqualTo(0f));
        Assert.That(child2.X, Is.EqualTo(110f));
        Assert.That(child2.Y, Is.EqualTo(0f));
        Assert.That(child2.H, Is.EqualTo(40f));

        //子组件2高度 40 -> 60, 触发Row.OnChildSizeChanged的dy分支
        height2.Value = 60f;
        RelayoutChildAndNotifyParent(child2, 50f, 40f);

        //Row高度更新为最高子级 60, 子级位置不变
        Assert.That(row.W, Is.EqualTo(160f));
        Assert.That(row.H, Is.EqualTo(60f));
        Assert.That(child2.H, Is.EqualTo(60f));
        Assert.That(child1.X, Is.EqualTo(0f));
        Assert.That(child1.Y, Is.EqualTo(0f));
        Assert.That(child2.X, Is.EqualTo(110f));
        Assert.That(child2.Y, Is.EqualTo(0f));
    }

    [Test]
    public void ChildHeightChangedRecenterTest()
    {
        var width1 = new RxValue<float?>(100f);
        var height1 = new RxValue<float?>(20f);
        var width2 = new RxValue<float?>(50f);
        var height2 = new RxValue<float?>(40f);
        var child1 = CreateChild(width1, height1);
        var child2 = CreateChild(width2, height2);
        var row = new Row(VerticalAlignment.Middle, 10f);
        row.Children.Add(child1);
        row.Children.Add(child2);

        row.PerformLayout(300f, 100f);

        //初始: 最高子级 40, child1 垂直居中 Y = (40 - 20) / 2 = 10
        Assert.That(row.H, Is.EqualTo(40f));
        Assert.That(child1.Y, Is.EqualTo(10f));
        Assert.That(child2.Y, Is.EqualTo(0f));

        //子组件2高度 40 -> 60, 最高子级变为 60
        height2.Value = 60f;
        RelayoutChildAndNotifyParent(child2, 50f, 40f);

        //child1 重新居中 Y = (60 - 20) / 2 = 20
        Assert.That(row.H, Is.EqualTo(60f));
        Assert.That(child1.Y, Is.EqualTo(20f));
        Assert.That(child2.Y, Is.EqualTo(0f));
    }

    [Test]
    public void ChildWidthChangedTest()
    {
        var width1 = new RxValue<float?>(100f);
        var height1 = new RxValue<float?>(20f);
        var width2 = new RxValue<float?>(50f);
        var height2 = new RxValue<float?>(40f);
        var child1 = CreateChild(width1, height1);
        var child2 = CreateChild(width2, height2);
        var row = new Row(VerticalAlignment.Top, 10f);
        row.Children.Add(child1);
        row.Children.Add(child2);

        row.PerformLayout(300f, 100f);

        //初始: Row.W = 160, child2.X = 110
        Assert.That(row.W, Is.EqualTo(160f));
        Assert.That(child2.X, Is.EqualTo(110f));

        //子组件1宽度 100 -> 60, 触发Row.OnChildSizeChanged的dx分支(无Expanded)
        width1.Value = 60f;
        RelayoutChildAndNotifyParent(child1, 100f, 20f);

        //总宽更新为 60 + 10 + 50 = 120, child2 左移至 70
        Assert.That(row.W, Is.EqualTo(120f));
        Assert.That(row.H, Is.EqualTo(40f));
        Assert.That(child1.W, Is.EqualTo(60f));
        Assert.That(child1.X, Is.EqualTo(0f));
        Assert.That(child2.X, Is.EqualTo(70f));
        Assert.That(child2.Y, Is.EqualTo(0f));
    }

    [Test]
    public void ChildSizeChangedPropagatesToParentTest()
    {
        var width = new RxValue<float?>(100f);
        var height = new RxValue<float?>(20f);
        var child = CreateChild(width, height);
        var row = new Row(VerticalAlignment.Top);
        row.Children.Add(child);
        var column = new Column(HorizontalAlignment.Left);
        column.Children.Add(row);

        column.PerformLayout(300f, 100f);

        //初始: Row (100, 20), Column (100, 20)
        Assert.That(row.W, Is.EqualTo(100f));
        Assert.That(row.H, Is.EqualTo(20f));
        Assert.That(column.W, Is.EqualTo(100f));
        Assert.That(column.H, Is.EqualTo(20f));

        //子组件高度 20 -> 50: Row高度增量更新后继续向上传播至Column
        height.Value = 50f;
        RelayoutChildAndNotifyParent(child, 100f, 20f);

        Assert.That(child.H, Is.EqualTo(50f));
        Assert.That(row.H, Is.EqualTo(50f));
        Assert.That(row.W, Is.EqualTo(100f));
        Assert.That(row.Y, Is.EqualTo(0f));
        Assert.That(column.H, Is.EqualTo(50f));
        Assert.That(column.W, Is.EqualTo(100f));
    }

    [Test]
    public void ChildWidthChangedWithExpandedTest()
    {
        var width1 = new RxValue<float?>(100f);
        var height1 = new RxValue<float?>(20f);
        var height2 = new RxValue<float?>(20f);
        var child1 = CreateChild(width1, height1);
        var child2 = new Container();
        child2.Height = height2;
        var expanded = new Expanded(child2);
        var row = new Row(VerticalAlignment.Top, 10f);
        row.Children.Add(child1);
        row.Children.Add(expanded);

        row.PerformLayout(300f, 100f);

        //初始: Expanded充满剩余空间 300 - 10 - 100 = 190
        Assert.That(row.W, Is.EqualTo(300f));
        Assert.That(row.H, Is.EqualTo(20f));
        Assert.That(expanded.W, Is.EqualTo(190f));
        Assert.That(expanded.X, Is.EqualTo(110f));
        Assert.That(child2.W, Is.EqualTo(190f));
        Assert.That(child2.H, Is.EqualTo(20f));

        //子组件1宽度 100 -> 60: Expanded重新获得 300 - 10 - 60 = 230
        width1.Value = 60f;
        RelayoutChildAndNotifyParent(child1, 100f, 20f);

        Assert.That(row.W, Is.EqualTo(300f));
        Assert.That(child1.W, Is.EqualTo(60f));
        Assert.That(child1.X, Is.EqualTo(0f));
        Assert.That(expanded.W, Is.EqualTo(230f));
        Assert.That(expanded.X, Is.EqualTo(70f));
        Assert.That(child2.W, Is.EqualTo(230f));
        Assert.That(child2.H, Is.EqualTo(20f));

        //子组件1宽度 60 -> 150: Expanded缩小为 300 - 10 - 150 = 140
        width1.Value = 150f;
        RelayoutChildAndNotifyParent(child1, 60f, 20f);

        Assert.That(row.W, Is.EqualTo(300f));
        Assert.That(child1.X, Is.EqualTo(0f));
        Assert.That(expanded.W, Is.EqualTo(140f));
        Assert.That(expanded.X, Is.EqualTo(160f));
        Assert.That(child2.W, Is.EqualTo(140f));
    }
}
