namespace PixUI;

/// <summary>
/// Manages the single active tooltip for a window.
/// </summary>
public sealed class ToolTipService : IDisposable
{
    private static readonly Point PointerOffset = new(12, 18);

    internal ToolTipService(UIWindow window)
    {
        _window = window;
    }

    private readonly UIWindow _window;
    private readonly HashSet<MouseRegion> _registeredMouseRegions = new();
    private readonly Dictionary<Widget, Action> _ownerUnmountHandlers = new();
    private Timer? _showTimer;
    private Timer? _closeTimer;
    private CandidateState? _pending;
    private CandidateState? _active;
    private ToolTipOverlayEntry? _entry;
    private Point _lastPointerPosition = new(-1, -1);
    private Point _pendingPointerPosition = new(-1, -1);
    private TimeSpan _showDelay = TimeSpan.FromMilliseconds(500);
    private TimeSpan _closeDelay = TimeSpan.FromMilliseconds(350);
    private long _showGeneration;
    private long _closeGeneration;
    private bool _disposed;

    /// <summary>
    /// Default time the pointer must remain over a candidate before its tooltip opens.
    /// </summary>
    public TimeSpan ShowDelay
    {
        get => _showDelay;
        set
        {
            if (value < TimeSpan.Zero)
                throw new ArgumentOutOfRangeException(nameof(value));
            _showDelay = value;
        }
    }

    /// <summary>
    /// Grace period for moving from a candidate to its tooltip.
    /// </summary>
    public TimeSpan CloseDelay
    {
        get => _closeDelay;
        set
        {
            if (value < TimeSpan.Zero)
                throw new ArgumentOutOfRangeException(nameof(value));
            _closeDelay = value;
        }
    }

    public bool IsOpen => _entry != null;

    internal void UpdateMouseRegionRegistration(MouseRegion mouseRegion, Widget owner)
    {
        if (_disposed)
            return;

        if (owner.IsMounted && ReferenceEquals(owner.Root?.Window, _window) && mouseRegion.HasToolTip)
        {
            _registeredMouseRegions.Add(mouseRegion);
            return;
        }

        _registeredMouseRegions.Remove(mouseRegion);
        CloseForOwner(owner);
    }

    internal void UnregisterMouseRegion(MouseRegion mouseRegion, Widget owner)
    {
        _registeredMouseRegions.Remove(mouseRegion);
        CloseForOwner(owner);
    }

    /// <summary>
    /// Shows a tooltip for a mounted mouse-region owner.
    /// The content widget must not already belong to another widget tree.
    /// </summary>
    public void ShowToolTip(Widget owner, ToolTipCandidate candidate)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ThrowIfDisposed();

        if (candidate.Key == null || candidate.Content == null)
            throw new ArgumentException("The tooltip candidate is uninitialized.", nameof(candidate));
        if (owner is not IMouseRegion)
            throw new ArgumentException("The tooltip owner must implement IMouseRegion.", nameof(owner));
        if (!owner.IsMounted || !ReferenceEquals(owner.Root?.Window, _window))
            throw new InvalidOperationException("The tooltip owner must be mounted in this window.");

        if (candidate.Content.Parent != null &&
            !ReferenceEquals(candidate.Content.Parent, _entry))
        {
            throw new InvalidOperationException("The tooltip content widget already has a parent.");
        }

        if (_active is { } active && IsSameCandidate(active, owner, candidate))
        {
            CancelCloseTimer();
            return;
        }

        CancelPending();
        CancelCloseTimer();
        HideActive();

        var pointerPosition = _lastPointerPosition.X >= 0
            ? _lastPointerPosition
            : new Point(_window.LastMouseX, _window.LastMouseY);
        var position = candidate.Position ??
                       new Point(pointerPosition.X + PointerOffset.X,
                           pointerPosition.Y + PointerOffset.Y);
        var entry = new ToolTipOverlayEntry(candidate.Content, position);
        _entry = entry;
        _active = new CandidateState(owner, candidate);
        RefreshOwnerSubscriptions();

        _window.Overlay.Show(entry);
        if (_window.LastMouseX >= 0 && _window.LastMouseY >= 0)
            _window.NewHitTestForPopup();
    }

    internal void OnPointerMove(float x, float y, HitTestResult hitResult)
    {
        if (_disposed) return;

        var position = new Point(x, y);
        var moved = !_lastPointerPosition.Equals(position);
        _lastPointerPosition = position;
        if (_registeredMouseRegions.Count == 0 && _entry == null && _pending == null)
            return;

        if (IsPointerOverTooltip(hitResult))
        {
            CancelPending();
            CancelCloseTimer();
            RefreshOwnerSubscriptions();
            return;
        }

        CandidateState? candidate = null;
        if (hitResult.TryGetToolTipCandidate(x, y, _registeredMouseRegions, out var owner, out var value))
            candidate = new CandidateState(owner!, value!.Value);

        if (_active is { } active && candidate is { } current && IsSameCandidate(active, current))
        {
            _active = current;
            CancelPending();
            CancelCloseTimer();
            RefreshOwnerSubscriptions();
            return;
        }

        if (candidate is not { } resolved)
        {
            CancelPending();
            if (_active != null)
                ScheduleClose();
            RefreshOwnerSubscriptions();
            return;
        }

        if (_pending is not { } pending || !IsSameCandidate(pending, resolved) ||
            (moved && !_pendingPointerPosition.Equals(position)))
            ScheduleShow(resolved, position);

        if (_active is { } currentActive && !IsSameCandidate(currentActive, resolved))
            ScheduleClose();

        RefreshOwnerSubscriptions();
    }

    internal void OnPointerLeaveWindow()
    {
        if (_disposed) return;

        _lastPointerPosition = new Point(-1, -1);
        if (_entry == null && _pending == null)
            return;

        CancelPending();
        if (_active != null)
            ScheduleClose();
        RefreshOwnerSubscriptions();
    }

    internal void OnPointerInput(HitTestResult hitResult)
    {
        if (_disposed || (_entry == null && _pending == null)) return;

        CancelPending();
        if (IsPointerOverTooltip(hitResult))
            CancelCloseTimer();
        else
            HideActive();
    }

    internal void OnScroll(HitTestResult hitResult) => OnPointerInput(hitResult);

    internal void OnKeyboardInput(HitTestResult hitResult)
    {
        if (_disposed || (_entry == null && _pending == null)) return;

        CancelPending();
        if (_entry != null &&
            (IsPointerOverTooltip(hitResult) || _window.FocusManagerStack.IsFocusedWithin(_entry)))
        {
            CancelCloseTimer();
            return;
        }

        HideActive();
    }

    private void ScheduleShow(CandidateState candidate, Point pointerPosition)
    {
        CancelPending();
        _pending = candidate;
        _pendingPointerPosition = pointerPosition;
        var generation = ++_showGeneration;
        var delay = candidate.Candidate.ShowDelay ?? ShowDelay;
        if (delay < TimeSpan.Zero)
            throw new InvalidOperationException("Tooltip show delay cannot be negative.");

        if (delay == TimeSpan.Zero)
        {
            ShowPending(generation);
            return;
        }

        _showTimer = new Timer(_ =>
        {
            UIApplication.Current.BeginInvoke(() => ShowPending(generation));
        }, null, delay, Timeout.InfiniteTimeSpan);
    }

    private void ShowPending(long generation)
    {
        if (_disposed || generation != _showGeneration || _pending == null)
            return;

        if (_pending is not { } candidate)
            return;

        if (!candidate.Owner.IsMounted || !ReferenceEquals(candidate.Owner.Root?.Window, _window))
        {
            CancelPending();
            return;
        }

        _pending = null;
        _showTimer?.Dispose();
        _showTimer = null;
        CancelCloseTimer();
        ShowToolTip(candidate.Owner, candidate.Candidate);
    }

    private void ScheduleClose()
    {
        if (_closeTimer != null)
            return;

        CancelCloseTimer();
        var generation = ++_closeGeneration;

        if (CloseDelay == TimeSpan.Zero)
        {
            HideActive();
            return;
        }

        _closeTimer = new Timer(_ =>
        {
            UIApplication.Current.BeginInvoke(() =>
            {
                if (!_disposed && generation == _closeGeneration)
                    HideActive();
            });
        }, null, CloseDelay, Timeout.InfiniteTimeSpan);
    }

    private bool IsPointerOverTooltip(HitTestResult hitResult)
    {
        var hitWidget = hitResult.LastHitWidget;
        return _entry != null && hitWidget != null &&
               (ReferenceEquals(hitWidget, _entry) || _entry.IsAnyParentOf(hitWidget));
    }

    private static bool IsSameCandidate(CandidateState left, CandidateState right) =>
        IsSameCandidate(left, right.Owner, right.Candidate);

    private static bool IsSameCandidate(CandidateState left, Widget owner, ToolTipCandidate candidate) =>
        ReferenceEquals(left.Owner, owner) && Equals(left.Candidate.Key, candidate.Key);

    private void CancelPending()
    {
        _showGeneration++;
        _showTimer?.Dispose();
        _showTimer = null;
        _pending = null;
    }

    private void CancelCloseTimer()
    {
        _closeGeneration++;
        _closeTimer?.Dispose();
        _closeTimer = null;
    }

    private void HideActive()
    {
        CancelCloseTimer();
        var entry = _entry;
        _entry = null;
        _active = null;

        if (entry != null)
        {
            _window.Overlay.Remove(entry);
            entry.Content = null;
            if (_window.LastMouseX >= 0 && _window.LastMouseY >= 0)
                _window.NewHitTestForPopup();
        }

        RefreshOwnerSubscriptions();
    }

    private void RefreshOwnerSubscriptions()
    {
        while (true)
        {
            Widget? staleOwner = null;
            foreach (var owner in _ownerUnmountHandlers.Keys)
            {
                if (!IsOwnerTracked(owner))
                {
                    staleOwner = owner;
                    break;
                }
            }

            if (staleOwner == null)
                break;

            UnsubscribeOwner(staleOwner);
        }

        if (_active is { } active)
            SubscribeOwner(active.Owner);
        if (_pending is { } pending)
            SubscribeOwner(pending.Owner);
    }

    private bool IsOwnerTracked(Widget owner) =>
        (_active is { } active && ReferenceEquals(active.Owner, owner)) ||
        (_pending is { } pending && ReferenceEquals(pending.Owner, owner));

    private void SubscribeOwner(Widget owner)
    {
        if (_ownerUnmountHandlers.ContainsKey(owner))
            return;

        Action handler = () => OnOwnerUnmounted(owner);
        _ownerUnmountHandlers.Add(owner, handler);
        ((IMouseRegion)owner).MouseRegion.OwnerUnmounted += handler;
    }

    private void UnsubscribeOwner(Widget owner)
    {
        ((IMouseRegion)owner).MouseRegion.OwnerUnmounted -= _ownerUnmountHandlers[owner];
        _ownerUnmountHandlers.Remove(owner);
    }

    private void OnOwnerUnmounted(Widget owner)
    {
        if (_pending is { } pending && ReferenceEquals(pending.Owner, owner))
            CancelPending();
        if (_active is { } active && ReferenceEquals(active.Owner, owner))
            HideActive();
        RefreshOwnerSubscriptions();
    }

    private void CloseForOwner(Widget owner)
    {
        if (_pending is { } pending && ReferenceEquals(pending.Owner, owner))
            CancelPending();
        if (_active is { } active && ReferenceEquals(active.Owner, owner))
            HideActive();
        RefreshOwnerSubscriptions();
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(ToolTipService));
    }

    public void Dispose()
    {
        if (_disposed) return;

        _disposed = true;
        CancelPending();
        CancelCloseTimer();
        HideActive();
        foreach (var (owner, handler) in _ownerUnmountHandlers)
            ((IMouseRegion)owner).MouseRegion.OwnerUnmounted -= handler;
        _ownerUnmountHandlers.Clear();
    }

    private readonly struct CandidateState
    {
        public CandidateState(Widget owner, ToolTipCandidate candidate)
        {
            Owner = owner;
            Candidate = candidate;
        }

        public Widget Owner { get; }
        public ToolTipCandidate Candidate { get; }
    }

    private sealed class ToolTipOverlayEntry : Widget
    {
        public ToolTipOverlayEntry(Widget content, Point position)
        {
            Content = content;
            _position = position;
        }

        private Point _position;

        public Widget? Content
        {
            get => _content;
            set
            {
                if (_content == value) return;
                _content?.Parent = null;
                _content = value;
                _content?.Parent = this;
            }
        }

        private Widget? _content;

        public override void VisitChildren<TVisitor>(ref TVisitor visitor)
        {
            if (_content != null)
                visitor.Visit(_content);
        }

        protected override void OnLayout(Size maxSize)
        {
            if (_content == null)
            {
                SetLayoutSize(0, 0);
                return;
            }

            _content.PerformLayout(maxSize);
            _content.SetLayoutLocation(0, 0);
            var x = Math.Clamp(_position.X, 0, Math.Max(0, maxSize.Width - _content.W));
            var y = Math.Clamp(_position.Y, 0, Math.Max(0, maxSize.Height - _content.H));
            SetLayoutLocation(x, y);
            SetLayoutSize(_content.W, _content.H);
        }
    }
}
