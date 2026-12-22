namespace PixUI.KanBan;

/// <summary>
/// 看板控制器：持有列数据与拖放配置，并执行卡片移动
/// </summary>
/// <typeparam name="TCard">卡片数据类型</typeparam>
public sealed class KanBanController<TCard>
{
    /// <summary>
    /// 看板列集合，创建 KanBanView 前填充完毕；整体替换后调用 Refresh() 重建
    /// </summary>
    public List<KanBanColumn<TCard>> Columns { get; } = new();

    internal Func<TCard, Widget>? CardBuilder { get; set; }

    internal KanBanView<TCard>? View { get; set; }

    /// <summary>
    /// 卡片被点击时触发(按下与抬起间未发生拖拽即视为点击；发生真实拖拽后点击会被抑制)
    /// </summary>
    public Action<TCard>? OnCardTap { get; set; }

    #region ====DragDrop====

    /// <summary>
    /// 是否允许拖动卡片
    /// </summary>
    public bool AllowDrag { get; set; } = true;

    /// <summary>
    /// 是否允许放置卡片
    /// </summary>
    public bool AllowDrop { get; set; } = true;

    /// <summary>
    /// 判断指定卡片是否可拖动，返回 false 时禁止拖动
    /// </summary>
    public Func<TCard, bool>? OnAllowDrag { get; set; }

    /// <summary>
    /// 判断卡片是否可放置到目标列，dragEvent 携带 DropPosition
    /// </summary>
    public Func<KanBanColumn<TCard>, TCard, DragEvent, bool>? OnAllowDrop { get; set; }

    #endregion

    /// <summary>
    /// 卡片移动完成后触发（源列、源索引、目标列、目标索引）
    /// </summary>
    public event Action<KanBanColumn<TCard>, int, KanBanColumn<TCard>, int>? CardMoved;

    /// <summary>
    /// 将卡片移动到目标列的指定索引位置，索引基于包含被拖卡片的列表计算
    /// </summary>
    /// <returns>是否实际发生了移动</returns>
    public bool MoveCard(TCard card, KanBanColumn<TCard> targetColumn, int targetIndex)
    {
        var sourceColumn = FindColumn(card);
        if (sourceColumn == null) return false;

        var oldIndex = sourceColumn.Cards.IndexOf(card);
        if (oldIndex < 0) return false;

        //同列且落回原位：不移动
        if (ReferenceEquals(sourceColumn, targetColumn)
            && (targetIndex == oldIndex || targetIndex == oldIndex + 1))
            return false;

        sourceColumn.Cards.RemoveAt(oldIndex);
        var index = targetIndex;
        if (ReferenceEquals(sourceColumn, targetColumn) && index > oldIndex)
            index--;
        index = Math.Clamp(index, 0, targetColumn.Cards.Count);
        targetColumn.Cards.Insert(index, card);

        UpdateColumns(sourceColumn, targetColumn);
        CardMoved?.Invoke(sourceColumn, oldIndex, targetColumn, index);
        return true;
    }

    /// <summary>
    /// 从看板中移除卡片
    /// </summary>
    /// <returns>是否实际移除了卡片</returns>
    public bool RemoveCard(TCard card)
    {
        var column = FindColumn(card);
        if (column == null) return false;

        var index = column.Cards.IndexOf(card);
        if (index < 0) return false;

        column.Cards.RemoveAt(index);
        UpdateColumns(column);
        return true;
    }

    /// <summary>
    /// 全量重建看板列，替换 Columns 后调用
    /// </summary>
    public void Refresh() => View?.RebuildAllColumns();

    internal KanBanColumn<TCard>? FindColumn(TCard card)
    {
        foreach (var column in Columns)
        {
            if (column.Cards.Contains(card))
                return column;
        }

        return null;
    }

    private void UpdateColumns(params KanBanColumn<TCard>[] columns) => View?.UpdateColumns(columns);
}