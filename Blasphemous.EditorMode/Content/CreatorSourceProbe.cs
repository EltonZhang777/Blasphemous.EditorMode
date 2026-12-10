using System;

namespace Blasphemous.EditorMode.Content;

internal enum CreatorSourceProbeState
{
    NotLoaded,
    Ready,
    Failed
}

internal readonly struct CreatorSourceProbeResult
{
    private CreatorSourceProbeResult(
        CreatorSourceProbeState state,
        CreatorFailure failure,
        object source)
    {
        State = state;
        Failure = failure;
        Source = source;
    }

    internal CreatorSourceProbeState State { get; }

    /// <summary>Keyed-or-external description of a failed probe, default for a non-failed state.</summary>
    internal CreatorFailure Failure { get; }

    /// <summary>English identity text of <see cref="Failure"/>; kept for runtime diagnostics.</summary>
    internal string FailureReason { get { return Failure.Message; } }

    internal bool RegistryFailure { get { return Failure.RegistryFailure; } }

    internal object Source { get; }

    internal static CreatorSourceProbeResult NotLoaded()
    {
        return new CreatorSourceProbeResult(
            CreatorSourceProbeState.NotLoaded,
            default,
            null);
    }

    internal static CreatorSourceProbeResult Ready(object source)
    {
        return new CreatorSourceProbeResult(
            CreatorSourceProbeState.Ready,
            default,
            source);
    }

    /// <summary>Records text another component produced; it stays exactly as written.</summary>
    internal static CreatorSourceProbeResult Failed(
        string reason,
        bool registryFailure = false)
    {
        return Failed(CreatorFailure.External(
            reason ?? "Creator source result could not be read.",
            registryFailure));
    }

    internal static CreatorSourceProbeResult Failed(CreatorFailure failure)
    {
        return new CreatorSourceProbeResult(
            CreatorSourceProbeState.Failed,
            failure,
            null);
    }
}

internal static class CreatorSourceProbe
{
    internal static CreatorSourceProbeResult Inspect(
        Func<object> readResult,
        Func<object, bool> isUnavailable = null)
    {
        if (readResult == null)
            return CreatorSourceProbeResult.Failed(CreatorFailure.ResultUnreadable(null));

        try
        {
            object result = readResult();
            bool unavailable = result == null
                || (isUnavailable != null && isUnavailable(result));
            return unavailable
                ? CreatorSourceProbeResult.NotLoaded()
                : CreatorSourceProbeResult.Ready(result);
        }
        catch (Exception exception)
        {
            return CreatorSourceProbeResult.Failed(
                CreatorFailure.ResultUnreadable(exception.Message));
        }
    }

    internal static bool TryConfirmLoadedSource(
        Func<object> readResult,
        out CreatorFailure failure,
        Func<object, bool> isUnavailable = null)
    {
        CreatorSourceProbeResult result = Inspect(readResult, isUnavailable);
        if (result.State == CreatorSourceProbeState.Ready)
        {
            failure = default;
            return true;
        }

        failure = result.State == CreatorSourceProbeState.Failed
            ? result.Failure
            : CreatorFailure.NoObject();
        return false;
    }
}