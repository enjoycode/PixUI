namespace PixUI.MarkdownRender;

/// <summary>
/// 宿主侧单元格包装：Compute 只测量与回调重排，不持有引用、不 Dispose（生命周期归宿主）。
/// 含多段落的单元格由宿主包装类聚合：IntrinsicWidth = 各段 LongestLine 最大值，
/// Height = Σ 段高 + (n−1)×MarkdownTableRender.CellParagraphSpacing；Compute 对聚合结果无感知。
/// </summary>
public abstract class MarkdownTableCell
{
    /// <summary>按测量宽（availableWidth − 2×CellPadding）布局后的最长行宽；超宽内容截断到测量宽</summary>
    public abstract float IntrinsicWidth { get; }

    /// <summary>最近一次 Layout 宽度下的当前高度</summary>
    public abstract float Height { get; }

    /// <summary>按指定宽度重布局（幂等）。Compute 会先以测量宽调用一次，再对非固定列以分配宽调用</summary>
    public abstract void Layout(float width);

    public virtual void Dispose() { }
}
