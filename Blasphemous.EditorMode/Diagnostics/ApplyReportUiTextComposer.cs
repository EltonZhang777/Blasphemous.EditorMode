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
/// A keyed report body keeps the same distinction: a slot that names a page or an operation
/// arrives as a <see cref="ReportTextArgument"/> and is resolved here, when the body is composed,
/// so a translated sentence never formats a domain enum or a stable id.
/// </para>
/// <para>
/// A missing seam, a throwing lookup, an unmapped value, and a malformed template all degrade
/// through <see cref="StatusParagraphComposer"/> to
/// <see cref="EditorLocalizationFallback.MissingText"/>; this class adds no second fallback policy
/// and never throws.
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
    /// keep the language their author produced. A slot named through
    /// <see cref="ReportTextArgument"/> resolves here, when the body is composed, rather than
    /// being captured in the current language when the entry was recorded, so a domain name such
    /// as an operation, a page, or a provenance draws the language selected now. Every other
    /// argument is authored data and is drawn as its own text. A key that cannot resolve, a slot
    /// with no drawn name, a lookup that throws, and a template whose placeholders do not match
    /// its arguments degrade to <see cref="EditorLocalizationFallback.MissingText"/> through
    /// <see cref="StatusParagraphComposer"/>; a raw key is never drawn.
    /// </remarks>
    internal static string MessageBody(IEditorLocalization localization, ApplyReportEntry entry)
    {
        if (entry == null)
            return string.Empty;

        if (entry.MessageKey == null)
            return entry.Message ?? string.Empty;

        string template = StatusParagraphComposer.Resolve(localization, entry.MessageKey);
        return StatusParagraphComposer.Format(
            template,
            DrawnArguments(localization, entry.MessageArguments));
    }

    /// <summary>
    /// Resolves every drawn argument of one body and leaves authored data untouched.
    /// </summary>
    /// <remarks>
    /// Only a <see cref="ReportTextArgument"/> is text the composer owes the player; a framework
    /// diagnostic, a placement id, or a count is data whose identity an operator reads, so it is
    /// passed to the template unchanged.
    /// </remarks>
    private static object[] DrawnArguments(IEditorLocalization localization, object[] arguments)
    {
        if (arguments == null || arguments.Length == 0)
            return arguments;

        object[] drawn = new object[arguments.Length];
        for (int i = 0; i < arguments.Length; i++)
        {
            drawn[i] = arguments[i] is ReportTextArgument text
                ? ResolveText(localization, text)
                : arguments[i];
        }

        return drawn;
    }

    private static string OperationText(IEditorLocalization localization, string operation)
    {
        return ResolveText(localization, ReportTextArgument.Operation(operation));
    }

    /// <summary>Resolves one drawn argument through the one fallback rule this class owns.</summary>
    /// <remarks>
    /// A mapped value resolves through the seam and degrades to the placeholder on a missing seam,
    /// a missing key, or a throwing lookup. A value with no mapped name draws its own authored text
    /// when the caller supplied one - an ad-hoc operation label - so the sentence stays complete;
    /// a value with neither a key nor authored text, such as an unmapped page, draws the same
    /// placeholder a missing key draws.
    /// </remarks>
    private static string ResolveText(IEditorLocalization localization, ReportTextArgument argument)
    {
        if (argument.Key != null)
            return StatusParagraphComposer.Resolve(localization, argument.Key);

        return string.IsNullOrEmpty(argument.UntranslatedText)
            ? EditorLocalizationFallback.MissingText
            : argument.UntranslatedText;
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
    internal static string OperationDisplayKey(string operation)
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

    /// <summary>Display key of an editor page, or null when the page has no captioned name.</summary>
    /// <remarks>
    /// A sentence names a page by its bare name, not by the page control's own caption: the caption
    /// carries the control's prefix (<c>Page: Additions</c>), which reads as a label inside a
    /// sentence. The name entries ship beside the captions and say the same page without it.
    /// </remarks>
    internal static string PageDisplayKey(EditorPage page)
    {
        switch (page)
        {
            case EditorPage.Additions:
                return LocalizationKeys.UiPageAdditionsName;
            case EditorPage.OriginalObjects:
                return LocalizationKeys.UiPageOriginalName;
            default:
                return null;
        }
    }
}