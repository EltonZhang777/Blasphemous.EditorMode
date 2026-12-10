using Blasphemous.EditorMode.Diagnostics;
using Blasphemous.EditorMode.Localization;
using System;
using Xunit;

namespace Blasphemous.EditorMode.Tests;

public sealed class ApplyReportStatusTextTests
{
    [Fact]
    public void AllCodeGroupsAreAppendedWhenTheStatusHasRoom()
    {
        ApplyReport report = new ApplyReport();
        report.Error("PROPERTY_INVALID", "properties[0]", "first");
        report.Error("PROPERTY_INVALID", "properties[1]", "second");
        report.Warning("RUNTIME_APPLY_FAILED", "placement", "third");

        string result = ApplyReportStatusText.AppendCodeGroups(
            "PROPERTY_INVALID x2",
            null,
            report,
            new KeyEchoLocalization(),
            _ => true);

        Assert.Equal(
            "PROPERTY_INVALID x2\nPROPERTY_INVALID x2, RUNTIME_APPLY_FAILED x1",
            result);
    }

    [Fact]
    public void ConstrainedStatusKeepsAPartialGroupSummaryAndTheOmissionMarker()
    {
        ApplyReport report = new ApplyReport();
        report.Error("PROPERTY_INVALID", "one", "first");
        report.Error("RUNTIME_APPLY_FAILED", "two", "second");
        report.Error("PLACEMENT_LOCKED", "three", "third");
        string expected = "base\nPROPERTY_INVALID x1\n" + OmissionMarker(2);

        string result = ApplyReportStatusText.AppendCodeGroups(
            "base",
            null,
            report,
            new KeyEchoLocalization(),
            candidate => candidate.Length <= expected.Length + 1);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void TheOmissionMarkerComesFromItsKeyAndKeepsTheOmittedCount()
    {
        ApplyReport report = new ApplyReport();
        report.Error("FIRST", "one", "first");
        report.Error("SECOND", "two", "second");
        string expected = "base\nFIRST x1\n" + OmissionMarker(1);

        string result = ApplyReportStatusText.AppendCodeGroups(
            "base",
            null,
            report,
            new KeyEchoLocalization(),
            candidate => string.Equals(candidate, expected, StringComparison.Ordinal));

        Assert.Equal(expected, result);
        Assert.Contains(LocalizationKeys.StatusMarkerMore, result);
    }

    [Fact]
    public void ConstrainedStatusNeverSilentlyDropsTheOmissionMarker()
    {
        ApplyReport report = new ApplyReport();
        report.Error("PROPERTY_INVALID", "properties[0]", "first");

        string result = ApplyReportStatusText.AppendCodeGroups(
            "base diagnostic text",
            null,
            report,
            new KeyEchoLocalization(),
            candidate => candidate.Length <= 8);

        Assert.Contains("…", result);
        Assert.True(result.Length <= 8, result);
    }

    [Fact]
    public void ReportsWithoutNonInfoDiagnosticsKeepTheBaseStatusUnchanged()
    {
        ApplyReport report = new ApplyReport();
        report.Info("PREVIEW_CREATED", "preview", "informational");

        string result = ApplyReportStatusText.AppendCodeGroups(
            "base",
            null,
            report,
            new KeyEchoLocalization(),
            _ => true);

        Assert.Equal("base", result);
    }

    [Fact]
    public void AnEllipsisIsReturnedWhenNoLargerCandidateFits()
    {
        ApplyReport report = new ApplyReport();
        report.Error("PROPERTY_INVALID", "properties[0]", "first");

        string result = ApplyReportStatusText.AppendCodeGroups(
            "base",
            null,
            report,
            new KeyEchoLocalization(),
            _ => false);

        Assert.Equal("…", result);
    }

    [Fact]
    public void AnEllipsisIsReturnedWhenEvenTheActionableDiagnosticCannotFit()
    {
        ApplyReport report = new ApplyReport();
        report.Error("PROPERTY_INVALID", "properties[0]", "first");

        string result = ApplyReportStatusText.AppendCodeGroups(
            "base",
            "[PROPERTY_INVALID] first",
            report,
            new KeyEchoLocalization(),
            _ => false);

        Assert.Equal("…", result);
    }

    [Fact]
    public void NarrowStatusPrioritizesTheFirstActionableDiagnostic()
    {
        ApplyReport report = new ApplyReport();
        report.Error("PROPERTY_INVALID", "properties[0]", "bad property");
        const string actionable = "[PROPERTY_INVALID] bad property";

        string result = ApplyReportStatusText.AppendCodeGroups(
            "PROPERTY_INVALID x1   RUNTIME_APPLY_FAILED x1",
            actionable,
            report,
            new KeyEchoLocalization(),
            candidate => candidate.Length <= actionable.Length + 2);

        Assert.Equal(actionable + "\n…", result);
    }

    [Fact]
    public void AMissingLocalizationSeamStillDrawsAMarkerInsteadOfThrowing()
    {
        ApplyReport report = new ApplyReport();
        report.Error("FIRST", "one", "first");
        report.Error("SECOND", "two", "second");

        string result = ApplyReportStatusText.AppendCodeGroups(
            "base",
            null,
            report,
            null,
            candidate => candidate.Contains(EditorLocalizationFallback.MissingText));

        Assert.Equal("base\nFIRST x1\n" + EditorLocalizationFallback.MissingText, result);
        Assert.DoesNotContain("more", result);
    }

    private static string OmissionMarker(int omittedCount)
    {
        return "<" + LocalizationKeys.StatusMarkerMore + " " + omittedCount + ">";
    }

    /// <summary>
    /// Seam that answers with the key it was asked for plus the caller's placeholder slot.
    /// </summary>
    /// <remarks>
    /// A test must prove that drawn wording came from a key and must still observe the argument the
    /// caller supplied. This fake does both while staying free of shipped English, so it cannot mask
    /// a key that drifted out of the localization file.
    /// </remarks>
    private sealed class KeyEchoLocalization : IEditorLocalization
    {
        public string Localize(string key)
        {
            return "<" + key + " {0}>";
        }
    }
}