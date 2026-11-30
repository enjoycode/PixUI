namespace PixUI.Live.Design;

internal sealed class StateGroup : View
{
    public StateGroup(DesignController designController)
    {
        _designController = designController;

        Child = new Column(HorizontalAlignment.Left)
        {
            Children =
            {
                new Container
                {
                    Padding = EdgeInsets.Only(5, 0, 0, 0),
                    IsLayoutTight = true,
                    Child = new Row(spacing: 5)
                    {
                        Children =
                        {
                            new Text("State") { FontWeight = DesignController.BoldText },
                            new Row
                            {
                                Children =
                                {
                                    new Button(icon: MaterialIcons.Add)
                                    {
                                        OnTap = OnAddState, Fill = _buttonFill, Shape = _buttonPills
                                    },
                                    new Button(icon: MaterialIcons.Remove)
                                    {
                                        OnTap = OnRemoveState, Fill = _buttonFill, Shape = _buttonPills,
                                    },
                                }
                            }
                        }
                    }
                },
                new Card
                {
                    Height = 119 + 6 * 2,
                    Child = new DataGrid<LiveState>(_designController.StatesController)
                        .AddTextColumn("Name", s => s.Name)
                        .AddTextColumn("Type", s => s.Type.ToString())
                        .AddButtonColumn("Value", (s, _) => new Button(icon: MaterialIcons.Edit)
                        {
                            Fill = _buttonFill,
                            Shape = _buttonPills,
                            OnTap = _ => OnEditState(s),
                        }, 50)
                }
            }
        };
    }

    private readonly DesignController _designController;

    private readonly DefaultStyle<ButtonFill> _buttonFill = ButtonFill.Transparent;
    private readonly DefaultStyle<ButtonShape> _buttonPills = ButtonShape.Pills;

    private async void OnAddState(PointerEvent e)
    {
        var dlg = new NewStateDialog(_designController);
        var dlgResult = await dlg.ShowAsync();
        if (dlgResult != DialogResult.OK) return;

        var item = new LiveState() { Name = dlg.Name, Type = dlg.Type };
        if (item.Type != LiveStateType.DataTable)
            item.Value = DesignSettings.CreateLiveStateValue(item.Type); //暂在这里直接新建，防止未设置状态值时绑定至组件
        _designController.StatesController.Add(item);
    }

    private void OnRemoveState(PointerEvent e)
    {
        if (_designController.StatesController.CurrentRowIndex < 0) return;

        //TODO: check usages
        _designController.StatesController.RemoveAt(_designController.StatesController.CurrentRowIndex);
    }

    private async void OnEditState(LiveState state)
    {
        if (DesignSettings.GetStateEditor == null!)
            return;

        if (state.Type == LiveStateType.DataTable)
        {
            var dlg = DesignSettings.GetStateEditor(_designController, state);
            dlg?.Show();
        }
        else
        {
            var dlg = DesignSettings.GetStateEditor(_designController, state);
            if (dlg != null)
            {
                var res = await dlg.ShowAsync();
                if (res == DialogResult.OK)
                    _designController.NotifyStateValueChanged?.Invoke(state);
            }
        }
    }
}