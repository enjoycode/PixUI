using System;
using System.Threading.Tasks;

namespace PixUI;

public abstract class Dialog : Popup
{
    /// <summary>
    /// 对话框归属指定窗口的 Overlay；window 为 null（未挂载/无宿主窗口）时抛带说明异常。
    /// </summary>
    protected Dialog(UIWindow? window) : base(ResolveOverlay(window))
    {
        //注意不在这里构建WidgetTree,参照以下OnMounted时的说明
    }

    private static Overlay ResolveOverlay(UIWindow? window) =>
        window?.Overlay ?? throw new InvalidOperationException(
            "Dialog requires an explicit window anchor (unmounted or no host window)");

    private Card? _child;
    private Widget? _body;
    protected readonly State<string> Title = "";
    private TaskCompletionSource<DialogResult>? _closeDone;

    protected sealed override bool IsDialog => true;

    #region ====Build====

    private void TryBuildChild()
    {
        if (_child != null) return;

        _body = BuildBody();
        _child = new Card
        {
            Elevation = 20,
            Child = new Column
            {
                Children =
                {
                    new DialogTitle(this),
                    new Expanded(_body),
                    BuildFooter()
                }
            }
        };
        _child.Parent = this;
    }

    protected abstract Widget BuildBody();

    /// <summary>
    /// 构建对话框的Footer, 必须指定高度
    /// </summary>
    protected virtual Widget BuildFooter()
    {
        return new Container
        {
            Height = Button.DefaultHeight + 20 + 20,
            Padding = EdgeInsets.All(20),
            Child = new Row(VerticalAlignment.Middle, 20)
            {
                Children =
                {
                    new Expanded(),
                    new Button(nameof(DialogResult.Cancel)) { Width = 80, OnTap = _ => Close(DialogResult.Cancel) },
                    new Button(nameof(DialogResult.OK)) { Width = 80, OnTap = _ => Close(DialogResult.OK) }
                }
            }
        };
    }

    #endregion

    #region ====Show & Close====

    /// <summary>
    /// 显示不等待关闭
    /// </summary>
    public void Show()
    {
        base.Show(null, null, DialogTransitionBuilder);

        OnShowed();
    }

    /// <summary>
    /// 已显示后的操作，默认Focus第一个IFocusable组件
    /// </summary>
    protected virtual void OnShowed()
    {
        if (_body != null)
        {
            var focusable = FocusManager.FindFocusableForward(_body, null);
            if (focusable != null)
                FocusManager.Focus(focusable, Overlay.Owner);
        }
    }

    /// <summary>
    /// 显示并等待关闭
    /// </summary>
    public Task<DialogResult> ShowAsync()
    {
        Show();
        _closeDone = new TaskCompletionSource<DialogResult>();
        return _closeDone.Task;
    }

    /// <summary>
    /// 关闭前处理
    /// </summary>
    /// <returns>true=abort close</returns>
    protected virtual ValueTask<bool> OnClosing(DialogResult result) => new(false);

    public async void Close(DialogResult result)
    {
        if (await OnClosing(result)) return; //aborted
        Hide();
        _closeDone?.SetResult(result);
    }

    #endregion

    #region ====Widget Overrides====

    protected override void OnMounted()
    {
        //由于转换为Web后，继承自Dialog构造的初始化顺序问题, 所以在这里构建WidgetTree
        // class SomeDialog extends Dialog<string> {
        //      private State<string> _someState = "Hello";
        //      constructor(overlay: Overlay) {
        //          super(overlay); //如果在这里构建WidgetTree,则_someState为undefined
        //      }
        // }
        TryBuildChild();
        base.OnMounted();
    }

    public override void VisitChildren<TVisitor>(ref TVisitor visitor) => visitor.Visit(_child!);

    public override bool ContainsPoint(float x, float y) => true;

    protected internal override bool HitTest(float x, float y, HitTestResult result)
    {
        //always hit dialog
        result.Add(this);
        HitTestChild(_child!, x, y, result);
        return true;
    }

    protected override void OnLayout(Size maxSize)
    {
        TryBuildChild();
        _child!.PerformLayout(Width.Value ?? AvailableSize.Width, Height.Value ?? AvailableSize.Height);
        //不用设置_child位置,显示时设置自身位置，另外不能设置自身大小为无限，因为弹出动画需要
        SetLayoutSize(_child.W, _child.H);
    }

    #endregion

    private sealed class DialogTitle : SingleChildWidget, IMouseRegion
    {
        public DialogTitle(Dialog owner)
        {
            _owner = owner;
            MouseRegion = new MouseRegion(() => Window!.Cursors.Hand, false);
            MouseRegion.PointerMove += OnPointerMove;
            MouseRegion.PointerUp += OnPointerUp;

            Child = new Row()
            {
                Height = 40,
                Children =
                {
                    new Container { Width = Button.DefaultHeight }, //与关闭按钮同宽,使标题视觉居中
                    new Expanded
                    {
                        Child = new Center
                        {
                            Child = new Text(_owner.Title)
                            {
                                FontSize = 16,
                                FontWeight = FontWeight.SemiBold,
                            }
                        }
                    },
                    new Button(null, MaterialIcons.Close)
                    {
                        Fill = ButtonFill.Transparent,
                        OnTap = _ => _owner.Close(DialogResult.None),
                    },
                }
            };
        }

        private readonly Dialog _owner;
        private bool _isDragging;
        public MouseRegion MouseRegion { get; }

        private void OnPointerMove(PointerEvent e)
        {
            if (e.Buttons != PointerButtons.Left) return;

            _isDragging = true;
            var newX = _owner.LayoutLocation.X + e.DeltaX;
            var newY = _owner.LayoutLocation.Y + e.DeltaY;
            _owner.UpdatePosition(newX, newY);
        }

        private void OnPointerUp(PointerEvent e)
        {
            if (e.Buttons == PointerButtons.Left && _isDragging)
            {
                _isDragging = false;
                _owner.Window?.NewHitTestForPopup(); //暂简单强制重新HitTest
            }
        }

        public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
        {
            var rect = Rect.FromLTWH(0, 0, W, H);
            var paint = Paint.Shared(new Color(0xFFF5F7FA)); //浅色标题带,macOS风格
            canvas.DrawRect(rect, paint);

            base.OnPaint(canvas, area);
        }
    }
}

/// <summary>
/// Dialog 展示入口——UIWindow 接收者；widget 调用点经 Widget.Window（未挂载为 null）。
/// 窗口未挂载或为 null 时抛带说明异常（与 Dialog 构造契约一致）。
/// </summary>
public static class DialogExtensions
{
    #region ====UIWindow? 接收者（显式窗口）====

    /// <summary>
    /// 显示对话框不等待关闭
    /// </summary>
    public static Dialog ShowDialog(this UIWindow? window, string title, Func<Dialog, Widget> bodyBuilder,
        Func<Dialog, Widget>? footerBuilder = null, Size? size = null)
    {
        var dlg = new WrapDialog(window, title, bodyBuilder, footerBuilder, size);
        dlg.Show();
        return dlg;
    }

    /// <summary>
    /// 显示对话框并等待关闭
    /// </summary>
    public static Task<DialogResult> ShowDialogAsync(this UIWindow? window, string title,
        Func<Dialog, Widget> bodyBuilder, Func<Dialog, Widget>? footerBuilder = null, Size? size = null)
    {
        var dlg = new WrapDialog(window, title, bodyBuilder, footerBuilder, size);
        return dlg.ShowAsync();
    }

    /// <summary>
    /// 显示确认操作的对话框
    /// </summary>
    public static Task<DialogResult> ShowConfirmDialogAsync(this UIWindow? window, string title, string message,
        Size? size = null)
    {
        return window.ShowDialogAsync(title,
            _ => new Center()
            {
                Child = new Row()
                {
                    Children =
                    [
                        new Icon(MaterialIcons.Help) { Size = 25, Color = Colors.Red },
                        new Text(message) { TextColor = Colors.Red }
                    ]
                }
            },
            dlg => new Container
            {
                Height = Button.DefaultHeight + 20 + 20,
                Padding = EdgeInsets.All(20),
                Child = new Row(VerticalAlignment.Middle, 20)
                {
                    Children =
                    {
                        new Expanded(),
                        new Button(nameof(DialogResult.No)) { Width = 80, OnTap = _ => dlg.Close(DialogResult.No) },
                        new Button(nameof(DialogResult.Yes)) { Width = 80, OnTap = _ => dlg.Close(DialogResult.Yes) }
                    }
                }
            },
            size ?? new(280, 180)
        );
    }

    /// <summary>
    /// 显示简单文本输入框的对话框
    /// </summary>
    public static Task<DialogResult> ShowTextInputDialogAsync(this UIWindow? window, string title, string label,
        State<string> value, Size? size = null)
    {
        return window.ShowDialogAsync(title,
            _ => new Container()
            {
                Padding = EdgeInsets.Only(20, 20, 20, 0),
                Child = new Row()
                {
                    Children =
                    [
                        new Text(label),
                        new TextInput(value),
                    ]
                }
            },
            dlg => new Container
            {
                Height = Button.DefaultHeight + 20 + 20,
                Padding = EdgeInsets.All(20),
                Child = new Row(VerticalAlignment.Middle, 20)
                {
                    Children =
                    {
                        new Expanded(),
                        new Button(nameof(DialogResult.Cancel))
                            { Width = 80, OnTap = _ => dlg.Close(DialogResult.Cancel) },
                        new Button(nameof(DialogResult.OK)) { Width = 80, OnTap = _ => dlg.Close(DialogResult.OK) }
                    }
                }
            },
            size ?? new(280, 180)
        );
    }

    #endregion
}