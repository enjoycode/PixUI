using System.Globalization;
using Markdig.Extensions.TaskLists;
using Markdig.Syntax;

namespace PixUI.Markdown;

internal sealed class MarkdownListBlockElement : MarkdownBlockElement
{
    private const float MarkerWidth = 20;
    private const float ParagraphSpacing = 2;
    private readonly ListLayout _rootLayout;
    private IFont? _markerFont;

    public MarkdownListBlockElement(ListBlock block) : base(block)
    {
        _rootLayout = BuildListLayout(block);
    }

    /// <summary>递归校验列表项子块是否均为受支持内容：段落或同样满足该约束的嵌套列表（空项视为支持，空段落由构建时补齐）</summary>
    internal static bool IsSupported(ListBlock list)
    {
        foreach (var child in list)
        {
            if (child is not ListItemBlock item || !IsItemSupported(item))
                return false;
        }

        return true;
    }

    private static bool IsItemSupported(ListItemBlock item)
    {
        foreach (var child in item)
        {
            switch (child)
            {
                case ParagraphBlock:
                    break;
                case ListBlock nested when IsSupported(nested):
                    break;
                default:
                    return false;
            }
        }

        return true;
    }

    public override void Layout(float availableWidth)
    {
        Width = availableWidth;
        Height = LayoutList(_rootLayout, availableWidth, 0, 0);
    }

    public override void Paint(ICanvas canvas)
    {
        PaintList(_rootLayout, canvas, 0);
    }

    public override MarkdownHitTestResult? HitTest(float x, float y)
    {
        if (x < 0 || x > Width || y < 0 || y > Height)
            return null;

        return HitTestList(_rootLayout, x, y, 0);
    }

    public override IEnumerable<MarkdownParagraphElement> GetEditableParagraphs()
    {
        foreach (var paragraph in EnumerateParagraphs(_rootLayout))
            yield return paragraph;
    }

    public override void PaintOverlay(
        ICanvas canvas, MarkdownParagraphElement? activeParagraph, bool hasFocus)
    {
        PaintOverlayList(_rootLayout, canvas, activeParagraph, hasFocus);
    }

    public override bool InsertParagraphAfter(
        MarkdownParagraphElement paragraph,
        MarkdownParagraphElement insertedParagraph)
    {
        var (item, list) = FindItemAndList(_rootLayout, paragraph);
        if (item == null || list == null) return false;

        var itemIndex = list.Items.IndexOf(item);
        var blockIndex = item.Block.IndexOf(paragraph.Block);
        if (blockIndex < 0) return false;

        var newItemBlock = new ListItemBlock(item.Block.Parser ??
            throw new InvalidOperationException("The list item block has no inline parser."));
        list.Block.Insert(itemIndex + 1, newItemBlock);
        newItemBlock.Add(insertedParagraph.Block);

        var taskParagraph = item.Paragraphs.FirstOrDefault(p => p.IsTaskItem);
        if (taskParagraph != null)
            insertedParagraph.SetTaskListPrefix(new TaskList { Checked = taskParagraph.TaskChecked });

        var newItem = new ListItemLayout(newItemBlock);
        newItem.Paragraphs.Add(insertedParagraph);

        var movedBlocks = new List<Block>();
        for (var i = blockIndex + 1; i < item.Block.Count; i++)
            movedBlocks.Add(item.Block[i]);

        foreach (var movedBlock in movedBlocks)
        {
            item.Block.Remove(movedBlock);
            newItemBlock.Add(movedBlock);
        }

        foreach (var movedBlock in movedBlocks)
        {
            switch (movedBlock)
            {
                case ParagraphBlock movedParagraphBlock:
                    var movedParagraph = item.Paragraphs.First(p => ReferenceEquals(p.Block, movedParagraphBlock));
                    item.Paragraphs.Remove(movedParagraph);
                    newItem.Paragraphs.Add(movedParagraph);
                    break;
                case ListBlock:
                    newItem.NestedList = item.NestedList;
                    item.NestedList = null;
                    if (newItem.NestedList != null)
                        newItem.NestedList.ParentItem = newItem;
                    break;
            }
        }

        list.Items.Insert(itemIndex + 1, newItem);
        return true;
    }

    public override bool InsertParagraphInContainer(
        MarkdownParagraphElement paragraph,
        MarkdownParagraphElement insertedParagraph)
    {
        var (item, _) = FindItemAndList(_rootLayout, paragraph);
        if (item == null) return false;

        var paragraphIndex = item.Paragraphs.IndexOf(paragraph);
        var blockIndex = item.Block.IndexOf(paragraph.Block);
        if (paragraphIndex < 0 || blockIndex < 0) return false;

        item.Block.Insert(blockIndex + 1, insertedParagraph.Block);
        item.Paragraphs.Insert(paragraphIndex + 1, insertedParagraph);
        return true;
    }

    public override bool IsTrailingEmptyItem(MarkdownParagraphElement paragraph)
    {
        var (item, list) = FindItemAndList(_rootLayout, paragraph);
        return item != null && list != null && IsTrailingEmptyItem(list, item, paragraph);
    }

    public override (MarkdownParagraphElement? LandingParagraph, bool ListEmptied) RemoveTrailingEmptyItem(
        MarkdownParagraphElement paragraph)
    {
        var (item, list) = FindItemAndList(_rootLayout, paragraph);
        if (item == null || list == null || !IsTrailingEmptyItem(list, item, paragraph))
            return (null, false);

        if (list.ParentItem == null)
        {
            RemoveItem(list, item);
            return (null, list.Items.Count == 0);
        }

        var parentItem = list.ParentItem;
        var inheritsTaskList = paragraph.IsTaskItem;
        var taskChecked = paragraph.TaskChecked;
        RemoveItem(list, item);
        if (list.Items.Count == 0)
        {
            parentItem.Block.Remove(list.Block);
            parentItem.NestedList = null;
        }

        var (_, parentList) = EnumerateItemsWithOwner(_rootLayout)
            .FirstOrDefault(pair => ReferenceEquals(pair.Item, parentItem));
        if (parentList == null) return (null, false);

        var parentIndex = parentList.Items.IndexOf(parentItem);
        var newItemBlock = new ListItemBlock(list.Block.Parser ??
            throw new InvalidOperationException("The list item block has no inline parser."));
        parentList.Block.Insert(parentIndex + 1, newItemBlock);

        var newParagraphBlock = new ParagraphBlock { Inline = new Markdig.Syntax.Inlines.ContainerInline() };
        newItemBlock.Add(newParagraphBlock);
        var newParagraph = new MarkdownParagraphElement(newParagraphBlock);
        if (inheritsTaskList)
            newParagraph.SetTaskListPrefix(new TaskList { Checked = taskChecked });

        var newItem = new ListItemLayout(newItemBlock);
        newItem.Paragraphs.Add(newParagraph);
        parentList.Items.Insert(parentIndex + 1, newItem);
        return (newParagraph, false);
    }

    /// <summary>
    /// 从列表项中抽出段落：从项内移除并级联移除被清空的项；所属列表被抽空时，
    /// 嵌套列表直接从父项移除，顶层列表以 listEmptied=true 返回供上层容器移除
    /// </summary>
    internal bool ExtractParagraph(MarkdownParagraphElement paragraph, out bool listEmptied)
    {
        foreach (var (item, ownerList) in EnumerateItemsWithOwner(_rootLayout))
        {
            if (!item.Paragraphs.Contains(paragraph)) continue;

            var paragraphIndex = item.Paragraphs.IndexOf(paragraph);
            item.Block.Remove(paragraph.Block);
            item.Paragraphs.RemoveAt(paragraphIndex);

            if (item.Paragraphs.Count == 0 && item.NestedList == null)
            {
                ownerList.Block.Remove(item.Block);
                ownerList.Items.Remove(item);
            }

            listEmptied = false;
            if (ownerList.Items.Count == 0)
            {
                if (ownerList.ParentItem is { } parentItem)
                {
                    parentItem.Block.Remove(ownerList.Block);
                    parentItem.NestedList = null;
                }
                else
                {
                    listEmptied = true;
                }
            }

            return true;
        }

        listEmptied = false;
        return false;
    }

    internal bool IsSoleEmptyTopLevelItem(MarkdownParagraphElement paragraph)
    {
        var (item, list) = FindItemAndList(_rootLayout, paragraph);
        return item != null && list != null &&
               list.ParentItem == null &&
               list.Items.Count == 1 &&
               IsTrailingEmptyItem(list, item, paragraph);
    }

    public override MarkdownParagraphElement? MergeParagraphIntoPrevious(MarkdownParagraphElement paragraph)
    {
        var (item, list) = FindItemAndList(_rootLayout, paragraph);
        if (item == null || list == null) return null;

        var paragraphIndex = item.Paragraphs.IndexOf(paragraph);
        if (paragraphIndex > 0)
        {
            var previous = item.Paragraphs[paragraphIndex - 1];
            previous.AppendParagraph(paragraph);
            item.Block.Remove(paragraph.Block);
            item.Paragraphs.RemoveAt(paragraphIndex);
            return previous;
        }

        if (paragraphIndex < 0) return null;

        var itemIndex = list.Items.IndexOf(item);
        if (itemIndex > 0)
            return MergeItemInto(list, item, list.Items[itemIndex - 1]);

        return list.ParentItem != null ? MergeItemInto(list, item, list.ParentItem) : null;
    }

    public override IReadOnlyList<MarkdownParagraphElement>? GetParagraphsInContainer(
        MarkdownParagraphElement paragraph)
    {
        foreach (var item in EnumerateItems(_rootLayout))
        {
            if (item.Paragraphs.Contains(paragraph))
                return item.Paragraphs;
        }

        return null;
    }

    public override void Dispose()
    {
        DisposeList(_rootLayout);
    }

    private MarkdownParagraphElement? MergeItemInto(
        ListLayout sourceList, ListItemLayout sourceItem, ListItemLayout targetItem)
    {
        if (targetItem.Paragraphs.Count == 0) return null;
        if (sourceItem.NestedList != null && targetItem.NestedList != null) return null;

        var mergeTarget = targetItem.Paragraphs[^1];
        var junction = mergeTarget.Text.Length;

        foreach (var sourceParagraph in sourceItem.Paragraphs)
            mergeTarget.AppendParagraph(sourceParagraph);

        if (sourceItem.NestedList is { } sourceNested)
        {
            sourceItem.Block.Remove(sourceNested.Block);
            targetItem.Block.Add(sourceNested.Block);
            targetItem.NestedList = sourceNested;
            sourceNested.ParentItem = targetItem;
            sourceItem.NestedList = null;
        }

        sourceList.Block.Remove(sourceItem.Block);
        sourceList.Items.Remove(sourceItem);

        if (sourceList.Items.Count == 0 && sourceList.ParentItem != null)
        {
            sourceList.ParentItem.Block.Remove(sourceList.Block);
            sourceList.ParentItem.NestedList = null;
        }

        foreach (var sourceParagraph in sourceItem.Paragraphs)
            sourceParagraph.Dispose();
        sourceItem.Paragraphs.Clear();

        mergeTarget.SetSelectionRange(junction, junction);
        return mergeTarget;
    }

    private float LayoutList(ListLayout layout, float availableWidth, int depth, float relativeTop)
    {
        var indent = depth * MarkerWidth;
        var y = relativeTop;
        foreach (var item in layout.Items)
        {
            var itemTop = y;
            var contentWidth = Math.Max(1, availableWidth - indent - MarkerWidth - 8);
            var paragraphY = itemTop;
            foreach (var paragraph in item.Paragraphs)
            {
                paragraph.Layout(contentWidth);
                paragraph.Left = Left + indent + MarkerWidth;
                paragraph.Top = Top + paragraphY;
                paragraphY += paragraph.Height + ParagraphSpacing;
            }

            if (item.Paragraphs.Count > 0)
                paragraphY -= ParagraphSpacing;

            var height = paragraphY - itemTop;
            if (item.NestedList is { } nested)
                height += LayoutList(nested, availableWidth, depth + 1, paragraphY);

            item.Top = itemTop;
            item.Height = height;
            y = itemTop + height;
        }

        return y - relativeTop;
    }

    private void PaintList(ListLayout layout, ICanvas canvas, int depth)
    {
        var indent = depth * MarkerWidth;
        var itemIndex = 0;
        foreach (var item in layout.Items)
        {
            PaintMarker(canvas, layout, item, indent, itemIndex);

            foreach (var paragraph in item.Paragraphs)
                PaintParagraph(canvas, paragraph);

            if (item.NestedList is { } nested)
                PaintList(nested, canvas, depth + 1);

            itemIndex++;
        }
    }

    private void PaintMarker(ICanvas canvas, ListLayout layout, ListItemLayout item, float indent, int itemIndex)
    {
        var firstParagraph = item.Paragraphs.FirstOrDefault();
        if (firstParagraph?.IsTaskItem == true)
        {
            var rect = GetTaskCheckboxRect(item, indent);
            canvas.DrawRect(rect, global::PixUI.Paint.Shared(MarkdownPalette.ListMarker, PaintStyle.Stroke));
            if (firstParagraph.TaskChecked)
            {
                var paint = global::PixUI.Paint.Shared(MarkdownPalette.CheckboxCheckMark, PaintStyle.Stroke, 1.5f);
                canvas.DrawLine(rect.Left + 2, rect.Top + 5, rect.Left + 4, rect.Bottom - 2, paint);
                canvas.DrawLine(rect.Left + 4, rect.Bottom - 2, rect.Right - 1, rect.Top + 2, paint);
            }

            return;
        }

        var markerY = item.Top + Math.Max(4, ((firstParagraph?.FirstLineHeight ?? Theme.FontSize + 6) - 10) / 2);
        if (layout.Block.IsOrdered)
        {
            var label = $"{GetOrderedNumber(layout, itemIndex)}{GetOrderedDelimiter(layout)}";
            var font = _markerFont ??= CreateMarkerFont();
            var x = indent + MarkerWidth - 2 - font.MeasureString(label).Width;
            canvas.DrawString(label, x, markerY + 8, font, Theme.TextColor);
            return;
        }

        canvas.DrawCircle(indent + 8, markerY + 5, 2, global::PixUI.Paint.Shared(MarkdownPalette.ListMarker));
    }

    private static Rect GetTaskCheckboxRect(ListItemLayout item, float indent)
    {
        var firstParagraph = item.Paragraphs.FirstOrDefault();
        var markerY = item.Top + Math.Max(4, ((firstParagraph?.FirstLineHeight ?? Theme.FontSize + 6) - 10) / 2);
        return Rect.FromLTWH(indent + 3, markerY, 10, 10);
    }

    private static char GetOrderedDelimiter(ListLayout layout)
    {
        var delimiter = layout.Block.OrderedDelimiter;
        return delimiter == 0 ? '.' : delimiter;
    }

    private static int GetOrderedNumber(ListLayout layout, int itemIndex)
    {
        var start = 0;
        if (layout.Block.OrderedStart != null)
            int.TryParse(layout.Block.OrderedStart, NumberStyles.Integer, CultureInfo.InvariantCulture, out start);

        // 序号由绘制循环传入，避免每项 IndexOf 造成每帧 O(n^2)
        return (start == 0 ? 1 : start) + itemIndex;
    }

    private static IFont CreateMarkerFont()
    {
        var typeface = OperatingSystem.IsBrowser()
            ? FontCollection.FindTypeface(FontCollection.DefaultFamilyName, false, false)
            : FontCollection.DefaultFallback('X', null, false, false);
        return typeface!.MakeFont(Theme.FontSize);
    }

    private void PaintOverlayList(
        ListLayout layout, ICanvas canvas, MarkdownParagraphElement? activeParagraph, bool hasFocus)
    {
        foreach (var item in layout.Items)
        {
            foreach (var paragraph in item.Paragraphs)
                PaintParagraphOverlay(canvas, paragraph, activeParagraph, hasFocus);

            if (item.NestedList is { } nested)
                PaintOverlayList(nested, canvas, activeParagraph, hasFocus);
        }
    }

    private MarkdownHitTestResult? HitTestList(ListLayout layout, float x, float y, int depth)
    {
        var indent = depth * MarkerWidth;
        foreach (var item in layout.Items)
        {
            if (y < item.Top || y > item.Top + item.Height) continue;

            if (item.Paragraphs.FirstOrDefault() is { IsTaskItem: true } taskParagraph)
            {
                var hitRect = Rect.FromLTWH(indent, item.Top, MarkerWidth, taskParagraph.Height);
                if (x >= hitRect.Left && x <= hitRect.Right && y >= hitRect.Top && y <= hitRect.Bottom)
                    return new MarkdownHitTestResult(this, x, y, new MarkdownTaskCheckboxTarget(taskParagraph));
            }

            foreach (var paragraph in item.Paragraphs)
            {
                if (HitTestParagraph(paragraph, x, y) is { } hit)
                    return hit;
            }

            if (item.NestedList is { } nested)
            {
                var nestedHit = HitTestList(nested, x, y, depth + 1);
                if (nestedHit != null)
                    return nestedHit;
            }
        }

        return null;
    }

    private static IEnumerable<MarkdownParagraphElement> EnumerateParagraphs(ListLayout layout)
    {
        foreach (var item in layout.Items)
        {
            foreach (var paragraph in item.Paragraphs)
                yield return paragraph;

            if (item.NestedList is { } nested)
                foreach (var paragraph in EnumerateParagraphs(nested))
                    yield return paragraph;
        }
    }

    private static IEnumerable<ListItemLayout> EnumerateItems(ListLayout layout)
    {
        foreach (var item in layout.Items)
        {
            yield return item;

            if (item.NestedList is { } nested)
                foreach (var child in EnumerateItems(nested))
                    yield return child;
        }
    }

    private static (ListItemLayout? Item, ListLayout? List) FindItemAndList(
        ListLayout layout, MarkdownParagraphElement paragraph)
    {
        foreach (var (item, owner) in EnumerateItemsWithOwner(layout))
        {
            if (item.Paragraphs.Contains(paragraph))
                return (item, owner);
        }

        return (null, null);
    }

    private static IEnumerable<(ListItemLayout Item, ListLayout Owner)> EnumerateItemsWithOwner(ListLayout layout)
    {
        foreach (var item in layout.Items)
        {
            yield return (item, layout);

            if (item.NestedList is { } nested)
                foreach (var pair in EnumerateItemsWithOwner(nested))
                    yield return pair;
        }
    }

    private static bool IsTrailingEmptyItem(
        ListLayout list, ListItemLayout item, MarkdownParagraphElement paragraph) =>
        ReferenceEquals(list.Items[^1], item) &&
        item.NestedList == null &&
        item.Paragraphs.Count == 1 &&
        ReferenceEquals(item.Paragraphs[0], paragraph) &&
        paragraph.Text.Length == 0;

    private static void RemoveItem(ListLayout list, ListItemLayout item)
    {
        list.Block.Remove(item.Block);
        list.Items.Remove(item);
    }

    private static ListLayout BuildListLayout(ListBlock listBlock)
    {
        var layout = new ListLayout(listBlock);
        foreach (var child in listBlock)
        {
            if (child is not ListItemBlock itemBlock)
                throw new NotSupportedException(
                    $"Markdown list child type '{child.GetType().Name}' is not supported.");

            var item = new ListItemLayout(itemBlock);
            BuildItemContent(itemBlock, item);
            layout.Items.Add(item);
        }

        return layout;
    }

    private static void BuildItemContent(ListItemBlock itemBlock, ListItemLayout item)
    {
        foreach (var child in itemBlock)
        {
            switch (child)
            {
                case ParagraphBlock paragraphBlock:
                    item.Paragraphs.Add(new MarkdownParagraphElement(paragraphBlock));
                    break;
                case ListBlock nestedListBlock:
                    var nested = BuildListLayout(nestedListBlock);
                    nested.ParentItem = item;
                    item.NestedList = nested;
                    break;
                default:
                    throw new NotSupportedException(
                        $"Markdown list item block type '{child.GetType().Name}' is not supported.");
            }
        }

        if (itemBlock.Count == 0)
        {
            var empty = new ParagraphBlock { Inline = new Markdig.Syntax.Inlines.ContainerInline() };
            itemBlock.Add(empty);
            item.Paragraphs.Add(new MarkdownParagraphElement(empty));
        }
    }

    private static void DisposeList(ListLayout layout)
    {
        foreach (var item in layout.Items)
        {
            foreach (var paragraph in item.Paragraphs)
                paragraph.Dispose();

            if (item.NestedList is { } nested)
                DisposeList(nested);
        }
    }

    private sealed class ListLayout(ListBlock block)
    {
        public ListBlock Block { get; } = block;
        public List<ListItemLayout> Items { get; } = [];
        public ListItemLayout? ParentItem { get; set; }
    }

    private sealed class ListItemLayout(ListItemBlock block)
    {
        public ListItemBlock Block { get; } = block;
        public List<MarkdownParagraphElement> Paragraphs { get; } = [];
        public ListLayout? NestedList { get; set; }
        public float Top { get; set; }
        public float Height { get; set; }
    }
}