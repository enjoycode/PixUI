using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace PixUI.Platform.Win;

public sealed class WinWindow : NativeWindow
{
    private const long ImeShowCompositionWindow = 0x80000000L;

    public WinWindow(Widget child) : base(child) { }
    internal IntPtr HWND { get; private set; }
    private float _scaleFactor = 1;
    public override float ScaleFactor => _scaleFactor;
    private bool _imeCaretCreated;
    private int _textInputRectVersion;
    private Rect _textInputRect;
    private bool _isImeComposing;
    private int _imeCharsToIgnore;
    private static bool _hasRegisterWinCls = false;
    private static readonly WndProcFunc _wndProc = new WndProcFunc(WndProc);

    /// <summary>
    /// HWND→窗口路由表（WndProc 按句柄直达所属窗口，不依赖全局活动窗口引用）；
    /// Win 窗口永不销毁（WM_CLOSE 直接退出进程），无需注销；创建与消息泵均在 UI 线程，无需加锁
    /// </summary>
    private static readonly Dictionary<IntPtr, WinWindow> WindowsByHWND = new();
    internal static Action OnInvalidateRequest = null!;

    private char _highSurrogate; //cache for WM_CHAR

    private void InitWindow()
    {
        var x = 50;
        var y = 50;
        var width = (int)(950 * _scaleFactor);
        var height = (int)(705 * _scaleFactor);

        var className = RegisterWindowClass();
        HWND = WinApi.Win32CreateWindow(WindowExStyles.WS_EX_APPWINDOW, className, "Demo",
            WindowStyles.WS_OVERLAPPEDWINDOW,
            x, y, width, height, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        if (HWND == IntPtr.Zero)
            throw new Exception("Can't create native window");

        WindowsByHWND[HWND] = this; // 创建期消息(CreateWindowEx同步派发)经表未命中直落 DefWindowProc，与旧行为一致
    }

    public override bool Attach(BackendType backendType)
    {
        var systemDpi = WinApi.Win32GetDpiForSystem();
        _scaleFactor = systemDpi / 96f;

        InitWindow();

        //WindowContext = new WinRasterWindowContext(this, new DisplayParams());
        WindowContext = new WinD3D12WindowContext(this, new DisplayParams());
        OnBackendCreated();

        return true;
    }

    protected override void Show()
    {
        WinApi.Win32ShowWindow(HWND, WindowPlacementFlags.SW_SHOWNORMAL);
        //WinApi.Win32UpdateWindow(HWND);
    }

    public override void SetTextInputRect(Rect rect)
    {
        _textInputRect = rect;
        var version = ++_textInputRectVersion;
        App.BeginInvoke(() =>
        {
            if (version == _textInputRectVersion)
                ApplyTextInputRect(rect);
        });
    }

    private void ApplyTextInputRect(Rect rect)
    {
        if (!_imeCaretCreated)
            _imeCaretCreated = WinApi.Win32CreateCaret(HWND, IntPtr.Zero, 2, 2);

        var hIMC = WinApi.Win32ImmGetContext(HWND);
        if (hIMC == IntPtr.Zero) return;
        try
        {
            var left = (int)(rect.Left * ScaleFactor);
            var top = (int)(rect.Top * ScaleFactor);
            var right = (int)(rect.Right * ScaleFactor);
            var bottom = (int)(rect.Bottom * ScaleFactor);

            if (_imeCaretCreated)
                WinApi.Win32SetCaretPos(right, bottom);

            var candidateForm = new CANDIDATEFORM
            {
                dwIndex = 0,
                dwStyle = (uint)ImeFormStyles.CFS_EXCLUDE,
                ptCurrentPos = new POINT { x = left, y = top },
                rcArea = new RECT { left = left, top = top, right = right, bottom = bottom + 1 }
            };
            WinApi.Win32ImmSetCandidateWindow(hIMC, ref candidateForm);
        }
        finally
        {
            WinApi.Win32ImmReleaseContext(HWND, hIMC);
        }
    }

    public override void StopTextInput()
    {
        _textInputRectVersion++;
        _isImeComposing = false;
        _imeCharsToIgnore = 0;
        if (_imeCaretCreated)
        {
            WinApi.Win32DestroyCaret();
            _imeCaretCreated = false;
        }

        base.StopTextInput();
    }

    private static string RegisterWindowClass()
    {
        var className = $"PixUIApp";
        if (_hasRegisterWinCls) return className;
        _hasRegisterWinCls = true;

        var wndClass = new WNDCLASS();
        wndClass.style = 1 | 2 | 0x00000008 | 0x00000020; //CS_HREDRAW | CS_VREDRAW | CS_DBLCLKS | CS_OWNDC;
        wndClass.lpfnWndProc = _wndProc;
        wndClass.cbClsExtra = 0;
        wndClass.cbWndExtra = 0;
        wndClass.hbrBackground = (IntPtr)(GetSysColorIndex.COLOR_WINDOW + 1);
        wndClass.hCursor = WinApi.Win32LoadCursor(IntPtr.Zero, LoadCursorType.IDC_ARROW);
        wndClass.hIcon = IntPtr.Zero;
        wndClass.hInstance = IntPtr.Zero;
        wndClass.lpszClassName = className;
        wndClass.lpszMenuName = "";

        var result = WinApi.Win32RegisterClass(ref wndClass);
        if (!result)
            throw new Exception("Can't register window class");

        return className;
    }

    private static IntPtr WndProc(IntPtr hWnd, Msg msg, IntPtr wParam, IntPtr lParam)
    {
        var eventHandled = IntPtr.Zero;
        var ps = new PAINTSTRUCT();

        //HWND 路由表查找（未注册窗口——他窗或创建期——直落 DefWindowProc）
        if (!WindowsByHWND.TryGetValue(hWnd, out var win))
            return WinApi.Win32DefWindowProc(hWnd, msg, wParam, lParam);

        switch (msg)
        {
            case Msg.WM_CLOSE:
                WinApi.Win32PostQuitMessage(0);
                return eventHandled;
            case Msg.WM_WINDOWPOSCHANGED:
            {
                WinApi.Win32GetClientRect(win.HWND, out var rect);
                var newWidth = rect.right - rect.left;
                var newHeight = rect.bottom - rect.top;
                if (win.WindowContext!.Width != newWidth || win.WindowContext.Height != newHeight)
                    win.OnResize(newWidth, newHeight);
                return WinApi.Win32DefWindowProc(hWnd, msg, wParam, lParam);
            }
            case Msg.WM_MOUSEMOVE:
            {
                var xPos = (lParam.ToInt32() & 0xFFFF) / win.ScaleFactor;
                var yPos = (lParam.ToInt32() >> 16) / win.ScaleFactor;
                var buttons = GetButtonsFromWParam(wParam.ToInt64());
                //Console.WriteLine($"MouseMove: pos=[{xPos}, {yPos}] btn={buttons}");
                win.OnPointerMove(PointerEvent.UseDefault(buttons, xPos, yPos, xPos - win.LastMouseX,
                    yPos - win.LastMouseY));
                return eventHandled;
            }
            case Msg.WM_NCMOUSEMOVE:
            {
                win.OnPointerMoveOutWindow();
                return eventHandled;
            }
            case Msg.WM_MOUSEWHEEL:
            {
                var xPos = (lParam.ToInt32() & 0xFFFF) / win.ScaleFactor;
                var yPos = (lParam.ToInt32() >> 16) / win.ScaleFactor;
                var delta = (short)(wParam.ToInt64() >> 16);
                //Console.WriteLine($"MouseWheel: {delta}");
                var isShiftPressed = (WinApi.Win32GetKeyState(VirtualKeys.VK_SHIFT) & 0x8000) != 0;
                win.OnScroll(ScrollEvent.Make(xPos, yPos, isShiftPressed ? -delta : 0, isShiftPressed ? 0 : -delta));
                return eventHandled;
            }
            case Msg.WM_MOUSEHWHEEL:
            {
                var xPos = (lParam.ToInt32() & 0xFFFF) / win.ScaleFactor;
                var yPos = (lParam.ToInt32() >> 16) / win.ScaleFactor;
                var delta = (short)(wParam.ToInt64() >> 16);
                win.OnScroll(ScrollEvent.Make(xPos, yPos, delta, 0));
                return eventHandled;
            }
            case Msg.WM_LBUTTONDOWN:
            case Msg.WM_RBUTTONDOWN:
            case Msg.WM_RBUTTONDBLCLK:
            {
                var xPos = (lParam.ToInt32() & 0xFFFF) / win.ScaleFactor;
                var yPos = (lParam.ToInt32() >> 16) / win.ScaleFactor;
                win.OnPointerDown(PointerEvent.UseDefault(GetButtonsFromWParam(wParam.ToInt64()), xPos, yPos, 0, 0));
                return eventHandled;
            }
            case Msg.WM_LBUTTONDBLCLK:
            {
                var xPos = (lParam.ToInt32() & 0xFFFF) / win.ScaleFactor;
                var yPos = (lParam.ToInt32() >> 16) / win.ScaleFactor;
                win.OnPointerDown(PointerEvent.UseDefault(GetButtonsFromWParam(wParam.ToInt64()), xPos, yPos, 0, 0, 2));
                return eventHandled;
            }
            case Msg.WM_LBUTTONUP:
            case Msg.WM_RBUTTONUP:
            {
                var xPos = (lParam.ToInt32() & 0xFFFF) / win.ScaleFactor;
                var yPos = (lParam.ToInt32() >> 16) / win.ScaleFactor;
                var buttons = msg == Msg.WM_LBUTTONUP ? PointerButtons.Left : PointerButtons.Right;
                win.OnPointerUp(PointerEvent.UseDefault(buttons, xPos, yPos, 0, 0));
                //win.OnPointerUp(PointerEvent.UseDefault(GetButtonsFromWParam(wParam.ToInt64()), xPos, yPos, 0, 0));
                return eventHandled;
            }
            case Msg.WM_SETCURSOR:
                if (WinCursors.Current == null || (lParam.ToInt32() & 0xFFFF) != 1 /*HTCLIENT*/)
                    return WinApi.Win32DefWindowProc(hWnd, msg, wParam, lParam);
                WinApi.Win32SetCursor(((WinCursor)WinCursors.Current).Handle);
                return (IntPtr)1;
            case Msg.WM_IME_SETCONTEXT:
                WinApi.Win32DefWindowProc(hWnd, msg, wParam,
                    new IntPtr(lParam.ToInt64() & ~ImeShowCompositionWindow));
                return eventHandled;
            case Msg.WM_IME_STARTCOMPOSITION:
                win._isImeComposing = true;
                win.ApplyTextInputRect(win._textInputRect);
                return eventHandled;
            case Msg.WM_IME_ENDCOMPOSITION:
                win._isImeComposing = false;
                return eventHandled;
            case Msg.WM_IME_COMPOSITION:
            {
                if (((ImeCompositionFlags)unchecked((uint)lParam.ToInt64()) &
                     ImeCompositionFlags.GCS_RESULTSTR) != 0)
                {
                    var result = win.GetImeResultString();
                    if (!string.IsNullOrEmpty(result))
                    {
                        win._imeCharsToIgnore = result.Length;
                        win.OnTextInput(result);
                    }
                }

                var resultCode = WinApi.Win32DefWindowProc(hWnd, msg, wParam, lParam);
                win.ApplyTextInputRect(win._textInputRect);
                return resultCode;
            }
            case Msg.WM_IME_CHAR:
                return eventHandled;
            case Msg.WM_KEYDOWN:
            case Msg.WM_SYSKEYDOWN:
            {
                if (win._imeCharsToIgnore > 0)
                    win._imeCharsToIgnore = 0;
                var keys = (Keys)wParam.ToInt32();
                win.OnKeyDown(KeyEvent.UseDefault(keys | GetModifierKeys()));
                return eventHandled;
            }
            case Msg.WM_KEYUP:
            case Msg.WM_SYSKEYUP:
            {
                var keys = (Keys)wParam.ToInt32();
                win.OnKeyUp(KeyEvent.UseDefault(keys | GetModifierKeys()));
                return eventHandled;
            }
            case Msg.WM_CHAR:
            {
                if (win._isImeComposing)
                    return eventHandled;
                if (win._imeCharsToIgnore > 0)
                {
                    win._imeCharsToIgnore--;
                    return eventHandled;
                }

                var ch = (char)wParam.ToInt32();
                //Don't post text events for unprintable characters
                if (ch < ' ' || ch == 127)
                    return eventHandled;

                if (IsHighSurrogate(ch))
                {
                    win._highSurrogate = ch;
                }
                else if (IsHighSurrogate(win._highSurrogate) && IsLowSurrogate(ch))
                {
                    var text = string.Create<object?>(2, null, (span, arg) =>
                    {
                        span[0] = win._highSurrogate;
                        span[1] = ch;
                    });
                    win._highSurrogate = (char)0;
                }
                else
                {
                    win.OnTextInput(ch.ToString());
                }

                return eventHandled;
            }
            case Msg.WM_PAINT:
                //Console.WriteLine($"Got WM_PAINT {DateTime.Now}");
                WinApi.Win32BeginPaint(win.HWND, ref ps);
                OnInvalidateRequest();
                WinApi.Win32EndPaint(win.HWND, ref ps);
                return eventHandled;
            default:
                return WinApi.Win32DefWindowProc(hWnd, msg, wParam, lParam);
        }
    }

    private static PointerButtons GetButtonsFromWParam(long param)
    {
        PointerButtons buttons = PointerButtons.None;

        if ((param & 0x0001) != 0)
            buttons |= PointerButtons.Left;
        if ((param & 0x0010) != 0)
            buttons |= PointerButtons.Middle;
        if ((param & 0x0002) != 0)
            buttons |= PointerButtons.Right;

        return buttons;
    }

    private static Keys GetModifierKeys()
    {
        Keys key_state = Keys.None;
        if ((WinApi.Win32GetKeyState(VirtualKeys.VK_SHIFT) & 0x8000) != 0)
            key_state |= Keys.Shift;
        if ((WinApi.Win32GetKeyState(VirtualKeys.VK_CONTROL) & 0x8000) != 0)
            key_state |= Keys.Control;
        if ((WinApi.Win32GetKeyState(VirtualKeys.VK_MENU) & 0x8000) != 0)
            key_state |= Keys.Alt;
        return key_state;
    }

    private static bool IsHighSurrogate(char ch) => (ch >= 0xd800) && (ch <= 0xdbff);

    private static bool IsLowSurrogate(char ch) => (ch >= 0xdc00) && (ch <= 0xdfff);

    private string? GetImeResultString()
    {
        var hIMC = WinApi.Win32ImmGetContext(HWND);
        if (hIMC == IntPtr.Zero) return null;

        try
        {
            var byteCount = WinApi.Win32ImmGetCompositionString(hIMC, ImeCompositionFlags.GCS_RESULTSTR,
                IntPtr.Zero, 0);
            if (byteCount <= 0) return null;

            var buffer = Marshal.AllocHGlobal(byteCount);
            try
            {
                var copied = WinApi.Win32ImmGetCompositionString(hIMC, ImeCompositionFlags.GCS_RESULTSTR,
                    buffer, (uint)byteCount);
                if (copied <= 0) return null;
                return Marshal.PtrToStringUni(buffer, copied / sizeof(char));
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
        finally
        {
            WinApi.Win32ImmReleaseContext(HWND, hIMC);
        }
    }
}