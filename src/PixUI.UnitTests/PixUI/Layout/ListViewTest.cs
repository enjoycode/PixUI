using System.Collections.Generic;
using System.Collections.ObjectModel;
using NUnit.Framework;

namespace PixUI.UnitTests;

public class ListViewTest
{
    [Test]
    public void AddItemIncrementalTest()
    {
        var buildCount = 0;
        var built = new List<Widget>();

        Widget BuildItem(string data, int index)
        {
            buildCount++;
            var child = new Container { Height = 20, DebugLabel = data };
            built.Add(child);
            return child;
        }

        var dataSource = new List<string> { "a", "b" };
        var controller = new ListViewController<string>();
        var listView = new ListView<string>(BuildItem, dataSource, controller);

        listView.PerformLayout(100f, 200f);
        Assert.That(buildCount, Is.EqualTo(2));
        Assert.That(listView.Children.Count, Is.EqualTo(2));
        Assert.That(listView.Children[0].Y, Is.EqualTo(0f));
        Assert.That(listView.Children[1].Y, Is.EqualTo(20f));

        // 添加项：仅构建新增的子组件，已有子组件被复用
        controller.Add("c");
        Assert.That(buildCount, Is.EqualTo(3));
        Assert.That(listView.Children.Count, Is.EqualTo(3));
        Assert.That(ReferenceEquals(listView.Children[0], built[0]), Is.True);
        Assert.That(ReferenceEquals(listView.Children[1], built[1]), Is.True);
        Assert.That(ReferenceEquals(listView.Children[2], built[2]), Is.True);

        // 无需全量布局：新增子组件已完成布局且位置正确
        Assert.That(listView.Children[2].H, Is.EqualTo(20f));
        Assert.That(listView.Children[2].Y, Is.EqualTo(40f));

        // 重新布局后，新增子组件位置正确
        listView.PerformLayout(100f, 200f);
        Assert.That(listView.Children[2].Y, Is.EqualTo(40f));
    }

    [Test]
    public void RemoveItemIncrementalTest()
    {
        var buildCount = 0;
        var built = new List<Widget>();

        Widget BuildItem(string data, int index)
        {
            buildCount++;
            var child = new Container { Height = 20, DebugLabel = data };
            built.Add(child);
            return child;
        }

        var dataSource = new List<string> { "a", "b", "c" };
        var controller = new ListViewController<string>();
        var listView = new ListView<string>(BuildItem, dataSource, controller);
        listView.PerformLayout(100f, 200f);
        Assert.That(buildCount, Is.EqualTo(3));

        // 删除中间项：仅移除对应子组件，不重建其余子组件
        controller.RemoveAt(1);
        Assert.That(buildCount, Is.EqualTo(3));
        Assert.That(listView.Children.Count, Is.EqualTo(2));
        Assert.That(ReferenceEquals(listView.Children[0], built[0]), Is.True);
        Assert.That(ReferenceEquals(listView.Children[1], built[2]), Is.True);

        // 无需全量布局：受影响的子组件位置已更新
        Assert.That(listView.Children[1].Y, Is.EqualTo(20f));

        // 重新布局后，受影响的子组件位置更新
        listView.PerformLayout(100f, 200f);
        Assert.That(listView.Children[0].Y, Is.EqualTo(0f));
        Assert.That(listView.Children[1].Y, Is.EqualTo(20f));
    }

    [Test]
    public void NotifyCollectionChangedIncrementalTest()
    {
        var buildCount = 0;

        Widget BuildItem(string data, int index)
        {
            buildCount++;
            return new Container { Height = 20 };
        }

        var dataSource = new ObservableCollection<string> { "a", "b" };
        var listView = new ListView<string>(BuildItem, dataSource);
        listView.PerformLayout(100f, 200f);
        Assert.That(buildCount, Is.EqualTo(2));

        // ObservableCollection.Add → 增量添加，仅构建新增项
        dataSource.Add("c");
        Assert.That(buildCount, Is.EqualTo(3));
        Assert.That(listView.Children.Count, Is.EqualTo(3));

        // ObservableCollection.RemoveAt → 增量移除，仅移除对应子组件
        dataSource.RemoveAt(0);
        Assert.That(buildCount, Is.EqualTo(3));
        Assert.That(listView.Children.Count, Is.EqualTo(2));

        listView.PerformLayout(100f, 200f);
        Assert.That(listView.Children[0].Y, Is.EqualTo(0f));
        Assert.That(listView.Children[1].Y, Is.EqualTo(20f));

        // 整体替换数据源 → 全量重建
        listView.Controller.DataSource = new List<string> { "x", "y", "z" };
        Assert.That(buildCount, Is.EqualTo(6));
        Assert.That(listView.Children.Count, Is.EqualTo(3));
    }

    [Test]
    public void ReplaceItemIncrementalTest()
    {
        var buildCount = 0;
        var built = new List<Widget>();

        Widget BuildItem(string data, int index)
        {
            buildCount++;
            var child = new Container { Height = 20, DebugLabel = data };
            built.Add(child);
            return child;
        }

        var dataSource = new ObservableCollection<string> { "a", "b", "c" };
        var listView = new ListView<string>(BuildItem, dataSource);
        listView.PerformLayout(100f, 200f);
        Assert.That(buildCount, Is.EqualTo(3));

        // 替换中间项：仅重新构建被替换的子组件
        dataSource[1] = "B";
        Assert.That(buildCount, Is.EqualTo(4));
        Assert.That(listView.Children.Count, Is.EqualTo(3));
        Assert.That(ReferenceEquals(listView.Children[0], built[0]), Is.True);
        Assert.That(ReferenceEquals(listView.Children[1], built[3]), Is.True);
        Assert.That(ReferenceEquals(listView.Children[2], built[2]), Is.True);

        // 无需全量布局：新子组件已完成布局且位置正确
        Assert.That(listView.Children[1].H, Is.EqualTo(20f));
        Assert.That(listView.Children[1].Y, Is.EqualTo(20f));

        listView.PerformLayout(100f, 200f);
        Assert.That(listView.Children[1].Y, Is.EqualTo(20f));
    }

    [Test]
    public void MoveItemIncrementalTest()
    {
        var buildCount = 0;
        var built = new List<Widget>();

        Widget BuildItem(string data, int index)
        {
            buildCount++;
            var child = new Container { Height = 20, DebugLabel = data };
            built.Add(child);
            return child;
        }

        var dataSource = new ObservableCollection<string> { "a", "b", "c" };
        var listView = new ListView<string>(BuildItem, dataSource);
        listView.PerformLayout(100f, 200f);
        Assert.That(buildCount, Is.EqualTo(3));

        // 向后移动：不重新构建，仅移动子组件位置
        dataSource.Move(0, 2);
        Assert.That(buildCount, Is.EqualTo(3));
        Assert.That(ReferenceEquals(listView.Children[0], built[1]), Is.True);
        Assert.That(ReferenceEquals(listView.Children[1], built[2]), Is.True);
        Assert.That(ReferenceEquals(listView.Children[2], built[0]), Is.True);

        // 向前移动：同样仅移动位置
        dataSource.Move(2, 1);
        Assert.That(buildCount, Is.EqualTo(3));
        Assert.That(ReferenceEquals(listView.Children[0], built[1]), Is.True);
        Assert.That(ReferenceEquals(listView.Children[1], built[0]), Is.True);
        Assert.That(ReferenceEquals(listView.Children[2], built[2]), Is.True);

        // 无需全量布局：子组件位置已更新
        Assert.That(listView.Children[1].Y, Is.EqualTo(20f));
        Assert.That(listView.Children[2].Y, Is.EqualTo(40f));

        listView.PerformLayout(100f, 200f);
        Assert.That(listView.Children[0].Y, Is.EqualTo(0f));
        Assert.That(listView.Children[2].Y, Is.EqualTo(40f));
    }

    [Test]
    public void ChildSizeChangedTest()
    {
        var child0 = new ResizableWidget();
        var child1 = new ResizableWidget();
        var listView = new ListView();
        listView.Children.Add(child0);
        listView.Children.Add(child1);

        listView.PerformLayout(300f, 200f);
        Assert.That(child0.LayoutCount, Is.EqualTo(1));
        Assert.That(child1.LayoutCount, Is.EqualTo(1));
        Assert.That(child0.Y, Is.EqualTo(0f));
        Assert.That(child1.Y, Is.EqualTo(20f));

        // 模拟子组件尺寸动态变化（高度20 -> 50）并通知上级组件
        child0.ItemHeight = 50f;
        var oldW = child0.W;
        var oldH = child0.H;
        child0.PerformLayout(child0.AvailableSize);
        child0.TryNotifyParentIfSizeChanged(oldW, oldH, AffectsByRelayout.Default);

        // 仅变化的子组件被重新布局，后续子组件只重算位置
        Assert.That(child0.LayoutCount, Is.EqualTo(2));
        Assert.That(child1.LayoutCount, Is.EqualTo(1));
        Assert.That(child0.H, Is.EqualTo(50f));
        Assert.That(child1.Y, Is.EqualTo(50f));

        // ListView自身尺寸不受子组件尺寸变化影响
        Assert.That(listView.W, Is.EqualTo(300f));
        Assert.That(listView.H, Is.EqualTo(200f));
    }

    private sealed class ResizableWidget : SingleChildWidget
    {
        public int LayoutCount;
        public float ItemHeight = 20f;

        protected override void OnLayout(Size maxSize)
        {
            LayoutCount++;
            SetLayoutSize(maxSize.Width, ItemHeight);
        }
    }
}