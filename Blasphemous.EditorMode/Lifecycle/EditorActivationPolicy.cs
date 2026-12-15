namespace Blasphemous.EditorMode.Lifecycle;

internal enum EditorActivationDecision
{
    Allowed,
    ShowRecoveryReport,
    RejectedRoomOverlay,
    DeferredWidget
}

internal static class EditorActivationPolicy
{
    internal static EditorActivationDecision Decide(
        bool hasLevelEditSession,
        bool hasPlacementManager,
        bool hasActionableReport,
        bool hasWidget)
    {
        if (!hasLevelEditSession || !hasPlacementManager)
        {
            return hasActionableReport
                ? EditorActivationDecision.ShowRecoveryReport
                : EditorActivationDecision.RejectedRoomOverlay;
        }

        if (!hasWidget)
        {
            return EditorActivationDecision.DeferredWidget;
        }

        return EditorActivationDecision.Allowed;
    }
}