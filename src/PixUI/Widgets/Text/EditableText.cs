namespace PixUI;

[BindableWidget]
public sealed partial class EditableText : TextBase, IMouseRegion, IFocusable, IScrollable
{
    public EditableText()
    {
        MouseRegion = new MouseRegion(() => Window!.Cursors.IBeam);
        MouseRegion.PointerDown += _OnPointerDown;
        MouseRegion.PointerMove += _OnPointerMove;

        FocusNode = new FocusNode(true);
        FocusNode.FocusChanged += _OnFocusChanged;
        FocusNode.TextInput += _OnTextInput;
        FocusNode.KeyDown += _OnKeyDown;

        _caret = new Caret(this, GetCaretBounds, GetCaretColor);
    }

    private readonly Caret _caret;
    private readonly ScrollController _scrollController = new(ScrollDirection.Horizontal);
    private int _caretPosition;
    private int _selectionStart;
    private int _selectionEnd;
    private bool _changeByTextInput;

    public readonly State<bool> Focused = false;

    private IParagraph? _hintParagraph;
    private string? _hintText;

    [BindableProperty(listener: "OnReadonlyChanged")]
    public partial BindableProperty<bool> Readonly { get; set; }

    internal bool IsReadonly => Readonly.Value;

    public MouseRegion MouseRegion { get; }
    public FocusNode FocusNode { get; }

    /// <summary>
    /// 字体行高
    /// </summary>
    private float FontHeight => FontSize.Value + 4;

    protected override bool ForceHeight => true;

    public bool IsObscure { get; set; }

    public string? HintText
    {
        get => _hintText;
        set
        {
            _hintText = value;
            _hintParagraph = null;
            Repaint();
        }
    }

    /// <summary>
    /// 验证输入的内容，返回false不接受输入
    /// </summary>
    public Func<string, bool>? PreviewInput { get; set; }

    /// <summary>
    /// 按下回车键或失去焦点时递交变更
    /// </summary>
    public Action<string>? CommitChanges { get; set; }

    #region ====Event Handlers====

    private void OnReadonlyChanged(State? _)
    {
        if (IsReadonly)
            Window?.StopTextInput();
        else
            Window?.StartTextInput();
    }

    private void _OnFocusChanged(FocusChangedEvent e)
    {
        Focused.Value = e.IsFocused;
        if (e.IsFocused)
        {
            if (!IsReadonly)
            {
                e.Window.StartTextInput();
                UpdateTextInputRect(e.Window);
            }

            _caret.Show();
        }
        else
        {
            if (!IsReadonly)
                e.Window.StopTextInput();
            _caret.Hide();
            ClearSelection();
            Commit();
        }
    }

    private void _OnTextInput(string text)
    {
        if (IsReadonly) return;

        var insertPos = _caretPosition;
        var oldText = Text.Value == null! ? string.Empty : Text.Value;
        if (_selectionStart != _selectionEnd)
        {
            oldText = oldText.Remove(_selectionStart, _selectionEnd - _selectionStart);
            insertPos = _selectionStart;
        }

        var newText = oldText.Insert(insertPos, text);
        if (PreviewInput != null && !PreviewInput(newText))
            return;

        _changeByTextInput = true;
        Text = newText;
        _changeByTextInput = false;
        _caretPosition = insertPos + text.Length;
        _selectionStart = _selectionEnd = _caretPosition;
        EnsureCaretVisible();
        UpdateTextInputRect();
    }

    protected override void OnTextChanged(State? state)
    {
        if (!_changeByTextInput)
            _caretPosition = Text.Value == null! ? 0 : Text.Value.Length;

        base.OnTextChanged(state);

        if (!_changeByTextInput)
        {
            EnsureCaretVisible(); //外部修改文本后光标移至末尾，确保其可见
            UpdateTextInputRect();
        }
    }

    private int GetCaretPosition(float x, float y)
    {
        var res = 0;
        if (CachedParagraph != null)
        {
            //指针事件坐标为视口坐标，加上滚动偏移转换为段落坐标
            var pos = CachedParagraph.GetGlyphPositionAtCoordinate(
                x + _scrollController.OffsetX, y + _scrollController.OffsetY);
            Log.Debug($"pos={pos.Position} affinity={pos.Affinity}");
            res = pos.Position;
        }

        return res;
    }

    private void ClearSelection()
    {
        if (_selectionStart != _selectionEnd)
        {
            _selectionStart = _selectionEnd = _caretPosition;
            Repaint();
        }
    }

    private void _OnPointerDown(PointerEvent e)
    {
        if (e.Buttons != PointerButtons.Left) return;

        var newPos = GetCaretPosition(e.X, e.Y);
        if (newPos != _caretPosition)
        {
            _caretPosition = newPos;
            ClearSelection();
            _caret.NotifyPositionChanged(); //需要通知刷新
            UpdateTextInputRect();
        }
    }

    private void _OnPointerMove(PointerEvent e)
    {
        if (e.Buttons != PointerButtons.Left) return;

        var oldStart = _selectionStart;
        var oldEnd = _selectionEnd;

        var pos = GetCaretPosition(e.X, e.Y);
        if (pos < _caretPosition)
        {
            _selectionStart = pos;
            _selectionEnd = _caretPosition;
        }
        else if (pos > _caretPosition)
        {
            _selectionStart = _caretPosition;
            _selectionEnd = pos;
        }
        else
            _selectionStart = _selectionEnd = _caretPosition;

        if (oldStart != _selectionStart || oldEnd != _selectionEnd)
            Repaint();

        //拖动选择时，指针超出可视区边界则自动滚动
        EnsurePointerVisible(e.X);
    }

    private void _OnKeyDown(KeyEvent keyEvent)
    {
        if (TryHandleClipboardShortcut(keyEvent))
        {
            keyEvent.StopPropagate();
            return;
        }

        switch (keyEvent.KeyCode)
        {
            case Keys.Back:
                DeleteBack();
                break;
            case Keys.Left:
                MoveLeft();
                break;
            case Keys.Right:
                MoveRight();
                break;
            case Keys.Return:
                Commit();
                break;
        }
    }

    private bool TryHandleClipboardShortcut(KeyEvent keyEvent)
    {
        var modifier = Window!.App.IsMacOS() ? Keys.Meta : Keys.Control;
        var expectedKeyData = modifier | keyEvent.KeyCode;
        if (keyEvent.KeyData != expectedKeyData) return false;

        switch (keyEvent.KeyCode)
        {
            case Keys.C:
                CopySelection();
                return true;
            case Keys.X:
                CutSelection();
                return true;
            case Keys.V:
                PasteFromClipboard();
                return true;
            default:
                return false;
        }
    }

    private void CopySelection()
    {
        if (_selectionStart == _selectionEnd) return;
        Window.ClipboardWriteText(GetSelectedText());
    }

    private void CutSelection()
    {
        if (IsReadonly || _selectionStart == _selectionEnd) return;

        CopySelection();
        _changeByTextInput = true;
        DeleteSelection();
        _changeByTextInput = false;
        _caret.NotifyPositionChanged();
        EnsureCaretVisible();
        UpdateTextInputRect();
    }

    private async void PasteFromClipboard()
    {
        if (IsReadonly) return;

        var win = Window; //await前捕获所属窗口（ReadText经win.App路由）
        var text = await win.ClipboardReadText();
        if (string.IsNullOrEmpty(text) || IsReadonly) return;

        var oldText = Text.Value ?? string.Empty;
        var insertPos = _selectionStart == _selectionEnd ? _caretPosition : _selectionStart;
        var removedLength = _selectionEnd == _selectionStart
            ? 0
            : _selectionEnd - _selectionStart;
        if (insertPos < 0 || insertPos > oldText.Length || removedLength < 0 ||
            insertPos + removedLength > oldText.Length)
            return;

        var newText = oldText.Remove(insertPos, removedLength).Insert(insertPos, text);
        if (PreviewInput != null && !PreviewInput(newText)) return;

        _changeByTextInput = true;
        Text = newText;
        _changeByTextInput = false;
        _caretPosition = insertPos + text.Length;
        _selectionStart = _selectionEnd = _caretPosition;
        _caret.NotifyPositionChanged();
        EnsureCaretVisible();
        UpdateTextInputRect();
    }

    private string GetSelectedText()
    {
        var text = Text.Value ?? string.Empty;
        var start = Math.Clamp(_selectionStart, 0, text.Length);
        var end = Math.Clamp(_selectionEnd, 0, text.Length);
        if (start > end) (start, end) = (end, start);
        return text.Substring(start, end - start);
    }

    private bool DeleteSelection()
    {
        if (_selectionStart == _selectionEnd) return false;

        Text = Text.Value.Remove(_selectionStart, _selectionEnd - _selectionStart);
        _caretPosition = _selectionEnd = _selectionStart;
        return true;
    }

    private void DeleteBack()
    {
        if (IsReadonly) return;

        _changeByTextInput = true;
        if (!DeleteSelection() && _caretPosition != 0)
        {
            Text = Text.Value.Remove(_caretPosition - 1, 1);
            _caretPosition--;
        }

        _changeByTextInput = false;
        EnsureCaretVisible();
        UpdateTextInputRect();
    }

    private void MoveLeft()
    {
        if (_caretPosition == 0) return;

        ClearSelection();
        _caretPosition--;
        _caret.NotifyPositionChanged();
        EnsureCaretVisible();
        UpdateTextInputRect();
    }

    private void MoveRight()
    {
        if (_caretPosition == Text.Value.Length)
            return;

        ClearSelection();
        _caretPosition++;
        _caret.NotifyPositionChanged();
        EnsureCaretVisible();
        UpdateTextInputRect();
    }

    private void Commit()
    {
        CommitChanges?.Invoke(Text.Value);
    }

    #endregion

    #region ====IWidgetWithCaret====

    private Rect GetCaretBounds()
    {
        const float caretWidth = 2;
        var caret = Rect.FromLTWH(GetCaretLeft(), 0, caretWidth, H);
        
        //手动限定到可视区域，避免滚动时绘制到输入框外部
        var viewport = Rect.FromLTWH(_scrollController.OffsetX, 0, W, H);
        return Rect.Intersect(caret, viewport);
    }

    private void UpdateTextInputRect(UIWindow? window = null)
    {
        if (!Focused.Value || IsReadonly) return;

        window ??= Window;
        if (window == null) return;

        const float caretWidth = 2;
        var caretLeft = GetCaretLeft() - _scrollController.OffsetX;
        var topLeft = LocalToWindow(caretLeft, 0);
        var bottomRight = LocalToWindow(caretLeft + caretWidth, H);
        var inputRect = Rect.FromLTWH(topLeft.X, topLeft.Y,
            bottomRight.X - topLeft.X, bottomRight.Y - topLeft.Y);
        window.SetTextInputRect(inputRect);
    }

    private static Color GetCaretColor() => Theme.CaretColor; //TODO:

    /// <summary>
    /// 获取光标左边缘的X坐标(段落坐标系)
    /// </summary>
    private float GetCaretLeft()
    {
        //TODO: cache result
        const float caretWidth = 2;
        const float halfCaretWidth = caretWidth / 2;

        TryBuildParagraph();

        var pos = new Point(0, 0);
        if (_caretPosition != 0)
        {
            if (_caretPosition == Text.Value.Length)
            {
                var textbox = CachedParagraph!.GetRectForPosition(_caretPosition - 1,
                    BoxHeightStyle.Tight, BoxWidthStyle.Tight);
                pos.Offset(textbox.Rect.Left + textbox.Rect.Width, 0);
            }
            else
            {
                var textbox = CachedParagraph!.GetRectForPosition(_caretPosition,
                    BoxHeightStyle.Tight, BoxWidthStyle.Tight);
                pos.Offset(textbox.Rect.Left, 0);
            }
        }

        return pos.X - halfCaretWidth;
    }

    #endregion

    #region ====IScrollable====

    float IScrollable.ScrollOffsetX => _scrollController.OffsetX;
    float IScrollable.ScrollOffsetY => _scrollController.OffsetY;
    ScrollDirection IScrollable.ScrollDirection => ScrollDirection.Horizontal;
    ScrollBarVisibility IScrollable.ShowScrollBar => ScrollBarVisibility.Never;

    Offset IScrollable.OnScroll(float dx, float dy)
    {
        var offset = _scrollController.OnScroll(dx, dy, MaxScrollOffsetX, 0);
        if (!offset.IsEmpty)
        {
            Repaint();
            UpdateTextInputRect();
        }
        return offset;
    }

    /// <summary>
    /// 最大水平滚动偏移量
    /// </summary>
    private float MaxScrollOffsetX => Math.Max(0, (CachedParagraph?.MaxIntrinsicWidth ?? 0) - W);

    /// <summary>
    /// 确保光标位于可视区域内，超出边界时自动滚动
    /// </summary>
    private void EnsureCaretVisible()
    {
        if (W <= 0) return;

        const float caretWidth = 2;
        var caretLeft = GetCaretLeft();
        var caretRight = caretLeft + caretWidth;
        var viewLeft = _scrollController.OffsetX;
        var viewRight = viewLeft + W;

        var delta = 0f;
        if (caretLeft < viewLeft)
            delta = caretLeft - viewLeft;
        else if (caretRight > viewRight)
            delta = caretRight - viewRight;

        //delta为0时仅将滚动偏移限定在有效范围内
        ((IScrollable)this).OnScroll(delta, 0);
    }

    /// <summary>
    /// 拖动选择文本时，若指针超出可视区边界则自动滚动
    /// </summary>
    private void EnsurePointerVisible(float pointerX)
    {
        if (W <= 0) return;

        var delta = 0f;
        if (pointerX < 0)
            delta = pointerX;
        else if (pointerX > W)
            delta = pointerX - W;

        if (delta == 0) return;
        ((IScrollable)this).OnScroll(delta, 0);
    }

    #endregion

    #region ====Overrides====

    private void TryBuildParagraph()
    {
        if (CachedParagraph != null) return;
        if (string.IsNullOrEmpty(Text.Value) || Text.Value.Length == 0) return;

        var text = IsObscure ? new string('●', Text.Value.Length) : Text.Value;
        BuildParagraph(text, float.PositiveInfinity);
    }

    protected override void OnLayout(Size maxSize)
    {
        TryBuildParagraph();
        SetLayoutSize(maxSize.Width, Math.Min(maxSize.Height, FontHeight));

        //布局尺寸变化后，将滚动偏移限定在有效范围内
        _scrollController.Clamp(MaxScrollOffsetX, 0);
        UpdateTextInputRect();
    }

    public override void OnPaint(ICanvas canvas, IDirtyArea? area = null)
    {
        const float offsetY = 2;
        if (string.IsNullOrEmpty(Text.Value) || Text.Value.Length == 0)
        {
            if (string.IsNullOrEmpty(HintText)) return;

            _hintParagraph ??= BuildParagraphInternal(HintText, float.PositiveInfinity, Colors.Gray);

            canvas.DrawParagraph(_hintParagraph, 0, offsetY);
        }
        else
        {
            TryBuildParagraph();
            if (CachedParagraph == null) return;

            canvas.DrawParagraph(CachedParagraph, 0, offsetY);
            DrawSelection(canvas);
        }
    }

    private void DrawSelection(ICanvas canvas)
    {
        if (_selectionStart == _selectionEnd) return;

        var s = CachedParagraph!.GetRectForPosition(_selectionStart, BoxHeightStyle.Tight, BoxWidthStyle.Tight);
        var e = CachedParagraph!.GetRectForPosition(_selectionEnd - 1, BoxHeightStyle.Tight, BoxWidthStyle.Tight);
        var rect = new Rect(s.Rect.Left, 0, e.Rect.Right, H);
        var paint = Paint.Shared(0xFFB3D7FF);
        paint.BlendMode = BlendMode.Difference;
        //paint.IsAntialias = true;
        canvas.DrawRect(rect, paint);
    }

    protected internal override void BeforePaint(ICanvas canvas, bool onlyTransform = false,
        IDirtyArea? dirtyArea = null)
    {
        if (!onlyTransform)
        {
            canvas.Save();
            canvas.Translate(X, Y);
            canvas.ClipRect(Rect.FromLTWH(0, 0, W, H), ClipOp.Intersect, false);
            dirtyArea?.ApplyClip(canvas);
            canvas.Translate(-_scrollController.OffsetX, -_scrollController.OffsetY);
        }
        else
        {
            //光标等Overlay装饰器跟随滚动
            canvas.Translate(X - _scrollController.OffsetX, Y - _scrollController.OffsetY);
        }
    }

    protected internal override void AfterPaint(ICanvas canvas) => canvas.Restore();

    #endregion
}
