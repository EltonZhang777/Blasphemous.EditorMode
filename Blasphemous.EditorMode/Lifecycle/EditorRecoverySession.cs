using System;

namespace Blasphemous.EditorMode.Lifecycle;

/// <summary>Owns the guarded runtime state used by the recovery-only report.</summary>
internal sealed class EditorRecoverySession
{
    private readonly EditorModeGuard _guard;
    private readonly Func<EditorRuntimeState> _createState;
    private bool _ownsGuard;
    private bool _isDeferred;

    internal EditorRecoverySession(
        EditorModeGuard guard,
        Func<EditorRuntimeState> createState)
    {
        _guard = guard ?? throw new ArgumentNullException(nameof(guard));
        _createState = createState ?? throw new ArgumentNullException(nameof(createState));
    }

    internal bool IsActive { get { return _ownsGuard; } }
    internal bool IsDeferred { get { return _isDeferred; } }

    internal bool TryBegin(
        bool widgetReady,
        out bool showNow,
        out string error)
    {
        showNow = false;
        error = null;
        if (_ownsGuard)
        {
            error = "The recovery report is already active.";
            return false;
        }

        if (!_guard.TryEnter(true, _createState(), out error))
            return false;

        _ownsGuard = true;
        _isDeferred = !widgetReady;
        showNow = widgetReady;
        return true;
    }

    internal bool TryPresentDeferred()
    {
        if (!_ownsGuard || !_isDeferred)
            return false;

        _isDeferred = false;
        return true;
    }

    internal bool TryEnd(out string error)
    {
        error = null;
        if (!_ownsGuard)
        {
            _isDeferred = false;
            return true;
        }

        if (!_guard.TryExit(out error))
            return false;

        _ownsGuard = false;
        _isDeferred = false;
        return true;
    }

    internal void CancelDeferred()
    {
        _isDeferred = false;
    }
}