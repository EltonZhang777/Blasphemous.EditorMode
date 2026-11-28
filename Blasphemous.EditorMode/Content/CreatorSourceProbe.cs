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
        string failureReason,
        bool registryFailure,
        object source)
    {
        State = state;
        FailureReason = failureReason;
        RegistryFailure = registryFailure;
        Source = source;
    }

    internal CreatorSourceProbeState State { get; }
    internal string FailureReason { get; }
    internal bool RegistryFailure { get; }
    internal object Source { get; }

    internal static CreatorSourceProbeResult NotLoaded()
    {
        return new CreatorSourceProbeResult(
            CreatorSourceProbeState.NotLoaded,
            null,
            false,
            null);
    }

    internal static CreatorSourceProbeResult Ready(object source)
    {
        return new CreatorSourceProbeResult(
            CreatorSourceProbeState.Ready,
            null,
            false,
            source);
    }

    internal static CreatorSourceProbeResult Failed(
        string reason,
        bool registryFailure = false)
    {
        return new CreatorSourceProbeResult(
            CreatorSourceProbeState.Failed,
            reason ?? "Creator source result could not be read.",
            registryFailure,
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
            return CreatorSourceProbeResult.Failed("Creator source result could not be read.");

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
                "Creator source result could not be read: " + exception.Message);
        }
    }

    internal static bool TryConfirmLoadedSource(
        Func<object> readResult,
        out string failureReason,
        Func<object, bool> isUnavailable = null)
    {
        CreatorSourceProbeResult result = Inspect(readResult, isUnavailable);
        if (result.State == CreatorSourceProbeState.Ready)
        {
            failureReason = null;
            return true;
        }

        failureReason = result.State == CreatorSourceProbeState.Failed
            ? result.FailureReason
            : "Creator source load returned no object.";
        return false;
    }
}