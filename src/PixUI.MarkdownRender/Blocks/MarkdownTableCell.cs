namespace PixUI.MarkdownRender;

/// <summary>
/// 宿主侧单元格包装：Compute 只测量与回调重排，不持有引用、不 Dispose（生命周期归宿主）。
/// 含多段落的单元格由宿主包装类聚合：IntrinsicWidth = 各段 MaxIntrinsicWidth 最大值，
/// Height = Σ 段高 + (n−1)×MarkdownTableRender.CellParagraphSpacing；Compute 对聚合结果无感知。
/// </summary>
public abstract class MarkdownTableCell
{
    /// <summary>与当前可用宽度无关的最大固有宽；宿主应基于 IParagraph.MaxIntrinsicWidth 实现，
    /// 不要使用受测量宽度折行影响的 LongestLine</summary>
    public abstract float IntrinsicWidth { get; }

    /// <summary>最近一次 Layout 宽度下的当前高度</summary>
    public abstract float Height { get; }

    /// <summary>按指定宽度重布局（幂等）。Compute 会先以测量宽调用一次以初始化段落，
    /// 再按最终分配宽调用以计算行高</summary>
    public abstract void Layout(float width);

    public virtual void Dispose() { }
}