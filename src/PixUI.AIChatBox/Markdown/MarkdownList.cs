using Markdig.Extensions.TaskLists;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace PixUI.AIChatBox;

internal sealed class MarkdownList : MarkdownBlock
{
    private readonly List<ListItemInfo> _items = [];
    private int _level;
    private IFont? _markerFont;

    internal override float Height => _items.Sum(i => i.Height);

    internal override void Build(Block node, float availableWidth)
    {
        _items.ForEach(i => i.Dispose());
        _items.Clear();

        var listNode = (ListBlock)node;
        _level = GetListBlockLevel(listNode);
        var contentWidth = GetContentWidth(availableWidth);

        foreach (var child in listNode)
        {
            if (child is not ListItemBlock itemNode) continue;

            var blocks = new List<MarkdownBlock>();
            foreach (var item in itemNode)
            {
                var block = MarkdownElement.CreateBlock(item);
                block.Build(item, contentWidth);
                blocks.Add(block);
            }

            var (isTask, isChecked) = InspectTask(itemNode);
            var firstLineHeight = (blocks.FirstOrDefault() as MarkdownParagraph)?.FirstLineHeight;
            _items.Add(new ListItemInfo(listNode, blocks, isTask, isChecked, firstLineHeight));
        }
    }

    internal override void Relayout(float availableWidth)
    {
        var contentWidth = GetContentWidth(availableWidth);
        foreach (var item in _items)
            item.Relayout(contentWidth);
    }

    internal override void OnPaint(ICanvas canvas, ChatBoxController controller)
    {
        var indent = _level * MarkdownListRender.MarkerWidth;
        var contentX = indent + MarkdownListRender.MarkerWidth;
        var offsetY = 0f;
        for (var i = 0; i < _items.Count; i++)
        {
            var item = _items[i];
            var orderedLabel = item.Ordered ? MarkdownListRender.BuildOrderedLabel(item.List, i) : null;
            MarkdownListRender.PaintMarker(canvas, indent, offsetY, item.FirstLineHeight,
                orderedLabel, item.IsTask, item.IsChecked,
                _markerFont ??= MarkdownListRender.CreateMarkerFont());

            foreach (var block in item.Blocks)
            {
                canvas.Translate(contentX, offsetY);
                block.OnPaint(canvas, controller);
                canvas.Translate(-contentX, -offsetY);
                offsetY += block.Height;
            }
        }
    }

    internal override void Dispose()
    {
        _items.ForEach(i => i.Dispose());
        _items.Clear();
    }

    private float GetContentWidth(float availableWidth)
    {
        var indent = _level * MarkdownListRender.MarkerWidth;
        return Math.Max(1, availableWidth - indent - MarkdownListRender.MarkerWidth - 8);
    }

    private static int GetListBlockLevel(ListBlock listBlock)
    {
        int level = 0;
        ContainerBlock? temp = listBlock;
        while (temp != null)
        {
            if (temp.Parent is not ListItemBlock)
                break;

            temp = temp.Parent.Parent;
            level++;
        }

        return level;
    }

    /// <summary>任务列表判定：首段首个 inline 节点为 TaskList（walker 已跳过该节点；段落文本已修剪前导空格）</summary>
    private static (bool IsTask, bool IsChecked) InspectTask(ListItemBlock itemNode)
    {
        if (itemNode.Count > 0 && itemNode[0] is ParagraphBlock { Inline: ContainerInline inline }
            && inline.FirstChild is TaskList task)
            return (true, task.Checked);

        return (false, false);
    }

    private sealed class ListItemInfo
    {
        public ListItemInfo(ListBlock list, List<MarkdownBlock> blocks,
            bool isTask, bool isChecked, float? firstLineHeight)
        {
            List = list;
            Blocks = blocks;
            IsTask = isTask;
            IsChecked = isChecked;
            FirstLineHeight = firstLineHeight;
        }

        public ListBlock List { get; }
        public List<MarkdownBlock> Blocks { get; }
        public bool IsTask { get; }
        public bool IsChecked { get; }
        public float? FirstLineHeight { get; }

        public bool Ordered => List.IsOrdered;

        public float Height
        {
            get
            {
                var height = 0f;
                foreach (var block in Blocks)
                    height += block.Height;
                return height;
            }
        }

        public void Relayout(float availableWidth)
        {
            foreach (var block in Blocks)
                block.Relayout(availableWidth);
        }

        public void Dispose()
        {
            Blocks.ForEach(block => block.Dispose());
            Blocks.Clear();
        }
    }
}
