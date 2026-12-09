using Blasphemous.EditorMode.Diagnostics;
using Blasphemous.EditorMode.Editing;
using Blasphemous.EditorMode.Localization;
using System;
using System.Collections.Generic;
using Xunit;

namespace Blasphemous.EditorMode.Tests;

/// <summary>
/// Coverage of the pure composer behind the localized last-report line, and of the surface that
/// keeps operation identity separate from operation display text.
/// </summary>
/// <remarks>
/// The marker seams answer with the key a lookup asked for instead of shipped wording, so the
/// tests observe the mapping. The shipped-localization tests read the checked-in file through
/// <see cref="LocalizationFileFixture"/> and never keep a key-to-English table of their own.
/// </remarks>
public sealed class ApplyReportUiTextComposerTests
{
    [Fact]
    public void TheSentenceStatusAndDisplayNameResolveThroughTheSeam()
    {
        ApplyReport report = new();
        report.Applied();
        report.Warning("SKIPPED_WARNING", "item[1]", "skipped warning", true);

        string text = ApplyReportUiTextComposer.Compose(
            new SlotEchoLocalization(),
            EditStepJumpRouter.Operation,
            report);

        Assert.Equal(
            "<" + LocalizationKeys.ReportSummary + ">"
            + "<" + LocalizationKeys.ReportOperationJumpToEditStep + ">|"
            + "<" + LocalizationKeys.ReportStatusPartial + ">|1|1|0|1",
            text);
    }

    [Fact]
    public void EachSeveritySelectsItsOwnStatusKey()
    {
        AssertStatusKey(LocalizationKeys.ReportStatusPassed, report => report.Info("INFO", "$", "info"));
        AssertStatusKey(LocalizationKeys.ReportStatusPartial, report => report.Warning("WARNING", "$", "warning"));
        AssertStatusKey(LocalizationKeys.ReportStatusFailed, report => report.Error("ERROR", "$", "error"));
    }

    [Fact]
    public void EveryOperationPublishedByTheEditorResolvesToItsOwnDisplayKey()
    {
        (string Id, string Key)[] operations =
        {
            ("Clear preview", LocalizationKeys.ReportOperationClearPreview),
            ("Copy", LocalizationKeys.ReportOperationCopy),
            ("Creator inventory", LocalizationKeys.ReportOperationCreatorInventory),
            ("Creator source", LocalizationKeys.ReportOperationCreatorSource),
            ("Delete", LocalizationKeys.ReportOperationDelete),
            ("Delete Original Object", LocalizationKeys.ReportOperationDeleteOriginalObject),
            ("Framework reload", LocalizationKeys.ReportOperationFrameworkReload),
            (EditStepJumpRouter.Operation, LocalizationKeys.ReportOperationJumpToEditStep),
            ("Level export", LocalizationKeys.ReportOperationLevelExport),
            ("Level import", LocalizationKeys.ReportOperationLevelImport),
            ("Lock", LocalizationKeys.ReportOperationLock),
            ("Page", LocalizationKeys.ReportOperationPage),
            ("Paste", LocalizationKeys.ReportOperationPaste),
            ("Pick", LocalizationKeys.ReportOperationPick),
            ("Pick at cursor", LocalizationKeys.ReportOperationPickAtCursor),
            ("Pick candidate", LocalizationKeys.ReportOperationPickCandidate),
            ("Place", LocalizationKeys.ReportOperationPlace),
            ("Preview", LocalizationKeys.ReportOperationPreview),
            ("Properties", LocalizationKeys.ReportOperationProperties),
            ("Redo", LocalizationKeys.ReportOperationRedo),
            ("Remove Original Object edit", LocalizationKeys.ReportOperationRemoveOriginalObjectEdit),
            ("Reset", LocalizationKeys.ReportOperationReset),
            ("Resolve Original Object conflict", LocalizationKeys.ReportOperationResolveOriginalObjectConflict),
            ("Room cleanup", LocalizationKeys.ReportOperationRoomCleanup),
            ("Room context refresh", LocalizationKeys.ReportOperationRoomContextRefresh),
            ("Room import", LocalizationKeys.ReportOperationRoomImport),
            ("Select", LocalizationKeys.ReportOperationSelect),
            ("Select candidate", LocalizationKeys.ReportOperationSelectCandidate),
            ("Select Original Object", LocalizationKeys.ReportOperationSelectOriginalObject),
            ("Transform", LocalizationKeys.ReportOperationTransform),
            ("Undo", LocalizationKeys.ReportOperationUndo),
        };

        foreach ((string id, string key) in operations)
        {
            ApplyReport report = new();
            string text = ApplyReportUiTextComposer.Compose(
                new SlotEchoLocalization(),
                id,
                report);

            Assert.StartsWith("<" + LocalizationKeys.ReportSummary + "><" + key + ">|", text, StringComparison.Ordinal);
            Assert.DoesNotContain("<" + LocalizationKeys.ReportSummary + ">" + id + "|", text);
        }
    }

    [Fact]
    public void AnOperationWithoutADisplayKeyFallsBackToItsIdInsideAFullSentence()
    {
        ApplyReport report = new();
        report.Applied();

        string text = ApplyReportUiTextComposer.Compose(
            new SlotEchoLocalization(),
            "Ad-hoc operation",
            report);

        Assert.StartsWith(
            "<" + LocalizationKeys.ReportSummary + ">Ad-hoc operation|",
            text,
            StringComparison.Ordinal);
        Assert.Contains("|1|0|0|0", text);
        Assert.DoesNotContain(LocalizationKeys.ReportOperationJumpToEditStep, text);
    }

    [Fact]
    public void AMissingLocalizationSeamDrawsTheFailureLiteralAndNeverThrows()
    {
        ApplyReport report = new();
        report.Applied();

        string text = ApplyReportUiTextComposer.Compose(null, EditStepJumpRouter.Operation, report);

        Assert.Equal(EditorLocalizationFallback.MissingText, text);
    }

    [Fact]
    public void AThrowingLookupDrawsTheFailureLiteralAndNeverThrows()
    {
        ApplyReport report = new();
        report.Applied();

        string text = ApplyReportUiTextComposer.Compose(
            new ThrowingLocalization(),
            EditStepJumpRouter.Operation,
            report);

        Assert.Equal(EditorLocalizationFallback.MissingText, text);
    }

    [Fact]
    public void TheSurfaceKeepsTheStableOperationIdAndComparesItOrdinally()
    {
        ApplyReportSurface surface = new(new SlotEchoLocalization());
        ApplyReport report = new();
        report.Applied();
        surface.Publish(EditStepJumpRouter.Operation, report);

        Assert.Equal(EditStepJumpRouter.Operation, surface.LastOperation);
        Assert.False(surface.ClearOperation(EditStepJumpRouter.Operation.ToLowerInvariant()));
        Assert.True(surface.ClearOperation(EditStepJumpRouter.Operation));
        Assert.Null(surface.LastOperation);
    }

    [Fact]
    public void UiTextResolvesAgainWhenTheLanguageChangesWithoutRepublishing()
    {
        ReloadingLocalization localization = new("en");
        ApplyReportSurface surface = new(localization);
        ApplyReport report = new();
        report.Applied();
        surface.Publish(EditStepJumpRouter.Operation, report);

        string english = surface.UiText;
        localization.Language = "zh";
        string chinese = surface.UiText;

        Assert.Contains("<en:" + LocalizationKeys.ReportSummary + ">", english);
        Assert.Contains("<zh:" + LocalizationKeys.ReportSummary + ">", chinese);
        Assert.DoesNotContain("<en:", chinese);
    }

    [Fact]
    public void ActionableMessageKeepsTheFrameworkDiagnosticCopy()
    {
        ApplyReportSurface surface = new(new SlotEchoLocalization());
        ApplyReport report = new();
        report.Error("JSON_SYNTAX", "room.json", "Malformed JSON.");
        surface.Publish(EditStepJumpRouter.Operation, report);

        Assert.Equal("[JSON_SYNTAX] Malformed JSON.", surface.ActionableMessage);
        Assert.Contains("<" + LocalizationKeys.ReportStatusFailed + ">", surface.UiText);
    }

    [Fact]
    public void ActionableMessageResolvesAndFormatsAKeyedEditorMessageThroughTheSeam()
    {
        ApplyReportSurface surface = new(new ReportTemplateLocalization());
        ApplyReport report = new();
        report.ErrorKey(
            "PREVIEW_FAILED",
            "preview",
            "The previous Preview could not be discarded: boom",
            LocalizationKeys.ReportMessagePreviousPreviewNotDiscarded,
            "boom");
        surface.Publish("Preview", report);

        Assert.Equal(
            "[PREVIEW_FAILED] <" + LocalizationKeys.ReportMessagePreviousPreviewNotDiscarded + ">(boom)",
            surface.ActionableMessage);
        Assert.Equal(
            "The previous Preview could not be discarded: boom",
            report.Entries[0].Message);
    }

    [Fact]
    public void ActionableMessageResolvesAgainWhenTheLanguageChangesWithoutRepublishing()
    {
        ReloadingLocalization localization = new("en");
        ApplyReportSurface surface = new(localization);
        ApplyReport report = new();
        report.ErrorKey(
            "PREVIEW_FAILED",
            "preview",
            "English log text",
            LocalizationKeys.ReportMessagePreviousPreviewNotDiscarded,
            "boom");
        surface.Publish("Preview", report);

        string english = surface.ActionableMessage;
        localization.Language = "zh";
        string chinese = surface.ActionableMessage;

        Assert.Contains("<en:" + LocalizationKeys.ReportMessagePreviousPreviewNotDiscarded + ">", english);
        Assert.Contains("<zh:" + LocalizationKeys.ReportMessagePreviousPreviewNotDiscarded + ">", chinese);
        Assert.DoesNotContain("<en:", chinese);
    }

    [Fact]
    public void AKeyedActionableMessageWithoutASeamDrawsThePlaceholderInsteadOfTheRawKey()
    {
        ApplyReportSurface surface = new();
        ApplyReport report = new();
        report.ErrorKey(
            "PREVIEW_FAILED",
            "preview",
            "English log text",
            LocalizationKeys.ReportMessagePreviousPreviewNotDiscarded,
            "boom");
        surface.Publish("Preview", report);

        Assert.Equal("[PREVIEW_FAILED] " + EditorLocalizationFallback.MissingText, surface.ActionableMessage);
        Assert.DoesNotContain(LocalizationKeys.ReportMessagePreviousPreviewNotDiscarded, surface.ActionableMessage);
    }

    [Fact]
    public void AKeyedActionableMessageWithAThrowingOrMalformedLookupDrawsThePlaceholder()
    {
        foreach (IEditorLocalization localization in new IEditorLocalization[]
        {
            new ThrowingLocalization(),
            new MalformedTemplateLocalization(),
        })
        {
            ApplyReportSurface surface = new(localization);
            ApplyReport report = new();
            report.WarningKey(
                "WARNING_CODE",
                "preview",
                "English log text",
                LocalizationKeys.ReportMessagePreviousPreviewNotDiscarded,
                "boom");
            surface.Publish("Preview", report);

            Assert.Equal("[WARNING_CODE] " + EditorLocalizationFallback.MissingText, surface.ActionableMessage);
        }
    }

    [Fact]
    public void AKeyedWarningResolvesAfterAnEarlierInfoEntryAndABeforeWarningDoesNot()
    {
        ApplyReportSurface surface = new(new ReportTemplateLocalization());
        ApplyReport report = new();
        report.Info("INFO", "$", "info");
        report.WarningKey(
            "WARNING_CODE",
            "preview",
            "English log text",
            LocalizationKeys.ReportMessagePreviousPreviewNotDiscarded,
            "boom");
        surface.Publish("Preview", report);

        Assert.Equal(
            "[WARNING_CODE] <" + LocalizationKeys.ReportMessagePreviousPreviewNotDiscarded + ">(boom)",
            surface.ActionableMessage);
    }

    [Fact]
    public void ThePublisherLogsTheEnglishDomainSummaryWhileTheUiDrawsTheLocalizedSentence()
    {
        ApplyReportSurface surface = new(LocalizationFileFixture.Seam(LocalizationFileFixture.ChineseLanguage));
        List<string> logs = [];
        ApplyReportPublisher publisher = new(surface, (_, message) => logs.Add(message));
        ApplyReport report = new();
        report.Applied();

        publisher.Publish(EditStepJumpRouter.Operation, report);

        LocalizationDocument document = LocalizationFileFixture.ParseShipped();
        Assert.Equal(report.ToSummary(EditStepJumpRouter.Operation), logs[0]);
        Assert.NotEqual(logs[0], surface.UiText);
        Assert.Contains(
            document.Text(LocalizationFileFixture.ChineseLanguage, LocalizationKeys.ReportOperationJumpToEditStep),
            surface.UiText);
    }

    [Fact]
    public void TheShippedEnglishSentenceMatchesTheDomainSummary()
    {
        ApplyReportSurface surface = new(LocalizationFileFixture.Seam(LocalizationFileFixture.EnglishLanguage));
        ApplyReport report = new();
        report.Applied();
        report.Warning("WARNING", "$", "warning");
        surface.Publish(EditStepJumpRouter.Operation, report);

        Assert.Equal(report.ToSummary(EditStepJumpRouter.Operation), surface.UiText);
    }

    [Fact]
    public void TheShippedChineseSentenceUsesChineseWordingForEveryLocalizedPart()
    {
        LocalizationDocument document = LocalizationFileFixture.ParseShipped();
        ApplyReportSurface surface = new(LocalizationFileFixture.Seam(LocalizationFileFixture.ChineseLanguage));
        ApplyReport report = new();
        report.Applied();
        report.Warning("WARNING", "$", "warning");
        surface.Publish(EditStepJumpRouter.Operation, report);

        Assert.Contains(
            document.Text(LocalizationFileFixture.ChineseLanguage, LocalizationKeys.ReportOperationJumpToEditStep),
            surface.UiText);
        Assert.Contains(
            document.Text(LocalizationFileFixture.ChineseLanguage, LocalizationKeys.ReportStatusPartial),
            surface.UiText);
        Assert.DoesNotContain(
            document.Text(LocalizationFileFixture.EnglishLanguage, LocalizationKeys.ReportOperationJumpToEditStep),
            surface.UiText);
        Assert.DoesNotContain(
            document.Text(LocalizationFileFixture.EnglishLanguage, LocalizationKeys.ReportStatusPartial),
            surface.UiText);
    }

    [Fact]
    public void AProductionUndoReportDrawsTheShippedChineseKeyedMessage()
    {
        EditCommandHistory history = new();
        ApplyReport report = new();
        Assert.False(history.Undo(report));

        ApplyReportEntry entry = Assert.Single(report.Entries);
        Assert.Equal(LocalizationKeys.ReportMessageUndoEmpty, entry.MessageKey);

        LocalizationDocument document = LocalizationFileFixture.ParseShipped();
        ApplyReportSurface surface = new(
            LocalizationFileFixture.Seam(LocalizationFileFixture.ChineseLanguage));
        surface.Publish("Undo", report);

        string chinese = document.Text(
            LocalizationFileFixture.ChineseLanguage,
            LocalizationKeys.ReportMessageUndoEmpty);
        string english = document.Text(
            LocalizationFileFixture.EnglishLanguage,
            LocalizationKeys.ReportMessageUndoEmpty);
        Assert.Contains(chinese, surface.ActionableMessage);
        Assert.DoesNotContain(english, surface.ActionableMessage);
        Assert.Contains("[" + entry.Code + "]", surface.ActionableMessage);
    }

    private static void AssertStatusKey(string expectedKey, Action<ApplyReport> populate)
    {
        ApplyReport report = new();
        populate(report);

        string text = ApplyReportUiTextComposer.Compose(
            new SlotEchoLocalization(),
            "operation",
            report);

        Assert.Contains("<" + expectedKey + ">", text);
    }

    /// <summary>Seam whose summary keeps one visible slot per argument and whose other answers echo the key.</summary>
    private sealed class SlotEchoLocalization : IEditorLocalization
    {
        private static readonly string Template =
            "<" + LocalizationKeys.ReportSummary + ">{0}|{1}|{2}|{3}|{4}|{5}";

        public string Localize(string key)
        {
            return string.Equals(key, LocalizationKeys.ReportSummary, StringComparison.Ordinal)
                ? Template
                : "<" + key + ">";
        }
    }

    private sealed class ThrowingLocalization : IEditorLocalization
    {
        public string Localize(string key)
        {
            throw new InvalidOperationException("the seam failed");
        }
    }

    /// <summary>Seam that keeps one placeholder per message key so the supplied argument stays observable.</summary>
    private sealed class ReportTemplateLocalization : IEditorLocalization
    {
        public string Localize(string key)
        {
            return string.Equals(key, LocalizationKeys.ReportSummary, StringComparison.Ordinal)
                ? "{0} {1}"
                : "<" + key + ">({0})";
        }
    }

    /// <summary>Seam whose message template names a placeholder the caller never supplies.</summary>
    private sealed class MalformedTemplateLocalization : IEditorLocalization
    {
        public string Localize(string key)
        {
            return string.Equals(key, LocalizationKeys.ReportSummary, StringComparison.Ordinal)
                ? "{0} {1}"
                : "{9}";
        }
    }

    /// <summary>Seam whose answer carries the language it is currently rendering for.</summary>
    private sealed class ReloadingLocalization : IEditorLocalization
    {
        internal ReloadingLocalization(string language)
        {
            Language = language;
        }

        internal string Language { get; set; }

        public string Localize(string key)
        {
            if (string.Equals(key, LocalizationKeys.ReportSummary, StringComparison.Ordinal))
            {
                return "<" + Language + ":" + key + ">{0}|{1}|{2}|{3}|{4}|{5}";
            }

            return "<" + Language + ":" + key + ">";
        }
    }
}