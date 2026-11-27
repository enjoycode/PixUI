using System.Text.Json;

namespace PixUI.Live.Json;

/// <summary>
/// 支持Json序列化的LiveStateValue
/// </summary>
public interface IJsonStateValue : ILiveStateValue
{
    void WriteTo(Utf8JsonWriter writer);

    void ReadFrom(ref Utf8JsonReader reader, LiveState state);
}