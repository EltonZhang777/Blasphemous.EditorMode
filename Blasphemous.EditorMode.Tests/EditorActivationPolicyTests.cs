using Blasphemous.EditorMode.Diagnostics;
using Blasphemous.EditorMode.Lifecycle;
using Xunit;

namespace Blasphemous.EditorMode.Tests;

public sealed class EditorActivationPolicyTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void Actionable_import_report_selects_recovery_without_mutating_editor(
        bool hasLevelEditSession,
        bool hasPlacementManager)
    {
        ApplyReportSurface reportSurface = PublishActionableImportReport();

        EditorActivationDecision decision = EditorActivationPolicy.Decide(
            hasLevelEditSession,
            hasPlacementManager,
            hasActionableReport: true,
            hasWidget: true);

        Assert.Equal(EditorActivationDecision.ShowRecoveryReport, decision);
        Assert.NotEqual(EditorActivationDecision.Allowed, decision);
        Assert.True(reportSurface.HasActionableMessage);
        Assert.Contains("JSON_SYNTAX", reportSurface.ActionableMessage);
    }

    [Fact]
    public void Missing_room_overlay_without_report_rejects_entry()
    {
        Assert.Equal(
            EditorActivationDecision.RejectedRoomOverlay,
            EditorActivationPolicy.Decide(
                hasLevelEditSession: false,
                hasPlacementManager: false,
                hasActionableReport: false,
                hasWidget: true));
    }

    [Fact]
    public void A_report_cleared_during_room_transition_cannot_reopen_recovery()
    {
        ApplyReportSurface reportSurface = PublishActionableImportReport();
        reportSurface.Clear();

        Assert.Equal(
            EditorActivationDecision.RejectedRoomOverlay,
            EditorActivationPolicy.Decide(
                hasLevelEditSession: false,
                hasPlacementManager: false,
                hasActionableReport: reportSurface.HasActionableMessage,
                hasWidget: true));
    }

    [Fact]
    public void Actionable_report_with_a_pending_widget_selects_recovery_without_mutating_editor()
    {
        Assert.Equal(
            EditorActivationDecision.ShowRecoveryReport,
            EditorActivationPolicy.Decide(
                hasLevelEditSession: false,
                hasPlacementManager: false,
                hasActionableReport: true,
                hasWidget: false));
    }

    [Fact]
    public void Level_edit_session_and_widget_readiness_allows_entry()
    {
        Assert.Equal(
            EditorActivationDecision.Allowed,
            EditorActivationPolicy.Decide(
                hasLevelEditSession: true,
                hasPlacementManager: true,
                hasActionableReport: true,
                hasWidget: true));
    }

    [Fact]
    public void Missing_widget_defers_entry_when_level_edit_session_is_ready()
    {
        Assert.Equal(
            EditorActivationDecision.DeferredWidget,
            EditorActivationPolicy.Decide(
                hasLevelEditSession: true,
                hasPlacementManager: true,
                hasActionableReport: false,
                hasWidget: false));
    }

    private static ApplyReportSurface PublishActionableImportReport()
    {
        ApplyReportSurface surface = new();
        ApplyReport report = new();
        report.Error("JSON_SYNTAX", "room.json", "Malformed JSON.");
        surface.Publish("Room import", report);
        return surface;
    }
}