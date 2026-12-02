using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using OllamaSharp;
using PixUI.AIChatBox;
using PixUI.Demo.Agent.Tools;

namespace PixUI.Demo.Agent;

internal sealed class AgentView : View
{
    public AgentView()
    {
        _chatController = new ChatBoxController();
        _chatController.OnSendMessage = OnSendMessage;

        Child = new ChatBox(_chatController);

        BuildAgent();
    }

    private readonly ChatBoxController _chatController;
    private AIAgent _agent = null!;
    private AgentSession? _session;

    private const string INSTRUCTIONS =
        """
        你是C#和PixUI专家，作为Agent帮助用户理解与学习PixUI
        在问题适用时使用可用的 skills，并按需加载技能说明和参考资料。
        
        ## Markdown输出要求:
        * 不要包含Html block及Html inline.
        * 不要包含Code block，使用FencedCodeBlock.
        * mermaid图表用FencedCodeBlock.
        
        ## 工作流约定:
        * 修改示例代码不要改变原class name.
        * 修改示例代码后检查问题.
        """;

    private void BuildAgent()
    {
        IChatClient ollamaClient = new OllamaApiClient(AIOptions.Url, AIOptions.Model);
        // var loggingClient = new ChatClientBuilder(ollamaClient)
        //     .UseLogging(loggerFactory)
        //     //.UseAIContextProviders()
        //     .Build();

        var skillsProvider = new AgentSkillsProvider(ResolveSkillsDirectory(),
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
                Temperature = 1,
                TopP = 0.95f,
                TopK = 64,
                AllowMultipleToolCalls = false,
                // ResponseFormat = ChatResponseFormat.Json,
                // Reasoning = new ReasoningOptions() { Effort = ReasoningEffort.Medium, Output = ReasoningOutput.Full },
                // AdditionalProperties = new AdditionalPropertiesDictionary(new Dictionary<string, object?>
                // {
                //     { "think", true }
                // })
            },
            ChatHistoryProvider = new InMemoryChatHistoryProvider(), // 默认
            AIContextProviders = [skillsProvider],
        };
        _agent = new ChatClientAgent(ollamaClient, clientOptions);
    }

    private static string ResolveSkillsDirectory()
    {
        var appBaseDirectory = AppContext.BaseDirectory;
        var candidates = new[]
        {
            System.IO.Path.Combine(appBaseDirectory, "skills"),
            System.IO.Path.GetFullPath(System.IO.Path.Combine(appBaseDirectory, "..", "Resources", "skills"))
        };

        foreach (var candidate in candidates)
        {
            if (Directory.Exists(candidate))
                return candidate;
        }

        throw new DirectoryNotFoundException(
            $"Could not find the Agent Skills directory. Checked: {string.Join(", ", candidates)}");
    }

    private static IList<AITool> BuildTools() =>
    [
        AIFunctionFactory.Create(CodeTool.ReadDemoCode),
        AIFunctionFactory.Create(CodeTool.ReplaceDemoCode),
        AIFunctionFactory.Create(CodeTool.PatchDemoCode),
        AIFunctionFactory.Create(CodeTool.GetDemoCodeProblems),
    ];

    private async void OnSendMessage(string message)
    {
        _session ??= await _agent.CreateSessionAsync();
        //TODO：load_skill / read_skill_resource / request_tool_approval

        await foreach (var update in _agent.RunStreamingAsync(message, _session))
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
                    //TODO: should show functionResultContent.Exception
                }
                else
                {
                    Console.WriteLine(content.ToString());
                }
            }
        }
    }
}