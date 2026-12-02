using Blasphemous.EditorMode.Lifecycle;
using Xunit;

namespace Blasphemous.EditorMode.Tests;

public sealed class EditorRecoverySessionTests
{
    [Fact]
    public void Opening_recovery_blocks_gameplay_and_reveals_the_cursor_until_closed()
    {
        TestState state = new TestState();
        EditorRecoverySession session = CreateSession(state);
        string error;

        Assert.True(session.TryBegin(widgetReady: true, out bool showNow, out error), error);
        Assert.True(showNow);
        Assert.True(session.IsActive);
        Assert.True(state.Current.Paused);
        Assert.True(state.Current.EditorInputBlocked);
        Assert.False(state.Current.PlayerControlEnabled);
        Assert.True(state.Current.CursorVisible);
        Assert.Equal(0, state.Current.CursorLockState);

        Assert.True(session.TryEnd(out error), error);
        Assert.False(session.IsActive);
        Assert.Same(state.Original, state.Current);
        Assert.False(state.Current.EditorInputBlocked);
        Assert.False(state.Current.CursorVisible);
        Assert.Equal(1, state.Current.CursorLockState);
    }

    [Fact]
    public void Deferred_recovery_is_discarded_when_the_room_transition_ends_it()
    {
        TestState state = new TestState();
        EditorRecoverySession session = CreateSession(state);
        string error;

        Assert.True(session.TryBegin(widgetReady: false, out bool showNow, out error), error);
        Assert.False(showNow);
        Assert.True(session.IsDeferred);

        Assert.True(session.TryEnd(out error), error);
        Assert.False(session.TryPresentDeferred());
        Assert.False(session.IsDeferred);
        Assert.Same(state.Original, state.Current);
    }

    [Fact]
    public void Deferred_recovery_presents_once_after_the_widget_becomes_ready()
    {
        TestState state = new TestState();
        EditorRecoverySession session = CreateSession(state);
        string error;

        Assert.True(session.TryBegin(widgetReady: false, out _, out error), error);
        Assert.True(session.TryPresentDeferred());
        Assert.False(session.TryPresentDeferred());
        Assert.True(session.IsActive);
        Assert.True(session.TryEnd(out error), error);
        Assert.Same(state.Original, state.Current);
    }

    [Fact]
    public void Ending_an_inactive_recovery_session_is_idempotent()
    {
        TestState state = new TestState();
        EditorRecoverySession session = CreateSession(state);

        Assert.True(session.TryEnd(out string error), error);
        Assert.False(session.IsActive);
        Assert.False(session.IsDeferred);
        Assert.Equal(0, state.Applies);
    }

    private static EditorRecoverySession CreateSession(TestState state)
    {
        EditorModeGuard guard = new EditorModeGuard(
            () => state.Current,
            snapshot =>
            {
                state.Applies++;
                state.Current = snapshot;
            });
        return new EditorRecoverySession(guard, CreateRecoveryState);
    }

    private static EditorRuntimeState CreateRecoveryState()
    {
        return new EditorRuntimeState(
            0f,
            true,
            true,
            false,
            false,
            false,
            false,
            false,
            false,
            false,
            false,
            true,
            0);
    }

    private static EditorRuntimeState CreateGameplayState()
    {
        return new EditorRuntimeState(
            0.75f,
            false,
            false,
            true,
            true,
            true,
            true,
            false,
            true,
            true,
            false,
            false,
            1);
    }

    private sealed class TestState
    {
        internal readonly EditorRuntimeState Original = CreateGameplayState();
        internal EditorRuntimeState Current;
        internal int Applies;

        internal TestState()
        {
            Current = Original;
        }
    }
}