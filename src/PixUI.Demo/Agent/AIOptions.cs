namespace PixUI.Demo.Agent;

public static class AIOptions
{
    public static string Provider { get; set; } = "ollama";
    public static string Url { get; set; } = "http://localhost:11434/";
    public static string Model { get; set; } = "qwen3.5:9b-mlx";
}