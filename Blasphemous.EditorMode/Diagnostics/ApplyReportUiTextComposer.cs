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
    /// <see cref="EditStepJumpRouter.Operation"/> is the only stable operation id that reaches the
    /// UI surface today. Do not add an entry here for an id that cannot reach the surface; those
    /// ids would become dead translations.
    /// </remarks>
    private static string OperationDisplayKey(string operation)
    {
        return string.Equals(operation, EditStepJumpRouter.Operation, StringComparison.Ordinal)
            ? LocalizationKeys.ReportOperationJumpToEditStep
            : null;
    }
}