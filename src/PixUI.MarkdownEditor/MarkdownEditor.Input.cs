namespace PixUI.Markdown;

/// <summary>
/// 输入事件分发：鼠标（指针/悬停/焦点）与键盘（编辑键/剪贴板/撤销重做）路由
/// </summary>
public sealed partial class MarkdownEditor
{
    private CodeLanguageMenu? _codeLanguageMenu;

    internal bool IsCodeLanguageMenuOpen => _codeLanguageMenu != null;

    internal CodeLanguageMenu? ActiveCodeLanguageMenu => _codeLanguageMenu;

    private void OnPointerDown(PointerEvent e)
    {
        if (e.Buttons.HasFlag(PointerButtons.Right))
        {
            OnRightPointerDown(e);
            return;
        }

        if (e.Buttons != PointerButtons.Left) return;
        _lastPointerX = e.X;
        _lastPointerY = e.Y;

        var hit = HitTestBlock(e.X, e.Y);
        UpdateHoverCursor(hit);
        if (hit is not { } hitResult)
        {
            _insertAnchorBlock = _blocks.LastOrDefault()?.Block;
            DeactivateActiveCodeBlock();
            SelectionManager.SetActiveParagraph(null);
            return;
        }

        // 命中元素可能是嵌套子元素（如引用内列表），插入锚点取顶层属主
        _insertAnchorBlock = hitResult.Owner.Block;
        if (hitResult.Block is MarkdownCodeBlockElement codeBlock &&
            hitResult.Target is MarkdownCodeBlockAction action)
        {
            switch (action)
            {
                case MarkdownCodeBlockAction.Copy:
                    CopyCodeBlock(codeBlock.CodeSource);
                    break;
                case MarkdownCodeBlockAction.TogglePreview:
                    codeBlock.TogglePreview();
                    DeactivateActiveCodeBlock();
                    Relayout();
                    Repaint();
                    break;
                case MarkdownCodeBlockAction.SelectLanguage:
                    if (!Readonly) ShowCodeLanguageMenu(codeBlock);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(action), action, null);
            }

            return;
        }

        if (hitResult.Target is MarkdownTaskCheckboxTarget checkbox)
        {
            if (Readonly) return;

            RunTrackedEdit(() =>
            {
                checkbox.Paragraph.ToggleTaskChecked();
                return true;
            }, [hitResult.Owner.Block]);
            Repaint();
            return;
        }

        if (hitResult.Block is MarkdownCodeBlockElement targetCodeBlock &&
            targetCodeBlock.IsEditorArea(hitResult.Y) &&
            targetCodeBlock.TryBeginEdit(hitResult.X, hitResult.Y))
        {
            if (!ReferenceEquals(_activeCodeBlock, targetCodeBlock))
            {
                DeactivateActiveCodeBlock();
                _activeCodeBlock = targetCodeBlock;
                SelectionManager.SetActiveParagraph(null);
            }

            _codeSelectionDragging = true;
            RepaintSelectionOverlay();
            return;
        }

        DeactivateActiveCodeBlock();
        var paragraph = hitResult.Block as MarkdownParagraphElement ??
                        hitResult.Target as MarkdownParagraphElement;
        if (paragraph != null)
        {
            SelectionManager.BeginSelection(paragraph, hitResult.X, hitResult.Y);
        }
        else
        {
            SelectionManager.BeginBlockSelection(hitResult.Block, e.Y + ScrollOffsetY);
        }
    }

    private void OnPointerMove(PointerEvent e)
    {
        _lastPointerX = e.X;
        _lastPointerY = e.Y;

        if (e.Buttons == PointerButtons.None)
        {
            UpdateHoverCursor(HitTestBlock(e.X, e.Y));
            return;
        }

        if (e.Buttons != PointerButtons.Left) return;
        var hit = HitTestBlock(e.X, e.Y);
        if (_codeSelectionDragging && _activeCodeBlock is { } draggingBlock &&
            draggingBlock.TryUpdateEditSelection(e.X, e.Y + ScrollOffsetY - draggingBlock.Top))
        {
            RepaintSelectionOverlay();
            return;
        }

        if (hit is not { } hitResult) return;
        if (hitResult.Target is MarkdownTaskCheckboxTarget) return;

        if (hitResult.Block is MarkdownCodeBlockElement codeBlock &&
            codeBlock.IsEditorArea(hitResult.Y) &&
            SelectionManager.IsSelectingFromBlock(codeBlock))
            return;

        var paragraph = hitResult.Block as MarkdownParagraphElement ??
                        hitResult.Target as MarkdownParagraphElement;
        if (paragraph != null)
            SelectionManager.UpdateSelectionOnParagraph(paragraph, hitResult.X, hitResult.Y);
        else
            SelectionManager.UpdateSelectionOnBlock(hitResult.Block, e.Y + ScrollOffsetY);
    }

    private void OnPointerUp(PointerEvent e)
    {
        _codeSelectionDragging = false;
        SelectionManager.EndSelection();
    }

    private Cursor GetHoverCursor() => _hoverCursor ?? Window!.Cursors.IBeam;

    private void UpdateHoverCursor(MarkdownHitTestResult? hit)
    {
        var cursors = Window!.Cursors; //命中路径必已挂载
        var cursor = hit?.HoverCursor(cursors) ?? cursors.IBeam;
        if (ReferenceEquals(_hoverCursor, cursor)) return;
        _hoverCursor = cursor;
        cursors.SetCursor(cursor);
    }

    private void OnHoverChanged(bool hover)
    {
        if (hover)
        {
            if (MaxScrollOffsetY > 0)
                _scrollBars.Show();
        }
        else
        {
            // 指针已离开编辑器内容区：清空滚轮锚点，避免拖动 Overlay 滚动条时被代码块内部滚动截胡
            _lastPointerX = float.NaN;
            _lastPointerY = float.NaN;
            _scrollBars.Hide(false);
            _hoverCursor = null;
        }
    }

    private void OnFocusChanged(FocusChangedEvent e)
    {
        if (e.IsFocused)
        {
            if (_activeCodeBlock == null &&
                SelectionManager.ActiveParagraph == null &&
                !SelectionManager.IsSelecting &&
                !SelectionManager.HasSelection)
                SelectionManager.SetActiveParagraph(GetAllEditableParagraphs().FirstOrDefault());
            if (!Readonly)
                e.Window.StartTextInput();
        }
        else
        {
            e.Window.StopTextInput();
        }

        SelectionManager.SetFocused(e.IsFocused);
    }

    private void OnTextInput(string text)
    {
        if (Readonly) return;

        if (_activeCodeBlock is { } codeBlock && codeBlock.HandleEditTextInput(text))
            return;

        if (!RunTrackedEdit(() => SelectionManager.InsertText(text))) return;
        InvalidateTextAndOverlay();
    }

    private void OnKeyDown(KeyEvent e)
    {
        if (_activeCodeBlock is { } codeBlock)
        {
            if (e.KeyCode == Keys.Escape)
            {
                DeactivateActiveCodeBlock();
                RepaintSelectionOverlay();
                e.StopPropagate();
                return;
            }

            var result = codeBlock.HandleEditKeyDown(e);
            if (result != MarkdownCodeKeyResult.NotHandled)
            {
                if (result == MarkdownCodeKeyResult.Caret)
                    RepaintSelectionOverlay();
                e.StopPropagate();
                return;
            }
        }

        if (TryHandleClipboardKeys(e))
        {
            e.StopPropagate();
            return;
        }

        if (TryHandleUndoRedo(e))
        {
            e.StopPropagate();
            return;
        }

        if (SelectionManager.ActiveParagraph == null && !SelectionManager.HasSelection) return;

        switch (e.KeyCode)
        {
            case Keys.Back:
                if (!RunTrackedEdit(() => SelectionManager.DeleteBackward())) return;
                InvalidateTextAndOverlay();
                break;
            case Keys.Delete:
                if (!RunTrackedEdit(() => SelectionManager.DeleteForward())) return;
                InvalidateTextAndOverlay();
                break;
            case Keys.Left:
                if (!SelectionManager.MoveCaret(-1)) return;
                RepaintSelectionOverlay();
                break;
            case Keys.Right:
                if (!SelectionManager.MoveCaret(1)) return;
                RepaintSelectionOverlay();
                break;
            case Keys.Up:
                if (!SelectionManager.MoveCaretVertical(-1)) return;
                RepaintSelectionOverlay();
                break;
            case Keys.Down:
                if (!SelectionManager.MoveCaretVertical(1)) return;
                RepaintSelectionOverlay();
                break;
            case Keys.Home:
                if (!(e.Control || e.KeyData.HasFlag(Keys.Meta)
                        ? SelectionManager.MoveCaretToCellEdge(false)
                        : SelectionManager.MoveCaretToLineEdge(false))) return;
                RepaintSelectionOverlay();
                break;
            case Keys.End:
                if (!(e.Control || e.KeyData.HasFlag(Keys.Meta)
                        ? SelectionManager.MoveCaretToCellEdge(true)
                        : SelectionManager.MoveCaretToLineEdge(true))) return;
                RepaintSelectionOverlay();
                break;
            case Keys.Return:
                if (!(e.KeyData.HasFlag(Keys.Shift)
                        ? RunTrackedEdit(() => InsertParagraphInContainerAtCaret() || InsertParagraphAfterCaret())
                        : RunTrackedEdit(() => InsertParagraphAfterCaret())))
                    return;
                InvalidateTextAndOverlay();
                break;
            default:
                return;
        }

        e.StopPropagate();
    }

    private bool TryHandleUndoRedo(KeyEvent e)
    {
        if (Readonly) return false;

        var modifyKey = Window!.App.IsMacOS() ? Keys.Meta : Keys.Control;
        if ((e.KeyData & modifyKey) == 0) return false;

        switch (e.KeyCode)
        {
            case Keys.Z when e.Shift:
                if (!_undoStack.CanRedo) return false;
                _undoStack.Redo(op => ApplyMarkdownEdit(op, toBefore: false));
                return true;
            case Keys.Z:
                if (!_undoStack.CanUndo) return false;
                _undoStack.Undo(op => ApplyMarkdownEdit(op, toBefore: true));
                return true;
            case Keys.Y:
                if (!_undoStack.CanRedo) return false;
                _undoStack.Redo(op => ApplyMarkdownEdit(op, toBefore: false));
                return true;
            default:
                return false;
        }
    }

    private bool TryHandleClipboardKeys(KeyEvent e)
    {
        var modifyKey = Window!.App.IsMacOS() ? Keys.Meta : Keys.Control;
        if ((e.KeyData & modifyKey) == 0) return false;
        if ((e.KeyData & (Keys.Shift | Keys.Alt)) != 0) return false;

        switch (e.KeyCode)
        {
            case Keys.C:
                if (!SelectionManager.HasSelection) return false;
                CopySelection();
                return true;
            case Keys.X:
                if (Readonly || !SelectionManager.HasSelection) return false;
                CutSelection();
                return true;
            case Keys.V:
                if (Readonly) return false;
                PasteFromClipboard();
                return true;
            default:
                return false;
        }
    }

    private void ShowCodeLanguageMenu(MarkdownCodeBlockElement codeBlock)
    {
        CloseCodeLanguageMenu();
        var overlay = Window?.Overlay;
        if (overlay == null) return;

        var labelRect = codeBlock.LanguageButtonRect;
        var origin = LocalToWindow(0, 0);
        _codeLanguageMenu = new CodeLanguageMenu(
            overlay,
            codeBlock.DisplayLanguage,
            FocusNode,
            language =>
            {
                codeBlock.SetLanguage(language);
                InvalidateTextAndOverlay();
            },
            CloseCodeLanguageMenu);
        _codeLanguageMenu.ShowAt(Rect.FromLTWH(
            origin.X + labelRect.Left,
            origin.Y + codeBlock.Top - ScrollOffsetY + labelRect.Top,
            labelRect.Width,
            labelRect.Height));
    }

    private void CloseCodeLanguageMenu()
    {
        if (_codeLanguageMenu == null) return;
        var menu = _codeLanguageMenu;
        _codeLanguageMenu = null;
        menu.Hide();
        menu.Dispose();
    }
}