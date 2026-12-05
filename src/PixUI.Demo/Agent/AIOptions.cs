namespace PixUI.Demo.Agent;

public static class AIOptions
{
    public static string Provider { get; set; } = "openai";
    public static string Url { get; set; } = "http://127.0.0.1:8000/v1";
    public static string Model { get; set; } = "unsloth/Qwen4-35B-A3B-GGUF:UD-Q4_K_M";
    public static string ApiKey { get; set; } = "local";
}