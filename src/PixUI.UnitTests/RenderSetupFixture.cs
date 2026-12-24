using NUnit.Framework;
using PixUI.Drawing.Skia;

namespace PixUI.UnitTests;

/// <summary>
/// 程序集级初始化:确保命名空间内任何测试运行前 Render.Backend 已初始化,
/// 避免 MaterialIcons、LiveWidgetManager 等静态构造先于 Render.Init 执行时
/// 因执行顺序不定而抛空引用。
/// </summary>
[SetUpFixture]
public class RenderSetupFixture
{
    [OneTimeSetUp]
    public void OneTimeSetUp()
    {
        Render.Init(new SkiaRender());
    }
}
