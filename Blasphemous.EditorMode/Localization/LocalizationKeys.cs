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
    // Bare page names drawn inside report sentences; the captions above carry the control prefix.
    internal const string UiPageAdditionsName = "editor.ui.page.additions.name";
    internal const string UiPageOriginalName = "editor.ui.page.original.name";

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
    internal const string ReportOperationClearPreview = "editor.report.operation.clearpreview";
    internal const string ReportOperationCopy = "editor.report.operation.copy";
    internal const string ReportOperationCreatorInventory = "editor.report.operation.creatorinventory";
    internal const string ReportOperationCreatorSource = "editor.report.operation.creatorsource";
    internal const string ReportOperationDelete = "editor.report.operation.delete";
    internal const string ReportOperationDeleteOriginalObject = "editor.report.operation.deleteoriginalobject";
    internal const string ReportOperationFrameworkReload = "editor.report.operation.frameworkreload";
    internal const string ReportOperationJumpToEditStep = "editor.report.operation.jumptoeditstep";
    internal const string ReportOperationLevelExport = "editor.report.operation.levelexport";
    internal const string ReportOperationLevelImport = "editor.report.operation.levelimport";
    internal const string ReportOperationLock = "editor.report.operation.lock";
    internal const string ReportOperationPage = "editor.report.operation.page";
    internal const string ReportOperationPaste = "editor.report.operation.paste";
    internal const string ReportOperationPick = "editor.report.operation.pick";
    internal const string ReportOperationPickAtCursor = "editor.report.operation.pickatcursor";
    internal const string ReportOperationPickCandidate = "editor.report.operation.pickcandidate";
    internal const string ReportOperationPlace = "editor.report.operation.place";
    internal const string ReportOperationPreview = "editor.report.operation.preview";
    internal const string ReportOperationProperties = "editor.report.operation.properties";
    internal const string ReportOperationRedo = "editor.report.operation.redo";
    internal const string ReportOperationRemoveOriginalObjectEdit = "editor.report.operation.removeoriginalobjectedit";
    internal const string ReportOperationReset = "editor.report.operation.reset";
    internal const string ReportOperationResolveOriginalObjectConflict = "editor.report.operation.resolveoriginalobjectconflict";
    internal const string ReportOperationRoomCleanup = "editor.report.operation.roomcleanup";
    internal const string ReportOperationRoomContextRefresh = "editor.report.operation.roomcontextrefresh";
    internal const string ReportOperationRoomImport = "editor.report.operation.roomimport";
    internal const string ReportOperationSelect = "editor.report.operation.select";
    internal const string ReportOperationSelectCandidate = "editor.report.operation.selectcandidate";
    internal const string ReportOperationSelectOriginalObject = "editor.report.operation.selectoriginalobject";
    internal const string ReportOperationTransform = "editor.report.operation.transform";
    internal const string ReportOperationUndo = "editor.report.operation.undo";

    // editor.report.provenance.* - drawn names of the provenance classes an Original Object
    // snapshot can carry. The enum keeps its identity in diagnostics; only the sentence the player
    // reads resolves a name, at render time, through the seam.
    internal const string ReportProvenanceBaseline = "editor.report.provenance.baseline";
    internal const string ReportProvenanceLevelFramework = "editor.report.provenance.levelframework";
    internal const string ReportProvenanceEditorMode = "editor.report.provenance.editormode";
    internal const string ReportProvenanceLevelFrameworkExtended = "editor.report.provenance.levelframeworkextended";
    internal const string ReportProvenanceThirdParty = "editor.report.provenance.thirdparty";
    internal const string ReportProvenancePostBaseline = "editor.report.provenance.postbaseline";
    internal const string ReportProvenanceClone = "editor.report.provenance.clone";
    internal const string ReportProvenanceUnknown = "editor.report.provenance.unknown";

    // editor.report.message.* - drawn bodies of editor-authored report entries. Framework,
    // dependency, and pure-logic text carries no key and stays in the author's language.
    internal const string ReportMessageAdditionsCandidateUnavailable = "editor.report.message.additionscandidateunavailable";
    internal const string ReportMessageChangingCreatorPreviewFailed = "editor.report.message.changingcreatorpreviewfailed";
    internal const string ReportMessageCreatorCatalogNotReady = "editor.report.message.creatorcatalognotready";
    internal const string ReportMessageCreatorInventoryEmpty =
        "editor.report.message.creatorinventoryempty";
    internal const string ReportMessageCreatorInventoryFailed =
        "editor.report.message.creatorinventoryfailed";
    internal const string ReportMessageCreatorInventoryMissingCollection =
        "editor.report.message.creatorinventorymissingcollection";
    internal const string ReportMessageCreatorInventoryNoEntryCollection =
        "editor.report.message.creatorinventorynoentrycollection";
    internal const string ReportMessageCreatorInventoryReaderNotSupplied =
        "editor.report.message.creatorinventoryreadernotsupplied";
    internal const string ReportMessageCreatorInventorySummary =
        "editor.report.message.creatorinventorysummary";
    internal const string ReportMessageCreatorLoaderMissing =
        "editor.report.message.creatorloadermissing";
    internal const string ReportMessageCreatorModifierMissing =
        "editor.report.message.creatormodifiermissing";
    internal const string ReportMessageCreatorPreviewCreationFailed = "editor.report.message.creatorpreviewcreationfailed";
    internal const string ReportMessageCreatorPreviewGameplayAffecting = "editor.report.message.creatorpreviewgameplayaffecting";
    internal const string ReportMessageCreatorPreviewInventoryMissing = "editor.report.message.creatorpreviewinventorymissing";
    internal const string ReportMessageCreatorPreviewNotIsolated = "editor.report.message.creatorpreviewnotisolated";
    internal const string ReportMessageCreatorPreviewSourceFactoryUnavailable = "editor.report.message.creatorpreviewsourcefactoryunavailable";
    internal const string ReportMessageCreatorRegistryEntryInvalid = "editor.report.message.creatorregistryentryinvalid";
    internal const string ReportMessageCreatorSourceLoadCouldNotStart = "editor.report.message.creatorsourceloadcouldnotstart";
    internal const string ReportMessageCreatorSourceLoadFailedDetail = "editor.report.message.creatorsourceloadfaileddetail";
    internal const string ReportMessageCreatorSourceLoadInterrupted = "editor.report.message.creatorsourceloadinterrupted";
    internal const string ReportMessageCreatorSourceLoadNoEnumerator = "editor.report.message.creatorsourceloadnoenumerator";
    internal const string ReportMessageCreatorSourceNoObject = "editor.report.message.creatorsourcenoobject";
    internal const string ReportMessageCreatorSourceReadFailed = "editor.report.message.creatorsourcereadfailed";
    internal const string ReportMessageCursorLookupFailed = "editor.report.message.cursorlookupfailed";
    internal const string ReportMessageCursorNoPlacement = "editor.report.message.cursornoplacement";
    internal const string ReportMessageFlowRecovered = "editor.report.message.flowrecovered";
    internal const string ReportMessageFlowRecoveryFailed = "editor.report.message.flowrecoveryfailed";
    internal const string ReportMessageFlowRetrying = "editor.report.message.flowretrying";
    internal const string ReportMessageNoEditableOverlay = "editor.report.message.noeditableoverlay";
    internal const string ReportMessageOriginalCandidateUnavailable = "editor.report.message.originalcandidateunavailable";
    internal const string ReportMessageOriginalOperationTargetUnavailable = "editor.report.message.originaloperationtargetunavailable";
    internal const string ReportMessagePageCommandUnavailable = "editor.report.message.pagecommandunavailable";
    internal const string ReportMessagePickNoSelection = "editor.report.message.picknoselection";
    internal const string ReportMessagePickPointerOverEditor = "editor.report.message.pickpointerovereditor";
    internal const string ReportMessagePlacementNotReady = "editor.report.message.placementnotready";
    internal const string ReportMessagePreviewDiscardFailed = "editor.report.message.previewdiscardfailed";
    internal const string ReportMessagePreviousPreviewNotDiscarded = "editor.report.message.previouspreviewnotdiscarded";
    internal const string ReportMessageRedoEmpty = "editor.report.message.redoempty";
    internal const string ReportMessageRoomContextNoEffectsStore = "editor.report.message.roomcontextnoeffectsstore";
    internal const string ReportMessageSelectLocatableOriginal = "editor.report.message.selectlocatableoriginal";
    internal const string ReportMessageTransformNineValues = "editor.report.message.transformninevalues";
    internal const string ReportMessageUndoEmpty = "editor.report.message.undoempty";

    internal const string ReportMessageOriginalModificationRequired = "editor.report.message.originalmodificationrequired";
    internal const string ReportMessageOriginalLiveProjectionUnavailable = "editor.report.message.originalliveprojectionunavailable";
    internal const string ReportMessageOriginalModifierUnresolved = "editor.report.message.originalmodifierunresolved";
    internal const string ReportMessageOriginalModifierUnavailable = "editor.report.message.originalmodifierunavailable";
    internal const string ReportMessageOriginalStateCaptureFailed = "editor.report.message.originalstatecapturefailed";
    internal const string ReportMessageOriginalBaseModifierFailed = "editor.report.message.originalbasemodifierfailed";
    internal const string ReportMessageOriginalModifierFailed = "editor.report.message.originalmodifierfailed";
    internal const string ReportMessageOriginalLiveStateRestoreFailed = "editor.report.message.originallivestaterestorefailed";
    internal const string ReportMessagePlacementOrCreatorInvalid = "editor.report.message.placementorcreatorinvalid";
    internal const string ReportMessageCreatorNoPositionEditing = "editor.report.message.creatornopositionediting";
    internal const string ReportMessageCreatorNoRotationEditing = "editor.report.message.creatornorotationediting";
    internal const string ReportMessageCreatorNoScaleEditing = "editor.report.message.creatornoscaleediting";
    internal const string ReportMessageTransformRequired = "editor.report.message.transformrequired";
    internal const string ReportMessageTransformFiniteRequired = "editor.report.message.transformfiniterequired";
    internal const string ReportMessageConditionFormat = "editor.report.message.conditionformat";
    internal const string ReportMessageConditionKindUnsupported = "editor.report.message.conditionkindunsupported";
    internal const string ReportMessageConditionValueBlank = "editor.report.message.conditionvalueblank";
    internal const string ReportMessageCreatorPropertyUnsupported = "editor.report.message.creatorpropertyunsupported";
    internal const string ReportMessageCreatorRegistryUnavailableAdditionsPreserved = "editor.report.message.creatorregistryunavailableadditionspreserved";
    internal const string ReportMessageCreatorUnresolvedRegistryUnavailable = "editor.report.message.creatorunresolvedregistryunavailable";
    internal const string ReportMessageRoundTripSessionsRequired = "editor.report.message.roundtripsessionsrequired";
    internal const string ReportMessageRoundTripRoomIdentityChanged = "editor.report.message.roundtriproomidentitychanged";
    internal const string ReportMessageRoundTripPlacementCountChanged = "editor.report.message.roundtripplacementcountchanged";
    internal const string ReportMessageRoundTripPlacementIdentityLost = "editor.report.message.roundtripplacementidentitylost";
    internal const string ReportMessageRoundTripPlacementStateChanged = "editor.report.message.roundtripplacementstatechanged";
    internal const string ReportMessageSnapshotStoreUnavailableNoReload = "editor.report.message.snapshotstoreunavailablenoreload";
    internal const string ReportMessageSnapshotRoomKeyRequired = "editor.report.message.snapshotroomkeyrequired";
    internal const string ReportMessageSnapshotDocumentRequired = "editor.report.message.snapshotdocumentrequired";
    internal const string ReportMessageSnapshotCaptureFailed = "editor.report.message.snapshotcapturefailed";
    internal const string ReportMessageSnapshotReloadFailed = "editor.report.message.snapshotreloadfailed";
    internal const string ReportMessageSnapshotRestoredCommitted = "editor.report.message.snapshotrestoredcommitted";
    internal const string ReportMessageSnapshotRestoreFailedRestart = "editor.report.message.snapshotrestorefailedrestart";
    internal const string ReportMessageSnapshotReloadNoSnapshot = "editor.report.message.snapshotreloadnosnapshot";
    internal const string ReportMessageSnapshotReloadMatchCount = "editor.report.message.snapshotreloadmatchcount";
    internal const string ReportMessageSnapshotStoreUnavailable = "editor.report.message.snapshotstoreunavailable";
    internal const string ReportMessageOriginalCaptureNoLevelKey = "editor.report.message.originalcapturenolevelkey";
    internal const string ReportMessageOriginalCaptureFailed = "editor.report.message.originalcapturefailed";

    internal const string ReportMessageRoomIdentityRequired = "editor.report.message.roomidentityrequired";
    internal const string ReportMessageLevelExportFileRequired = "editor.report.message.levelexportfilerequired";
    internal const string ReportMessageLevelExportRoomMismatch = "editor.report.message.levelexportroommismatch";
    internal const string ReportMessageLevelExportNotImportable = "editor.report.message.levelexportnotimportable";
    internal const string ReportMessageCreatorSourceUnavailableRetained = "editor.report.message.creatorsourceunavailableretained";
    internal const string ReportMessageCreatorLoaderMissingRetained = "editor.report.message.creatorloadermissingretained";
    internal const string ReportMessagePlacementIdDuplicatedRetained = "editor.report.message.placementidduplicatedretained";
    internal const string ReportMessageLegacyOriginalTypePreserved = "editor.report.message.legacyoriginaltypepreserved";
    internal const string ReportMessagePlacementRequired = "editor.report.message.placementrequired";
    internal const string ReportMessageOnlyEditablePlacementsEditable = "editor.report.message.onlyeditableplacementseditable";
    internal const string ReportMessagePlacementIdExists = "editor.report.message.placementidexists";
    internal const string ReportMessagePlacementNotEditable = "editor.report.message.placementnoteditable";
    internal const string ReportMessagePlacementNotInSession = "editor.report.message.placementnotinsession";
    internal const string ReportMessageOriginalNotRemovable = "editor.report.message.originalnotremovable";
    internal const string ReportMessageOriginalConflictResolveBeforeEdit = "editor.report.message.originalconflictresolvebeforeedit";
    internal const string ReportMessageOriginalIdentityRequired = "editor.report.message.originalidentityrequired";
    internal const string ReportMessageOriginalConflictCannotRestore = "editor.report.message.originalconflictcannotrestore";
    internal const string ReportMessageOriginalConflictCannotRestoreImported = "editor.report.message.originalconflictcannotrestoreimported";
    internal const string ReportMessageOriginalImportedRemainingMissing = "editor.report.message.originalimportedremainingmissing";
    internal const string ReportMessageOriginalOperationMissing = "editor.report.message.originaloperationmissing";
    internal const string ReportMessageOriginalConflictResolveBeforeRemoval = "editor.report.message.originalconflictresolvebeforeremoval";
    internal const string ReportMessageOriginalChosenOperationRequired = "editor.report.message.originalchosenoperationrequired";
    internal const string ReportMessageOriginalChosenOperationMissing = "editor.report.message.originalchosenoperationmissing";
    internal const string ReportMessageOriginalNoUnresolvedConflict = "editor.report.message.originalnounresolvedconflict";
    internal const string ReportMessageOriginalNotImportedConflict = "editor.report.message.originalnotimportedconflict";
    internal const string ReportMessageFailedSessionCannotExport = "editor.report.message.failedsessioncannotexport";
    internal const string ReportMessageExportFailedPreviousKept = "editor.report.message.exportfailedpreviouskept";
    internal const string ReportMessageOriginalModificationTypeAndIdRequired = "editor.report.message.originalmodificationtypeandidrequired";
    internal const string ReportMessageOriginalDeletionIdentityRequired = "editor.report.message.originaldeletionidentityrequired";

    internal const string ReportMessageNoAdditionsCandidatesAtPointer = "editor.report.message.noadditionscandidatesatpointer";
    internal const string ReportMessageSelectedAdditionsCandidateGone = "editor.report.message.selectedadditionscandidategone";
    internal const string ReportMessageCreatorUnavailableUnsupported = "editor.report.message.creatorunavailableunsupported";
    internal const string ReportMessageRuntimeFactorySourceUnsupported = "editor.report.message.runtimefactorysourceunsupported";
    internal const string ReportMessageRuntimeFactoryNoEditableProjection = "editor.report.message.runtimefactorynoeditableprojection";
    internal const string ReportMessageOnlyLiveProjectionsSelectable = "editor.report.message.onlyliveprojectionsselectable";
    internal const string ReportMessageOriginalViaOriginalPage = "editor.report.message.originalviaoriginalpage";
    internal const string ReportMessageOnlyCurrentSessionPlacementsProjected = "editor.report.message.onlycurrentsessionplacementsprojected";
    internal const string ReportMessageExistingProjectionNotLive = "editor.report.message.existingprojectionnotlive";
    internal const string ReportMessageAdopterInvalidReconciliation = "editor.report.message.adopterinvalidreconciliation";
    internal const string ReportMessageFactoryInvalidReconciliation = "editor.report.message.factoryinvalidreconciliation";
    internal const string ReportMessageLockedPlacementCannotMove = "editor.report.message.lockedplacementcannotmove";
    internal const string ReportMessageLockedPlacementCannotEdit = "editor.report.message.lockedplacementcannotedit";
    internal const string ReportMessagePropertyKeyUnsupported = "editor.report.message.propertykeyunsupported";
    internal const string ReportMessageOnlyEditablePlacementsRemovable = "editor.report.message.onlyeditableplacementsremovable";
    internal const string ReportMessageLockedPlacementCannotRemove = "editor.report.message.lockedplacementcannotremove";
    internal const string ReportMessageRegistryUnavailableCannotRemove = "editor.report.message.registryunavailablecannotremove";
    internal const string ReportMessageProjectionNoSessionPlacement = "editor.report.message.projectionnosessionplacement";
    internal const string ReportMessageFactoryInvalidProjection = "editor.report.message.factoryinvalidprojection";
    internal const string ReportMessagePreviouslyDestroyedProjectionUnrestorable = "editor.report.message.previouslydestroyedprojectionunrestorable";
    internal const string ReportMessageRuntimeRollbackThrew = "editor.report.message.runtimerollbackthrew";
    internal const string ReportMessageCommittedPropertyEmbeddedCrLfRaw = "editor.report.message.committedpropertyembeddedcrlfraw";

    internal const string ReportMessageOriginalBaselineTargetRequired = "editor.report.message.originalbaselinetargetrequired";
    internal const string ReportMessageOriginalModificationBaselineMismatch = "editor.report.message.originalmodificationbaselinemismatch";
    internal const string ReportMessageOriginalStateCaptureAfterModificationFailed = "editor.report.message.originalstatecaptureaftermodificationfailed";
    internal const string ReportMessageOriginalDeletionRecoverableStateRequired = "editor.report.message.originaldeletionrecoverablestaterequired";
    internal const string ReportMessageOriginalDeletionStateOtherObject = "editor.report.message.originaldeletionstateotherobject";
    internal const string ReportMessageOriginalDeletionPreviewFailed = "editor.report.message.originaldeletionpreviewfailed";
    internal const string ReportMessageOriginalIdentityAndLiveStateRequired = "editor.report.message.originalidentityandlivestaterequired";
    internal const string ReportMessageOriginalLiveStateOtherObject = "editor.report.message.originallivestateotherobject";
    internal const string ReportMessageOriginalLiveStateRestoreFailedGeneric = "editor.report.message.originallivestaterestorefailedgeneric";
    internal const string ReportMessageOriginalScenePathDifferentObject = "editor.report.message.originalscenepathdifferentobject";

    internal const string ReportMessageOriginalBaselineMissingForRoom = "editor.report.message.originalbaselinemissingforroom";
    internal const string ReportMessageOriginalBaselineNoLevelKey = "editor.report.message.originalbaselinenolevelkey";
    internal const string ReportMessageOriginalProvenanceExcluded = "editor.report.message.originalprovenanceexcluded";
    internal const string ReportMessageOriginalScenePathDifferentObjectShort = "editor.report.message.originalscenepathdifferentobjectshort";
    internal const string ReportMessageOriginalScenePathClaimed = "editor.report.message.originalscenepathclaimed";
    internal const string ReportMessageOriginalGameObjectClaimed = "editor.report.message.originalgameobjectclaimed";
    internal const string ReportMessageOriginalBaselineOtherRoom = "editor.report.message.originalbaselineotherroom";
    internal const string ReportMessageOriginalIdentityNotInCatalog = "editor.report.message.originalidentitynotincatalog";
    internal const string ReportMessageOriginalInactiveNoOperation = "editor.report.message.originalinactivenooperation";
    internal const string ReportMessageOriginalRowNotInOverlap = "editor.report.message.originalrownotinoverlap";
    internal const string ReportMessageOriginalHitSourceUnavailable = "editor.report.message.originalhitsourceunavailable";
    internal const string ReportMessageOriginalHitCollectionFailed = "editor.report.message.originalhitcollectionfailed";
    internal const string ReportMessageOriginalInactiveBaselineNoOperation = "editor.report.message.originalinactivebaselinenooperation";
    internal const string ReportMessageNoAddressableVanillaUnderPointer = "editor.report.message.noaddressablevanillaunderpointer";
    internal const string ReportMessageNoEditableLevelEditSession = "editor.report.message.noeditableleveleditsession";
    internal const string ReportMessageLivePreviewRollbackAfterModificationFailed = "editor.report.message.livepreviewrollbackaftermodificationfailed";
    internal const string ReportMessageLivePreviewRollbackSessionRejectedModification = "editor.report.message.livepreviewrollbacksessionrejectedmodification";
    internal const string ReportMessageSelectLocatableBeforeProperties = "editor.report.message.selectlocatablebeforeproperties";
    internal const string ReportMessageOriginalConflictResolveBeforeEditingProperties = "editor.report.message.originalconflictresolvebeforeeditingproperties";
    internal const string ReportMessageApplyModifyBeforeRawProperties = "editor.report.message.applymodifybeforerawproperties";
    internal const string ReportMessageLivePreviewRollbackSessionRejectedProperty = "editor.report.message.livepreviewrollbacksessionrejectedproperty";
    internal const string ReportMessageModifierUnavailableRawPropertiesCommitted = "editor.report.message.modifierunavailablerawpropertiescommitted";
    internal const string ReportMessageCommittedPropertyCrLfLineEditor = "editor.report.message.committedpropertycrlflineeditor";
    internal const string ReportMessageSelectLocatableBeforeDelete = "editor.report.message.selectlocatablebeforedelete";
    internal const string ReportMessageOriginalConflictResolveBeforeDeleting = "editor.report.message.originalconflictresolvebeforedeleting";
    internal const string ReportMessageOriginalPendingDeletionExists = "editor.report.message.originalpendingdeletionexists";
    internal const string ReportMessageLivePreviewRollbackSessionRejectedDeletion = "editor.report.message.livepreviewrollbacksessionrejecteddeletion";
    internal const string ReportMessageSelectedOperationNoLongerPresent = "editor.report.message.selectedoperationnolongerpresent";
    internal const string ReportMessageUnlocatableOperationReadOnlyConflict = "editor.report.message.unlocatableoperationreadonlyconflict";
    internal const string ReportMessageModifierUnavailableConflictPreviewNotApplied = "editor.report.message.modifierunavailableconflictpreviewnotapplied";
    internal const string ReportMessageSelectOperationBeforeRemove = "editor.report.message.selectoperationbeforeremove";
    internal const string ReportMessageLivePreviewRollbackSessionRejectedEditRemoval = "editor.report.message.livepreviewrollbacksessionrejectededitremoval";
    internal const string ReportMessageOriginalLiveProjectionUnavailableDuringTeardown = "editor.report.message.originalliveprojectionunavailableduringteardown";
    internal const string ReportMessageOriginalPreviewCannotReapplyConflict = "editor.report.message.originalpreviewcannotreapplyconflict";
    internal const string ReportMessageOriginalPreviewsRestoredRollbackFailed = "editor.report.message.originalpreviewsrestoredrollbackfailed";
    internal const string ReportMessageOriginalHistorySnapshotMissing = "editor.report.message.originalhistorysnapshotmissing";
    internal const string ReportMessageLivePreviewRollbackHistoryRestoreFailed = "editor.report.message.livepreviewrollbackhistoryrestorefailed";
    internal const string ReportMessageOriginalNotInBaselineCatalog = "editor.report.message.originalnotinbaselinecatalog";
    internal const string ReportMessagePendingOperationNoLongerResolves = "editor.report.message.pendingoperationnolongerresolves";
    internal const string ReportMessageOperationInExportNoVanilla = "editor.report.message.operationinexportnovanilla";
    internal const string ReportMessageOriginalConflictReadOnlyUntilResolved = "editor.report.message.originalconflictreadonlyuntilresolved";
    internal const string ReportMessageOriginalPreviewRestoreAfterResetFailed = "editor.report.message.originalpreviewrestoreafterresetfailed";

    internal const string ReportMessageP0TargetGameEvidencePending = "editor.report.message.p0targetgameevidencepending";

    internal const string ReportMessageNoCurrentObjectResolves = "editor.report.message.nocurrentobjectresolves";
    internal const string ReportMessageObjectNotRepresentableByScenePath = "editor.report.message.objectnotrepresentablebyscenepath";
    internal const string ReportMessagePointerHitDiffersBaseline = "editor.report.message.pointerhitdiffersbaseline";
    internal const string ReportMessageNoPendingOriginalOperation = "editor.report.message.nopendingoriginaloperation";
    internal const string ReportMessageIdentityConflictCannotRemove = "editor.report.message.identityconflictcannotremove";
    internal const string ReportMessageOriginalModifierUnavailableWithReason = "editor.report.message.originalmodifierunavailablewithreason";
    internal const string ReportMessageConditionNotActiveRuntime = "editor.report.message.conditionnotactiveruntime";
    internal const string ReportMessageInactiveProjectionCleanupRejected = "editor.report.message.inactiveprojectioncleanuprejected";
    internal const string ReportMessageProjectionRejectedReconciliation = "editor.report.message.projectionrejectedreconciliation";
    internal const string ReportMessageProjectionRejectedCleanup = "editor.report.message.projectionrejectedcleanup";
    internal const string ReportMessageProjectionRejectedRemoval = "editor.report.message.projectionrejectedremoval";
    internal const string ReportMessageProjectionRejectedHistoryRestore = "editor.report.message.projectionrejectedhistoryrestore";
    internal const string ReportMessageInvalidProjectionNotRemoved = "editor.report.message.invalidprojectionnotremoved";
    internal const string ReportMessageProjectionNotRestored = "editor.report.message.projectionnotrestored";
    internal const string ReportMessageCreatedProjectionNotRemoved = "editor.report.message.createdprojectionnotremoved";
    internal const string ReportMessageInvalidRestoredProjectionNotRemoved = "editor.report.message.invalidrestoredprojectionnotremoved";
    internal const string ReportMessageOriginalTargetNotResolved = "editor.report.message.originaltargetnotresolved";
    internal const string ReportMessageP0CheckNoPassingEvidence = "editor.report.message.p0checknopassingevidence";
    internal const string ReportMessageRuntimeProjectionRejectedTransform = "editor.report.message.runtimeprojectionrejectedtransform";
    internal const string ReportMessageRuntimeProjectionRejectedProperty = "editor.report.message.runtimeprojectionrejectedproperty";
    internal const string ReportMessageRuntimeProjectionRejectedProperties = "editor.report.message.runtimeprojectionrejectedproperties";
    internal const string ReportMessageRuntimeProjectionThrew = "editor.report.message.runtimeprojectionthrew";
    internal const string ReportMessageRuntimeModifierThrew = "editor.report.message.runtimemodifierthrew";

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