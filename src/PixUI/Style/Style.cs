namespace PixUI;

public interface IStyle<TSelf> where TSelf : Style, IStyle<TSelf>
{
    static abstract TSelf? Default { get; set; }
}

public abstract class Style
{
    /// <summary>
    /// null表式主题默认，否则是StyleSheet组件
    /// </summary>
    public Widget? Owner { get; init; }
}