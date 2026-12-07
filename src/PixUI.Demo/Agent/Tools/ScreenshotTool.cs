using System;
using System.ComponentModel;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Extensions.AI;

namespace PixUI.Demo.Agent.Tools;

public static class ScreenshotTool
{
    [Description(
        "Capture a screenshot of the current screen and return it as an image for visual analysis. " +
        "The captured image is delivered to you automatically as part of the tool result.")]
    public static Task<DataContent> TakeScreenshot()
    {
        // 说明：返回的 DataContent 会被 ChatClientAgent 原样保留在会话历史中（供 UI 渲染），
        //       发请求时由 ScreenshotRelayChatClient 中转成 input_image 用户消息补给模型。

        var ctx = PlaygroundContext.Instance;
        using var image = ctx.PreviewController.TakeScreenshot?.Invoke();
        if (image is null)
            throw new Exception("Failed to capture screenshot");

        //TODO: 降采样/压缩（如长边限制到 1024~1568px）
        using var ms = new MemoryStream(4096);
        if (!image.Encode(ms, EncodedImageFormat.Webp, 80))
            throw new Exception("Failed to encode screenshot");

        var bytes = ms.ToArray();
        var content = new DataContent(bytes, "image/webp");
        return Task.FromResult(content);
    }
}