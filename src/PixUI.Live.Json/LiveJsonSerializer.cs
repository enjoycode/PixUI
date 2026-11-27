using System.Diagnostics;
using System.Text.Json;
using PixUI.Live.Design;

namespace PixUI.Live.Json;

public sealed class LiveJsonSerializer : ILiveSerializer
{
    private const string WidgetTypePropName = "$Type";
    private const string WidgetTypePropNameOld = "Type"; //TODO:待改完后移除
    private const string WidgetStylePropName = "$Style";
    
    public LiveJsonSerializer(DesignController controller)
    {
        _controller = controller;
    }

    private readonly DesignController _controller;

    public void Write(Utf8JsonWriter writer)
    {
        writer.WriteStartObject();

        //Background
        WriteBackground(writer);

        //State
        WriteStates(writer);

        //Root
        writer.WritePropertyName("Root");
        WriteWidget(writer, _controller.RootElement);

        writer.WriteEndObject();
    }

    private void WriteBackground(Utf8JsonWriter writer)
    {
        if (_controller.Background == null) return;

        writer.WritePropertyName(nameof(_controller.Background));
        JsonSerializer.Serialize(writer, _controller.Background);
    }

    private void WriteStates(Utf8JsonWriter writer)
    {
        var states = _controller.StatesController.DataSource;
        if (states == null || states.Count == 0)
            return;

        writer.WritePropertyName("State");
        writer.WriteStartObject();

        foreach (var state in states)
        {
            writer.WritePropertyName(state.Name);
            writer.WriteStartObject();

            //Type
            writer.WriteString(nameof(LiveState.Type), state.Type.ToString());
            //AllowNull
            if (state.Type != LiveStateType.DataTable)
                writer.WriteBoolean(nameof(LiveState.AllowNull), state.AllowNull);
            //Value
            if (state.Value == null)
            {
                writer.WriteNull(nameof(LiveState.Value));
            }
            else
            {
                writer.WritePropertyName(nameof(LiveState.Value));
                // ReSharper disable once SuspiciousTypeConversion.Global
                if (state.Value is IJsonStateValue serializable)
                    serializable.WriteTo(writer);
                else
                    throw new JsonException(
                        $"{state.Value.GetType().Name} must implement {nameof(IJsonStateValue)}");
            }

            writer.WriteEndObject();
        }

        writer.WriteEndObject();
    }

    private static void WriteWidget(Utf8JsonWriter writer, DesignElement element)
    {
        var meta = element.Meta;
        var data = element.Data;
        if (meta == null)
        {
            //element is a placeholder.
            writer.WriteStartObject();
            writer.WriteNull(WidgetTypePropName);
            writer.WriteNumber("Width", element.LayoutBounds.Width);
            writer.WriteNumber("Height", element.LayoutBounds.Height);
            writer.WriteEndObject();
            return;
        }

        writer.WriteStartObject();
        // Type
        writer.WriteString(WidgetTypePropName, meta.Name);

        // Properties
        if (data.Properties != null)
        {
            foreach (var property in data.Properties)
            {
                var propMeta = meta.GetPropertyMeta(property.Name);
                writer.WritePropertyName(property.Name);
                JsonExtensions.WriteLiveValue(property.Value, writer, propMeta);
            }
        }

        // Events
        if (data.Events is { Count: > 0 })
        {
            writer.WritePropertyName("Events");
            writer.WriteStartObject();
            foreach (var eventValue in data.Events)
            {
                writer.WritePropertyName(eventValue.Name);
                writer.WriteStartObject();
                writer.WriteString("Handler", eventValue.Action.ActionName);
                if (eventValue.Action is IJsonEventAction serializable)
                    serializable.WriteProperties(writer);
                else
                    throw new JsonException(
                        $"{eventValue.Action.GetType().Name} must implement {nameof(IJsonEventAction)}");
                writer.WriteEndObject();
            }

            writer.WriteEndObject();
        }

        // Slots
        if (element is { IsContainer: true, Child: not null })
        {
            var childs = DesignController.GetAllChildrenElements(element);
            var slots = childs.GroupBy(c => c.SlotName);
            foreach (var group in slots)
            {
                var slot = meta.GetSlot(group.Key);
                writer.WritePropertyName(slot.PropertyName);

                if (slot.ContainerType == ContainerType.MultiChild)
                {
                    writer.WriteStartArray();
                    foreach (var childElement in group)
                    {
                        WriteWidget(writer, childElement);
                    }

                    writer.WriteEndArray();
                }
                else
                {
                    WriteWidget(writer, group.First());
                }
            }
        }

        writer.WriteEndObject();
    }

    public void Load(ReadOnlySpan<byte> json)
    {
#if DEBUG
        var ts = Stopwatch.GetTimestamp();
#endif

        var parent = (SingleChildWidget?)_controller.RootElement.Parent; //null for unit test
        DesignElement? rootElement = null;
        var reader = new Utf8JsonReader(json);
        while (reader.Read())
        {
            if (reader.TokenType != JsonTokenType.PropertyName) continue;

            var propName = reader.GetString();
            switch (propName)
            {
                case "Background":
                    ReadBackground(ref reader);
                    break;
                case "State":
                    ReadStates(ref reader);
                    break;
                case "Root":
                    rootElement = (DesignElement)ReadWidget(ref reader, string.Empty);
                    break;
            }
        }

        if (rootElement != null)
        {
            parent?.Child = rootElement;
            _controller.RootElement = rootElement;
            parent?.Relayout();
        }

        _controller.Select(_controller.RootElement); // always select root element

#if DEBUG
        Log.Debug($"加载耗时: {Stopwatch.GetElapsedTime(ts).TotalMilliseconds}ms");
#endif
    }

    private void ReadBackground(ref Utf8JsonReader reader)
    {
        _controller.Background = JsonSerializer.Deserialize<LiveViewBackground>(ref reader);
    }

    private void ReadStates(ref Utf8JsonReader reader)
    {
        var states = new List<LiveState>();

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject) break;
            if (reader.TokenType != JsonTokenType.PropertyName) continue;

            var propName = reader.GetString()!;
            ReadState(ref reader, propName, states);
        }

        _controller.StatesController.DataSource = states;
    }

    private static void ReadState(ref Utf8JsonReader reader, string name, List<LiveState> states)
    {
        var state = new LiveState { Name = name };
        reader.Read(); //{
        reader.Read(); //Type prop
        reader.Read(); //Type value
        state.Type = Enum.Parse<LiveStateType>(reader.GetString()!);
        if (state.Type == LiveStateType.DataTable)
        {
            reader.Read(); //Value prop
            var peekReader = reader;
            if (!(peekReader.Read() && peekReader.TokenType == JsonTokenType.Null))
            {
                var ds = DesignSettings.CreateLiveStateValue(state.Type);
                // ReSharper disable once SuspiciousTypeConversion.Global
                if (ds is IJsonStateValue serializable)
                    serializable.ReadFrom(ref reader, state);
                else
                    throw new JsonException($"{ds.GetType().Name} must implement {nameof(IJsonStateValue)}");
                state.Value = ds;
            }
            else
            {
                reader.Read(); //Value null
            }
        }
        else
        {
            //AllowNull
            reader.Read(); //AllowNull prop
            reader.Read(); //AllowNull value
            state.AllowNull = reader.GetBoolean();

            //Value
            reader.Read(); //Value prop
            var peekReader = reader;
            if (!(peekReader.Read() && peekReader.TokenType == JsonTokenType.Null))
            {
                var vs = DesignSettings.CreateLiveStateValue(state.Type);
                // ReSharper disable once SuspiciousTypeConversion.Global
                if (vs is IJsonStateValue serializable)
                    serializable.ReadFrom(ref reader, state);
                else
                    throw new JsonException($"{vs.GetType().Name} must implement {nameof(IJsonStateValue)}");
                state.Value = vs;
            }
            else
            {
                reader.Read(); //Value null
            }
        }

        reader.Read(); //}

        states.Add(state);
    }

    private Widget ReadWidget(ref Utf8JsonReader reader, string slotName)
    {
        Widget result = null!;
        DesignElement element = null!;
        LiveWidgetMeta meta = null!;

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject) break;
            if (reader.TokenType != JsonTokenType.PropertyName) continue;

            var propName = reader.GetString()!;
            if (propName is WidgetTypePropName or WidgetTypePropNameOld)
            {
                reader.Read();
                var type = reader.GetString();
                if (string.IsNullOrEmpty(type))
                {
                    //element is a placeholder
                    reader.Read();
                    reader.Read();
                    var width = reader.GetSingle();
                    reader.Read();
                    reader.Read();
                    var height = reader.GetSingle();
                    result = element = new DesignElement(_controller, slotName) { Width = width, Height = height };
                    continue;
                }

                meta = LiveWidgetManager.GetByName(type);
                if (meta.IsReversedWrapElement)
                {
                    result = meta.CreateInstance();
                    element = new DesignElement(_controller, meta, slotName);
                    meta.DefaultSlot.SetChild(result, element);
                }
                else
                {
                    result = element = new DesignElement(_controller, slotName);
                    element.ChangeMeta(meta, false);
                    element.Child = meta.CreateInstance();
                }
            }
            else if (propName == "Events")
            {
                ReadEvents(ref reader, element);
            }
            else if (meta.IsSlot(propName, out var childSlot))
            {
                if (childSlot!.ContainerType == ContainerType.MultiChild)
                {
                    ReadWidgetArray(ref reader, element.Target!, childSlot);
                }
                else if (childSlot.ContainerType == ContainerType.SingleChildReversed)
                {
                    var child = ReadWidget(ref reader, childSlot.PropertyName);
                    element.Child = child;
                }
                else
                {
                    var child = ReadWidget(ref reader, childSlot.PropertyName);
                    childSlot.SetChild(element.Target!, child);
                }
            }
            else
            {
                var prop = new PropertyValue { Name = propName };
                var propMeta = meta.GetPropertyMeta(prop.Name);
                prop.Value = JsonExtensions.ReadLiveValue(ref reader, propMeta);

                element.Data.AddPropertyValue(prop);
                element.SetPropertyValue(prop);
            }
        }

        return result;
    }

    private static void ReadEvents(ref Utf8JsonReader reader, DesignElement element)
    {
        reader.Read(); //{

        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndObject) break;

            var eventName = reader.GetString()!;
            var eventAction = ReadEventAction(ref reader);
            element.Data.SetEventValue(new EventValue() { Name = eventName, Action = eventAction });
        }
    }

    private static IEventAction ReadEventAction(ref Utf8JsonReader reader)
    {
        reader.Read(); //{
        reader.Read(); // Handler prop
        Debug.Assert(reader.GetString() == "Handler");
        reader.Read(); // Handler value
        var handler = reader.GetString()!;
        //根据类型创建实例
        var res = LiveWidgetManager.EventActionManager.Create(handler);
        if (res is IJsonEventAction serializable)
            serializable.ReadProperties(ref reader);
        else
            throw new JsonException($"{res.GetType().Name} must implement {nameof(IJsonEventAction)}");
        return res;
    }

    private void ReadWidgetArray(ref Utf8JsonReader reader, Widget parent, ContainerSlot childrenSlot)
    {
        while (reader.Read())
        {
            if (reader.TokenType == JsonTokenType.EndArray) break;
            if (reader.TokenType != JsonTokenType.StartObject) continue;

            var child = ReadWidget(ref reader, childrenSlot.PropertyName);
            childrenSlot.AddChild(parent, child);
        }
    }
}