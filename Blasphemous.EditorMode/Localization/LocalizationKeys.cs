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
    internal const string UiPagePrevious = "editor.ui.page.previous";
    internal const string UiPageNext = "editor.ui.page.next";
    internal const string UiPageCounter = "editor.ui.page.counter";

    // editor.ui.catalog.* - the creator catalog panel, its availability reasons, and its statuses.
    internal const string CatalogDetails = "editor.ui.catalog.details";
    internal const string CatalogDetailsRetry = "editor.ui.catalog.details.retry";
    internal const string CatalogDetailsEmpty = "editor.ui.catalog.details.empty";
    internal const string CatalogRegistryEmpty = "editor.ui.catalog.registry.empty";
    internal const string CatalogRegistryUnavailable = "editor.ui.catalog.registry.unavailable";
    internal const string CatalogDiagnostics = "editor.ui.catalog.diagnostics";
    internal const string CatalogStatusUnavailable = "editor.ui.catalog.status.unavailable";
    internal const string CatalogStatusNotRequested = "editor.ui.catalog.status.notrequested";
    internal const string CatalogStatusLoading = "editor.ui.catalog.status.loading";
    internal const string CatalogStatusReady = "editor.ui.catalog.status.ready";
    internal const string CatalogStatusFailed = "editor.ui.catalog.status.failed";
    internal const string CatalogActionAvailable = "editor.ui.catalog.action.available";
    internal const string CatalogActionDisabled = "editor.ui.catalog.action.disabled";
    internal const string CatalogActionUnavailable = "editor.ui.catalog.action.unavailable";
    internal const string CatalogReasonSelect = "editor.ui.catalog.reason.select";
    internal const string CatalogReasonNotLoaded = "editor.ui.catalog.reason.notloaded";
    internal const string CatalogReasonLoading = "editor.ui.catalog.reason.loading";
    internal const string CatalogReasonCancelled = "editor.ui.catalog.reason.cancelled";
    internal const string CatalogReasonInventory = "editor.ui.catalog.reason.inventory";
    internal const string CatalogReasonLoader = "editor.ui.catalog.reason.loader";
    internal const string CatalogReasonModifier = "editor.ui.catalog.reason.modifier";
    internal const string CatalogReasonRegistry = "editor.ui.catalog.reason.registry";
    internal const string CatalogReasonSource = "editor.ui.catalog.reason.source";
    internal const string CatalogReasonSourceRetry = "editor.ui.catalog.reason.sourceretry";
    internal const string CatalogReasonLoadFailure = "editor.ui.catalog.reason.loadfailure";
    internal const string CatalogReasonReadFailure = "editor.ui.catalog.reason.readfailure";
    internal const string CatalogReasonPlacement = "editor.ui.catalog.reason.placement";
    internal const string CatalogPlacementRoomUnloaded = "editor.ui.catalog.placement.room";
    internal const string CatalogPlacementOverlayNotReady = "editor.ui.catalog.placement.overlay";
    internal const string CatalogPreviewSuffix = "editor.ui.catalog.preview.suffix";
    internal const string CatalogTitle = "editor.ui.catalog.title";
    internal const string CatalogSelected = "editor.ui.catalog.selected";
    internal const string CatalogRow = "editor.ui.catalog.row";
    internal const string CatalogPreviewAction = "editor.ui.catalog.preview";
    internal const string CatalogPlaceAction = "editor.ui.catalog.place";

    // editor.ui.action.* - captions of the buttons that command the editor.
    internal const string ActionApply = "editor.ui.action.apply";
    internal const string ActionImport = "editor.ui.action.import";
    internal const string ActionExport = "editor.ui.action.export";
    internal const string ActionUndo = "editor.ui.action.undo";
    internal const string ActionRedo = "editor.ui.action.redo";
    internal const string ActionCopy = "editor.ui.action.copy";
    internal const string ActionPaste = "editor.ui.action.paste";
    internal const string ActionDelete = "editor.ui.action.delete";
    internal const string ActionLock = "editor.ui.action.lock";
    internal const string ActionReset = "editor.ui.action.reset";
    internal const string ActionExit = "editor.ui.action.exit";
    internal const string ActionFreeze = "editor.ui.action.freeze";
    internal const string ActionResume = "editor.ui.action.resume";
    internal const string ActionPick = "editor.ui.action.pick";
    internal const string ActionClear = "editor.ui.action.clear";
    internal const string ActionClose = "editor.ui.action.close";
    internal const string ActionSelect = "editor.ui.action.select";
    internal const string ActionKeep = "editor.ui.action.keep";

    // editor.ui.inspector.* - headings and field captions shared by both editor pages.
    internal const string InspectorSelection = "editor.ui.inspector.selection";
    internal const string InspectorOriginal = "editor.ui.inspector.original";
    internal const string InspectorPosition = "editor.ui.inspector.position";
    internal const string InspectorRotation = "editor.ui.inspector.rotation";
    internal const string InspectorScale = "editor.ui.inspector.scale";
    internal const string InspectorProperties = "editor.ui.inspector.properties";
    internal const string InspectorReadOnly = "editor.ui.inspector.readonly";
    internal const string InspectorOverlapAdditions = "editor.ui.inspector.overlap.additions";

    // editor.ui.original.* - the Original Objects page chrome, inspector, and operation rows.
    internal const string OriginalTitle = "editor.ui.original.title";
    internal const string OriginalCandidatesHeader = "editor.ui.original.candidates.header";
    internal const string OriginalOperationsHeader = "editor.ui.original.operations.header";
    internal const string OriginalOperationsEmpty = "editor.ui.original.operations.empty";
    internal const string OriginalInspectorEmpty = "editor.ui.original.inspector.empty";
    internal const string OriginalInspectorSummary = "editor.ui.original.inspector.summary";
    internal const string OriginalActiveYes = "editor.ui.original.active.yes";
    internal const string OriginalActiveNo = "editor.ui.original.active.no";
    internal const string OriginalActiveTargeted = "editor.ui.original.active.targeted";
    internal const string OriginalEditConflict = "editor.ui.original.edit.conflict";
    internal const string OriginalEditDeletion = "editor.ui.original.edit.deletion";
    internal const string OriginalEditBaseline = "editor.ui.original.edit.baseline";
    internal const string OriginalEditModification = "editor.ui.original.edit.modification";
    internal const string OriginalApplyModify = "editor.ui.original.apply";
    internal const string OriginalRemoveEdit = "editor.ui.original.remove";
    internal const string OriginalOperationModify = "editor.ui.original.operation.modify";
    internal const string OriginalOperationDelete = "editor.ui.original.operation.delete";
    internal const string OriginalOperationImported = "editor.ui.original.operation.imported";
    internal const string OriginalOperationPending = "editor.ui.original.operation.pending";
    internal const string OriginalOperationUnknown = "editor.ui.original.operation.unknown";
    internal const string OriginalOperationLocatable = "editor.ui.original.operation.locatable";
    internal const string OriginalOperationUnlocatable = "editor.ui.original.operation.unlocatable";
    internal const string OriginalOperationConflict = "editor.ui.original.operation.conflict";
    internal const string OriginalOperationType = "editor.ui.original.operation.type";
    internal const string OriginalOperationId = "editor.ui.original.operation.id";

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

    // editor.status.original.* - the Original Objects status paragraph and its report tail.
    internal const string StatusOriginalParagraph = "editor.status.original.paragraph";
    internal const string StatusOriginalLast = "editor.status.original.last";

    // editor.report.* - the recovery report panel that shows apply diagnostics.
    internal const string ReportRecoveryTitle = "editor.report.recovery.title";
    internal const string ReportRecoveryEmpty = "editor.report.recovery.empty";
    internal const string ReportSummary = "editor.report.summary";
    internal const string ReportStatusPassed = "editor.report.status.passed";
    internal const string ReportStatusPartial = "editor.report.status.partial";
    internal const string ReportStatusFailed = "editor.report.status.failed";
    internal const string ReportOperationJumpToEditStep = "editor.report.operation.jumptoeditstep";

    // editor.history.* - reserved for the history panel.
    internal const string HistoryTitle = "editor.history.title";
    internal const string HistoryUndo = "editor.history.undo";
    internal const string HistoryRedo = "editor.history.redo";
    internal const string HistoryOpen = "editor.history.open";
    internal const string HistoryClose = "editor.history.close";

    // editor.history.step.* - humanized labels for the stable step kinds, plus the row template.
    internal const string HistoryStepRow = "editor.history.step.row";
    internal const string HistoryStepPlace = "editor.history.step.place";
    internal const string HistoryStepPaste = "editor.history.step.paste";
    internal const string HistoryStepCopy = "editor.history.step.copy";
    internal const string HistoryStepPick = "editor.history.step.pick";
    internal const string HistoryStepLock = "editor.history.step.lock";
    internal const string HistoryStepTransform = "editor.history.step.transform";
    internal const string HistoryStepProperty = "editor.history.step.property";
    internal const string HistoryStepProperties = "editor.history.step.properties";
    internal const string HistoryStepDelete = "editor.history.step.delete";
    internal const string HistoryStepModifyOriginal = "editor.history.step.modifyoriginal";
    internal const string HistoryStepEditOriginalProperties = "editor.history.step.editoriginalproperties";
    internal const string HistoryStepDeleteOriginal = "editor.history.step.deleteoriginal";
    internal const string HistoryStepResolveConflict = "editor.history.step.resolveconflict";
    internal const string HistoryStepRemoveOriginalEdit = "editor.history.step.removeoriginaledit";
    internal const string HistoryStepOther = "editor.history.step.other";

    // editor.history.marker.* - the stable cursor-position marker, independent of the rows.
    internal const string HistoryMarkerEmpty = "editor.history.marker.empty";
    internal const string HistoryMarkerBeforeFirst = "editor.history.marker.beforefirst";
    internal const string HistoryMarkerCurrent = "editor.history.marker.current";
}