namespace PixUI.Live;

public interface IEventAction
{
    /// <summary>
    /// 名称 eg: FetchData or Expression
    /// </summary>
    string ActionName { get; }

    /// <summary>
    /// 运行时执行
    /// </summary>
    /// <param name="liveContext"></param>
    /// <param name="eventArg"></param>
    void Run(ILiveContext liveContext, object? eventArg = null);
}