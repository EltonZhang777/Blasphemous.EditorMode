using Blasphemous.EditorMode.Editing;
using Blasphemous.EditorMode.Localization;
using System;

namespace Blasphemous.EditorMode.Diagnostics;

/// <summary>
/// Assembles the Original Objects status paragraph from localized entries instead of English
/// literals.
/// </summary>
/// <remarks>
/// <para>
/// The widget owns the surface and supplies plain values; this composer owns the paragraph
/// template, the sentinel mapping, and the optional last-report tail, so the assembly rule can be
/// exercised without constructing a MonoBehaviour.
/// </para>
/// <para>
/// Session state is mapped by an explicit lookup over <see cref="LevelEditSessionState"/>, never by
/// <see cref="object.ToString"/>, so the enum spelling never reaches the interface. A value the
/// composer does not recognize maps to the not-ready entry, and the room identity and selected
/// display text pass through unchanged as data because they are authored content.
/// </para>
/// <para>
/// No path throws and no path draws a raw key. A missing seam, a throwing lookup, and a template
/// whose placeholders do not match the supplied arguments all degrade to
/// <see cref="EditorLocalizationFallback.MissingText"/> through the shared
/// <see cref="StatusParagraphComposer"/> helpers, which is the literal the ModdingAPI handler
/// itself draws for a key it cannot resolve.
/// </para>
/// </remarks>
internal static class OriginalObjectStatusComposer
{
    /// <summary>
    /// Placeholder slots the shipped paragraph template declares, in draw order: room, session
    /// state, catalog count, visible count, overlap candidate count, selected display text.
    /// </summary>
    internal const int TemplateArgumentCount = 6;

    /// <summary>Builds the Original Objects status paragraph for the supplied surface values.</summary>
    /// <param name="localization">Seam the paragraph and its sentinels resolve through; may be null.</param>
    /// <param name="values">Raw status values, before sentinel mapping or localization.</param>
    internal static string Compose(IEditorLocalization localization, OriginalObjectStatusValues values)
    {
        if (values == null)
            throw new ArgumentNullException(nameof(values));

        string paragraph = StatusParagraphComposer.Format(
            StatusParagraphComposer.Resolve(localization, LocalizationKeys.StatusOriginalParagraph),
            DataOrNone(localization, values.Room),
            SessionState(localization, values.SessionState),
            values.CatalogCount,
            values.VisibleCount,
            values.CandidateCount,
            DataOrNone(localization, values.SelectedDisplayText));

        if (string.IsNullOrEmpty(values.LastReportText))
            return paragraph;

        return paragraph
            + '\n'
            + StatusParagraphComposer.Format(
                StatusParagraphComposer.Resolve(localization, LocalizationKeys.StatusOriginalLast),
                values.LastReportText);
    }

    private static string SessionState(IEditorLocalization localization, LevelEditSessionState? state)
    {
        switch (state)
        {
            case LevelEditSessionState.Clean:
                return StatusParagraphComposer.Resolve(
                    localization,
                    LocalizationKeys.StatusSessionStateClean);
            case LevelEditSessionState.Partial:
                return StatusParagraphComposer.Resolve(
                    localization,
                    LocalizationKeys.StatusSessionStatePartial);
            case LevelEditSessionState.Dirty:
                return StatusParagraphComposer.Resolve(
                    localization,
                    LocalizationKeys.StatusSessionStateDirty);
            case LevelEditSessionState.Failed:
                return StatusParagraphComposer.Resolve(
                    localization,
                    LocalizationKeys.StatusSessionStateFailed);
            default:
                return StatusParagraphComposer.Resolve(
                    localization,
                    LocalizationKeys.StatusSessionStateNotReady);
        }
    }

    private static string DataOrNone(IEditorLocalization localization, string data)
    {
        return string.IsNullOrEmpty(data)
            ? StatusParagraphComposer.Resolve(localization, LocalizationKeys.StatusNone)
            : data;
    }
}

/// <summary>Raw values the Original Objects status paragraph draws, before localization.</summary>
/// <remarks>
/// The widget fills this from the live editor session. A null room or selected display text means
/// the corresponding "no room loaded" or "nothing selected" state, which the composer maps through
/// <see cref="LocalizationKeys.StatusNone"/>; the counts are plain numbers and the last report text,
/// when present, is report or framework content that stays untranslated.
/// </remarks>
internal sealed class OriginalObjectStatusValues
{
    /// <summary>Loaded room identity, or null when no room is loaded.</summary>
    internal string Room { get; set; }

    /// <summary>Session state, or null when no room overlay session exists yet.</summary>
    internal LevelEditSessionState? SessionState { get; set; }

    /// <summary>Number of Original Objects the current catalog can locate.</summary>
    internal int CatalogCount { get; set; }

    /// <summary>Number of Original Objects visible in the current room.</summary>
    internal int VisibleCount { get; set; }

    /// <summary>Number of overlap candidates waiting for a row choice.</summary>
    internal int CandidateCount { get; set; }

    /// <summary>Display text of the selected Original Object, or null when none is selected.</summary>
    internal string SelectedDisplayText { get; set; }

    /// <summary>Report text of the last operation, or null when no report was published yet.</summary>
    internal string LastReportText { get; set; }
}