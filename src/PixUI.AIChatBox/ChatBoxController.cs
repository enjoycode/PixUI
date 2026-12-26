using Markdig;

namespace PixUI.AIChatBox;

public sealed class ChatBoxController
{
    public ChatBoxController()
    {
        ScrollController = new ScrollController(ScrollDirection.Vertical);
        MarkdownPipeline = new MarkdownPipelineBuilder()
            .UseEmphasisExtras()
            .UsePipeTables()
            .UseTaskLists()
            .Build();
    }

    private const float SPACING = 10f;
    internal readonly ScrollController ScrollController;
    public readonly State<bool> SessionRunning = false;
    internal readonly List<ChatMessage> Messages = [];
    internal float Width { get; set; }
    // 消息区宽度是否就绪(已完成首次布局)：历史回放等依赖布局尺寸的批量渲染的前置条件
    public bool IsWidthReady => Width > 0;
    internal readonly MarkdownPipeline MarkdownPipeline;

    internal Action<float>? MaybeScrollToEnd { get; set; }
    internal Action? RepaintAction { get; set; }
    
    public Action<string>? OnSendMessage { get; set; }
    public Action? OnCancelSession { get; set; }
    public Action? OnAddFile { get; set; }
    public Action? OnResetSession { get; set; }
    public Action? OnShowSessionHistory { get; set; }

    internal float TotalHeight => Messages.Count == 0 ? 0 : Messages[^1].Y + Messages[^1].H;

    public void AppendAIContent(string text, bool thinking = false)
    {
        var oldTotalHeight = TotalHeight;
        var lastAIMessage = GetOrCreateAIMessage();
        lastAIMessage.AppendContent(text, this, thinking);
        MaybeScrollToEnd?.Invoke(oldTotalHeight);
        RepaintAction?.Invoke(); //TODO: check is visible
    }

    public void AppendAIFunctionCall(string name, IDictionary<string, object?>? args)
    {
        var oldTotalHeight = TotalHeight;
        var lastAIMessage = GetOrCreateAIMessage();
        lastAIMessage.AppendFunctionCall(name, args, this);
        MaybeScrollToEnd?.Invoke(oldTotalHeight);
        RepaintAction?.Invoke(); //TODO: check is visible
    }

    private AIMessage GetOrCreateAIMessage()
    {
        if (Messages.Count == 0 || Messages[^1] is not AIMessage lastAIMessage)
        {
            lastAIMessage = new AIMessage();
            if (Messages.Count > 0)
                lastAIMessage.Y = Messages[^1].Y + Messages[^1].H + SPACING;
            Messages.Add(lastAIMessage);
        }

        return lastAIMessage;
    }

    public void SendUserMessage(string text /*TODO: 附件*/)
    {
        var oldTotalHeight = TotalHeight;
        AppendUserMessage(text);
        MaybeScrollToEnd?.Invoke(oldTotalHeight);
        OnSendMessage?.Invoke(text);
    }

    // 追加用户消息到消息区(不触发OnSendMessage)：历史回放用
    public void AppendUserMessage(string text)
    {
        var msg = new UserMessage(text, this);
        msg.Y = Messages.Count > 0 ? Messages[^1].Y + Messages[^1].H + SPACING : 0;
        Messages.Add(msg);
        RepaintAction?.Invoke(); //TODO: check is visible
    }

    // 清空消息区并回到顶部(不触发宿主回调)
    public void ClearMessages()
    {
        Messages.Clear();
        ScrollController.OffsetY = 0;
        RepaintAction?.Invoke();
    }

    // 重置会话：清空消息区，再通知宿主新建会话
    public void Reset()
    {
        ClearMessages();
        OnResetSession?.Invoke();
    }
}