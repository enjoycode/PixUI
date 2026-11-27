namespace PixUI.Live;

/// <summary>
/// 动态组件的事件定义
/// </summary>
public sealed class LiveEventMeta
{
    public LiveEventMeta(string name)
    {
        Name = name;
    }

    public readonly string Name;
}