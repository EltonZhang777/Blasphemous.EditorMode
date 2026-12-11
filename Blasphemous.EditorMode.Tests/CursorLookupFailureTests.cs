using Blasphemous.EditorMode.Diagnostics;
using Blasphemous.EditorMode.Localization;
using System;
using Xunit;

namespace Blasphemous.EditorMode.Tests;

/// <summary>
/// Coverage of the body the report draws when a cursor hit test finds no usable Placement.
/// </summary>
/// <remarks>
/// <para>
/// The two cursor actions share one failure value: the readiness guard is Editor-authored, so its
/// drawn body is the shipped keyed sentence and its English detail stays in the log; a runtime
/// detail is data from the hit test, so it is drawn as the slot of a translated frame rather than
/// as the whole sentence. The tests read the shipped file through
/// <see cref="LocalizationFileFixture"/>, and the fake seams echo the key they were asked for, so
/// no test keeps a key-to-English table of its own.
/// </para>
/// <para>
/// Report code, location, and the log message are identity, so every test asserts them beside the
/// drawn wording.
/// </para>
/// </remarks>
public sealed class CursorLookupFailureTests
{
    private const string CursorLocation = "cursor";
    private const string RuntimeDetail = "Main camera is unavailable.";

    [Theory]
    [InlineData(ReportCodes.PickFailed)]
    [InlineData(ReportCodes.SelectionFailed)]
    public void TheReadinessGuardDrawsTheShippedKeyedSentenceForEitherCursorAction(string reportCode)
    {
        ApplyReport report = new();
        CursorLookupFailure.NotReady().AddTo(report, reportCode, CursorLocation);

        ApplyReportEntry entry = Assert.Single(report.Entries);
        Assert.Equal(reportCode, entry.Code);
        Assert.Equal(CursorLocation, entry.Location);
        Assert.Equal(ApplySeverity.Error, entry.Severity);
        Assert.Equal(LocalizationKeys.ReportMessagePlacementNotReady, entry.MessageKey);
        Assert.Empty(entry.MessageArguments);
        // The readiness detail is kept for the log, not drawn as the body.
        Assert.Equal("Placement editing is not ready.", entry.Message);

        LocalizationDocument document = LocalizationFileFixture.ParseShipped();
        ApplyReportSurface surface = new(
            LocalizationFileFixture.Seam(LocalizationFileFixture.ChineseLanguage));
        surface.Publish("Pick at cursor", report);

        Assert.Equal(
            "[" + reportCode + "] "
            + document.Text(
                LocalizationFileFixture.ChineseLanguage,
                LocalizationKeys.ReportMessagePlacementNotReady),
            surface.ActionableMessage);
        Assert.DoesNotContain(
            document.Text(
                LocalizationFileFixture.EnglishLanguage,
                LocalizationKeys.ReportMessagePlacementNotReady),
            surface.ActionableMessage);
        Assert.DoesNotContain(
            LocalizationKeys.ReportMessagePlacementNotReady,
            surface.ActionableMessage);
    }

    [Fact]
    public void TheReadinessGuardKeepsTheShippedEnglishSentence()
    {
        ApplyReport report = new();
        CursorLookupFailure.NotReady().AddTo(report, ReportCodes.PickFailed, CursorLocation);

        LocalizationDocument document = LocalizationFileFixture.ParseShipped();
        ApplyReportSurface surface = new(
            LocalizationFileFixture.Seam(LocalizationFileFixture.EnglishLanguage));
        surface.Publish("Pick at cursor", report);

        Assert.Equal(
            "[" + ReportCodes.PickFailed + "] "
            + document.Text(
                LocalizationFileFixture.EnglishLanguage,
                LocalizationKeys.ReportMessagePlacementNotReady),
            surface.ActionableMessage);
        Assert.DoesNotContain(EditorLocalizationFallback.MissingText, surface.ActionableMessage);
    }

    [Theory]
    [InlineData(ReportCodes.PickFailed)]
    [InlineData(ReportCodes.SelectionFailed)]
    public void ARuntimeDetailIsDrawnAsASlotInsideTheTranslatedFrame(string reportCode)
    {
        ApplyReport report = new();
        CursorLookupFailure.Runtime(RuntimeDetail).AddTo(report, reportCode, CursorLocation);

        ApplyReportEntry entry = Assert.Single(report.Entries);
        Assert.Equal(reportCode, entry.Code);
        Assert.Equal(CursorLocation, entry.Location);
        Assert.Equal(LocalizationKeys.ReportMessageCursorLookupFailed, entry.MessageKey);
        Assert.Equal(RuntimeDetail, entry.Message);
        Assert.Equal(RuntimeDetail, Assert.Single(entry.MessageArguments));

        LocalizationDocument document = LocalizationFileFixture.ParseShipped();
        ApplyReportSurface surface = new(
            LocalizationFileFixture.Seam(LocalizationFileFixture.ChineseLanguage));
        surface.Publish("Pick at cursor", report);

        string chineseFrame = document.Text(
            LocalizationFileFixture.ChineseLanguage,
            LocalizationKeys.ReportMessageCursorLookupFailed);
        Assert.Equal(
            "[" + reportCode + "] " + string.Format(chineseFrame, RuntimeDetail),
            surface.ActionableMessage);
        Assert.Contains(RuntimeDetail, surface.ActionableMessage);
        // The detail is the slot, never the whole drawn body.
        Assert.NotEqual(RuntimeDetail, surface.ActionableMessage);
        Assert.DoesNotContain(
            LocalizationKeys.ReportMessageCursorLookupFailed,
            surface.ActionableMessage);
    }

    [Fact]
    public void TheRuntimeDetailFrameKeepsTheShippedEnglishWordingAndSlot()
    {
        ApplyReport report = new();
        CursorLookupFailure.Runtime(RuntimeDetail).AddTo(report, ReportCodes.SelectionFailed, CursorLocation);

        LocalizationDocument document = LocalizationFileFixture.ParseShipped();
        ApplyReportSurface surface = new(
            LocalizationFileFixture.Seam(LocalizationFileFixture.EnglishLanguage));
        surface.Publish("Select", report);

        string englishFrame = document.Text(
            LocalizationFileFixture.EnglishLanguage,
            LocalizationKeys.ReportMessageCursorLookupFailed);
        Assert.Equal(
            "[" + ReportCodes.SelectionFailed + "] " + string.Format(englishFrame, RuntimeDetail),
            surface.ActionableMessage);
        Assert.DoesNotContain(
            document.Text(
                LocalizationFileFixture.ChineseLanguage,
                LocalizationKeys.ReportMessageCursorLookupFailed),
            surface.ActionableMessage);
    }

    [Fact]
    public void BothBodiesResolveThroughTheSeamRatherThanTheEnglishDetail()
    {
        ApplyReportSurface surface = new(new KeyEchoLocalization());

        ApplyReport readiness = new();
        CursorLookupFailure.NotReady().AddTo(readiness, ReportCodes.PickFailed, CursorLocation);
        surface.Publish("Pick at cursor", readiness);
        Assert.Equal(
            "[" + ReportCodes.PickFailed + "] <"
            + LocalizationKeys.ReportMessagePlacementNotReady + ">",
            surface.ActionableMessage);

        ApplyReport runtime = new();
        CursorLookupFailure.Runtime(RuntimeDetail).AddTo(
            runtime,
            ReportCodes.SelectionFailed,
            CursorLocation);
        surface.Publish("Select", runtime);
        Assert.Equal(
            "[" + ReportCodes.SelectionFailed + "] <"
            + LocalizationKeys.ReportMessageCursorLookupFailed + ">(" + RuntimeDetail + ")",
            surface.ActionableMessage);
    }

    [Fact]
    public void BothBodiesResolveAgainWhenTheLanguageChangesWithoutRepublishing()
    {
        LanguageLocalization localization = new(LocalizationFileFixture.EnglishLanguage);
        ApplyReportSurface surface = new(localization);

        ApplyReport readiness = new();
        CursorLookupFailure.NotReady().AddTo(readiness, ReportCodes.PickFailed, CursorLocation);
        surface.Publish("Pick at cursor", readiness);
        string englishReadiness = surface.ActionableMessage;
        localization.Language = LocalizationFileFixture.ChineseLanguage;
        string chineseReadiness = surface.ActionableMessage;

        Assert.Contains(
            "<" + LocalizationFileFixture.EnglishLanguage + ":"
                + LocalizationKeys.ReportMessagePlacementNotReady + ">",
            englishReadiness);
        Assert.Contains(
            "<" + LocalizationFileFixture.ChineseLanguage + ":"
                + LocalizationKeys.ReportMessagePlacementNotReady + ">",
            chineseReadiness);
        Assert.DoesNotContain(
            "<" + LocalizationFileFixture.EnglishLanguage + ":",
            chineseReadiness);

        ApplyReport runtime = new();
        CursorLookupFailure.Runtime(RuntimeDetail).AddTo(
            runtime,
            ReportCodes.SelectionFailed,
            CursorLocation);
        surface.Publish("Select", runtime);
        string chineseRuntime = surface.ActionableMessage;
        localization.Language = LocalizationFileFixture.EnglishLanguage;
        string englishRuntime = surface.ActionableMessage;

        Assert.Contains(
            "<" + LocalizationFileFixture.ChineseLanguage + ":"
                + LocalizationKeys.ReportMessageCursorLookupFailed + ">",
            chineseRuntime);
        Assert.Contains(
            "<" + LocalizationFileFixture.EnglishLanguage + ":"
                + LocalizationKeys.ReportMessageCursorLookupFailed + ">",
            englishRuntime);
        Assert.Contains(RuntimeDetail, englishRuntime);
        Assert.DoesNotContain(
            "<" + LocalizationFileFixture.ChineseLanguage + ":",
            englishRuntime);
    }

    [Fact]
    public void AMissingSeamDrawsThePlaceholderInsteadOfEitherRawKey()
    {
        ApplyReportSurface surface = new();

        surface.Publish("Pick at cursor", ReadinessReport());
        Assert.Equal(
            "[" + ReportCodes.PickFailed + "] " + EditorLocalizationFallback.MissingText,
            surface.ActionableMessage);
        Assert.DoesNotContain(
            LocalizationKeys.ReportMessagePlacementNotReady,
            surface.ActionableMessage);

        surface.Publish("Select", RuntimeReport());
        Assert.Equal(
            "[" + ReportCodes.SelectionFailed + "] " + EditorLocalizationFallback.MissingText,
            surface.ActionableMessage);
        Assert.DoesNotContain(
            LocalizationKeys.ReportMessageCursorLookupFailed,
            surface.ActionableMessage);
        Assert.DoesNotContain(RuntimeDetail, surface.ActionableMessage);
    }

    [Fact]
    public void AMissingKeyDrawsThePlaceholderInsteadOfEitherRawKey()
    {
        ApplyReportSurface surface = new(new KeylessLocalization());

        surface.Publish("Pick at cursor", ReadinessReport());
        Assert.Equal(
            "[" + ReportCodes.PickFailed + "] " + EditorLocalizationFallback.MissingText,
            surface.ActionableMessage);

        surface.Publish("Select", RuntimeReport());
        Assert.Equal(
            "[" + ReportCodes.SelectionFailed + "] " + EditorLocalizationFallback.MissingText,
            surface.ActionableMessage);
        Assert.DoesNotContain(
            LocalizationKeys.ReportMessageCursorLookupFailed,
            surface.ActionableMessage);
        Assert.DoesNotContain(RuntimeDetail, surface.ActionableMessage);
    }

    [Fact]
    public void AThrowingLookupDrawsThePlaceholderForBothBodies()
    {
        ApplyReportSurface surface = new(new ThrowingLocalization());

        surface.Publish("Pick at cursor", ReadinessReport());
        Assert.Equal(
            "[" + ReportCodes.PickFailed + "] " + EditorLocalizationFallback.MissingText,
            surface.ActionableMessage);

        surface.Publish("Select", RuntimeReport());
        Assert.Equal(
            "[" + ReportCodes.SelectionFailed + "] " + EditorLocalizationFallback.MissingText,
            surface.ActionableMessage);
    }

    [Fact]
    public void AMalformedRuntimeFrameDrawsThePlaceholderInsteadOfThrowing()
    {
        ApplyReportSurface surface = new(new MalformedFrameLocalization());
        surface.Publish("Select", RuntimeReport());

        Assert.Equal(
            "[" + ReportCodes.SelectionFailed + "] " + EditorLocalizationFallback.MissingText,
            surface.ActionableMessage);
        Assert.DoesNotContain(RuntimeDetail, surface.ActionableMessage);
    }

    [Fact]
    public void AFailureWithoutADetailRecordsNothing()
    {
        ApplyReport report = new();
        default(CursorLookupFailure).AddTo(report, ReportCodes.PickFailed, CursorLocation);
        Assert.Empty(report.Entries);

        report = new ApplyReport();
        CursorLookupFailure.Runtime(null).AddTo(report, ReportCodes.PickFailed, CursorLocation);
        Assert.Empty(report.Entries);
        Assert.False(default(CursorLookupFailure).HasDetail);
        Assert.True(CursorLookupFailure.NotReady().HasDetail);
        Assert.True(CursorLookupFailure.NotReady().IsNotReady);
        Assert.False(CursorLookupFailure.Runtime(RuntimeDetail).IsNotReady);
    }

    private static ApplyReport ReadinessReport()
    {
        ApplyReport report = new();
        CursorLookupFailure.NotReady().AddTo(report, ReportCodes.PickFailed, CursorLocation);
        return report;
    }

    private static ApplyReport RuntimeReport()
    {
        ApplyReport report = new();
        CursorLookupFailure.Runtime(RuntimeDetail).AddTo(
            report,
            ReportCodes.SelectionFailed,
            CursorLocation);
        return report;
    }

    /// <summary>Seam that echoes the requested key and keeps one visible slot for the frame.</summary>
    private sealed class KeyEchoLocalization : IEditorLocalization
    {
        public string Localize(string key)
        {
            return string.Equals(
                key,
                LocalizationKeys.ReportMessageCursorLookupFailed,
                StringComparison.Ordinal)
                ? "<" + key + ">({0})"
                : "<" + key + ">";
        }
    }

    /// <summary>Seam whose answers carry the language currently rendered for.</summary>
    private sealed class LanguageLocalization : IEditorLocalization
    {
        internal LanguageLocalization(string language)
        {
            Language = language;
        }

        internal string Language { get; set; }

        public string Localize(string key)
        {
            string language = "<" + Language + ":" + key + ">";
            return string.Equals(
                key,
                LocalizationKeys.ReportMessageCursorLookupFailed,
                StringComparison.Ordinal)
                ? language + "({0})"
                : language;
        }
    }

    /// <summary>Seam that knows no key at all, like a stale or missing localization file.</summary>
    private sealed class KeylessLocalization : IEditorLocalization
    {
        public string Localize(string key)
        {
            return null;
        }
    }

    private sealed class ThrowingLocalization : IEditorLocalization
    {
        public string Localize(string key)
        {
            throw new InvalidOperationException("the seam failed");
        }
    }

    /// <summary>Seam whose frame names a placeholder the caller never supplies.</summary>
    private sealed class MalformedFrameLocalization : IEditorLocalization
    {
        public string Localize(string key)
        {
            return string.Equals(
                key,
                LocalizationKeys.ReportMessageCursorLookupFailed,
                StringComparison.Ordinal)
                ? "{1}"
                : "<" + key + ">";
        }
    }
}