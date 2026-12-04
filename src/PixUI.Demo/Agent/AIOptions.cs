namespace PixUI.Demo.Agent;

public static class AIOptions
{
    public static string Provider { get; set; } = "openai";
    public static string Url { get; set; } = "http://127.0.0.1:8000/v1";
    public static string Model { get; set; } = "mlx-community/Qwen3.6-35B-A3B-4bit";
    public static string ApiKey { get; set; } = "local";
}