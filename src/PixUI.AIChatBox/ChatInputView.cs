namespace PixUI.AIChatBox;

internal sealed class ChatInputView : View
{
    //TODO: 暂简单实现
    public ChatInputView(ChatBoxController controller)
    {
        _controller = controller;
        var runColor = controller.SessionRunning.ToComputed(r => r ? Colors.Red : Colors.Black);
        var runIcon = controller.SessionRunning.ToComputed(r => r ? MaterialIcons.Stop : MaterialIcons.Upload);

        Child = new Card()
        {
            Child = new Column
            {
                Children =
                [
                    new TextInput(_input)
                    {
                        Readonly = _controller.SessionRunning,
                        Border = new RxValue<InputBorder?>(null),
                        HintText = "Describe the task for the agent",
                        OnCommitChanges = _ => SendMessage()
                    },
                    new Row()
                    {
                        Children =
                        [
                            new Button(icon: MaterialIcons.Add)
                                { Fill = ButtonFill.Transparent, Shape = ButtonShape.Pills },
                            new Expanded(),
                            new Button(icon: MaterialIcons.Refresh)
                            {
                                Fill = ButtonFill.Transparent, Shape = ButtonShape.Pills,
                                Enabled = _controller.SessionRunning.ToComputed(r => !r), //运行中禁止重置，避免与本轮会话保存冲突
                                OnTap = _ => OnResetButtonTap()
                            },
                            new Button(icon: runIcon)
                            {
                                Fill = ButtonFill.Transparent, Shape = ButtonShape.Pills,
                                TextColor = runColor,
                                OnTap = _ => OnSendButtonTap()
                            }
                        ]
                    }
                ]
            }
        };
    }

    private readonly ChatBoxController _controller;
    private readonly State<string> _input = string.Empty;

    private void OnSendButtonTap()
    {
        if (_controller.SessionRunning.Value)
            _controller.OnCancelSession?.Invoke();
        else
            SendMessage();
    }

    private void OnResetButtonTap()
    {
        _input.Value = string.Empty;
        _controller.Reset();
    }

    private void SendMessage()
    {
        var text = _input.Value;
        if (string.IsNullOrEmpty(text)) return;

        _input.Value = string.Empty;
        _controller.SendUserMessage(text);
    }
}