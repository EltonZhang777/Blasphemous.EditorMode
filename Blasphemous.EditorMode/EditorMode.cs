using Blasphemous.EditorMode.Components;
using Blasphemous.EditorMode.Content;
using Blasphemous.EditorMode.Diagnostics;
using Blasphemous.EditorMode.Editing;
using Blasphemous.EditorMode.Framework;
using Blasphemous.EditorMode.Lifecycle;
using Blasphemous.EditorMode.Localization;
using Blasphemous.EditorMode.Runtime;
using Blasphemous.Framework.Levels;
using Blasphemous.Framework.Levels.Loaders;
using Blasphemous.Framework.Levels.Modifiers;
using Blasphemous.Framework.UI;
using Blasphemous.ModdingAPI;
using Blasphemous.ModdingAPI.Localization;
using Framework.FrameworkCore;
using Framework.Managers;
using Gameplay.UI;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Tools.Level.Layout;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Blasphemous.EditorMode;

internal class EditorMode : BlasMod
{
    private const string PropertiesOperation = "Properties";

    internal EditorWidget EditorWidget { get; private set; }

    internal bool IsActive { get { return _editorGuard != null && _editorGuard.IsActive; } }
    internal static SpriteStorage SpriteStorage { get; private set; }
    internal ContentCatalog Catalog { get; private set; }
    internal RuntimeCreatorInventory CreatorInventory { get; private set; }
    internal CreatorCatalogController CreatorCatalog { get; private set; }
    internal RoomIdentity CurrentRoom { get { return _lifecycleBridge?.CurrentRoom; } }
    internal LevelEditSession Session { get { return _overlayReconciler?.CurrentSession; } }
    internal RuntimePlacementManager PlacementManager { get { return _overlayReconciler?.Manager; } }
    internal EditorPageController Pages { get { return _overlayReconciler?.Pages; } }
    internal EditorPage ActivePage
    {
        get { return Pages == null ? EditorPage.Additions : Pages.ActivePage; }
    }
    internal ApplyReportSurface ReportSurface { get { return _reportPublisher.Surface; } }
    internal IEditorLocalization Localization { get; private set; }
    internal string PreviewStatus
    {
        get
        {
            return _catalogActions == null
                ? "none"
                : _catalogActions.PreviewStatus;
        }
    }

    internal string ClipboardStatus
    {
        get
        {
            RuntimePlacementManager manager = PlacementManager;
            return manager == null || manager.Clipboard == null ? "empty" : manager.Clipboard.Id;
        }
    }

    internal bool TryResumeGameplay(out string error)
    {
        if (_editorGuard == null)
        {
            error = "Editor Mode state guard is not ready.";
            return false;
        }

        return _editorGuard.TryResumeGameplay(out error);
    }

    private bool _isStartingEditorWidget;
    private bool _localizationRegistered;
    private bool _verboseDiagnostics;
    private BlasphemousLifecycleBridge _lifecycleBridge;
    private EditorModeGuard _editorGuard;
    private EditorRecoverySession _recoverySession;
    private ApplyReportPublisher _reportPublisher;
    private readonly RoomRuntimeContextAdapter _roomRuntimeContext = new();
    private UnityRuntimePlacementFactory _runtimeFactory;
    private RoomOverlayReconciler _overlayReconciler;
    private readonly UnityOriginalObjectBaselineCapture _originalObjectBaselineCapture = new();
    private OriginalObjectBaseline _originalObjectBaseline;
    private bool _originalObjectBaselineSubscribed;
    private Coroutine _roomPreparation;
    private Coroutine _creatorPreload;
    private Coroutine _editorWidgetCreation;
    private bool _creatorPreloadStarted;
    private bool _pickAfterCandidateChoice;
    private int _presentationEpoch;
    private IOriginalObjectLiveProjector _originalObjectLiveProjector;
    private RoomIdentity _pendingRoomPreparation;
    private bool _creatorSourceLoadRunning;
    private bool _creatorSourceLoadsDisabled;
    private int _creatorSourceLoadToken;
    private CreatorCatalogActionRouter _catalogActions;

    internal EditorMode() : base(ModInfo.MOD_ID, ModInfo.MOD_NAME, ModInfo.MOD_AUTHOR, ModInfo.MOD_VERSION) { }

    protected override void OnRegisterServices(ModServiceProvider provider)
    {
        if (provider == null)
            return;

        provider.RegisterObjectCreator(
            OriginalObjectEditor.LegacyEmptyModificationType,
            new ObjectCreator(
                new EditorModeLegacyEmptyLoader(),
                new EditorModeLegacyEmptyFrameworkModifier()));
    }

    protected override void OnInitialize()
    {
        InitializeLocalization();

        EditorModeConfig config;
        try
        {
            config = ConfigHandler.Load<EditorModeConfig>() ?? new EditorModeConfig();
        }
        catch (System.Exception exception)
        {
            ModLog.Warn(
                "Unable to load Editor Mode configuration; using defaults. "
                + exception.GetType().Name + ": " + exception.Message);
            config = new EditorModeConfig();
        }

        _verboseDiagnostics = config.VerboseDiagnostics;
        _reportPublisher = new ApplyReportPublisher(
            new ApplyReportSurface(Localization),
            (severity, message) =>
            {
                if (severity == ApplySeverity.Error)
                {
                    ModLog.Error(message);
                }
                else if (severity == ApplySeverity.Warning)
                {
                    ModLog.Warn(message);
                }
                else
                {
                    ModLog.Info(message);
                }
            });
        _editorGuard = new EditorModeGuard(
            BlasphemousEditorRuntimeState.Capture,
            BlasphemousEditorRuntimeState.Apply);
        _recoverySession = new EditorRecoverySession(_editorGuard, CreateEditorState);
        _lifecycleBridge = new BlasphemousLifecycleBridge(
            OnRoomLoaded,
            OnRoomUnloaded);

        InputHandler.RegisterDefaultKeybindings(
            new()
            {
                { "OpenEditor", KeyCode.Semicolon },
                { "PickPlacement", KeyCode.P },
                { "PlacePreview", KeyCode.E },
                { "SelectPlacement", KeyCode.Mouse0 },
                { "CopyPlacement", KeyCode.C },
                { "PastePlacement", KeyCode.V },
                { "LeftControl", KeyCode.LeftControl },
                { "RightControl", KeyCode.RightControl },
            });
        SpriteStorage = new(FileHandler);
        LevelManager.OnLevelPreLoaded += CaptureOriginalObjectBaseline;
        _originalObjectBaselineSubscribed = true;
    }

    protected override void OnLevelPreloaded(string oldLevel, string newLevel)
    {
        _lifecycleBridge.OnLevelPreloaded(oldLevel, newLevel);
        RoomRuntimeContextRecord record = _roomRuntimeContext.ObserveAndRebindAtPreload(newLevel);
        LogRoomRuntimeContext(record);
        if (record.Kind == RoomRuntimeContextRecordKind.Failed
            && record.Reason == RoomRuntimeContextReasons.StoreComponentMissing)
        {
            ApplyReport report = new();
            report.ErrorKey(
                ReportCodes.RoomEffectsStoreMissing,
                record.ActiveScene,
                "The active room has no LevelEffectsStore component; its context was not refreshed.",
                LocalizationKeys.ReportMessageRoomContextNoEffectsStore);
            PublishReport("Room context refresh", report, false);
        }
    }

    /// <summary>
    /// Binds the localization seam and loads the mod's localization file exactly once.
    /// </summary>
    /// <remarks>
    /// The handler only accepts one registration and warns on a second one, so the editor records
    /// that it registered and never calls it again from this path. A missing handler means the mod
    /// ran without ModdingAPI: the seam still exists and answers every key with the same
    /// <c>LOC_ERROR</c> placeholder the handler itself draws for a missing key (ADR-0009), so the
    /// widget never throws over absent localization.
    /// </remarks>
    private void InitializeLocalization()
    {
        LocalizationHandler handler = LocalizationHandler;
        Localization = handler == null
            ? new ModLocalization(null)
            : new ModLocalization(handler.Localize);
        if (handler == null || _localizationRegistered)
            return;

        _localizationRegistered = true;
        try
        {
            handler.RegisterDefaultLanguage(ModLocalization.DefaultLanguage);
        }
        catch (System.Exception exception)
        {
            ModLog.Error(
                "Editor Mode localization could not be registered: "
                + exception.GetType().Name + ": " + exception.Message);
        }
    }

    private void LogRoomRuntimeContext(RoomRuntimeContextRecord record)
    {
        string line = record.ToLogLine();
        if (record.State == RoomRuntimeContextState.Failed)
        {
            ModLog.Error(line);
        }
        else if (record.State == RoomRuntimeContextState.ObservedNotReady)
        {
            ModLog.Warn(line);
        }
        else
        {
            ModLog.Info(line);
        }
    }

    protected override void OnLevelLoaded(string oldLevel, string newLevel)
    {
        LogRoomRuntimeContext(_roomRuntimeContext.ObserveAfterLoad(newLevel));
        bool roomLoaded = _lifecycleBridge.OnLevelLoaded(
            newLevel,
            SceneManager.GetActiveScene().name);

        if (roomLoaded)
        {
            SafeCreateEditorAfterDelay(1.5f);
        }
    }

    protected override void OnLevelUnloaded(string oldLevel, string newLevel)
    {
        _lifecycleBridge.OnLevelUnloaded(oldLevel, newLevel);
    }

    protected override void OnAllInitialized()
    {
        _creatorSourceLoadsDisabled = false;
        CreatorInventory = RuntimeCreatorInventoryReader.Read();
        List<string> invalidatedLoadedSourceTypes = [];
        if (CreatorCatalog != null)
        {
            CreatorCatalog.ResetSourceStates();
            invalidatedLoadedSourceTypes.AddRange(
                CreatorCatalog.GetInvalidatedLoadedSourceTypes());
            InvalidateCreatorSourceLoads();
        }
        CreatorCatalog = new CreatorCatalogController(
            CreatorInventory,
            TryInspectRuntimeSource,
            invalidatedLoadedSourceTypes,
            Localization);
        Catalog = ContentCatalog.FromInventory(
            CreatorInventory,
            sourcePreviewFactory: (metadata, source) => UnityPreviewFactory.Create(
                metadata,
                source,
                FindCurrentObjectHolder,
                CursorWorldPosition,
                _verboseDiagnostics));
        _originalObjectLiveProjector = new UnityOriginalObjectLiveProjector();
        _catalogActions = new CreatorCatalogActionRouter(
            CreatorCatalog,
            Catalog,
            TryPlaceAtCursor,
            Localization);
        PublishCreatorInventoryDiagnostics(CreatorInventory);
        PublishCreatorSourceProbeFailures(CreatorCatalog);
        _runtimeFactory = new UnityRuntimePlacementFactory(
            FindCurrentObjectHolder,
            _verboseDiagnostics,
            MarkCreatorRuntimeLookupFailed);
        _overlayReconciler = new RoomOverlayReconciler(
            Catalog,
            _runtimeFactory,
            _originalObjectLiveProjector,
            type => CreatorCatalog == null ? null : CreatorCatalog.GetFailedSourceReason(type));
        if (_lifecycleBridge.CurrentRoom != null)
        {
            StartRoomPreparation(_lifecycleBridge.CurrentRoom);
        }
    }

    protected override void OnDispose()
    {
        if (_originalObjectBaselineSubscribed)
        {
            LevelManager.OnLevelPreLoaded -= CaptureOriginalObjectBaseline;
            _originalObjectBaselineSubscribed = false;
        }
        _originalObjectBaseline = null;
        _presentationEpoch++;
        _recoverySession?.CancelDeferred();
        CancelEditorWidgetCreation();
        _creatorSourceLoadsDisabled = true;
        ExitEditorMode(hideOnFailure: true);
        DisposePreview();
        ClearRoomOverlay(roomUnloading: true);
        InvalidateCreatorSourceLoads();
        CreatorCatalog?.ResetSourceStates();
    }

    protected override void OnUpdate()
    {
        if (_pendingRoomPreparation != null)
            TryStartRoomPreparation();

        if (InputHandler.GetKeyDown("OpenEditor"))
        {
            ToggleEditorMode();
        }
    }

    internal bool IsInputActionPressed(string actionName) => InputHandler.GetKeyDown(actionName);

    internal bool IsInputActionHeld(string actionName) => InputHandler.GetKey(actionName);

    private void ToggleEditorMode()
    {
        if (_editorGuard.IsActive)
        {
            ExitEditorMode();
            return;
        }

        if (!_lifecycleBridge.TryBeginEditing())
        {
            ModLog.Warn("Editor Mode activation rejected: no compatible loaded room.");
            return;
        }

        bool hasActionableReport = ReportSurface != null
            && ReportSurface.HasActionableMessage;
        EditorActivationDecision activation = EditorActivationPolicy.Decide(
            Session != null,
            PlacementManager != null,
            hasActionableReport,
            EditorWidget != null);
        if (activation == EditorActivationDecision.ShowRecoveryReport)
        {
            _lifecycleBridge.EndEditing();
            ShowRecoveryReport();
            return;
        }

        if (activation == EditorActivationDecision.RejectedRoomOverlay)
        {
            _lifecycleBridge.EndEditing();
            ModLog.Warn("Editor Mode activation rejected: Room Overlay session or placement manager is not ready.");
            return;
        }

        if (activation == EditorActivationDecision.DeferredWidget)
        {
            _lifecycleBridge.EndEditing();
            SafeCreateEditorAfterDelay(1.5f);
            ModLog.Warn("Editor Mode activation deferred until its widget is ready.");
            return;
        }

        if (!_editorGuard.TryEnter(true, CreateEditorState(), out string error))
        {
            _lifecycleBridge.EndEditing();
            ModLog.Warn(error);
            return;
        }

        try
        {
            EditorWidget.ShowEditorSurface();
        }
        catch (System.Exception exception)
        {
            if (!_editorGuard.TryExit(out error))
            {
                ModLog.Error(error);
            }
            _lifecycleBridge.EndEditing();
            ModLog.Error("Editor Mode widget activation failed: " + exception.Message);
        }
    }

    private void ShowRecoveryReport()
    {
        if (ReportSurface == null || !ReportSurface.HasActionableMessage)
        {
            return;
        }

        if (!_recoverySession.TryBegin(
                EditorWidget != null,
                out bool showNow,
                out string error))
        {
            ModLog.Warn(error);
            return;
        }

        if (showNow)
        {
            ShowRecoveryReportToWidget();
            return;
        }

        if (SafeCreateEditorAfterDelay(1.5f))
            return;

        if (!_recoverySession.TryEnd(out error))
            ModLog.Error(error);
        ModLog.Warn("The recovery report could not be shown because the editor widget is unavailable.");
    }

    private void ShowRecoveryReportToWidget()
    {
        EditorWidget widget = EditorWidget;
        if (widget == null)
        {
            if (!_recoverySession.TryEnd(out string error))
                ModLog.Error(error);
            ModLog.Warn("The recovery report could not be shown because the editor widget is unavailable.");
            return;
        }

        if (ReportSurface == null || !ReportSurface.HasActionableMessage)
        {
            ExitEditorMode();
            return;
        }

        try
        {
            widget.ShowRecoveryReport(ReportSurface.UiText, ReportSurface.ActionableMessage);
        }
        catch (System.Exception exception)
        {
            bool restored = _recoverySession.TryEnd(out string error);
            if (!restored)
                ModLog.Error(error);
            else
                widget.HideEditorSurface();
            ModLog.Error("Recovery report activation failed: " + exception.Message);
        }
    }

    internal void DismissRecoveryReport()
    {
        ExitEditorMode();
    }

    private void ExitEditorMode(bool hideOnFailure = false)
    {
        _recoverySession?.CancelDeferred();
        bool exited = _recoverySession != null && _recoverySession.IsActive
            ? _recoverySession.TryEnd(out string error)
            : _editorGuard.TryExit(out error);
        if (!exited)
        {
            ModLog.Error(error);
            if (!hideOnFailure)
                return;
        }

        CancelEditorWidgetCreation();
        DisposePreview();
        CreatorCatalog?.InvalidateActiveSourceLoad();
        _lifecycleBridge.EndEditing();
        EditorWidget widget = EditorWidget;
        if (widget != null)
            widget.HideEditorSurface();
    }

    internal LevelEditSessionExportResult ExportCurrentRoom()
    {
        if (Session == null || _lifecycleBridge.CurrentRoom == null)
        {
            ApplyReport report = new();
            report.ErrorKey(
                ReportCodes.RoomRequired,
                "export",
                "No editable Room Overlay is loaded.",
                LocalizationKeys.ReportMessageNoEditableOverlay);
            PublishReport("Level export", report);
            return null;
        }

        LevelEditSessionExportResult result = LevelExportWorkflow
            .CreateRuntime(Session)
            .Export(RoomExportPath(_lifecycleBridge.CurrentRoom));
        PublishReport("Level export", result.Report);
        if (result.FrameworkReload != null)
            PublishReport("Framework reload", result.FrameworkReload.Report, false);
        return result;
    }

    internal bool TryBeginImportCurrentRoom()
    {
        RoomIdentity room = _lifecycleBridge.CurrentRoom;
        if (room == null || _overlayReconciler == null)
        {
            ApplyReport report = new();
            report.ErrorKey(
                ReportCodes.RoomRequired,
                "import",
                "No editable Room Overlay is loaded.",
                LocalizationKeys.ReportMessageNoEditableOverlay);
            PublishReport("Level import", report, false);
            return false;
        }

        StartRoomPreparation(room);
        return true;
    }

    internal bool TryPlaceAtCursor(string type, object source)
    {
        if (!RequireAdditionsPage("Place"))
            return false;

        RuntimePlacementManager manager = PlacementManager;
        if (manager == null)
        {
            ApplyReport unavailable = new();
            unavailable.ErrorKey(
                ReportCodes.PlaceNotReady,
                "placement",
                "Placement editing is not ready.",
                LocalizationKeys.ReportMessagePlacementNotReady);
            PublishReport("Place", unavailable);
            return false;
        }

        ApplyReport report = new();
        Vector3 position = CursorWorldPosition();
        LogCursorPosition("CURSOR_PLACE", position);
        bool result = manager.TryPlace(
            type,
            new PlacementTransform(
                position.x,
                position.y,
                position.z,
                0f,
                0f,
                0f,
                1f,
                1f,
                1f),
            [],
            string.Empty,
            source,
            report,
            out _);
        PublishReport("Place", report, !result);
        return result;
    }

    internal bool TryUndo()
    {
        ApplyReport report = new();
        bool result = Pages != null && Pages.TryUndo(report);
        PublishReport("Undo", report);
        return result;
    }

    internal bool TryRedo()
    {
        ApplyReport report = new();
        bool result = Pages != null && Pages.TryRedo(report);
        PublishReport("Redo", report);
        return result;
    }

    /// <summary>
    /// Moves the active page's edit history cursor to <paramref name="index"/> as one reported
    /// operation: the router creates exactly one <see cref="ApplyReport"/>, routes it through the
    /// active page once, and publishes it once, so a long jump does not publish one report per
    /// step. A failing step stops the jump at the last successful step, keeps the recorded steps,
    /// and reports the failure; the state restored across the steps that ran is best effort
    /// rather than atomic.
    /// </summary>
    internal bool TryJumpToEditStep(int index)
    {
        EditStepJumpRouter router = new(
            () => Pages,
            (operation, report) => PublishReport(operation, report));
        return router.TryJumpTo(index);
    }

    internal bool TryDeleteSelected()
    {
        if (!RequireAdditionsPage("Delete"))
            return false;

        RuntimePlacementManager manager = PlacementManager;
        if (manager == null || manager.Selected == null)
        {
            return false;
        }

        ApplyReport report = new();
        bool result = manager.TryDelete(manager.Selected.Id, report);
        PublishReport("Delete", report, false);
        return result;
    }

    internal bool TryDeleteSelectedOriginal()
    {
        if (ActivePage != EditorPage.OriginalObjects)
            return ReportPageCommandUnavailable("Delete Original Object");

        EditorPageController pages = Pages;
        ApplyReport report = new();
        bool result = pages != null && pages.TryDeleteOriginal(report);
        PublishReport("Delete Original Object", report, !result);
        return result;
    }

    internal bool TryToggleSelectedLock()
    {
        if (!RequireAdditionsPage("Lock"))
            return false;

        RuntimePlacementManager manager = PlacementManager;
        if (manager == null || manager.Selected == null)
        {
            return false;
        }

        ApplyReport report = new();
        bool result = manager.TrySetLocked(
            manager.Selected.Id,
            !manager.Selected.IsLocked,
            report);
        PublishReport("Lock", report);
        return result;
    }

    internal bool TryCopySelected()
    {
        if (!RequireAdditionsPage("Copy"))
            return false;

        RuntimePlacementManager manager = PlacementManager;
        if (manager == null || manager.Selected == null)
        {
            return false;
        }

        ApplyReport report = new();
        bool result = manager.TryCopy(manager.Selected.Id, report, out _);
        PublishReport("Copy", report);
        return result;
    }

    internal bool TryPickSelected()
    {
        if (!RequireAdditionsPage("Pick"))
            return false;

        RuntimePlacementManager manager = PlacementManager;
        ApplyReport report = new();
        if (manager == null)
        {
            report.ErrorKey(
                ReportCodes.PickNotReady,
                "clipboard",
                "Placement editing is not ready.",
                LocalizationKeys.ReportMessagePlacementNotReady);
            PublishReport("Pick", report);
            return false;
        }
        if (manager.Selected == null)
        {
            report.WarningKey(
                ReportCodes.PickNoSelection,
                "clipboard",
                "Select or place an Editable Overlay Placement before clicking Pick.",
                LocalizationKeys.ReportMessagePickNoSelection);
            PublishReport("Pick", report);
            return false;
        }

        return TryPickPlacement(manager.Selected.Id, "Pick");
    }

    internal bool TryPickAtCursor()
    {
        if (!RequireAdditionsPage("Pick at cursor"))
            return false;

        _pickAfterCandidateChoice = false;
        bool found = TryFindAllAtCursor(
            out IList<IRuntimePlacementHandle> handles,
            out CursorLookupFailure lookupFailure);
        if (!found && lookupFailure.HasDetail)
        {
            ApplyReport failure = new();
            lookupFailure.AddTo(failure, ReportCodes.PickFailed, "cursor");
            PublishReport("Pick at cursor", failure);
            return false;
        }

        ApplyReport report = new();
        bool result = Pages != null && Pages.TryPresentAdditionCandidates(handles, report);
        if (result && Pages.AdditionCandidates.Count == 1)
        {
            IRuntimePlacementHandle selected = FindCandidateHandle(
                handles,
                Pages.AdditionCandidates[0].Id);
            if (selected != null)
            {
                RuntimePlacementManager.ReportCreatorLookupFallback(selected, report);
                result = Pages.Additions.TryPick(selected.PlacementId, report, out _);
            }
        }
        else if (result)
        {
            _pickAfterCandidateChoice = true;
        }

        PublishReport("Pick at cursor", report);
        return result;
    }

    internal void ReportPickBlockedByEditorControl()
    {
        ApplyReport report = new();
        report.WarningKey(
            ReportCodes.PickPointerOverEditor,
            "cursor",
            "Move the pointer over the room and outside editor controls before pressing P.",
            LocalizationKeys.ReportMessagePickPointerOverEditor);
        PublishReport("Pick at cursor", report);
    }

    internal bool TrySwitchPage()
    {
        _pickAfterCandidateChoice = false;
        EditorPageController pages = Pages;
        ApplyReport report = new();
        if (pages == null)
        {
            report.ErrorKey(
                ReportCodes.RoomRequired,
                "page",
                "No editable Room Overlay is loaded.",
                LocalizationKeys.ReportMessageNoEditableOverlay);
            PublishReport("Page", report);
            return false;
        }

        bool result = pages.TrySwitchPage(report);
        PublishReport("Page", report);
        return result;
    }

    internal bool TryChooseAdditionCandidate(string identity)
    {
        EditorPageController pages = Pages;
        bool pickAfterSelection = _pickAfterCandidateChoice;
        _pickAfterCandidateChoice = false;
        ApplyReport report = new();
        if (pages == null
            || !pages.TryChooseAdditionCandidate(identity, report, out PlacementRecord selected))
        {
            if (report.Entries.Count == 0)
            {
                report.ErrorKey(
                    ReportCodes.SelectionCandidateNotFound,
                    identity ?? "$",
                    "The Additions candidate is unavailable.",
                    LocalizationKeys.ReportMessageAdditionsCandidateUnavailable);
            }
            PublishReport("Select candidate", report);
            return false;
        }

        report.Info(
            ReportCodes.SelectionCandidateSelected,
            selected.Id,
            "Selected " + selected.Type + " / " + selected.Id + " from the overlap list.");
        if (pickAfterSelection
            && !pages.Additions.TryPick(selected.Id, report, out _))
        {
            PublishReport("Pick candidate", report);
            return false;
        }

        PublishReport(pickAfterSelection ? "Pick candidate" : "Select candidate", report);
        return true;
    }

    internal bool TryChooseOriginalCandidate(string identity)
    {
        EditorPageController pages = Pages;
        if (pages == null || ActivePage != EditorPage.OriginalObjects)
            return ReportPageCommandUnavailable("Select Original Object");

        ApplyReport report = new();
        if (!pages.TryChooseOriginalCandidate(
            identity,
            report,
            out _))
        {
            if (report.Entries.Count == 0)
            {
                report.ErrorKey(
                    ReportCodes.SelectionCandidateNotFound,
                    identity ?? "$",
                    "The Original Object candidate is unavailable.",
                    LocalizationKeys.ReportMessageOriginalCandidateUnavailable);
            }
            PublishReport("Select Original Object", report);
            return false;
        }

        PublishReport("Select Original Object", report);
        return true;
    }

    internal bool TrySelectOriginal(string identity)
    {
        EditorPageController pages = Pages;
        if (pages == null || ActivePage != EditorPage.OriginalObjects)
            return ReportPageCommandUnavailable("Select Original Object");

        ApplyReport report = new();
        if (!pages.TrySelectOriginal(identity, report, out _))
        {
            if (report.Entries.Count == 0)
            {
                report.ErrorKey(
                    ReportCodes.SelectionCandidateNotFound,
                    identity ?? "$",
                    "The Original Object operation target is unavailable.",
                    LocalizationKeys.ReportMessageOriginalOperationTargetUnavailable);
            }
            PublishReport("Select Original Object", report);
            return false;
        }

        PublishReport("Select Original Object", report);
        return true;
    }

    private bool RequireAdditionsPage(string operation)
    {
        return ActivePage == EditorPage.Additions
            || ReportPageCommandUnavailable(operation);
    }

    private bool ReportPageCommandUnavailable(string operation)
    {
        ApplyReport report = new();
        report.WarningKey(
            ReportCodes.PageCommandUnavailable,
            ActivePage.ToString(),
            "The " + operation + " command is unavailable on the " + ActivePage + " page.",
            LocalizationKeys.ReportMessagePageCommandUnavailable,
            ReportTextArgument.Operation(operation),
            ReportTextArgument.Page(ActivePage));
        PublishReport(operation, report);
        return false;
    }

    internal bool TryPasteAtCursor()
    {
        if (!RequireAdditionsPage("Paste"))
            return false;

        RuntimePlacementManager manager = PlacementManager;
        if (manager == null)
        {
            return false;
        }

        ApplyReport report = new();
        PlacementRecord clipboard = manager.Clipboard;
        if (clipboard == null)
        {
            report.ErrorKey(
                ReportCodes.ClipboardEmpty,
                "paste",
                "The editor cursor has no Placement.",
                LocalizationKeys.ReportMessageCursorNoPlacement);
            PublishReport("Paste", report);
            return false;
        }

        Vector3 position = CursorWorldPosition();
        LogCursorPosition("CURSOR_PASTE", position);
        bool result = manager.TryPaste(
            new PlacementTransform(
                position.x,
                position.y,
                position.z,
                clipboard.Transform.RotationX,
                clipboard.Transform.RotationY,
                clipboard.Transform.RotationZ,
                clipboard.Transform.ScaleX,
                clipboard.Transform.ScaleY,
                clipboard.Transform.ScaleZ),
            report,
            out _);
        PublishReport("Paste", report, !result);
        return result;
    }

    internal bool TrySelectCatalogCreator(string type)
    {
        if (!RequireAdditionsPage("Preview"))
            return false;

        CreatorCatalogActionRouter actions = _catalogActions;
        if (actions == null)
        {
            return false;
        }

        bool selected = actions.TrySelect(type, out ApplyReport report);
        if (report != null)
            PublishReport("Preview", report);
        else if (selected)
            EditorWidget?.RefreshAfterReport(true);
        if (selected)
            EnsureCreatorSourceLoad();
        return selected;
    }

    internal bool TryPreviewSelectedCreator()
    {
        CreatorCatalogActionRouter actions = _catalogActions;
        if (actions == null)
        {
            PublishCatalogActionUnavailable(
                "Preview",
                ReportCodes.PreviewFailed,
                "The creator catalog is not ready.",
                LocalizationKeys.ReportMessageCreatorCatalogNotReady);
            return false;
        }

        LogCursorPosition("CURSOR_PREVIEW", CursorWorldPosition());
        bool result = actions.TryPreviewSelected(out ApplyReport report);
        if (report != null)
            PublishReport("Preview", report);
        return result;
    }

    internal bool TryPlaceSelectedCreator()
    {
        CreatorCatalogActionRouter actions = _catalogActions;
        if (actions == null)
        {
            PublishCatalogActionUnavailable(
                "Place",
                ReportCodes.PlaceNotReady,
                "The creator catalog is not ready.",
                LocalizationKeys.ReportMessageCreatorCatalogNotReady);
            return false;
        }

        bool result = actions.TryPlaceSelected(out ApplyReport report);
        if (report != null)
            PublishReport("Place", report);
        return result;
    }

    internal void UpdatePreviewAtCursor()
    {
        if (IsActive && ActivePage == EditorPage.Additions)
            _catalogActions?.FollowPreview();
    }

    internal void ClearPreview()
    {
        if (!RequireAdditionsPage("Clear preview"))
            return;

        if (_catalogActions == null || _catalogActions.Preview == null)
        {
            return;
        }

        ApplyReport report = new();
        System.Exception error = _catalogActions.ClearPreview();
        if (error == null)
        {
            report.Info(ReportCodes.PreviewDisposed, "preview", "Isolated preview discarded.");
        }
        else
        {
            report.ErrorKey(
                ReportCodes.PreviewFailed,
                "preview",
                "The isolated preview could not be discarded: " + error.Message,
                LocalizationKeys.ReportMessagePreviewDiscardFailed,
                error.Message);
        }
        PublishReport("Preview", report);
    }

    internal bool TryApplySelectedTransform(TransformInspectorValues values)
    {
        EditorPageController pages = Pages;
        RuntimePlacementManager manager = PlacementManager;
        PlacementRecord selectedPlacement = manager == null ? null : manager.Selected;
        OriginalObjectCatalogEntry selectedOriginal = pages == null
            ? null
            : pages.OriginalObjects.Selected;
        if (ActivePage == EditorPage.Additions
            && selectedPlacement == null)
        {
            return false;
        }

        ApplyReport report = new();
        PlacementTransform transform = null;
        string error = null;
        bool valid = values != null
            && values.TryCreateTransform(out transform, out error);
        if (!valid)
        {
            report.ErrorKey(
                ReportCodes.TransformInvalid,
                ActivePage == EditorPage.Additions
                    ? selectedPlacement.Id
                    : "Original Objects",
                "Exactly nine transform values are required.",
                LocalizationKeys.ReportMessageTransformNineValues);
            PublishReport("Transform", report);
            return false;
        }

        bool result;
        if (ActivePage == EditorPage.Additions)
        {
            result = manager.TryMove(selectedPlacement.Id, transform, report);
        }
        else
        {
            result = pages != null
                && pages.TryApplyOriginalModification(transform, report);
            if (selectedOriginal == null && report.Entries.Count == 0)
            {
                report.WarningKey(
                    ReportCodes.SelectionNoCandidates,
                    "Original Objects",
                    "Select a locatable Original Object before applying a modification.",
                    LocalizationKeys.ReportMessageSelectLocatableOriginal);
            }
        }
        PublishReport("Transform", report);
        return result;
    }

    internal bool TryApplySelectedProperties(string text)
    {
        ApplyReport report = new();
        bool result;
        if (ActivePage == EditorPage.OriginalObjects)
        {
            EditorPageController pages = Pages;
            result = pages != null
                && pages.TryApplyOriginalProperties(text, report);
        }
        else
        {
            RuntimePlacementManager manager = PlacementManager;
            result = manager != null
                && manager.Selected != null
                && manager.TryApplyProperties(manager.Selected.Id, text, report);
        }
        PublishReport(PropertiesOperation, report, !result);
        return result;
    }

    internal void OnRawPropertiesEditStarted()
    {
        if (!ClearRawPropertiesDiagnostics())
        {
            return;
        }

        EditorWidget widget = EditorWidget;
        if (widget != null)
            widget.RefreshAfterReport(true);
    }

    internal bool ClearRawPropertiesDiagnostics()
    {
        return _reportPublisher.Surface.ClearOperation(PropertiesOperation);
    }

    internal bool TrySelectAtCursor()
    {
        if (!RequireAdditionsPage("Select"))
            return false;

        _pickAfterCandidateChoice = false;
        bool found = TryFindAllAtCursor(
            out IList<IRuntimePlacementHandle> handles,
            out CursorLookupFailure lookupFailure);
        if (!found)
        {
            if (lookupFailure.HasDetail)
            {
                ApplyReport failure = new();
                lookupFailure.AddTo(failure, ReportCodes.SelectionFailed, "cursor");
                PublishReport("Select", failure, true);
            }
            return false;
        }

        ApplyReport report = new();
        bool result = Pages != null && Pages.TryPresentAdditionCandidates(handles, report);
        if (result && Pages.AdditionCandidates.Count == 1)
        {
            IRuntimePlacementHandle selected = FindCandidateHandle(
                handles,
                Pages.AdditionCandidates[0].Id);
            if (selected != null)
            {
                RuntimePlacementManager.ReportCreatorLookupFallback(selected, report);
                result = PlacementManager.TrySelectRuntimeObject(selected, report, out _);
            }
        }
        PublishReport("Select", report, !result);
        return result;
    }

    internal bool TrySelectOriginalAtCursor()
    {
        EditorPageController pages = Pages;
        RoomIdentity room = _lifecycleBridge?.CurrentRoom;
        if (pages == null || room == null)
        {
            ApplyReport failure = new();
            failure.ErrorKey(
                ReportCodes.RoomRequired,
                "Original Objects",
                "No editable Room Overlay is loaded.",
                LocalizationKeys.ReportMessageNoEditableOverlay);
            PublishReport("Select Original Object", failure);
            return false;
        }
        if (ActivePage != EditorPage.OriginalObjects)
            return ReportPageCommandUnavailable("Select Original Object");

        IOriginalObjectHitSource hitSource = new UnityOriginalObjectHitSource(
            room.FrameworkLevelKey,
            Input.mousePosition);
        ApplyReport report = new();
        bool result = pages.TryPresentOriginalCandidates(hitSource, report);
        PublishReport("Select Original Object", report);
        return result;
    }

    internal bool TryReset()
    {
        EditorPageController pages = Pages;
        ApplyReport report = new();
        if (pages == null)
        {
            report.ErrorKey(
                ReportCodes.RoomRequired,
                "Reset",
                "No editable Room Overlay is loaded.",
                LocalizationKeys.ReportMessageNoEditableOverlay);
            PublishReport("Reset", report);
            return false;
        }

        bool result = pages.TryReset(report);
        PublishReport("Reset", report);
        return result;
    }

    internal bool TryRemoveSelectedOriginalEdit()
    {
        if (ActivePage != EditorPage.OriginalObjects)
            return ReportPageCommandUnavailable("Remove Original Object edit");

        EditorPageController pages = Pages;
        ApplyReport report = new();
        bool result = pages != null && pages.TryRemoveOriginalEdit(report);
        PublishReport("Remove Original Object edit", report);
        return result;
    }

    internal bool TryResolveOriginalConflict(OriginalObjectOperation operation)
    {
        if (ActivePage != EditorPage.OriginalObjects)
            return ReportPageCommandUnavailable("Resolve Original Object conflict");

        EditorPageController pages = Pages;
        ApplyReport report = new();
        bool result = pages != null
            && pages.TryResolveOriginalConflict(operation, report);
        PublishReport("Resolve Original Object conflict", report);
        return result;
    }

    internal void ExitFromUi()
    {
        ExitEditorMode();
    }

    private void PublishReport(
        string operation,
        ApplyReport report,
        bool preservePropertiesDraft = true)
    {
        _reportPublisher.Publish(operation, report);
        EditorWidget widget = EditorWidget;
        if (widget != null)
            widget.RefreshAfterReport(preservePropertiesDraft);
    }

    private void PublishCreatorInventoryDiagnostics(RuntimeCreatorInventory inventory)
    {
        if (inventory.Diagnostics.Count == 0)
        {
            ModLog.Info(inventory.Message);
            return;
        }

        ApplyReport report = new();
        foreach (CreatorInventoryDiagnostic diagnostic in inventory.Diagnostics)
        {
            if (diagnostic.Severity == ApplySeverity.Error)
            {
                report.ErrorKey(
                    diagnostic.Code,
                    diagnostic.Location,
                    diagnostic.Message,
                    diagnostic.MessageKey,
                    diagnostic.MessageArguments);
            }
            else if (diagnostic.Severity == ApplySeverity.Warning)
            {
                report.WarningKey(
                    diagnostic.Code,
                    diagnostic.Location,
                    diagnostic.Message,
                    diagnostic.MessageKey,
                    diagnostic.MessageArguments);
            }
            else
            {
                report.InfoKey(
                    diagnostic.Code,
                    diagnostic.Location,
                    diagnostic.Message,
                    diagnostic.MessageKey,
                    diagnostic.MessageArguments);
            }
        }

        PublishReport("Creator inventory", report);
    }

    private bool RunManagerCommand(
        string operation,
        System.Func<RuntimePlacementManager, ApplyReport, bool> command)
    {
        RuntimePlacementManager manager = PlacementManager;
        if (manager == null)
        {
            return false;
        }

        ApplyReport report = new();
        bool result = command(manager, report);
        PublishReport(operation, report, false);
        return result;
    }

    private void OnRoomLoaded(RoomIdentity room)
    {
        ModLog.Info("Room Overlay ready: " + room.FrameworkLevelKey);
        StartRoomPreparation(room);
    }

    private void OnRoomUnloaded(RoomIdentity room)
    {
        _presentationEpoch++;
        _recoverySession?.CancelDeferred();
        CancelEditorWidgetCreation();
        ExitEditorMode(hideOnFailure: true);
        DisposePreview();
        ClearRoomOverlay(roomUnloading: true);
        _reportPublisher?.Surface.Clear();
        InvalidateCreatorSourceLoads();
        CreatorCatalog?.ResetSourceStates();
        CreatorCatalog?.SetPlacementReady(
            false,
            LocalizationKeys.CatalogPlacementRoomUnloaded);
        PublishCreatorSourceProbeFailures(CreatorCatalog);
        ModLog.Info("Room Overlay cleared: " + room.FrameworkLevelKey);
    }

    private void StartRoomPreparation(RoomIdentity room)
    {
        if (room == null || _overlayReconciler == null)
        {
            return;
        }

        _pendingRoomPreparation = room;
        TryStartRoomPreparation();
    }

    private void TryStartRoomPreparation()
    {
        RoomIdentity room = _pendingRoomPreparation;
        if (room == null || _overlayReconciler == null)
        {
            _pendingRoomPreparation = null;
            return;
        }
        if (!IsCurrentRoom(room))
        {
            _pendingRoomPreparation = null;
            return;
        }
        if (UIController.instance == null)
            return;

        _pendingRoomPreparation = null;
        if (_roomPreparation != null)
        {
            UIController.instance.StopCoroutine(_roomPreparation);
        }
        _roomPreparation = UIController.instance.StartCoroutine(PrepareRoomAfterFrame(room));
    }

    private IEnumerator PrepareRoomAfterFrame(RoomIdentity room)
    {
        yield return null;
        if (!IsCurrentRoom(room))
        {
            _roomPreparation = null;
            yield break;
        }

        FrameworkFileResult file = LevelFrameworkAdapter.ImportFile(
            RoomExportPath(room),
            room.ExportFileKey);
        List<string> sourceTypes = [.. LevelEditSession.GetReferencedCreatorTypes(
            file,
            Catalog.Entries)];
        foreach (string type in sourceTypes)
            CreatorCatalog?.RequireSourceLoad(type);
        EnsureCreatorSourceLoad();

        while (RequiresSourcePreparation(sourceTypes))
        {
            if (!IsCurrentRoom(room))
            {
                _roomPreparation = null;
                yield break;
            }

            foreach (string type in sourceTypes)
            {
                if (CreatorCatalog?.GetSourceState(type) == CreatorCatalogSourceState.NotRequested)
                    CreatorCatalog.RequireSourceLoad(type);
            }
            EnsureCreatorSourceLoad();
            yield return null;
        }

        _roomPreparation = null;
        if (!IsCurrentRoom(room))
            yield break;

        PrepareRoom(room, file);
    }

    private bool IsCurrentRoom(RoomIdentity room)
    {
        return _lifecycleBridge != null
            && _lifecycleBridge.CurrentRoom != null
            && _lifecycleBridge.CurrentRoom.Equals(room);
    }

    private bool RequiresSourcePreparation(IEnumerable<string> types)
    {
        if (CreatorCatalog == null)
            return false;

        foreach (string type in types)
        {
            CreatorCatalogSourceState state = CreatorCatalog.GetSourceState(type);
            if (state == CreatorCatalogSourceState.NotRequested
                || state == CreatorCatalogSourceState.Loading)
                return true;
        }

        return false;
    }

    private bool PrepareRoom(RoomIdentity room, FrameworkFileResult file)
    {
        if (room == null || _overlayReconciler == null || file == null)
            return false;

        OriginalObjectBaseline baseline = _originalObjectBaseline;
        if (baseline != null
            && !string.Equals(
                baseline.FrameworkLevelKey,
                room.FrameworkLevelKey,
                System.StringComparison.OrdinalIgnoreCase))
        {
            baseline = null;
        }
        RoomOverlayReconcileResult result = _overlayReconciler.Apply(
            room,
            file,
            baseline,
            new UnityOriginalObjectPathResolver());
        if (!result.Succeeded)
        {
            CreatorCatalog?.SetPlacementReady(
                false,
                LocalizationKeys.CatalogPlacementOverlayNotReady);
            PublishReport("Room import", result.Report, false);
            ModLog.Warn("Room Overlay session was not created; see the Room import summary.");
            return false;
        }

        CreatorCatalog?.SetPlacementReady(true);
        PublishReport("Room import", result.Report, false);
        EditorWidget?.RefreshAfterReport(true);
        return true;
    }

    private void ClearRoomOverlay(bool roomUnloading = false)
    {
        _pendingRoomPreparation = null;
        if (_roomPreparation != null && UIController.instance != null)
        {
            UIController.instance.StopCoroutine(_roomPreparation);
        }
        _roomPreparation = null;

        if (_overlayReconciler == null)
        {
            return;
        }

        ApplyReport report = new();
        bool cleared = roomUnloading
            ? _overlayReconciler.TryClearForRoomUnload(report)
            : _overlayReconciler.TryClear(report);
        if (!cleared && report.Entries.Count > 0)
        {
            PublishReport("Room cleanup", report, false);
        }
    }

    private void DisposePreview()
    {
        System.Exception error = _catalogActions?.ClearPreview();
        if (error != null)
            ModLog.Error("Preview cleanup failed: " + error.Message);
    }

    private void PublishCatalogActionUnavailable(
        string operation,
        string code,
        string reason,
        string messageKey)
    {
        ApplyReport report = new();
        report.WarningKey(code, operation.ToLowerInvariant(), reason, messageKey);
        PublishReport(operation, report);
    }

    private void PublishCreatorSourceFailure(
        string type,
        CreatorFailure failure)
    {
        try
        {
            ApplyReport report = new();
            // A registry failure is another mod's diagnostic, so AddTo draws it as text; every
            // editor-authored outcome is published through the keyed helper instead.
            failure.AddTo(
                report,
                failure.RegistryFailure
                    ? ReportCodes.CreatorUnsupported
                    : ReportCodes.RuntimeCreateFailed,
                type);
            PublishReport("Creator source", report);
        }
        catch (System.Exception exception)
        {
            ModLog.Error("Creator source failure could not be reported: " + exception.Message);
        }
    }

    private void MarkCreatorRuntimeLookupFailed(string type, string reason)
    {
        if (string.IsNullOrEmpty(type))
            return;

        // The runtime factory supplies this reason, so it is external text and stays as written.
        CreatorCatalog?.TrySetSourceState(
            type,
            CreatorCatalogSourceState.Failed,
            reason);
    }

    private void RefreshEditorAfterCreatorSourceLoad()
    {
        try
        {
            EditorWidget?.RefreshAfterReport(true);
        }
        catch (System.Exception exception)
        {
            ModLog.Error("Creator source UI refresh failed: " + exception.Message);
        }
    }

    private void EnsureCreatorSourceLoad()
    {
        if (_creatorSourceLoadsDisabled
            || _creatorSourceLoadRunning
            || CreatorCatalog == null
            || UIController.instance == null)
            return;

        _creatorSourceLoadRunning = true;
        int token = ++_creatorSourceLoadToken;
        try
        {
            UIController.instance.StartCoroutine(ProcessCreatorSourceLoads(token, CreatorCatalog));
        }
        catch (System.Exception exception)
        {
            _creatorSourceLoadRunning = false;
            CreatorFailure failure = CreatorFailure.LoadCouldNotStart(exception.Message);
            ModLog.Error(failure.Message);
            try
            {
                if (CreatorCatalog != null
                    && CreatorCatalog.TryFailNextSourceLoad(failure, out string failedType))
                {
                    PublishCreatorSourceFailure(failedType, failure);
                }

                PublishCreatorSourceProbeFailures(CreatorCatalog);
                RefreshEditorAfterCreatorSourceLoad();
            }
            catch (System.Exception reportingError)
            {
                ModLog.Error("Creator source scheduling failure could not be reported: " + reportingError.Message);
            }
        }
    }

    private void InvalidateCreatorSourceLoads()
    {
        _creatorSourceLoadToken++;
    }

    private IEnumerator ProcessCreatorSourceLoads(
        int token,
        CreatorCatalogController catalog)
    {
        string activeType = null;
        int activeGeneration = 0;
        bool completionRecorded = false;
        bool loadIterationInProgress = false;
        try
        {
            while (token == _creatorSourceLoadToken
                && ReferenceEquals(CreatorCatalog, catalog)
                && catalog.TryBeginNextSourceLoad(out string type, out int generation))
            {
                loadIterationInProgress = true;
                activeType = type;
                activeGeneration = generation;
                completionRecorded = false;
                ModLog.Info(
                    string.Equals(catalog.SelectedType, type, System.StringComparison.Ordinal)
                        ? "Creator source loading: " + type
                            + "; Preview disabled: " + catalog.PreviewUnavailableReason
                            + "; Place disabled: " + catalog.PlaceUnavailableReason
                        : "Creator source loading: " + type);
                CreatorFailure failure = default;
                bool succeeded = false;

                if (!RuntimeCreatorRegistry.TryGet(
                    type,
                    out Blasphemous.Framework.Levels.ObjectCreator creator,
                    out string reason))
                {
                    // The registry's reason comes from the Level Framework or another mod, so it
                    // is an external diagnostic and stays text in both the report and the catalog.
                    failure = CreatorFailure.External(reason, true);
                }
                else if (creator.Loader == null)
                {
                    failure = CreatorFailure.NoRuntimeLoader();
                }
                else
                {
                    IEnumerator load = null;
                    try
                    {
                        load = creator.Loader.Apply();
                    }
                    catch (System.Exception exception)
                    {
                        failure = CreatorFailure.LoadCouldNotStart(exception.Message);
                    }

                    if (load == null)
                    {
                        if (!failure.HasFailure)
                            failure = CreatorFailure.LoadReturnedNoEnumerator();
                    }
                    else
                    {
                        RefreshEditorAfterCreatorSourceLoad();
                        yield return null;

                        bool failed = false;
                        while (true)
                        {
                            bool hasNext;
                            object current = null;
                            try
                            {
                                hasNext = load.MoveNext();
                                if (hasNext)
                                    current = load.Current;
                            }
                            catch (System.Exception exception)
                            {
                                failed = true;
                                failure = CreatorFailure.LoadFailed(exception.Message);
                                break;
                            }

                            if (!hasNext)
                                break;

                            yield return current;
                        }

                        if (failed)
                        {
                            if (!failure.HasFailure)
                                failure = CreatorFailure.LoadFailed(null);
                        }
                        else
                        {
                            if (CreatorSourceProbe.TryConfirmLoadedSource(
                                () => creator.Loader.Result,
                                out CreatorFailure sourceFailure,
                                IsUnavailableUnityObject))
                                succeeded = true;
                            else
                                failure = sourceFailure;
                        }
                    }
                }

                if (!succeeded && !failure.HasFailure)
                    failure = CreatorFailure.LoadFailed(null);

                bool currentCompletion = catalog.CompleteSourceLoad(
                    type,
                    generation,
                    succeeded,
                    failure);
                completionRecorded = true;
                activeType = null;
                if (currentCompletion && !succeeded)
                {
                    PublishCreatorSourceFailure(type, failure);
                }
                else if (currentCompletion)
                {
                    ModLog.Info("Creator source ready: " + type);
                }

                yield return null;
                loadIterationInProgress = false;
            }
        }
        finally
        {
            _creatorSourceLoadRunning = false;
            bool interrupted = !completionRecorded && activeType != null;
            if (!completionRecorded && activeType != null)
            {
                try
                {
                    CreatorFailure interruptedFailure = CreatorFailure.LoadInterrupted();
                    if (catalog.CompleteSourceLoad(
                        activeType,
                        activeGeneration,
                        false,
                        interruptedFailure))
                    {
                        PublishCreatorSourceFailure(activeType, interruptedFailure);
                    }
                }
                catch (System.Exception exception)
                {
                    ModLog.Error("Creator source interruption could not be recorded: " + exception.Message);
                }
            }

            if (!_creatorSourceLoadsDisabled)
            {
                try
                {
                    if (ReferenceEquals(CreatorCatalog, catalog))
                        PublishCreatorSourceProbeFailures(catalog);
                    RefreshEditorAfterCreatorSourceLoad();
                    if (interrupted
                        || loadIterationInProgress
                        || token != _creatorSourceLoadToken
                        || !ReferenceEquals(CreatorCatalog, catalog))
                    {
                        EnsureCreatorSourceLoad();
                    }
                }
                catch (System.Exception exception)
                {
                    ModLog.Error("Creator source scheduler cleanup failed: " + exception.Message);
                }
            }
        }
    }

    private static CreatorSourceProbeResult TryInspectRuntimeSource(string type)
    {
        if (!RuntimeCreatorRegistry.TryGet(
                type,
                out Blasphemous.Framework.Levels.ObjectCreator creator,
                out string error))
        {
            // The registry's failure text is another component's diagnostic, so it stays text.
            return CreatorSourceProbeResult.Failed(
                CreatorFailure.External(error, true));
        }
        if (creator.Loader == null)
            return CreatorSourceProbeResult.Failed(CreatorFailure.NoRuntimeLoader());

        return CreatorSourceProbe.Inspect(
            () => creator.Loader.Result,
            IsUnavailableUnityObject);
    }

    private static bool IsUnavailableUnityObject(object value)
    {
        return value is UnityEngine.Object unityObject && unityObject == null;
    }

    private void PublishCreatorSourceProbeFailures(CreatorCatalogController catalog)
    {
        if (catalog == null)
            return;

        foreach (CreatorSourceProbeFailure failure in catalog.DrainProbeFailures())
        {
            PublishCreatorSourceFailure(
                failure.Type,
                failure.Failure);
        }
    }

    private string RoomExportPath(RoomIdentity room)
    {
        return Path.Combine(
            Path.Combine(
                Path.Combine(FileHandler.ModdingFolder, "levels"),
                ModInfo.MOD_NAME),
            room.ExportFileKey + ".json");
    }

    private static Transform FindCurrentObjectHolder()
    {
        LevelInitializer initializer = UnityEngine.Object.FindObjectOfType<LevelInitializer>();
        return initializer?.transform;
    }

    private static Vector3 CursorWorldPosition()
    {
        if (Camera.main == null)
        {
            return Vector3.zero;
        }

        Vector2 cameraPixels = UnityScreenCoordinateMapper.ToCameraPixels(Camera.main, Input.mousePosition);
        return UnityScreenCoordinateMapper.ToWorldPosition(Camera.main, cameraPixels);
    }

    private void LogCursorPosition(string action, Vector3 worldPosition)
    {
        if (!_verboseDiagnostics
            && string.Equals(action, "CURSOR_PREVIEW", System.StringComparison.Ordinal))
        {
            return;
        }

        Camera camera = Camera.main;
        Vector2 screenPosition = Input.mousePosition;
        Vector2 cameraPixels = UnityScreenCoordinateMapper.ToCameraPixels(camera, screenPosition);
        string targetTextureSize = camera == null || camera.targetTexture == null
            ? "<none>"
            : camera.targetTexture.width + "x" + camera.targetTexture.height;
        ModLog.Debug(
            "[DIAG] " + action
            + " screenPosition=" + screenPosition
            + " cameraPixelPosition=" + cameraPixels
            + " screenSize=" + Screen.width + "x" + Screen.height
            + " targetTextureSize=" + targetTextureSize
            + " worldPosition=" + worldPosition
            + " camera=" + (camera == null ? "<none>" : camera.name)
            + " orthographic=" + (camera != null && camera.orthographic)
            + " pixelRect=" + (camera == null ? "<none>" : camera.pixelRect.ToString()));
    }

    private bool TryPickPlacement(
        string id,
        string action,
        ApplyReport report = null)
    {
        RuntimePlacementManager manager = PlacementManager;
        report ??= new();
        if (manager == null)
        {
            report.ErrorKey(
                ReportCodes.PickNotReady,
                "clipboard",
                "Placement editing is not ready.",
                LocalizationKeys.ReportMessagePlacementNotReady);
            PublishReport(action, report);
            return false;
        }

        bool result = manager.TryPick(id, report, out _);
        PublishReport(action, report);
        return result;
    }

    private bool TryFindAllAtCursor(
        out IList<IRuntimePlacementHandle> handles,
        out CursorLookupFailure failure)
    {
        handles = new IRuntimePlacementHandle[0];
        failure = default;
        if (_runtimeFactory == null || PlacementManager == null)
        {
            failure = CursorLookupFailure.NotReady();
            return false;
        }

        bool found = _runtimeFactory.TryFindAllAtScreenPoint(
            Input.mousePosition,
            out handles,
            out string error);
        if (!found && !string.IsNullOrEmpty(error))
        {
            failure = CursorLookupFailure.Runtime(error);
        }

        return found;
    }

    private static IRuntimePlacementHandle FindCandidateHandle(
        IEnumerable<IRuntimePlacementHandle> handles,
        string placementId)
    {
        foreach (IRuntimePlacementHandle handle in handles ?? [])
        {
            if (handle != null
                && string.Equals(handle.PlacementId, placementId, StringComparison.OrdinalIgnoreCase))
                return handle;
        }

        return null;
    }

    private static EditorRuntimeState CreateEditorState()
    {
        return new EditorRuntimeState(
            0f,
            true,
            true,
            false,
            false,
            false,
            false,
            true,
            false,
            false,
            false,
            true,
            (int)CursorLockMode.None);
    }

    private void CaptureOriginalObjectBaseline(Level oldLevel, Level newLevel)
    {
        string frameworkLevelKey = newLevel?.LevelName ?? string.Empty;
        if (string.IsNullOrEmpty(frameworkLevelKey)
            || string.Equals(frameworkLevelKey, "MainMenu", System.StringComparison.OrdinalIgnoreCase))
        {
            _originalObjectBaseline = null;
            return;
        }

        OriginalObjectBaseline baseline = _originalObjectBaselineCapture.Capture(frameworkLevelKey);
        _originalObjectBaseline = baseline;
        if (baseline.CaptureReport.HasErrors)
        {
            ModLog.Error(
                "Editor Mode could not capture the pre-mod Original Object baseline for "
                + frameworkLevelKey
                + ". Original Objects remain unavailable for this room.");
        }
        else
        {
            ModLog.Info(
                "Captured pre-mod Original Object baseline for "
                + frameworkLevelKey
                + " before ModdingAPI dispatched OnLevelPreloaded.");
        }
    }

    private GameObject CreateEditorGameObject()
    {
        GameObject obj = new("Editor Widget");

        // Add and configure RectTransform BEFORE setting parent
        RectTransform rt = obj.AddComponent<RectTransform>();
        rt.sizeDelta = new(640f, 420f);
        rt.anchorMin = new(0.5f, 0.5f);
        rt.anchorMax = new(0.5f, 0.5f);
        rt.pivot = new(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;

        obj.transform.SetParent(UIModder.Parents.CanvasHighRes, false);
        obj.layer = LayerMask.NameToLayer("UI");
        obj.transform.SetAsLastSibling();

        obj.AddComponent<EditorWidget>();
        rt.localScale = Vector3.one * (rt.parent.GetComponent<RectTransform>().rect.width * 0.8f / rt.rect.width);

        // deactivate the GameObject after initialization for default.
        obj.SetActive(false);
#if DEBUG
        ModLog.Warn($"Created editor widget at anchor position `{rt.anchoredPosition}`, absolute position {rt.position}!");
        ModLog.Warn($"Editor widget anchor min: `{rt.anchorMin}`, pivot {rt.pivot}!");
#endif

        return obj;
    }

    private IEnumerator DelayAndCreateEditorGameObjectCoroutine(
        float delaySeconds,
        int pendingPresentationEpoch)
    {
        _isStartingEditorWidget = true;
        try
        {
            yield return new WaitForSecondsRealtime(delaySeconds);
            if (_presentationEpoch != pendingPresentationEpoch
                || _lifecycleBridge == null
                || _lifecycleBridge.CurrentRoom == null)
            {
                yield break;
            }

            System.Exception failure = null;
            try
            {
                if (EditorWidget == null)
                    EditorWidget = CreateEditorGameObject().GetComponent<EditorWidget>();

                _editorWidgetCreation = null;
                if (_recoverySession.TryPresentDeferred())
                    ShowRecoveryReportToWidget();
            }
            catch (System.Exception exception)
            {
                failure = exception;
            }

            _editorWidgetCreation = null;
            if (failure != null)
            {
                ModLog.Error("Editor Mode widget creation failed: " + failure.Message);
                ExitEditorMode(hideOnFailure: true);
            }
        }
        finally
        {
            _isStartingEditorWidget = false;
            _editorWidgetCreation = null;
        }
    }

    private bool SafeCreateEditorAfterDelay(float delaySeconds)
    {
        if (EditorWidget != null
            || _editorWidgetCreation != null
            || _isStartingEditorWidget)
        {
            return true;
        }

        if (UIController.instance == null)
        {
            ModLog.Warn("Editor Mode widget creation deferred because UI Framework is not ready.");
            return false;
        }

        int pendingPresentationEpoch = _presentationEpoch;
        _editorWidgetCreation = UIController.instance.StartCoroutine(
            DelayAndCreateEditorGameObjectCoroutine(delaySeconds, pendingPresentationEpoch));
        return _editorWidgetCreation != null;
    }

    private void CancelEditorWidgetCreation()
    {
        if (_editorWidgetCreation != null && UIController.instance != null)
            UIController.instance.StopCoroutine(_editorWidgetCreation);

        _editorWidgetCreation = null;
        _isStartingEditorWidget = false;
    }
}