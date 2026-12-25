using Blasphemous.EditorMode.Editing;
using Blasphemous.EditorMode.Localization;
using System;
using System.Globalization;

namespace Blasphemous.EditorMode.Diagnostics;

/// <summary>
/// Assembles the status paragraph - the surface that reports every editor error - from localized
/// entries instead of English literals.
/// </summary>
/// <remarks>
/// <para>
/// The widget that draws the paragraph is a MonoBehaviour and cannot be constructed in the test
/// project, so the assembly rule lives here, outside the engine, where it can be exercised against
/// a fake seam. The composer owns the paragraph template, the sentinel mapping, and the tail that
/// carries the last report text.
/// </para>
/// <para>
/// Each sentinel is mapped by an explicit lookup over values the composer knows, never by
/// <see cref="object.ToString"/> on an enum and never by translating a string in the hope that it is
/// a word. A value the composer does not recognize is passed through unchanged as data: a room key,
/// a placement id, a creator display name, or a clipboard placement id is authored content whose
/// identity an operator reads, so translating it would corrupt the value instead of localizing it.
/// </para>
/// <para>
/// No path throws and no path draws a raw key. A missing seam, a throwing lookup, and a template
/// whose placeholders do not match the supplied arguments all degrade to
/// <see cref="EditorLocalizationFallback.MissingText"/>, which is the literal the ModdingAPI
/// handler itself draws for a key it cannot resolve.
/// </para>
/// </remarks>
internal static class StatusParagraphComposer
{
    /// <summary>
    /// Placeholder slots the shipped paragraph template declares, in draw order: room, session
    /// state, selected placement, locked, dependencies, preview, clipboard, last report.
    /// </summary>
    internal const int TemplateArgumentCount = 8;

    /// <summary>
    /// Status the editor answers when no catalog preview is active. It is a sentinel of the domain
    /// layer, so the composer owns the mapping and the editor never has to know the wording.
    /// </summary>
    private const string PreviewNoneSentinel = "none";

    /// <summary>Status the editor answers when the placement clipboard holds nothing.</summary>
    private const string ClipboardEmptySentinel = "empty";

    /// <summary>Builds the whole status paragraph for the supplied session values.</summary>
    /// <param name="localization">Seam the paragraph and its sentinels resolve through; may be null.</param>
    /// <param name="values">Raw status values, before sentinel mapping or localization.</param>
    internal static string Compose(IEditorLocalization localization, StatusParagraphValues values)
    {
        if (values == null)
            throw new ArgumentNullException(nameof(values));

        return Format(
            Resolve(localization, LocalizationKeys.StatusParagraph),
            DataOrSentinel(localization, values.Room, LocalizationKeys.StatusNone),
            SessionState(localization, values.SessionState),
            DataOrSentinel(localization, values.SelectedPlacementId, LocalizationKeys.StatusNone),
            Locked(localization, values.IsLocked),
            Dependencies(localization, values.DependenciesCompatible),
            KnownOrData(
                localization,
                values.PreviewStatus,
                PreviewNoneSentinel,
                LocalizationKeys.StatusPreviewNone),
            KnownOrData(
                localization,
                values.ClipboardStatus,
                ClipboardEmptySentinel,
                LocalizationKeys.StatusClipboardEmpty),
            DataOrSentinel(localization, values.LastReportText, LocalizationKeys.StatusLastNone));
    }

    /// <summary>Resolves one key into text that is always safe to draw.</summary>
    /// <remarks>
    /// A missing seam answers with <see cref="EditorLocalizationFallback.MissingText"/> directly, and
    /// an answer is normalized through <see cref="EditorLocalizationFallback.Sanitize"/> so an empty
    /// answer, an answer that only repeats the key, and a lookup that throws all draw the same
    /// literal instead of a raw key or an exception.
    /// </remarks>
    internal static string Resolve(IEditorLocalization localization, string key)
    {
        if (localization == null)
            return EditorLocalizationFallback.MissingText;

        try
        {
            return EditorLocalizationFallback.Sanitize(key, localization.Localize(key));
        }
        catch (Exception)
        {
            return EditorLocalizationFallback.MissingText;
        }
    }

    /// <summary>Formats one resolved template, degrading instead of throwing on a shape mismatch.</summary>
    /// <remarks>
    /// The culture is fixed so a translated template's numeric arguments never change with the
    /// machine locale. A template with unbalanced or out-of-range placeholders is a translation
    /// defect; it must not escape as an exception in the middle of a render pass, so it draws
    /// <see cref="EditorLocalizationFallback.MissingText"/> like any other failed lookup.
    /// </remarks>
    internal static string Format(string template, params object[] arguments)
    {
        if (string.IsNullOrEmpty(template))
            return EditorLocalizationFallback.MissingText;

        if (arguments == null || arguments.Length == 0)
            return template;

        try
        {
            return string.Format(CultureInfo.InvariantCulture, template, arguments);
        }
        catch (FormatException)
        {
            return EditorLocalizationFallback.MissingText;
        }
    }

    private static string SessionState(IEditorLocalization localization, LevelEditSessionState? state)
    {
        if (state == null)
            return Resolve(localization, LocalizationKeys.StatusSessionStateNotReady);

        switch (state.Value)
        {
            case LevelEditSessionState.Clean:
                return Resolve(localization, LocalizationKeys.StatusSessionStateClean);
            case LevelEditSessionState.Partial:
                return Resolve(localization, LocalizationKeys.StatusSessionStatePartial);
            case LevelEditSessionState.Dirty:
                return Resolve(localization, LocalizationKeys.StatusSessionStateDirty);
            case LevelEditSessionState.Failed:
                return Resolve(localization, LocalizationKeys.StatusSessionStateFailed);
            default:
                return Resolve(localization, LocalizationKeys.StatusSessionStateNotReady);
        }
    }

    private static string Locked(IEditorLocalization localization, bool? isLocked)
    {
        if (isLocked == null)
            return Resolve(localization, LocalizationKeys.StatusLockedNone);

        return isLocked.Value
            ? Resolve(localization, LocalizationKeys.StatusLockedYes)
            : Resolve(localization, LocalizationKeys.StatusLockedNo);
    }

    private static string Dependencies(IEditorLocalization localization, bool? isCompatible)
    {
        if (isCompatible == null)
            return Resolve(localization, LocalizationKeys.StatusDependencyUnknown);

        return isCompatible.Value
            ? Resolve(localization, LocalizationKeys.StatusDependencyCompatible)
            : Resolve(localization, LocalizationKeys.StatusDependencyBlocked);
    }

    private static string DataOrSentinel(IEditorLocalization localization, string data, string sentinelKey)
    {
        return string.IsNullOrEmpty(data) ? Resolve(localization, sentinelKey) : data;
    }

    private static string KnownOrData(
        IEditorLocalization localization,
        string value,
        string knownSentinel,
        string sentinelKey)
    {
        if (string.IsNullOrEmpty(value) || string.Equals(value, knownSentinel, StringComparison.Ordinal))
            return Resolve(localization, sentinelKey);

        return value;
    }
}

/// <summary>Raw status values the paragraph draws, before sentinel mapping or localization.</summary>
/// <remarks>
/// The widget fills this from the live editor session. A null member means the domain reports the
/// corresponding "no session", "nothing selected", "unknown", or "no report yet" state, which the
/// composer maps through the sentinel key of that state; every other member is either data or a
/// domain sentinel string the composer recognizes.
/// </remarks>
internal sealed class StatusParagraphValues
{
    /// <summary>Loaded room identity, or null when no room is loaded.</summary>
    internal string Room { get; set; }

    /// <summary>Session state, or null when no room overlay session exists yet.</summary>
    internal LevelEditSessionState? SessionState { get; set; }

    /// <summary>Id of the selected placement, or null when nothing is selected.</summary>
    internal string SelectedPlacementId { get; set; }

    /// <summary>Whether the selected placement is locked, or null when nothing is selected.</summary>
    internal bool? IsLocked { get; set; }

    /// <summary>
    /// Whether the runtime dependencies are compatible, or null when the dependency gate has not
    /// produced a status.
    /// </summary>
    internal bool? DependenciesCompatible { get; set; }

    /// <summary>Preview status of the domain layer, either its "none" sentinel or authored data.</summary>
    internal string PreviewStatus { get; set; }

    /// <summary>Clipboard status, either the "empty" sentinel or a clipboard placement id.</summary>
    internal string ClipboardStatus { get; set; }

    /// <summary>Report text of the last operation, or null when no report was published yet.</summary>
    internal string LastReportText { get; set; }
}