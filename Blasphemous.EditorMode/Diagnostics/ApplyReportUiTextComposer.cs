using Blasphemous.EditorMode.Editing;
using Blasphemous.EditorMode.Localization;
using System;

namespace Blasphemous.EditorMode.Diagnostics;

/// <summary>
/// Builds the last-report line the editor draws from localized parts, without changing the
/// English domain summary in <see cref="ApplyReport.ToSummary"/>.
/// </summary>
/// <remarks>
/// <para>
/// The shipped sentence has six positional slots in draw order: operation display name, status
/// word, applied count, skipped count, failed count, and diagnostic count. The template owns the
/// order, so a translator may move the operation and the status word without changing this class.
/// </para>
/// <para>
/// Operation identity and operation display text are separate. The caller keeps the stable
/// operation id for identity comparisons; this composer maps that id to a display key and resolves
/// only the display name. An id with no mapped key is drawn as its own text, so an ad-hoc
/// operation label still composes a full sentence instead of a raw localization key.
/// </para>
/// <para>
/// A missing seam, a throwing lookup, and a malformed template all degrade through
/// <see cref="StatusParagraphComposer"/> to <see cref="EditorLocalizationFallback.MissingText"/>;
/// this class adds no second fallback policy and never throws.
/// </para>
/// </remarks>
internal static class ApplyReportUiTextComposer
{
    /// <summary>Placeholder slots the shipped report summary declares, in draw order.</summary>
    internal const int TemplateArgumentCount = 6;

    /// <summary>Builds the localized last-report line for one published report.</summary>
    /// <param name="localization">Seam the sentence, status word, and display name resolve through; may be null.</param>
    /// <param name="operation">Stable operation id, used only to derive the display name.</param>
    /// <param name="report">Report whose counts and severity the sentence describes.</param>
    internal static string Compose(IEditorLocalization localization, string operation, ApplyReport report)
    {
        if (report == null)
            return string.Empty;

        return StatusParagraphComposer.Format(
            StatusParagraphComposer.Resolve(localization, LocalizationKeys.ReportSummary),
            OperationText(localization, operation),
            StatusParagraphComposer.Resolve(localization, StatusKey(report)),
            report.AppliedCount,
            report.SkippedCount,
            report.FailedCount,
            report.DiagnosticCount);
    }

    private static string StatusKey(ApplyReport report)
    {
        if (report.HasErrors)
            return LocalizationKeys.ReportStatusFailed;

        return report.IsPartial
            ? LocalizationKeys.ReportStatusPartial
            : LocalizationKeys.ReportStatusPassed;
    }

    /// <summary>
    /// Resolves and formats one entry's drawn body without the report-code prefix.
    /// </summary>
    /// <remarks>
    /// Only an entry carrying a message key is localized. Framework diagnostics merged into the
    /// report, dependency text, and pure-logic <c>out string error</c> results carry no key and
    /// keep the language their author produced. A key that cannot resolve, a lookup that throws,
    /// and a template whose placeholders do not match its arguments degrade to
    /// <see cref="EditorLocalizationFallback.MissingText"/> through
    /// <see cref="StatusParagraphComposer"/>; a raw key is never drawn.
    /// </remarks>
    internal static string MessageBody(IEditorLocalization localization, ApplyReportEntry entry)
    {
        if (entry == null)
            return string.Empty;

        if (entry.MessageKey == null)
            return entry.Message ?? string.Empty;

        string template = StatusParagraphComposer.Resolve(localization, entry.MessageKey);
        return StatusParagraphComposer.Format(template, entry.MessageArguments);
    }

    private static string OperationText(IEditorLocalization localization, string operation)
    {
        string key = OperationDisplayKey(operation);
        return key == null
            ? operation ?? string.Empty
            : StatusParagraphComposer.Resolve(localization, key);
    }

    /// <summary>
    /// Display key of a stable operation id, or null when the id has no editor-authored name.
    /// </summary>
    /// <remarks>
    /// Every id published through <c>EditorMode.PublishReport</c> has an entry here. The id stays
    /// the identity token used by <see cref="ApplyReportSurface.ClearOperation"/>; only this
    /// display name is localized. An id with no entry is drawn as its own text so an ad-hoc label
    /// still composes a full sentence.
    /// </remarks>
    private static string OperationDisplayKey(string operation)
    {
        switch (operation)
        {
            case "Clear preview":
                return LocalizationKeys.ReportOperationClearPreview;
            case "Copy":
                return LocalizationKeys.ReportOperationCopy;
            case "Creator inventory":
                return LocalizationKeys.ReportOperationCreatorInventory;
            case "Creator source":
                return LocalizationKeys.ReportOperationCreatorSource;
            case "Delete":
                return LocalizationKeys.ReportOperationDelete;
            case "Delete Original Object":
                return LocalizationKeys.ReportOperationDeleteOriginalObject;
            case "Framework reload":
                return LocalizationKeys.ReportOperationFrameworkReload;
            case "Level export":
                return LocalizationKeys.ReportOperationLevelExport;
            case "Level import":
                return LocalizationKeys.ReportOperationLevelImport;
            case "Lock":
                return LocalizationKeys.ReportOperationLock;
            case "Page":
                return LocalizationKeys.ReportOperationPage;
            case "Paste":
                return LocalizationKeys.ReportOperationPaste;
            case "Pick":
                return LocalizationKeys.ReportOperationPick;
            case "Pick at cursor":
                return LocalizationKeys.ReportOperationPickAtCursor;
            case "Pick candidate":
                return LocalizationKeys.ReportOperationPickCandidate;
            case "Place":
                return LocalizationKeys.ReportOperationPlace;
            case "Preview":
                return LocalizationKeys.ReportOperationPreview;
            case "Properties":
                return LocalizationKeys.ReportOperationProperties;
            case "Redo":
                return LocalizationKeys.ReportOperationRedo;
            case "Remove Original Object edit":
                return LocalizationKeys.ReportOperationRemoveOriginalObjectEdit;
            case "Reset":
                return LocalizationKeys.ReportOperationReset;
            case "Resolve Original Object conflict":
                return LocalizationKeys.ReportOperationResolveOriginalObjectConflict;
            case "Room cleanup":
                return LocalizationKeys.ReportOperationRoomCleanup;
            case "Room context refresh":
                return LocalizationKeys.ReportOperationRoomContextRefresh;
            case "Room import":
                return LocalizationKeys.ReportOperationRoomImport;
            case "Select":
                return LocalizationKeys.ReportOperationSelect;
            case "Select candidate":
                return LocalizationKeys.ReportOperationSelectCandidate;
            case "Select Original Object":
                return LocalizationKeys.ReportOperationSelectOriginalObject;
            case "Transform":
                return LocalizationKeys.ReportOperationTransform;
            case "Undo":
                return LocalizationKeys.ReportOperationUndo;
            default:
                return string.Equals(operation, EditStepJumpRouter.Operation, StringComparison.Ordinal)
                    ? LocalizationKeys.ReportOperationJumpToEditStep
                    : null;
        }
    }
}