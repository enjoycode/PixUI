namespace PixUI.KanBan;

/// <summary>
/// 看板列数据模型
/// </summary>
/// <typeparam name="TCard">卡片数据类型</typeparam>
public sealed class KanBanColumn<TCard>
{
    public KanBanColumn(string title, IList<TCard>? cards = null)
    {
        Title = title;
        Cards = cards ?? new List<TCard>();
    }

    /// <summary>
    /// 列标题
    /// </summary>
    public string Title { get; set; }

    /// <summary>
    /// 列头状态色点(可选；null 不绘制)
    /// </summary>
    public Color? AccentColor { get; set; }

    /// <summary>
    /// 列中的卡片数据
    /// </summary>
    public IList<TCard> Cards { get; }
}