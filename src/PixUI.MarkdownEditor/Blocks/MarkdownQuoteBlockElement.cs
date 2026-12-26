using Markdig.Syntax;

namespace PixUI.Markdown;

/// <summary>
/// 引用块元素：左侧竖条 + 缩进内容区。子块经块工厂组合复用——段落/标题复用 MarkdownParagraphElement，
/// 列表/表格/代码块/分隔线/未支持占位/嵌套引用各自复用对应元素；布局/绘制/叠加层/命中/容器操作
/// 全部按子元素委托，回传的命中结果盖顶层属主(Owner)。本子块类型不再做预校验，
/// 不支持的子块由工厂按各自规则兜底为占位，构造函数不因合法 markdown 抛异常。
/// </summary>
internal sealed class MarkdownQuoteBlockElement : MarkdownBlockElement
{
    private const float QuoteBarWidth = MarkdownQuoteRender.QuoteBarWidth;

    private const float QuotePadding = MarkdownQuoteRender.QuotePadding;

    // 嵌套引用子元素的附加缩进：保证嵌套竖条不贴上级文字（与旧布局树的 IndentStep 语义一致）
    private const float NestedQuoteIndentExtra = MarkdownQuoteRender.NestedQuoteIndentExtra;

    // 子元素之间的纵向间距
    private const float ChildSpacing = MarkdownQuoteRender.ChildSpacing;

    private readonly QuoteBlock _quote;
    private readonly List<MarkdownBlockElement> _children = [];

    public MarkdownQuoteBlockElement(QuoteBlock block) : base(block)
    {
        _quote = block;
        foreach (var child in block)
            _children.Add(MarkdownBlockElementFactory.Create(child));
    }

    /// <summary>子元素（与 QuoteBlock 子块一一对应，供编辑器递归初始化代码块回调等）</summary>
    internal IReadOnlyList<MarkdownBlockElement> ChildElements => _children;

    public override void Layout(float availableWidth)
    {
        Width = availableWidth;
        var contentLeft = QuoteBarWidth + QuotePadding;
        var y = 0f;
        foreach (var child in _children)
        {
            var left = child is MarkdownQuoteBlockElement ? contentLeft + NestedQuoteIndentExtra : contentLeft;
            child.Left = Left + left;
            child.Top = Top + y;
            child.Layout(availableWidth - left);
            y += child.Height + ChildSpacing;
        }

        if (_children.Count > 0)
            y -= ChildSpacing;

        Height = y;
    }

    public override void Paint(ICanvas canvas)
    {
        MarkdownQuoteRender.PaintBackground(canvas, Width, Height);
        MarkdownQuoteRender.PaintBar(canvas, Height);

        foreach (var child in _children)
        {
            if (child is MarkdownParagraphElement paragraph)
            {
                PaintParagraph(canvas, paragraph);
                continue;
            }

            // 容器型子元素：画布平移至子元素原点后委托绘制（子元素内部按自身 Left/Top 换算）
            canvas.Save();
            canvas.Translate(child.Left - Left, child.Top - Top);
            child.Paint(canvas);
            canvas.Restore();
        }
    }

    public override MarkdownHitTestResult? HitTest(float x, float y)
    {
        if (x < 0 || x > Width || y < 0 || y > Height)
            return null;

        foreach (var child in _children)
        {
            var localY = y - (child.Top - Top);
            if (localY < 0 || localY > child.Height)
                continue;

            if (child is MarkdownParagraphElement paragraph)
            {
                // 段落子级：基类助手换算（Block=本元素、Target=段落、段落局部坐标）
                if (HitTestParagraph(paragraph, x, y) is { } hit)
                    return hit;

                continue;
            }

            var localX = x - (child.Left - Left);
            if (localX < 0 || localX > child.Width)
                continue;

            // 容器型子元素：坐标换算后委托命中，结果盖顶层属主
            if (child.HitTest(localX, localY) is { } childHit)
                return new MarkdownHitTestResult(childHit.Block, childHit.X, childHit.Y, childHit.Target, this);
        }

        // 竖条/空白区等未命中段落的位置按整块命中（与分隔线/占位块的整块选择一致）
        return new MarkdownHitTestResult(this, x, y);
    }

    public override IEnumerable<MarkdownParagraphElement> GetEditableParagraphs()
    {
        foreach (var child in _children)
        {
            if (child is MarkdownParagraphElement paragraph)
                yield return paragraph;
            else
                foreach (var childParagraph in child.GetEditableParagraphs())
                    yield return childParagraph;
        }
    }

    public override void PaintOverlay(
        ICanvas canvas, MarkdownParagraphElement? activeParagraph, bool hasFocus)
    {
        foreach (var child in _children)
        {
            if (child is MarkdownParagraphElement paragraph)
            {
                PaintParagraphOverlay(canvas, paragraph, activeParagraph, hasFocus);
                continue;
            }

            canvas.Save();
            canvas.Translate(child.Left - Left, child.Top - Top);
            child.PaintOverlay(canvas, activeParagraph, hasFocus);
            canvas.Restore();
        }
    }

    /// <summary>引用内回车：直接段落子级在同一引用容器内拆出新段落；容器子级委托属主子元素（列表拆项/表格单元格/嵌套引用）</summary>
    public override bool InsertParagraphAfter(
        MarkdownParagraphElement paragraph,
        MarkdownParagraphElement insertedParagraph)
    {
        var index = IndexOfChild(paragraph);
        if (index >= 0)
        {
            _quote.Insert(index + 1, insertedParagraph.Block);
            _children.Insert(index + 1, insertedParagraph);
            return true;
        }

        var owner = FindOwnerChild(paragraph);
        return owner != null && owner.InsertParagraphAfter(paragraph, insertedParagraph);
    }

    /// <summary>Shift+回车：容器子级委托属主子元素的容器内插入（如列表项内第二段）；直接段落等同 InsertParagraphAfter</summary>
    public override bool InsertParagraphInContainer(
        MarkdownParagraphElement paragraph,
        MarkdownParagraphElement insertedParagraph)
    {
        var owner = FindOwnerChild(paragraph);
        if (owner != null && owner.InsertParagraphInContainer(paragraph, insertedParagraph))
            return true;

        return base.InsertParagraphInContainer(paragraph, insertedParagraph);
    }

    /// <summary>
    /// 段首回退：直接段落子级与容器内前一 paragraph 合并；容器子级先委托属主子元素容器内合并（列表项合并/嵌套引用），
    /// 容器内无法合并时跨容器合并：把段落抽出并并入前一子元素的末段（清空的容器级联移除，不跨表格合并）
    /// </summary>
    public override MarkdownParagraphElement? MergeParagraphIntoPrevious(MarkdownParagraphElement paragraph)
    {
        var index = IndexOfChild(paragraph);
        if (index >= 0)
        {
            if (index == 0) return null;
            if (_children[index - 1] is MarkdownParagraphElement previous)
            {
                previous.AppendParagraph(paragraph);
                _quote.Remove(paragraph.Block);
                _children.RemoveAt(index);
                return previous;
            }

            // 前一子级为容器：并入其末段
            return MergeIntoChildEnd(_children[index - 1], paragraph, null);
        }

        var owner = FindOwnerChild(paragraph);
        if (owner == null) return null;

        // 容器内合并优先（列表项合并/嵌套引用递归）
        if (owner.MergeParagraphIntoPrevious(paragraph) is { } merged)
            return merged;

        // 跨容器：把段落从属主抽出，并入前一子元素的末段
        var ownerIndex = _children.IndexOf(owner);
        return ownerIndex > 0 ? MergeIntoChildEnd(_children[ownerIndex - 1], paragraph, owner) : null;
    }

    private MarkdownParagraphElement? MergeIntoChildEnd(
        MarkdownBlockElement previousChild, MarkdownParagraphElement paragraph, MarkdownBlockElement? extractingOwner)
    {
        // 不跨表格边界合并（与顶层行为一致）
        if (previousChild is MarkdownTableBlockElement) return null;

        var target = previousChild is MarkdownParagraphElement direct
            ? direct
            : previousChild.GetEditableParagraphs().LastOrDefault();
        if (target == null) return null;

        if (extractingOwner != null)
        {
            // 从属主容器抽出段落（清空的容器级联移除），抽出失败不合并
            if (!ExtractParagraphFromChildren(paragraph)) return null;
        }
        else
        {
            var index = IndexOfChild(paragraph);
            if (index < 0) return null;
            _quote.Remove(paragraph.Block);
            _children.RemoveAt(index);
        }

        target.AppendParagraph(paragraph);
        return target;
    }

    /// <summary>从子元素容器（列表/嵌套引用）中递归抽出段落，级联移除被清空的本引用子元素；未找到返回 false</summary>
    private bool ExtractParagraphFromChildren(MarkdownParagraphElement paragraph)
    {
        foreach (var child in _children)
        {
            switch (child)
            {
                case MarkdownQuoteBlockElement nested:
                    if (nested.ExtractParagraph(paragraph, out var nestedEmptied))
                    {
                        if (nestedEmptied) RemoveChildElement(nested);
                        return true;
                    }
                    break;
                case MarkdownListBlockElement list:
                    if (list.ExtractParagraph(paragraph, out var listEmptied))
                    {
                        if (listEmptied) RemoveChildElement(list);
                        return true;
                    }
                    break;
            }
        }

        return false;
    }

    /// <summary>递归抽出本子树中的段落；本子树被抽空时返回 quoteEmptied=true 供上层移除</summary>
    internal bool ExtractParagraph(MarkdownParagraphElement paragraph, out bool quoteEmptied)
    {
        var directIndex = IndexOfChild(paragraph);
        if (directIndex >= 0)
        {
            _quote.Remove(paragraph.Block);
            _children.RemoveAt(directIndex);
            quoteEmptied = _children.Count == 0;
            return true;
        }

        foreach (var child in _children)
        {
            switch (child)
            {
                case MarkdownQuoteBlockElement nested:
                    if (nested.ExtractParagraph(paragraph, out var nestedEmptied))
                    {
                        if (nestedEmptied) RemoveChildElement(nested);
                        quoteEmptied = _children.Count == 0;
                        return true;
                    }
                    break;
                case MarkdownListBlockElement list:
                    if (list.ExtractParagraph(paragraph, out var listEmptied))
                    {
                        if (listEmptied) RemoveChildElement(list);
                        quoteEmptied = _children.Count == 0;
                        return true;
                    }
                    break;
            }
        }

        quoteEmptied = false;
        return false;
    }

    public override bool IsTrailingEmptyItem(MarkdownParagraphElement paragraph)
    {
        var owner = FindOwnerChild(paragraph);
        return owner != null && owner.IsTrailingEmptyItem(paragraph);
    }

    /// <summary>
    /// 尾部空列表项退出：委托属主列表元素移除项；无论列表清空还是仍有项，
    /// 都在引用内列表之后新建段落作为落点（退出保持在引用内，不触发编辑器顶层摘除路径，ListEmptied 恒为 false）
    /// </summary>
    public override (MarkdownParagraphElement? LandingParagraph, bool ListEmptied) RemoveTrailingEmptyItem(
        MarkdownParagraphElement paragraph)
    {
        var owner = FindOwnerChild(paragraph);
        if (owner == null)
            return (null, false);

        var (landing, listEmptied) = owner.RemoveTrailingEmptyItem(paragraph);
        if (landing != null)
            return (landing, false);

        var listIndex = _children.IndexOf(owner);
        if (listEmptied)
        {
            _quote.Remove(owner.Block);
            _children.RemoveAt(listIndex);
        }

        var insertIndex = listEmptied ? listIndex : listIndex + 1;
        var paragraphBlock = new ParagraphBlock { Inline = new Markdig.Syntax.Inlines.ContainerInline() };
        var landingParagraph = (MarkdownParagraphElement)MarkdownBlockElementFactory.Create(paragraphBlock);
        _quote.Insert(insertIndex, paragraphBlock);
        _children.Insert(insertIndex, landingParagraph);
        return (landingParagraph, false);
    }

    public override IReadOnlyList<MarkdownParagraphElement>? GetParagraphsInContainer(
        MarkdownParagraphElement paragraph)
    {
        var owner = FindOwnerChild(paragraph);
        if (owner != null)
            return owner.GetParagraphsInContainer(paragraph);

        // 直接段落子级：返回引用容器内全部段落（Ctrl+Home/End 跳到引用首/尾段落）
        return GetEditableParagraphs().ToList();
    }

    /// <summary>移除子元素及其对应 AST 子块（嵌套原子块删除/跨容器merge 级联），非本子元素时返回 false</summary>
    internal bool RemoveChildElement(MarkdownBlockElement child)
    {
        var index = _children.IndexOf(child);
        if (index < 0) return false;

        _quote.Remove(_children[index].Block);
        _children.RemoveAt(index);
        return true;
    }

    /// <summary>在指定子块之前/之后插入新段落元素（引用容器内），保持 AST 与子元素一一对应</summary>
    internal void InsertParagraphAdjacentTo(Block anchorBlock, bool after, MarkdownParagraphElement paragraph)
    {
        var index = _quote.IndexOf(anchorBlock);
        if (index < 0) return;

        var insertIndex = after ? index + 1 : index;
        _quote.Insert(insertIndex, paragraph.Block);
        _children.Insert(insertIndex, paragraph);
    }

    public override void Dispose()
    {
        foreach (var child in _children)
            child.Dispose();

        _children.Clear();
    }

    private int IndexOfChild(MarkdownParagraphElement paragraph)
    {
        for (var i = 0; i < _children.Count; i++)
        {
            if (ReferenceEquals(_children[i], paragraph))
                return i;
        }

        return -1;
    }

    /// <summary>在子元素中查找直接拥有该段落的容器子元素（段落为直接子级时返回 null）</summary>
    internal MarkdownBlockElement? FindOwnerChild(MarkdownParagraphElement paragraph)
    {
        foreach (var child in _children)
        {
            if (ReferenceEquals(child, paragraph))
                continue;

            foreach (var candidate in child.GetEditableParagraphs())
            {
                if (ReferenceEquals(candidate, paragraph))
                    return child;
            }
        }

        return null;
    }
}
