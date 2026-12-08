namespace Blasphemous.EditorMode.Localization;

/// <summary>
/// Keys of the shipped localization file <c>resources/localization/Editor Mode.txt</c>, which the
/// existing packaging rule deploys as the mod's <c>localization/Editor Mode.txt</c>.
/// </summary>
/// <remarks>
/// Keys are surface-first dotted lowercase: the surface comes first (<c>editor.ui</c>,
/// <c>editor.status</c>, <c>editor.report</c>, <c>editor.history</c>), and the widget, field, or
/// message within that surface follows. The localization file is the translation glossary, so
/// every constant here needs an entry in every language section of the file, and a key that has
/// shipped is never renamed. The history namespace is reserved for the history panel.
/// </remarks>
internal static class LocalizationKeys
{
    // editor.ui.* - shared chrome that frames the editor surface.
    internal const string UiPageAdditions = "editor.ui.page.additions";
    internal const string UiPageOriginal = "editor.ui.page.original";
    internal const string UiStatusHeader = "editor.ui.status.header";

    // editor.status.* - the status paragraph and the sentinels it draws.
    internal const string StatusParagraph = "editor.status.paragraph";
    internal const string StatusNone = "editor.status.none";
    internal const string StatusLastNone = "editor.status.last.none";
    internal const string StatusSessionStateClean = "editor.status.sessionstate.clean";
    internal const string StatusSessionStatePartial = "editor.status.sessionstate.partial";
    internal const string StatusSessionStateDirty = "editor.status.sessionstate.dirty";
    internal const string StatusSessionStateFailed = "editor.status.sessionstate.failed";
    internal const string StatusSessionStateNotReady = "editor.status.sessionstate.notready";
    internal const string StatusPreviewNone = "editor.status.preview.none";
    internal const string StatusClipboardEmpty = "editor.status.clipboard.empty";
    internal const string StatusDependencyUnknown = "editor.status.dependency.unknown";
    internal const string StatusDependencyCompatible = "editor.status.dependency.compatible";
    internal const string StatusDependencyBlocked = "editor.status.dependency.blocked";
    internal const string StatusLockedNone = "editor.status.locked.none";
    internal const string StatusLockedYes = "editor.status.locked.yes";
    internal const string StatusLockedNo = "editor.status.locked.no";
    internal const string StatusMarkerMore = "editor.status.marker.more";

    // editor.report.* - the recovery report panel that shows apply diagnostics.
    internal const string ReportRecoveryTitle = "editor.report.recovery.title";
    internal const string ReportRecoveryEmpty = "editor.report.recovery.empty";

    // editor.history.* - reserved for the history panel.
    internal const string HistoryTitle = "editor.history.title";
    internal const string HistoryUndo = "editor.history.undo";
    internal const string HistoryRedo = "editor.history.redo";
}