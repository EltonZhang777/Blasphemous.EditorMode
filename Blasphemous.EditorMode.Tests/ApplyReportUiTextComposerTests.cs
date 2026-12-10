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

    [Fact]
    public void PageCommandRefusalResolvesTheOperationAndPageNamesThroughTheSeam()
    {
        ApplyReportSurface surface = new(new PageCommandLocalization());
        ApplyReport report = PageCommandRefusal(EditorPage.OriginalObjects, "Delete Original Object");
        surface.Publish("Delete Original Object", report);

        Assert.Equal(
            "[" + ReportCodes.PageCommandUnavailable + "] <"
            + LocalizationKeys.ReportOperationDeleteOriginalObject + ">|<"
            + LocalizationKeys.UiPageOriginalName + ">",
            surface.ActionableMessage);
        Assert.DoesNotContain("Delete Original Object", surface.ActionableMessage);
        Assert.DoesNotContain(EditorPage.OriginalObjects.ToString(), surface.ActionableMessage);

        ApplyReportEntry entry = Assert.Single(report.Entries);
        Assert.Equal(EditorPage.OriginalObjects.ToString(), entry.Location);
        Assert.Equal(LocalizationKeys.ReportMessagePageCommandUnavailable, entry.MessageKey);
        Assert.Contains("Delete Original Object", entry.Message);
    }

    [Fact]
    public void PageCommandRefusalResolvesAgainWhenTheLanguageChangesWithoutRepublishing()
    {
        LanguagePageCommandLocalization localization = new("en");
        ApplyReportSurface surface = new(localization);
        surface.Publish(
            "Select Original Object",
            PageCommandRefusal(EditorPage.Additions, "Select Original Object"));

        string english = surface.ActionableMessage;
        localization.Language = "zh";
        string chinese = surface.ActionableMessage;

        Assert.Contains("<en:" + LocalizationKeys.ReportOperationSelectOriginalObject + ">", english);
        Assert.Contains("<en:" + LocalizationKeys.UiPageAdditionsName + ">", english);
        Assert.Contains("<zh:" + LocalizationKeys.ReportOperationSelectOriginalObject + ">", chinese);
        Assert.Contains("<zh:" + LocalizationKeys.UiPageAdditionsName + ">", chinese);
        Assert.DoesNotContain("<en:", chinese);
    }

    [Fact]
    public void PageCommandRefusalDrawsTheShippedChineseNamesForEveryPageAndRefusedOperation()
    {
        LocalizationDocument document = LocalizationFileFixture.ParseShipped();
        ApplyReportSurface surface = new(
            LocalizationFileFixture.Seam(LocalizationFileFixture.ChineseLanguage));
        // Every stable operation id that can reach the refusal: the ten Additions commands refused
        // on the Original Objects page and the four Original Objects commands refused on Additions.
        (string Operation, string Key)[] operations =
        {
            ("Clear preview", LocalizationKeys.ReportOperationClearPreview),
            ("Copy", LocalizationKeys.ReportOperationCopy),
            ("Delete", LocalizationKeys.ReportOperationDelete),
            ("Delete Original Object", LocalizationKeys.ReportOperationDeleteOriginalObject),
            ("Lock", LocalizationKeys.ReportOperationLock),
            ("Paste", LocalizationKeys.ReportOperationPaste),
            ("Pick", LocalizationKeys.ReportOperationPick),
            ("Pick at cursor", LocalizationKeys.ReportOperationPickAtCursor),
            ("Place", LocalizationKeys.ReportOperationPlace),
            ("Preview", LocalizationKeys.ReportOperationPreview),
            ("Remove Original Object edit", LocalizationKeys.ReportOperationRemoveOriginalObjectEdit),
            ("Resolve Original Object conflict", LocalizationKeys.ReportOperationResolveOriginalObjectConflict),
            ("Select", LocalizationKeys.ReportOperationSelect),
            ("Select Original Object", LocalizationKeys.ReportOperationSelectOriginalObject),
        };
        EditorPage[] pages = { EditorPage.Additions, EditorPage.OriginalObjects };

        foreach (EditorPage page in pages)
        {
            string pageKey = page == EditorPage.Additions
                ? LocalizationKeys.UiPageAdditionsName
                : LocalizationKeys.UiPageOriginalName;
            string pageName = document.Text(LocalizationFileFixture.ChineseLanguage, pageKey);
            foreach ((string operation, string operationKey) in operations)
            {
                surface.Publish(operation, PageCommandRefusal(page, operation));
                string message = surface.ActionableMessage;
                string operationName = document.Text(
                    LocalizationFileFixture.ChineseLanguage,
                    operationKey);

                Assert.Equal(
                    "[" + ReportCodes.PageCommandUnavailable + "] "
                    + StatusParagraphComposer.Format(
                        document.Text(
                            LocalizationFileFixture.ChineseLanguage,
                            LocalizationKeys.ReportMessagePageCommandUnavailable),
                        operationName,
                        pageName),
                    message);
                Assert.Contains(operationName, surface.UiText);
                Assert.DoesNotContain(
                    document.Text(LocalizationFileFixture.EnglishLanguage, operationKey),
                    message);
                Assert.DoesNotContain(page.ToString(), message);
                Assert.DoesNotContain(EditorLocalizationFallback.MissingText, message);
            }
        }
    }

    [Fact]
    public void PageCommandRefusalKeepsTheShippedEnglishMeaningAndPlaceholderOrder()
    {
        LocalizationDocument document = LocalizationFileFixture.ParseShipped();
        ApplyReportSurface surface = new(
            LocalizationFileFixture.Seam(LocalizationFileFixture.EnglishLanguage));
        surface.Publish(
            "Select Original Object",
            PageCommandRefusal(EditorPage.Additions, "Select Original Object"));

        Assert.Equal(
            "[" + ReportCodes.PageCommandUnavailable + "] "
            + StatusParagraphComposer.Format(
                document.Text(
                    LocalizationFileFixture.EnglishLanguage,
                    LocalizationKeys.ReportMessagePageCommandUnavailable),
                document.Text(
                    LocalizationFileFixture.EnglishLanguage,
                    LocalizationKeys.ReportOperationSelectOriginalObject),
                document.Text(
                    LocalizationFileFixture.EnglishLanguage,
                    LocalizationKeys.UiPageAdditionsName)),
            surface.ActionableMessage);
        Assert.True(
            surface.ActionableMessage.IndexOf(
                "Select Original Object",
                StringComparison.Ordinal)
            < surface.ActionableMessage.IndexOf("Additions", StringComparison.Ordinal));
        Assert.DoesNotContain("Page: Additions", surface.ActionableMessage);
    }

    [Fact]
    public void APageCommandRefusalWithoutASeamDrawsThePlaceholderInsteadOfTheRawKey()
    {
        ApplyReportSurface surface = new();
        surface.Publish(
            "Delete Original Object",
            PageCommandRefusal(EditorPage.OriginalObjects, "Delete Original Object"));

        Assert.Equal(
            "[" + ReportCodes.PageCommandUnavailable + "] " + EditorLocalizationFallback.MissingText,
            surface.ActionableMessage);
        Assert.DoesNotContain(
            LocalizationKeys.ReportMessagePageCommandUnavailable,
            surface.ActionableMessage);
        Assert.DoesNotContain(EditorPage.OriginalObjects.ToString(), surface.ActionableMessage);
    }

    [Fact]
    public void APageCommandRefusalWithAThrowingLookupDrawsThePlaceholder()
    {
        ApplyReportSurface surface = new(new ThrowingLocalization());
        surface.Publish(
            "Delete Original Object",
            PageCommandRefusal(EditorPage.OriginalObjects, "Delete Original Object"));

        Assert.Equal(
            "[" + ReportCodes.PageCommandUnavailable + "] " + EditorLocalizationFallback.MissingText,
            surface.ActionableMessage);
    }

    [Fact]
    public void AMissingDisplayKeyNameDrawsThePlaceholderInsideTheWholeSentence()
    {
        ApplyReportSurface surface = new(new MissingNameLocalization());
        surface.Publish(
            "Delete Original Object",
            PageCommandRefusal(EditorPage.Additions, "Delete Original Object"));

        Assert.Equal(
            "[" + ReportCodes.PageCommandUnavailable + "] "
            + EditorLocalizationFallback.MissingText + "|" + EditorLocalizationFallback.MissingText,
            surface.ActionableMessage);
        Assert.DoesNotContain(LocalizationKeys.ReportOperationDeleteOriginalObject, surface.ActionableMessage);
        Assert.DoesNotContain(LocalizationKeys.UiPageAdditionsName, surface.ActionableMessage);
    }

    [Fact]
    public void APageWithoutACaptionStillComposesTheWholeSentenceWithThePlaceholder()
    {
        ApplyReportSurface surface = new(new PageCommandLocalization());
        ApplyReport report = PageCommandRefusal((EditorPage)42, "Delete Original Object");
        surface.Publish("Delete Original Object", report);

        Assert.Equal(
            "[" + ReportCodes.PageCommandUnavailable + "] <"
            + LocalizationKeys.ReportOperationDeleteOriginalObject + ">|"
            + EditorLocalizationFallback.MissingText,
            surface.ActionableMessage);
        Assert.DoesNotContain("42", surface.ActionableMessage);
        Assert.Equal("42", Assert.Single(report.Entries).Location);
    }

    [Fact]
    public void AnOperationWithoutADisplayNameFallsBackToItsLabelInsideTheRefusal()
    {
        ApplyReportSurface surface = new(new PageCommandLocalization());
        surface.Publish(
            "Ad-hoc operation",
            PageCommandRefusal(EditorPage.Additions, "Ad-hoc operation"));

        Assert.Equal(
            "[" + ReportCodes.PageCommandUnavailable + "] Ad-hoc operation|<"
            + LocalizationKeys.UiPageAdditionsName + ">",
            surface.ActionableMessage);
    }

    [Fact]
    public void AKeyedArgumentResolvesThroughTheSeamBeforeTheSentenceIsFormatted()
    {
        ApplyReport report = new();
        report.WarningKey(
            "WARNING_CODE",
            "location",
            "English log text",
            LocalizationKeys.ReportMessageOriginalProvenanceExcluded,
            ReportTextArgument.Keyed(LocalizationKeys.ReportMessageUndoEmpty));

        string text = ApplyReportUiTextComposer.MessageBody(
            new DrawnSlotTemplateLocalization(),
            report.Entries[0]);

        Assert.Equal("[<" + LocalizationKeys.ReportMessageUndoEmpty + ">]", text);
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

    /// <summary>
    /// Records the page-command refusal the way the editor does: page and operation identity stay
    /// in the location and the English log body, and the drawn slots carry their mapped names.
    /// </summary>
    private static ApplyReport PageCommandRefusal(EditorPage page, string operation)
    {
        ApplyReport report = new();
        report.WarningKey(
            ReportCodes.PageCommandUnavailable,
            page.ToString(),
            "The " + operation + " command is unavailable on the " + page + " page.",
            LocalizationKeys.ReportMessagePageCommandUnavailable,
            ReportTextArgument.Operation(operation),
            ReportTextArgument.Page(page));
        return report;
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

    /// <summary>Seam that keeps the exclusion sentence's slot and echoes every other key.</summary>
    private sealed class DrawnSlotTemplateLocalization : IEditorLocalization
    {
        public string Localize(string key)
        {
            return string.Equals(
                key,
                LocalizationKeys.ReportMessageOriginalProvenanceExcluded,
                StringComparison.Ordinal)
                ? "[{0}]"
                : "<" + key + ">";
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

    /// <summary>Seam whose refusal template keeps one visible slot per argument and echoes every name key.</summary>
    private sealed class PageCommandLocalization : IEditorLocalization
    {
        public string Localize(string key)
        {
            return string.Equals(
                key,
                LocalizationKeys.ReportMessagePageCommandUnavailable,
                StringComparison.Ordinal)
                ? "{0}|{1}"
                : "<" + key + ">";
        }
    }

    /// <summary>Seam whose refusal template and drawn-name keys both carry the current language.</summary>
    private sealed class LanguagePageCommandLocalization : IEditorLocalization
    {
        internal LanguagePageCommandLocalization(string language)
        {
            Language = language;
        }

        internal string Language { get; set; }

        public string Localize(string key)
        {
            return string.Equals(
                key,
                LocalizationKeys.ReportMessagePageCommandUnavailable,
                StringComparison.Ordinal)
                ? "<" + Language + ">{0}|{1}"
                : "<" + Language + ":" + key + ">";
        }
    }

    /// <summary>Seam that knows the refusal template but answers no drawn-name key.</summary>
    private sealed class MissingNameLocalization : IEditorLocalization
    {
        public string Localize(string key)
        {
            return string.Equals(
                key,
                LocalizationKeys.ReportMessagePageCommandUnavailable,
                StringComparison.Ordinal)
                ? "{0}|{1}"
                : null;
        }
    }
}