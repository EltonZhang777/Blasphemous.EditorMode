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

    // editor.status.* - labels of the status paragraph.
    internal const string StatusRoom = "editor.status.room";
    internal const string StatusSession = "editor.status.session";
    internal const string StatusSelected = "editor.status.selected";

    // editor.report.* - the recovery report panel that shows apply diagnostics.
    internal const string ReportRecoveryTitle = "editor.report.recovery.title";
    internal const string ReportRecoveryEmpty = "editor.report.recovery.empty";

    // editor.history.* - reserved for the history panel.
    internal const string HistoryTitle = "editor.history.title";
    internal const string HistoryUndo = "editor.history.undo";
    internal const string HistoryRedo = "editor.history.redo";
}