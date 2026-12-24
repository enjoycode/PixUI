using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;
using PixUI.Drawing.Skia;
using PixUI.Platform;
using PixUI.Platform.Headless;

namespace PixUI.UnitTests;

/// <summary>
/// 服务挂窗口路由验收：剪贴板/文件对话框/光标均经所属窗口→app 路由，
/// 多应用互不串扰；无头宿主可注入真实 provider
/// </summary>
public sealed class ProviderRoutingTest
{
    [SetUp]
    public void SetUp() => Render.Init(new SkiaRender());

    [Test]
    public async Task ClipboardRoutesViaOwnerWindowApp()
    {
        var rootA = new TestHoverWidget(120, 80);
        var appA = HeadlessApplication.Run(() => rootA, 240, 160);
        var appB = HeadlessApplication.Run(() => new TestHoverWidget(120, 80), 240, 160);
        var clipA = new RecordingClipboard();
        var clipB = new RecordingClipboard();
        appA.SetProviders(clipboard: clipA);
        appB.SetProviders(clipboard: clipB);
        try
        {
            await appA.Window.ClipboardWriteText("via-A");
            Assert.That(clipA.Written, Is.EqualTo("via-A"));
            Assert.That(clipB.Written, Is.Null); // 不串扰

            Assert.That(await appA.Window.ClipboardReadText(), Is.EqualTo("via-A"));
            Assert.That(await appB.Window.ClipboardReadText(), Is.Null);

            //Widget.Window：同路由（仍达 appA 的 provider）
            await rootA.Window.ClipboardWriteText("via-root");
            Assert.That(clipA.Written, Is.EqualTo("via-root"));
            Assert.That(await rootA.Window.ClipboardReadText(), Is.EqualTo("via-root"));

            // 无所属窗口：优雅跳过（不抛异常、不落数据）
            Assert.That(await ((UIWindow?)null).ClipboardReadText(), Is.Null);
            await ((UIWindow?)null).ClipboardWriteText("dropped");
            Assert.That(clipA.Written, Is.EqualTo("via-root"));
        }
        finally
        {
            appA.Dispose();
            appB.Dispose();
        }
    }

    [Test]
    public async Task FileDialogRoutesViaOwnerWindowApp()
    {
        var rootA = new TestHoverWidget(120, 80);
        var appA = HeadlessApplication.Run(() => rootA, 240, 160);
        var appB = HeadlessApplication.Run(() => new TestHoverWidget(120, 80), 240, 160);
        var dlgA = new RecordingFileDialog();
        var dlgB = new RecordingFileDialog();
        appA.SetProviders(fileDialog: dlgA);
        appB.SetProviders(fileDialog: dlgB);
        try
        {
            var files = await appA.Window.OpenFileAsync(new OpenFileOptions { Title = "t" });
            Assert.That(dlgA.OpenCalls, Is.EqualTo(1));
            Assert.That(dlgB.OpenCalls, Is.EqualTo(0)); // 不串扰
            Assert.That(files.Length, Is.EqualTo(1));

            //Widget.Window：同路由（仍达 appA 的 provider）
            await rootA.Window.OpenFileAsync(new OpenFileOptions { Title = "t" });
            Assert.That(dlgA.OpenCalls, Is.EqualTo(2));
            Assert.That(dlgB.OpenCalls, Is.EqualTo(0));

            //null/未挂载窗口：优雅跳过（空结果）
            var empty = await ((UIWindow?)null).OpenFileAsync(new OpenFileOptions());
            Assert.That(empty, Is.Empty);
            var unmounted = new TestHoverWidget(120, 80);
            Assert.That(await unmounted.Window.OpenFileAsync(new OpenFileOptions()), Is.Empty);
        }
        finally
        {
            appA.Dispose();
            appB.Dispose();
        }
    }

    [Test]
    public void CursorHoverRoutesViaOwnerWindowApp()
    {
        var appA = HeadlessApplication.Run(() => new TestHoverWidget(120, 80), 240, 160);
        var appB = HeadlessApplication.Run(() => new TestHoverWidget(120, 80), 240, 160);
        var cursA = new RecordingCursors();
        var cursB = new RecordingCursors();
        appA.SetProviders(cursors: cursA);
        appB.SetProviders(cursors: cursB);
        try
        {
            //appA 的悬停经窗口→app反向引用路由到 appA 自己的 provider（无全局应用引用可劫持）
            appA.Window.MovePointer(10, 10);
            Assert.That(cursA.Applied, Is.Not.Empty);
            Assert.That(cursA.Applied[0], Is.SameAs(cursA.Hand)); // 光标对象须来自 appA 自己的 provider
            Assert.That(cursB.Applied, Is.Empty); // appB 不触光标
        }
        finally
        {
            appA.Dispose();
            appB.Dispose();
        }
    }

    private sealed class TestHoverWidget : Widget, IMouseRegion
    {
        private readonly float _width;
        private readonly float _height;

        public TestHoverWidget(float width, float height)
        {
            _width = width;
            _height = height;
            MouseRegion = new MouseRegion(() => Window!.Cursors.Hand); //与生产部件同模式
        }

        public MouseRegion MouseRegion { get; }

        protected override void OnLayout(Size maxSize) =>
            SetLayoutSize(Math.Min(maxSize.Width, _width), Math.Min(maxSize.Height, _height));
    }

    private sealed class RecordingClipboard : IPlatformClipboard
    {
        public string? Written { get; private set; }

        public ValueTask<string?> ReadText(UIWindow? owner) => new(Written);

        public ValueTask WriteText(UIWindow? owner, string text)
        {
            Written = text;
            return ValueTask.CompletedTask;
        }
    }

    private sealed class RecordingFileDialog : IPlatformFileDialog
    {
        public int OpenCalls { get; private set; }

        public Task<OpenFileResult[]> OpenFileAsync(OpenFileOptions options)
        {
            OpenCalls++;
            return Task.FromResult(new[] { new OpenFileResult { FileName = "a.txt" } });
        }

        public Task SaveFileAsync(SaveFileOptions options) => Task.CompletedTask;
    }

    private sealed class RecordingCursors : IPlatformCursors
    {
        private readonly Cursor _arrow = new TestCursor();
        private readonly Cursor _hand = new TestCursor();
        private readonly Cursor _ibeam = new TestCursor();
        private readonly Cursor _resizeLR = new TestCursor();
        private readonly Cursor _resizeUD = new TestCursor();

        public List<Cursor> Applied { get; } = [];

        public Cursor Arrow => _arrow;

        public Cursor Hand => _hand;

        public Cursor IBeam => _ibeam;

        public Cursor ResizeLR => _resizeLR;

        public Cursor ResizeUD => _resizeUD;

        public void SetCursor(Cursor cursor) => Applied.Add(cursor);
    }

    private sealed class TestCursor : Cursor
    {
    }
}
