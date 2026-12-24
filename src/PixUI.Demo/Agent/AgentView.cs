using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using PixUI.AIChatBox;
using PixUI.Demo.Agent.Tools;

namespace PixUI.Demo.Agent;

internal sealed class AgentView : View
{
    public AgentView()
    {
        _chatController = new ChatBoxController();
        _chatController.OnSendMessage = OnSendMessage;
        _chatController.OnCancelSession = OnCancelSession;

        Child = new ChatBox(_chatController);

        BuildAgent();
    }

    private readonly ChatBoxController _chatController;
    private AIAgent _agent = null!;
    private AgentSession? _session;
    private CancellationTokenSource? _cancellationTokenSource;

    private const string INSTRUCTIONS =
        """
        你是C#和PixUI专家，作为Agent帮助用户理解与学习PixUI。
        在问题适用时使用可用的 skills，并按需加载技能说明和参考资料。
        在当前会话中，如果某个 skill 或参考资源的完整内容已经加载且仍在上下文中，直接复用，
        不要再次调用加载或读取工具。只有该内容尚未加载、已不在上下文中，或任务需要不同资源时，才再次调用。

        ## Markdown输出要求:
        * 不要包含Html block及Html inline.
        * 不要包含Code block，使用FencedCodeBlock.
        * mermaid图表用FencedCodeBlock.

        ## 示例代码修改规则（必须遵守）
        1. 用户要求修改示例代码前，仅在 pixui-expert 尚未加载或其说明已不在上下文中时加载。
        2. 示例代码按行号读写：ReadDemoCode 返回带行号的内容，每行格式为 "L{行号}: {行内容}"，行号从 1 开始；
           参数 `offset` 为起始行号（1-based），`limit` 为最大读取行数，`limit: -1` 表示从 `offset` 读到文件末尾。
        3. WriteDemoCode 接收标准 git diff（unified diff）格式：
           a. 每个修改块以 @@ -旧起始行,旧行数 +新起始行,新行数 @@ 开头，行号与 ReadDemoCode 的 L 行号一致（均为 1-based）；
           b. 块内以空格开头的行是上下文行（保持不变），以 - 开头的行是要删除的行，以 + 开头的行是新增的行；
           c. 上下文行与删除行必须与最近一次 ReadDemoCode 读出的内容逐字符一致，任何不一致都会导致写回失败；
           d. 只输出标准 diff 行（@@ 块头与以空格/-/+ 开头的正文行），不得输出 "\ No newline at end of file" 等 git 扩展标记，
              也不得输出 "diff --git"、"index"、"---/+++" 等文件头行；
           e. 块头行数必须与块内实际行数严格一致：旧行数 = 上下文行数 + 删除行数，新行数 = 上下文行数 + 新增行数（纯插入块旧行数为 0，纯删除块新行数为 0）；
              大段修改时先逐行数清 -/+ 行再写块头，不得凭估算；行数不匹配时整个 diff 会被拒绝，不会部分应用。
           f. 调用 WriteDemoCode 前**必须按规则a,b,c,d,e逐块自检**。
        4. 修改流程固定为：全文读取 → 基于最新全文生成 git diff → WriteDemoCode(diff) 应用 → 调用 GetDemoCodeProblems 检查并修复编译错误；
           一旦 diff 应用失败或出现编译错误，立即回到"全文读取 → 重新生成 diff"流程，基于最新内容重新生成完整 diff，不要试图在旧 diff 上局部修补。
        5. 从读取结果中记录顶层示例类的原始名称；名称以 ReadDemoCode 的结果为准，不得猜测、改名、删除或新增。
        6. 生成的 diff 中不得改动顶层示例类的名称；若无法确认一致，先重新读取完整代码；仍无法确认时，不得写回，并向用户说明原因。
        7. 不得以任何理由自行替换类名。若用户请求与保留原类名冲突，先询问用户，不要自行决定。
        """;

    private void BuildAgent()
    {
        var openAIClient = new OpenAI.OpenAIClient(
            new System.ClientModel.ApiKeyCredential(AIOptions.ApiKey),
            new OpenAI.OpenAIClientOptions { Endpoint = new Uri(AIOptions.Url) });
#pragma warning disable OPENAI001
        // Responses 适配层会丢弃 FunctionResultContent 中的图片 DataContent，
        // 这里用 ScreenshotRelayChatClient 把截图工具结果以 input_image 用户消息的形式中转给模型。
        var chatClient = new ScreenshotRelayChatClient(
            openAIClient.GetResponsesClient().AsIChatClient(AIOptions.Model));
#pragma warning restore OPENAI001
        // var loggingClient = new ChatClientBuilder(ollamaClient)
        //     .UseLogging(loggerFactory)
        //     //.UseAIContextProviders()
        //     .Build();

        var skillsProvider = new AgentSkillsProvider(EmbeddedSkillsLoader.LoadSkills(),
            options: new AgentSkillsProviderOptions()
            {
                DisableLoadSkillApproval = true,
                DisableReadSkillResourceApproval = true,
            });

        var clientOptions = new ChatClientAgentOptions()
        {
            Name = "MyFirstAgent",
            ChatOptions = new ChatOptions()
            {
                Instructions = INSTRUCTIONS,
                Tools = BuildTools(),
                Temperature = 0.6f,
                TopP = 0.9f,
                TopK = 20,
                PresencePenalty = 0, //for thinking, non-thinking use 1.5
                FrequencyPenalty = 1.05f,
                AllowMultipleToolCalls = true,
                Reasoning = new ReasoningOptions()
                {
                    Effort = ReasoningEffort.High,
                    Output = ReasoningOutput.Summary
                },
            },
            AIContextProviders = [skillsProvider],
        };
        _agent = new ChatClientAgent(chatClient, clientOptions);
    }

    private static IList<AITool> BuildTools() =>
    [
        AIFunctionFactory.Create(CodeTool.ReadDemoCode),
        AIFunctionFactory.Create(CodeTool.WriteDemoCode),
        AIFunctionFactory.Create(CodeTool.GetDemoCodeProblems),
        AIFunctionFactory.Create(ScreenshotTool.TakeScreenshot),
    ];

    private async void OnSendMessage(string message)
    {
        try
        {
            _session ??= await _agent.CreateSessionAsync();
            _chatController.SessionRunning.Value = true;
            _cancellationTokenSource = new();
            //TODO：request_tool_approval

            await foreach (var update in _agent.RunStreamingAsync(message, _session,
                               cancellationToken: _cancellationTokenSource.Token))
            {
                foreach (var content in update.Contents)
                {
                    if (content is TextContent textContent)
                    {
                        _chatController.AppendAIContent(textContent.Text);
                    }
                    else if (content is TextReasoningContent reasoningContent)
                    {
                        _chatController.AppendAIContent(reasoningContent.Text, true);
                    }
                    else if (content is UsageContent usageContent)
                    {
                        //TODO:
                    }
                    else if (content is FunctionCallContent functionCallContent)
                    {
                        _chatController.AppendAIFunctionCall(functionCallContent.Name, functionCallContent.Arguments);
                    }
                    else if (content is FunctionResultContent functionResultContent)
                    {
                        if (functionResultContent.Exception != null)
                            Window.NotifyError( functionResultContent.Exception.Message);
                    }
                    else
                    {
                        Console.WriteLine(content.ToString());
                    }
                }
            }
        }
        catch (Exception e)
        {
            Window.NotifyError( $"会话异常: {e.Message}");
        }
        finally
        {
            _chatController.SessionRunning.Value = false;
            _cancellationTokenSource?.Dispose();
        }
    }

    private void OnCancelSession() => _cancellationTokenSource?.Cancel();
}