using NUnit.Framework;
using static PixUI.UnitTests.LayoutUtils;

namespace PixUI.UnitTests;

public class ColumnTest
{
    [Test]
    public void ChildWidthChangedTest()
    {
        var width1 = new RxValue<float?>(100f);
        var height1 = new RxValue<float?>(20f);
        var width2 = new RxValue<float?>(50f);
        var height2 = new RxValue<float?>(40f);
        var child1 = CreateChild(width1, height1);
        var child2 = CreateChild(width2, height2);
        var column = new Column(HorizontalAlignment.Right, 10f);
        column.Children.Add(child1);
        column.Children.Add(child2);

        column.PerformLayout(300f, 100f);

        //初始布局: 总高 20 + 10 + 40 = 70, 最宽子级 100; Right对齐: child1.X = 0, child2.X = 50
        Assert.That(column.W, Is.EqualTo(100f));
        Assert.That(column.H, Is.EqualTo(70f));
        Assert.That(child1.X, Is.EqualTo(0f));
        Assert.That(child1.Y, Is.EqualTo(0f));
        Assert.That(child2.X, Is.EqualTo(50f));
        Assert.That(child2.Y, Is.EqualTo(30f));

        //子组件2宽度 50 -> 120, 触发Column.OnChildSizeChanged的dx分支
        width2.Value = 120f;
        RelayoutChildAndNotifyParent(child2, 50f, 40f);

        //最宽子级更新为 120 并按Right对齐重设X: child1.X = 120 - 100 = 20
        Assert.That(column.W, Is.EqualTo(120f));
        Assert.That(column.H, Is.EqualTo(70f));
        Assert.That(child2.W, Is.EqualTo(120f));
        Assert.That(child1.X, Is.EqualTo(20f));
        Assert.That(child1.Y, Is.EqualTo(0f));
        Assert.That(child2.X, Is.EqualTo(0f));
        Assert.That(child2.Y, Is.EqualTo(30f));
    }

    [Test]
    public void ChildHeightChangedTest()
    {
        var width1 = new RxValue<float?>(100f);
        var height1 = new RxValue<float?>(20f);
        var width2 = new RxValue<float?>(50f);
        var height2 = new RxValue<float?>(40f);
        var child1 = CreateChild(width1, height1);
        var child2 = CreateChild(width2, height2);
        var column = new Column(HorizontalAlignment.Right, 10f);
        column.Children.Add(child1);
        column.Children.Add(child2);

        column.PerformLayout(300f, 100f);

        //初始: Column (100, 70), child2.Y = 30
        Assert.That(column.W, Is.EqualTo(100f));
        Assert.That(column.H, Is.EqualTo(70f));
        Assert.That(child2.Y, Is.EqualTo(30f));

        //子组件1高度 20 -> 50, 触发Column.OnChildSizeChanged的dy分支(无Expanded)
        height1.Value = 50f;
        RelayoutChildAndNotifyParent(child1, 100f, 20f);

        //总高更新为 50 + 10 + 40 = 100, child2 下移至 60
        Assert.That(column.W, Is.EqualTo(100f));
        Assert.That(column.H, Is.EqualTo(100f));
        Assert.That(child1.H, Is.EqualTo(50f));
        Assert.That(child1.Y, Is.EqualTo(0f));
        Assert.That(child2.Y, Is.EqualTo(60f));
        Assert.That(child2.X, Is.EqualTo(50f));
    }

    [Test]
    public void ChildHeightChangedWithExpandedTest()
    {
        var width1 = new RxValue<float?>(100f);
        var height1 = new RxValue<float?>(20f);
        var width2 = new RxValue<float?>(100f);
        var height2 = new RxValue<float?>(20f);
        var child1 = CreateChild(width1, height1);
        var child2 = CreateChild(width2, height2);
        var expanded = new Expanded(child2);
        var column = new Column(HorizontalAlignment.Left, 10f);
        column.Children.Add(child1);
        column.Children.Add(expanded);

        column.PerformLayout(300f, 100f);

        //初始: Expanded充满剩余空间 100 - 10 - 20 = 70
        Assert.That(column.W, Is.EqualTo(100f));
        Assert.That(column.H, Is.EqualTo(100f));
        Assert.That(expanded.H, Is.EqualTo(70f));
        Assert.That(expanded.Y, Is.EqualTo(30f));
        Assert.That(child2.H, Is.EqualTo(20f));

        //子组件1高度 20 -> 50: Expanded重新获得 100 - 10 - 50 = 40
        height1.Value = 50f;
        RelayoutChildAndNotifyParent(child1, 100f, 20f);

        Assert.That(column.W, Is.EqualTo(100f));
        Assert.That(column.H, Is.EqualTo(100f));
        Assert.That(child1.H, Is.EqualTo(50f));
        Assert.That(child1.Y, Is.EqualTo(0f));
        Assert.That(expanded.H, Is.EqualTo(40f));
        Assert.That(expanded.Y, Is.EqualTo(60f));
        Assert.That(child2.H, Is.EqualTo(20f));

        //子组件1高度 50 -> 80: Expanded缩小为 100 - 10 - 80 = 10
        height1.Value = 80f;
        RelayoutChildAndNotifyParent(child1, 100f, 50f);

        Assert.That(column.H, Is.EqualTo(100f));
        Assert.That(child1.Y, Is.EqualTo(0f));
        Assert.That(expanded.H, Is.EqualTo(10f));
        Assert.That(expanded.Y, Is.EqualTo(90f));
        Assert.That(child2.H, Is.EqualTo(10f));
    }
}
