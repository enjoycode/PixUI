using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.AI;

namespace PixUI.Demo.Agent;

/// <summary>
/// 把图片工具结果中转给模型。
/// 当前 Responses API 适配器（Microsoft.Extensions.AI.OpenAI）会丢弃 FunctionResultContent 中的
/// DataContent/UriContent 结果，因此本客户端在每次请求前改写消息列表：
/// 图片工具结果替换为一段简短文本提示，图片本身紧随其后以用户消息的形式追加，
/// 适配器会将其转换为 input_image 项，模型即可在同一轮会话中看到图片。
/// 会话历史保持不变（FunctionResultContent 中仍是原始 DataContent，供 UI 渲染）。
/// </summary>
public sealed class ScreenshotRelayChatClient : DelegatingChatClient
{
    private const string RelayNote =
        "Image captured successfully. The image is attached in the next message; analyze it there.";

    public ScreenshotRelayChatClient(IChatClient innerClient) : base(innerClient)
    {
    }

    public override Task<ChatResponse> GetResponseAsync(IEnumerable<ChatMessage> chatMessages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        => base.GetResponseAsync(RelayImages(chatMessages), options, cancellationToken);

    public override IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> chatMessages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        => base.GetStreamingResponseAsync(RelayImages(chatMessages), options, cancellationToken);

    private static IEnumerable<ChatMessage> RelayImages(IEnumerable<ChatMessage> chatMessages)
    {
        foreach (var message in chatMessages)
        {
            List<DataContent>? images = null;
            List<AIContent>? contents = null;
            for (var i = 0; i < message.Contents.Count; i++)
            {
                if (message.Contents[i] is FunctionResultContent { Result: DataContent data } frc
                    && data.HasTopLevelMediaType("image"))
                {
                    images ??= [];
                    images.Add(data);
                    contents ??= [.. message.Contents];
                    contents[i] = new FunctionResultContent(frc.CallId, RelayNote);
                }
            }

            if (images is null)
            {
                yield return message;
                continue;
            }

            yield return new ChatMessage(message.Role, contents!);
            yield return new ChatMessage(ChatRole.User, [.. images]);
        }
    }
}