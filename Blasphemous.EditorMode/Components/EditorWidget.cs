using Blasphemous.EditorMode.Content;
using Blasphemous.EditorMode.Diagnostics;
using Blasphemous.EditorMode.Editing;
using Blasphemous.EditorMode.Framework;
using Blasphemous.EditorMode.Localization;
using Blasphemous.Framework.UI;
using Blasphemous.ModdingAPI;
using Framework.Managers;
using Gameplay.UI;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Blasphemous.EditorMode.Components;

/// <summary>Minimal P0 canvas for browsing and commanding the current Room Overlay.</summary>
[DefaultExecutionOrder(10000)]
internal class EditorWidget : MonoBehaviour
{
    private const int StatusFontSize = 13;
    private const int StatusMinimumFontSize = 10;

    internal GameObject freezeGameButtonObj;

    private RectTransform _root;
    private Canvas _canvas;
    private GraphicRaycaster _canvasRaycaster;
    private GameObject _fallbackEventSystem;
    private BaseInputModule[] _inputModulesBeforeEditor;
    private bool[] _inputModulesWereEnabled;
    private StandaloneInputModule _standaloneInputModule;
    private bool _standaloneInputModuleWasAdded;
    private bool _addedCanvasRaycaster;
    private bool _canvasRaycasterWasEnabled;
    private Text _statusText;
    private Text _originalStatusText;
    private GameObject _pageButtonObject;
    private Transform _additionsPageRoot;
    private Transform _originalPageRoot;
    private Transform _defaultParent;
    private Transform _catalogRoot;
    private Transform _candidateRoot;
    private Transform _originalCandidateRoot;
    private ScrollRect _originalCandidateScroll;
    private Transform _originalOperationsRoot;
    private ScrollRect _originalOperationsScroll;
    private Text _originalInspectorText;
    private Transform _propertyRoot;
    private InputField _propertiesField;
    private Text _propertiesWarning;
    private Button _propertiesApplyButton;
    private readonly RawPropertiesDraftState _propertiesDraft = new();
    private bool _settingPropertiesText;
    private readonly PropertiesScrollViewState _propertiesScroll = new();
    private InputField _originalPropertiesField;
    private Text _originalPropertiesWarning;
    private Button _originalPropertiesApplyButton;
    private readonly RawPropertiesDraftState _originalPropertiesDraft = new(StringComparer.Ordinal);
    private bool _settingOriginalPropertiesText;
    private readonly PropertiesScrollViewState _originalPropertiesScroll = new();
    private InputField[] _positionFields;
    private InputField[] _rotationFields;
    private InputField[] _scaleFields;
    private InputField[] _originalPositionFields;
    private InputField[] _originalRotationFields;
    private InputField[] _originalScaleFields;
    private string _selectedId;
    private string _candidateSignature;
    private PlacementTransform _selectedTransform;
    private bool _catalogBuilt;
    private Transform _recoveryRoot;
    private Text _recoveryText;
    private bool _recoveryOnly;
    private Transform _historyRoot;
    private Transform _historyRowsRoot;
    private ScrollRect _historyScroll;
    private Text _historyMarkerText;
    private bool _historyPanelOpen;
    private EditorPage _historyPanelPage;
    private CreatorCatalogController _catalogController;
    private CatalogRowView[] _catalogRows;
    private Button _catalogPreviousButton;
    private Button _catalogNextButton;
    private Text _catalogPageText;
    private Text _catalogDetailsText;
    private Button _catalogPreviewButton;
    private Button _catalogPlaceButton;
    private readonly EditorLabelRegistry _labels = new();
    private readonly IEditorFontProvider _fontProvider = new EditorFontProvider();
    private ITextLabelTarget _pageLabelTarget;
    private ITextLabelTarget _freezeLabelTarget;
    private ITextLabelTarget _recoveryMessageTarget;
    private Font _appliedFont;
    private readonly EditorLanguageRefreshState _languageRefresh = new();
    private bool _refreshingCore;

    private sealed class CatalogRowView
    {
        internal CatalogRowView(Button button, Text label)
        {
            Button = button;
            Label = label;
        }

        internal Button Button { get; }
        internal Text Label { get; }
        internal string Type { get; set; }
    }

    private void Awake()
    {
        _root = GetComponent<RectTransform>();
        _root ??= gameObject.AddComponent<RectTransform>();
        _root.sizeDelta = new Vector2(640f, 420f);
        _canvas = GetComponentInParent<Canvas>();

        Image background = gameObject.GetComponent<Image>() ?? gameObject.AddComponent<Image>();
        background.color = new Color(0f, 0f, 0f, 0.78f);
        background.raycastTarget = true;

        _additionsPageRoot = CreatePageRoot("Additions Page");
        _originalPageRoot = CreatePageRoot("Original Objects Page");
        _defaultParent = _additionsPageRoot;
        Button pageButton = CreateButton(
            "Page Toggle",
            string.Empty,
            new Vector2(0f, 190f),
            () => Main.EditorMode.TrySwitchPage(),
            transform);
        pageButton.GetComponent<RectTransform>().sizeDelta = new Vector2(150f, 26f);
        _pageButtonObject = pageButton.gameObject;
        _pageLabelTarget = new UnityTextLabelTarget(pageButton.GetComponentInChildren<Text>());
        _labels.Register(_pageLabelTarget, LocalizationKeys.UiPageAdditions);

        _statusText = CreateText(
            "Editor Status",
            new Vector2(0f, 148f),
            new Vector2(600f, 62f),
            StatusFontSize,
            TextAnchor.UpperLeft);
        _statusText.verticalOverflow = VerticalWrapMode.Truncate;

        _recoveryRoot = CreatePageRoot("Recovery Report Page");
        _recoveryRoot.gameObject.SetActive(false);
        Text recoveryHeader = CreateText(
            "Recovery Header",
            new Vector2(0f, 160f),
            new Vector2(560f, 34f),
            20,
            TextAnchor.MiddleLeft,
            _recoveryRoot);
        _labels.Register(new UnityTextLabelTarget(recoveryHeader), LocalizationKeys.ReportRecoveryTitle);
        _recoveryText = CreateText(
            "Recovery Message",
            new Vector2(0f, 25f),
            new Vector2(560f, 220f),
            15,
            TextAnchor.UpperLeft,
            _recoveryRoot);
        _recoveryText.verticalOverflow = VerticalWrapMode.Truncate;
        _recoveryMessageTarget = new UnityTextLabelTarget(_recoveryText);
        _labels.Register(_recoveryMessageTarget, LocalizationKeys.ReportRecoveryEmpty);
        CreateLabelButton(
            "Recovery Close",
            LocalizationKeys.ActionClose,
            new Vector2(0f, -170f),
            () => Main.EditorMode.DismissRecoveryReport(),
            _recoveryRoot);

        BuildHistoryPanel();

        CreateLabelText(
            "Catalog Header",
            new Vector2(-195f, 108f),
            new Vector2(230f, 28f),
            18,
            TextAnchor.MiddleLeft,
            LocalizationKeys.CatalogTitle);
        _catalogRoot = new GameObject("Catalog").transform;
        _catalogRoot.SetParent(_additionsPageRoot, false);
        _catalogRoot.localScale = Vector3.one;
        _candidateRoot = new GameObject("Overlap Candidates").transform;
        _candidateRoot.SetParent(_additionsPageRoot, false);
        _candidateRoot.localScale = Vector3.one;

        CreateLabelText(
            "Inspector Header",
            new Vector2(150f, 108f),
            new Vector2(250f, 28f),
            18,
            TextAnchor.MiddleLeft,
            LocalizationKeys.InspectorSelection);

        CreateLabelText("Position Label", new Vector2(100f, 78f), new Vector2(72f, 22f), 12, TextAnchor.MiddleCenter, LocalizationKeys.InspectorPosition);
        CreateLabelText("Rotation Label", new Vector2(190f, 78f), new Vector2(72f, 22f), 12, TextAnchor.MiddleCenter, LocalizationKeys.InspectorRotation);
        CreateLabelText("Scale Label", new Vector2(280f, 78f), new Vector2(72f, 22f), 12, TextAnchor.MiddleCenter, LocalizationKeys.InspectorScale);
        _positionFields = CreateTransformFields("Position", 100f);
        _rotationFields = CreateTransformFields("Rotation", 190f);
        _scaleFields = CreateTransformFields("Scale", 280f);
        CreateLabelButton("Apply Transform", LocalizationKeys.ActionApply, new Vector2(190f, -38f), ApplyTransform);
        CreatePropertiesEditor();

        CreateLabelButton("Import", LocalizationKeys.ActionImport, new Vector2(-235f, -192f), () => Main.EditorMode.TryBeginImportCurrentRoom());
        CreateLabelButton("Export", LocalizationKeys.ActionExport, new Vector2(-155f, -192f), () => Main.EditorMode.ExportCurrentRoom());
        CreateLabelButton("Undo", LocalizationKeys.ActionUndo, new Vector2(-75f, -192f), () => Main.EditorMode.TryUndo());
        CreateLabelButton("Redo", LocalizationKeys.ActionRedo, new Vector2(5f, -192f), () => Main.EditorMode.TryRedo());
        CreateLabelButton("Copy", LocalizationKeys.ActionCopy, new Vector2(85f, -192f), () => Main.EditorMode.TryCopySelected());
        CreateLabelButton("Paste", LocalizationKeys.ActionPaste, new Vector2(165f, -192f), () => Main.EditorMode.TryPasteAtCursor());
        CreateLabelButton("Delete", LocalizationKeys.ActionDelete, new Vector2(245f, -192f), () => Main.EditorMode.TryDeleteSelected());
        CreateLabelButton("Lock", LocalizationKeys.ActionLock, new Vector2(-155f, -160f), () => Main.EditorMode.TryToggleSelectedLock());
        Button historyButton = CreateButton(
            "History",
            string.Empty,
            new Vector2(-235f, -160f),
            OpenHistoryPanel);
        _labels.Register(
            new UnityTextLabelTarget(historyButton.GetComponentInChildren<Text>()),
            LocalizationKeys.HistoryOpen);
        CreateLabelButton("Reset", LocalizationKeys.ActionReset, new Vector2(-75f, -160f), () => Main.EditorMode.TryReset());
        CreateLabelButton("Exit", LocalizationKeys.ActionExit, new Vector2(5f, -160f), () => Main.EditorMode.ExitFromUi());
        Button freezeGameButton = CreateButton(
            "Freeze Game Button",
            string.Empty,
            new Vector2(85f, -160f),
            OnFreezeGameButtonClicked);
        freezeGameButtonObj = freezeGameButton.gameObject;
        _freezeLabelTarget = new UnityTextLabelTarget(freezeGameButton.GetComponentInChildren<Text>());
        _labels.Register(_freezeLabelTarget, LocalizationKeys.ActionFreeze);
        CreateLabelButton("Pick", LocalizationKeys.ActionPick, new Vector2(165f, -160f), () => Main.EditorMode.TryPickSelected());
        CreateLabelButton("Clear Preview", LocalizationKeys.ActionClear, new Vector2(245f, -160f), () => Main.EditorMode.ClearPreview());

        BuildOriginalPageShell();
        _originalPageRoot.gameObject.SetActive(false);
    }

    private void OnEnable()
    {
        EnsureUiInput();
        if (_recoveryOnly)
        {
            return;
        }

        Refresh();
        RefreshFreezeButton();
    }

    private void OnDisable()
    {
        if (_canvasRaycaster != null)
            _canvasRaycaster.enabled = !_addedCanvasRaycaster && _canvasRaycasterWasEnabled;

        if (_standaloneInputModuleWasAdded && _standaloneInputModule != null)
        {
            _standaloneInputModule.enabled = false;
            _standaloneInputModuleWasAdded = false;
        }

        if (_inputModulesBeforeEditor != null)
        {
            for (int i = 0; i < _inputModulesBeforeEditor.Length; i++)
            {
                if (_inputModulesBeforeEditor[i] != null)
                    _inputModulesBeforeEditor[i].enabled = _inputModulesWereEnabled[i];
            }
        }

        _inputModulesBeforeEditor = null;
        _inputModulesWereEnabled = null;
        _standaloneInputModule = null;
        if (_fallbackEventSystem != null)
            _fallbackEventSystem.SetActive(false);
    }

    private void OnDestroy()
    {
        _propertiesScroll.Dispose();
        _originalPropertiesScroll.Dispose();
    }

    private void Update()
    {
        if (_recoveryOnly)
        {
            return;
        }

        EditorMode editor = Main.EditorMode;
        if (editor == null)
        {
            return;
        }

        editor.UpdatePreviewAtCursor();

        if (IsInputFieldFocused())
        {
            return;
        }

        if (editor.ActivePage == EditorPage.OriginalObjects)
        {
            bool selectOriginal = editor.IsInputActionPressed("PickPlacement")
                || editor.IsInputActionPressed("SelectPlacement");
            if (selectOriginal && !IsPointerOverEditorControl())
                editor.TrySelectOriginalAtCursor();
            return;
        }

        if (editor.IsInputActionPressed("PickPlacement"))
        {
            if (IsPointerOverEditorControl())
            {
                editor.ReportPickBlockedByEditorControl();
                return;
            }

            editor.TryPickAtCursor();
            return;
        }

        if (editor.IsInputActionPressed("PlacePreview"))
        {
            if (!IsPointerOverEditorControl())
                editor.TryPlaceSelectedCreator();
            return;
        }

        bool controlPressed = editor.IsInputActionHeld("LeftControl")
            || editor.IsInputActionHeld("RightControl");

        if (controlPressed && editor.IsInputActionPressed("CopyPlacement"))
        {
            editor.TryCopySelected();
            return;
        }

        if (controlPressed && editor.IsInputActionPressed("PastePlacement"))
        {
            editor.TryPasteAtCursor();
            return;
        }

        if (editor.IsInputActionPressed("SelectPlacement") && !IsPointerOverEditorControl())
        {
            editor.TrySelectAtCursor();
        }
    }

    private void LateUpdate()
    {
        ApplyEditorTextAfterLanguageChange();
        if (_recoveryOnly)
        {
            return;
        }

        FollowPropertiesCaretHorizontally(_propertiesField, _propertiesScroll);
        FollowPropertiesCaretHorizontally(_originalPropertiesField, _originalPropertiesScroll);
    }

    private void FollowPropertiesCaretHorizontally(
        InputField field,
        PropertiesScrollViewState scroll)
    {
        if (field == null
            || field.textComponent == null
            || scroll.Viewport == null
            || scroll.Content == null)
            return;

        if (!field.isFocused)
        {
            SetPropertiesHorizontalOffset(scroll, 0f);
            ClearPropertiesFollowCache(scroll);
            return;
        }

        string fullText = field.text ?? string.Empty;
        Text text = field.textComponent;
        string displayedText = text.text ?? string.Empty;
        if (displayedText.Length == 0)
        {
            SetPropertiesHorizontalOffset(scroll, 0f);
            ClearPropertiesFollowCache(scroll);
            return;
        }

        TextGenerator generator = PreparePropertiesGenerator(scroll, text, displayedText);
        UpdatePropertiesLayout(field, scroll, text, displayedText, generator);
        float viewportWidth = scroll.Viewport.rect.width;
        if (viewportWidth <= 0f)
            return;

        int caretPosition = field.caretPosition;
        float contentWidth = scroll.Content.rect.width;
        if (string.Equals(scroll.FollowText, displayedText, StringComparison.Ordinal)
            && scroll.FollowCaret == caretPosition
            && Mathf.Approximately(scroll.FollowViewportWidth, viewportWidth)
            && Mathf.Approximately(scroll.FollowContentWidth, contentWidth))
            return;

        scroll.FollowText = displayedText;
        scroll.FollowCaret = caretPosition;
        scroll.FollowViewportWidth = viewportWidth;
        scroll.FollowContentWidth = contentWidth;

        int displayedStart = FindDisplayedStartIndex(fullText, displayedText, caretPosition);
        int localCaret = Mathf.Clamp(caretPosition - displayedStart, 0, displayedText.Length);
        float caretX = GetPropertiesCaretX(text, generator, displayedText, localCaret);
        float offset = scroll.Content.anchoredPosition.x;
        float followedOffset = PropertiesHorizontalScroll.FollowCaret(
            caretX,
            offset,
            viewportWidth,
            contentWidth);
        SetPropertiesHorizontalOffset(scroll, followedOffset);
    }

    private TextGenerator PreparePropertiesGenerator(
        PropertiesScrollViewState scroll,
        Text text,
        string displayedText)
    {
        float pixelsPerUnit = text.pixelsPerUnit;
        if (string.Equals(scroll.GeneratorText, displayedText, StringComparison.Ordinal)
            && Mathf.Approximately(scroll.GeneratorPixelsPerUnit, pixelsPerUnit))
        {
            return scroll.LayoutGenerator;
        }

        TextGenerationSettings settings = text.GetGenerationSettings(Vector2.zero);
        settings.generateOutOfBounds = true;
        scroll.LayoutGenerator.Populate(displayedText, settings);
        scroll.GeneratorText = displayedText;
        scroll.GeneratorPixelsPerUnit = pixelsPerUnit;
        return scroll.LayoutGenerator;
    }

    private void UpdatePropertiesLayout(
        InputField field,
        PropertiesScrollViewState scroll,
        Text text,
        string displayedText,
        TextGenerator generator)
    {
        if (scroll.Viewport == null || scroll.Content == null)
            return;

        RectTransform fieldRect = field.transform as RectTransform;
        if (fieldRect == null)
            return;

        float fieldWidth = fieldRect.rect.width;
        float fieldHeight = fieldRect.rect.height;
        if (fieldWidth <= 0f || fieldHeight <= 0f)
            return;

        if (string.Equals(scroll.SizedText, displayedText, StringComparison.Ordinal)
            && Mathf.Approximately(scroll.SizedFieldWidth, fieldWidth)
            && Mathf.Approximately(scroll.SizedFieldHeight, fieldHeight)
            && Mathf.Approximately(scroll.SizedPixelsPerUnit, text.pixelsPerUnit))
            return;

        scroll.SizedText = displayedText;
        scroll.SizedFieldWidth = fieldWidth;
        scroll.SizedFieldHeight = fieldHeight;
        scroll.SizedPixelsPerUnit = text.pixelsPerUnit;
        float innerWidth = Mathf.Max(1f, fieldWidth - 8f);
        float innerHeight = Mathf.Max(1f, fieldHeight - 8f);
        float lineHeight = generator.lineCount > 0
            ? generator.lines[0].height / text.pixelsPerUnit
            : 0f;
        float contentHeight = innerHeight;
        if (lineHeight > 0f)
        {
            int visibleLines = Mathf.Max(1, Mathf.FloorToInt((innerHeight + 0.001f) / lineHeight));
            contentHeight = Mathf.Min(innerHeight, visibleLines * lineHeight);
        }

        TextGenerationSettings widthSettings = text.GetGenerationSettings(Vector2.zero);
        float contentWidth = scroll.PreferredWidthGenerator.GetPreferredWidth(displayedText, widthSettings)
            / text.pixelsPerUnit;
        scroll.Content.sizeDelta = new Vector2(
            Mathf.Max(innerWidth, contentWidth + 4f),
            contentHeight);
        SetPropertiesViewportHeight(scroll, contentHeight);
    }

    private void SetPropertiesViewportHeight(PropertiesScrollViewState scroll, float height)
    {
        RectTransform parent = scroll.Viewport?.parent as RectTransform;
        if (parent == null)
            return;

        float parentHeight = parent.rect.height;
        if (parentHeight <= 0f)
            return;

        Vector2 min = scroll.Viewport.offsetMin;
        min.y = Mathf.Max(4f, parentHeight - 4f - height);
        Vector2 max = scroll.Viewport.offsetMax;
        max.y = -4f;
        if (!Mathf.Approximately(scroll.Viewport.offsetMin.y, min.y))
            scroll.Viewport.offsetMin = min;
        if (!Mathf.Approximately(scroll.Viewport.offsetMax.y, max.y))
            scroll.Viewport.offsetMax = max;
    }

    private static int FindDisplayedStartIndex(string fullText, string displayedText, int caretPosition)
    {
        int firstMatch = fullText.IndexOf(displayedText, StringComparison.Ordinal);
        int candidate = firstMatch;
        while (candidate >= 0)
        {
            int end = candidate + displayedText.Length;
            if (caretPosition >= candidate && caretPosition <= end)
                return candidate;

            candidate = fullText.IndexOf(displayedText, candidate + 1, StringComparison.Ordinal);
        }

        return firstMatch < 0 ? 0 : firstMatch;
    }

    private static float GetPropertiesCaretX(
        Text text,
        TextGenerator generator,
        string displayedText,
        int caretIndex)
    {
        float x = 0f;
        if (caretIndex == displayedText.Length && caretIndex > 0
            && (displayedText[caretIndex - 1] == '\n' || displayedText[caretIndex - 1] == '\r'))
        {
            x = 0f;
        }
        else if (caretIndex < generator.characterCountVisible)
        {
            x = generator.characters[caretIndex].cursorPos.x;
        }
        else if (caretIndex > 0)
        {
            UICharInfo previous = generator.characters[caretIndex - 1];
            x = previous.cursorPos.x + previous.charWidth;
        }

        return x / text.pixelsPerUnit;
    }

    private void SetPropertiesHorizontalOffset(PropertiesScrollViewState scroll, float offset)
    {
        if (scroll.Content == null)
            return;

        Vector2 position = scroll.Content.anchoredPosition;
        if (Mathf.Approximately(position.x, offset))
            return;

        position.x = offset;
        scroll.Content.anchoredPosition = position;
    }

    private void ClearPropertiesFollowCache(PropertiesScrollViewState scroll)
    {
        scroll.FollowText = null;
        scroll.FollowCaret = -1;
        scroll.FollowViewportWidth = float.NaN;
        scroll.FollowContentWidth = float.NaN;
    }

    private bool IsPointerOverEditorControl()
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null)
        {
            return false;
        }

        PointerEventData pointer = new(eventSystem)
        {
            position = Input.mousePosition
        };
        List<RaycastResult> raycastResults = [];
        eventSystem.RaycastAll(pointer, raycastResults);

        List<EditorPointerHit> hits = [];
        foreach (RaycastResult result in raycastResults)
        {
            GameObject hit = result.gameObject;
            if (hit == null)
                continue;

            Transform hitTransform = hit.transform;
            bool belongsToEditor = hitTransform == transform || hitTransform.IsChildOf(transform);
            bool hasEnabledSelectable = false;
            bool hasEnabledScrollRect = false;
            if (belongsToEditor)
            {
                FindEnabledEditorControls(
                    hitTransform,
                    out hasEnabledSelectable,
                    out hasEnabledScrollRect);
            }
            hits.Add(new EditorPointerHit(
                belongsToEditor,
                hasEnabledSelectable,
                hasEnabledScrollRect));
        }

        return EditorPointerHitPolicy.IsPointerOverInteractiveControl(hits);
    }

    private void FindEnabledEditorControls(
        Transform hitTransform,
        out bool hasEnabledSelectable,
        out bool hasEnabledScrollRect)
    {
        hasEnabledSelectable = false;
        hasEnabledScrollRect = false;
        for (Transform current = hitTransform; current != null; current = current.parent)
        {
            Selectable selectable = current.GetComponent<Selectable>();
            if (selectable != null && selectable.isActiveAndEnabled && selectable.IsInteractable())
                hasEnabledSelectable = true;

            ScrollRect scrollRect = current.GetComponent<ScrollRect>();
            if (scrollRect != null && scrollRect.isActiveAndEnabled)
                hasEnabledScrollRect = true;

            if (current == transform)
                break;
        }
    }

    internal void Refresh()
    {
        Main.EditorMode?.ClearRawPropertiesDiagnostics();
        RefreshCore(false);
    }

    internal void RefreshAfterReport(bool preservePropertiesDraft)
    {
        RefreshCore(preservePropertiesDraft);
    }

    internal void ShowRecoveryReport(string summary, string actionableMessage)
    {
        _recoveryOnly = true;
        SetRecoveryMessage(summary, actionableMessage);
        SetRecoveryVisibility(true);
        ApplyEditorText();
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
    }

    internal void HideEditorSurface()
    {
        _recoveryOnly = false;
        _historyPanelOpen = false;
        SetRecoveryVisibility(false);

        if (gameObject.activeSelf)
        {
            gameObject.SetActive(false);
        }
    }

    internal void ShowEditorSurface()
    {
        _recoveryOnly = false;
        _historyPanelOpen = false;
        if (_historyRoot != null)
        {
            _historyRoot.gameObject.SetActive(false);
        }

        SetRecoveryVisibility(false);
        if (gameObject.activeSelf)
        {
            gameObject.SetActive(false);
        }

        gameObject.SetActive(true);
        transform.SetAsLastSibling();
    }

    /// <summary>
    /// Guards one composition pass, including the pass a language change runs from
    /// <see cref="LateUpdate"/>.
    /// </summary>
    /// <remarks>
    /// A pass writes text into fields whose change callbacks can ask for another pass, so a
    /// re-entrant call is dropped instead of running the composition twice. The guard is released
    /// in <c>finally</c> so a pass that leaves through one of its early returns still reopens it.
    /// </remarks>
    private void RefreshCore(bool preservePropertiesDraft)
    {
        if (_refreshingCore)
        {
            return;
        }

        _refreshingCore = true;
        try
        {
            RefreshCorePass(preservePropertiesDraft);
        }
        finally
        {
            _refreshingCore = false;
        }
    }

    private void RefreshCorePass(bool preservePropertiesDraft)
    {
        if (_recoveryOnly)
        {
            RefreshRecoveryReport();
            ApplyEditorText();
            return;
        }

        EditorMode editor = Main.EditorMode;
        if (editor == null)
        {
            return;
        }

        EditorPage activePage = editor.ActivePage;
        if (_historyPanelOpen && activePage != _historyPanelPage)
        {
            // A page switch closes the panel. The panel is a full surface that hides the page
            // toggle, so this is an unreachable invariant today; it is kept so a future page
            // switch path cannot leave another page's history on screen.
            _historyPanelOpen = false;
        }

        RefreshPageVisibility(activePage);
        ApplyEditorText();
        ApplyHistoryPanelVisibility();
        if (_historyPanelOpen)
            RefreshHistoryPanel();
        if (activePage == EditorPage.OriginalObjects)
        {
            RefreshOriginalPage(editor, preservePropertiesDraft);
            return;
        }

        if (editor.CreatorCatalog != null
            && (!_catalogBuilt || !ReferenceEquals(_catalogController, editor.CreatorCatalog)))
        {
            BuildCatalog(editor.CreatorCatalog);
            ResolveLabels();
        }
        if (_catalogBuilt)
            RefreshCatalog();

        if (_statusText == null)
        {
            return;
        }

        string room = editor.CurrentRoom == null
            ? null
            : editor.CurrentRoom.FrameworkLevelKey + editor.CurrentRoom.TargetSceneSuffix;
        string selected = editor.PlacementManager == null || editor.PlacementManager.Selected == null
            ? null
            : editor.PlacementManager.Selected.Id;
        PlacementRecord selectedPlacement = editor.PlacementManager?.Selected;
        string selectedPlacementId = selectedPlacement?.Id;
        bool refreshTransformFields = TransformInspectorValues.ShouldRefreshTransformFields(
            _selectedId,
            _selectedTransform,
            selectedPlacementId,
            selectedPlacement?.Transform,
            out bool selectionChanged);
        if (selectionChanged)
        {
            _selectedId = selectedPlacementId;
            editor.ClearRawPropertiesDiagnostics();
        }
        if (refreshTransformFields)
        {
            _selectedTransform = selectedPlacement?.Transform;
            SetTransformFields(selectedPlacement);
        }
        SetPropertiesEditor(selectedPlacement, preservePropertiesDraft);
        ApplyReportSurface reportSurface = editor.ReportSurface;
        IEditorLocalization localization = editor.Localization;
        StatusParagraphValues paragraphValues = new()
        {
            Room = room,
            SessionState = editor.Session == null ? (LevelEditSessionState?)null : editor.Session.State,
            SelectedPlacementId = selected,
            IsLocked = selectedPlacement == null ? (bool?)null : selectedPlacement.IsLocked,
            DependenciesCompatible = Main.DependencyStatus == null
                ? (bool?)null
                : Main.DependencyStatus.IsCompatible,
            PreviewStatus = editor.PreviewStatus,
            ClipboardStatus = editor.ClipboardStatus,
            LastReportText = reportSurface == null ? null : reportSurface.UiText,
        };
        string paragraph = StatusParagraphComposer.Compose(localization, paragraphValues);
        _statusText.fontSize = StatusFontSize;
        string status = reportSurface == null || string.IsNullOrEmpty(reportSurface.UiText)
            ? paragraph
            : ComposeStatusText(reportSurface, paragraph, localization);
        _statusText.text = status;
        RefreshCandidateList(editor);
    }

    private void RefreshRecoveryReport()
    {
        ApplyReportSurface reportSurface = Main.EditorMode == null
            ? null
            : Main.EditorMode.ReportSurface;
        SetRecoveryMessage(
            reportSurface == null ? null : reportSurface.UiText,
            reportSurface == null ? null : reportSurface.ActionableMessage);
    }

    private void SetRecoveryMessage(string summary, string actionableMessage)
    {
        string message;
        if (string.IsNullOrEmpty(summary))
        {
            message = actionableMessage;
        }
        else if (string.IsNullOrEmpty(actionableMessage))
        {
            message = summary;
        }
        else
        {
            message = summary + "\n\n" + actionableMessage;
        }

        if (string.IsNullOrEmpty(message))
        {
            _labels.Register(_recoveryMessageTarget, LocalizationKeys.ReportRecoveryEmpty);
            return;
        }

        _labels.Unregister(_recoveryMessageTarget);
        _recoveryText.text = message;
    }

    private void ApplyEditorText()
    {
        ApplyEditorFont();
        _languageRefresh.MarkApplied(_fontProvider.CurrentLanguageCode);
        ResolveLabels();
    }

    private void ResolveLabels()
    {
        IEditorLocalization localization = Main.EditorMode == null
            ? null
            : Main.EditorMode.Localization;
        _labels.ResolveAll(localization);
    }

    private static string ResolveText(string key)
    {
        IEditorLocalization localization = Main.EditorMode == null
            ? null
            : Main.EditorMode.Localization;
        return StatusParagraphComposer.Resolve(localization, key);
    }

    private void ApplyEditorFont()
    {
        Font font = _fontProvider.ResolveCurrentFont();
        if (font == null || ReferenceEquals(font, _appliedFont))
            return;

        _appliedFont = font;
        Text[] texts = GetComponentsInChildren<Text>(true);
        for (int index = 0; index < texts.Length; index++)
        {
            if (texts[index].font != font)
                texts[index].font = font;
        }

        _propertiesScroll.InvalidateLayoutCache();
        _originalPropertiesScroll.InvalidateLayoutCache();
    }

    /// <summary>
    /// Re-runs the whole composition when the game language changes while the widget is open.
    /// </summary>
    /// <remarks>
    /// The label pass alone cannot redraw the composed surfaces: the status paragraph and its
    /// sentinels, the catalog details, the availability reason, the page counter, the Original
    /// Objects surface, and an open history panel are all built inside <see cref="RefreshCore"/>.
    /// Running that one pass also resolves the registered labels and the recovery report, so the
    /// recovery-only island keeps following the language even though <see cref="LateUpdate"/>
    /// returns early for it afterwards. The operator's raw properties draft is preserved because a
    /// language change is not an edit. The applied code is recorded by the pass itself, so the next
    /// frame observes no change and a language that did not change costs nothing.
    /// </remarks>
    private void ApplyEditorTextAfterLanguageChange()
    {
        if (!_languageRefresh.RequiresRefresh(_fontProvider.CurrentLanguageCode))
        {
            return;
        }

        RefreshCore(true);
    }

    private void RefreshPageVisibility(EditorPage activePage)
    {
        SetRecoveryVisibility(false);
        bool showOriginal = activePage == EditorPage.OriginalObjects;
        if (_additionsPageRoot != null)
            _additionsPageRoot.gameObject.SetActive(!showOriginal);
        if (_originalPageRoot != null)
            _originalPageRoot.gameObject.SetActive(showOriginal);

        _labels.Register(
            _pageLabelTarget,
            showOriginal ? LocalizationKeys.UiPageOriginal : LocalizationKeys.UiPageAdditions);
    }

    private void SetRecoveryVisibility(bool showRecovery)
    {
        if (_recoveryRoot != null)
        {
            _recoveryRoot.gameObject.SetActive(showRecovery);
        }

        if (_historyRoot != null)
        {
            _historyRoot.gameObject.SetActive(!showRecovery && _historyPanelOpen);
        }

        if (_statusText != null)
        {
            _statusText.gameObject.SetActive(!showRecovery);
        }

        if (_pageButtonObject != null)
        {
            _pageButtonObject.gameObject.SetActive(!showRecovery);
        }

        if (!showRecovery)
        {
            return;
        }

        if (_additionsPageRoot != null)
        {
            _additionsPageRoot.gameObject.SetActive(false);
        }

        if (_originalPageRoot != null)
        {
            _originalPageRoot.gameObject.SetActive(false);
        }
    }

    private void BuildHistoryPanel()
    {
        _historyRoot = CreatePageRoot("History Page");
        _historyRoot.gameObject.SetActive(false);

        Text header = CreateText(
            "History Header",
            new Vector2(-180f, 170f),
            new Vector2(240f, 34f),
            20,
            TextAnchor.MiddleLeft,
            _historyRoot);
        _labels.Register(new UnityTextLabelTarget(header), LocalizationKeys.HistoryTitle);

        Button close = CreateButton(
            "History Close",
            string.Empty,
            new Vector2(250f, 170f),
            CloseHistoryPanel,
            _historyRoot);
        close.GetComponent<RectTransform>().sizeDelta = new Vector2(90f, 28f);
        _labels.Register(
            new UnityTextLabelTarget(close.GetComponentInChildren<Text>()),
            LocalizationKeys.HistoryClose);

        _historyMarkerText = CreateText(
            "History Marker",
            new Vector2(0f, 132f),
            new Vector2(560f, 30f),
            14,
            TextAnchor.MiddleLeft,
            _historyRoot);

        _historyRowsRoot = CreateScrollView(
            "History Steps",
            _historyRoot,
            new Vector2(0f, -40f),
            new Vector2(560f, 300f),
            out _historyScroll);
    }

    private void OpenHistoryPanel()
    {
        _historyPanelOpen = true;
        _historyPanelPage = Main.EditorMode == null
            ? EditorPage.Additions
            : Main.EditorMode.ActivePage;
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem != null)
        {
            eventSystem.SetSelectedGameObject(null);
        }

        ApplyEditorText();
        ApplyHistoryPanelVisibility();
        RefreshHistoryPanel();
    }

    private void CloseHistoryPanel()
    {
        _historyPanelOpen = false;
        EditorMode editor = Main.EditorMode;
        if (editor != null)
        {
            RefreshPageVisibility(editor.ActivePage);
        }

        ApplyHistoryPanelVisibility();
        ApplyEditorText();
    }

    /// <summary>
    /// Re-asserts the panel and the page-root deactivation after every refresh pass.
    /// </summary>
    /// <remarks>
    /// <see cref="RefreshPageVisibility"/> always re-activates one page root and calls
    /// <see cref="SetRecoveryVisibility"/> with false, so a one-time setup would be undone by the
    /// next report. This runs after that call on every refresh to keep the full-surface panel
    /// covering the paginated editing surface and its always-visible chrome.
    /// </remarks>
    private void ApplyHistoryPanelVisibility()
    {
        bool show = _historyPanelOpen && !_recoveryOnly;
        if (_historyRoot != null)
        {
            _historyRoot.gameObject.SetActive(show);
        }

        if (!show)
        {
            return;
        }

        _historyRoot.SetAsLastSibling();

        if (_additionsPageRoot != null)
        {
            _additionsPageRoot.gameObject.SetActive(false);
        }

        if (_originalPageRoot != null)
        {
            _originalPageRoot.gameObject.SetActive(false);
        }

        if (_statusText != null)
        {
            _statusText.gameObject.SetActive(false);
        }

        if (_pageButtonObject != null)
        {
            _pageButtonObject.gameObject.SetActive(false);
        }
    }

    private void RefreshHistoryPanel()
    {
        if (!_historyPanelOpen || _historyRowsRoot == null || _historyMarkerText == null)
        {
            return;
        }

        EditorMode editor = Main.EditorMode;
        if (editor == null)
        {
            return;
        }

        EditCommandHistory history = ActiveHistory(editor);
        IEditorLocalization localization = editor.Localization;
        int stepCount = history == null ? 0 : history.StepCount;
        int currentIndex = history == null ? 0 : history.CurrentIndex;

        _historyMarkerText.text = HistoryPanelPresenter.ComposeMarker(
            localization,
            stepCount,
            currentIndex);

        for (int index = _historyRowsRoot.childCount - 1; index >= 0; index--)
        {
            UnityEngine.Object.Destroy(_historyRowsRoot.GetChild(index).gameObject);
        }

        IList<HistoryPanelRow> rows = HistoryPanelPresenter.BuildRows(
            history == null ? new string[0] : history.StepNames,
            currentIndex);

        const float rowHeight = 24f;
        const float rowWidth = 544f;
        for (int index = 0; index < rows.Count; index++)
        {
            HistoryPanelRow row = rows[index];
            int position = row.Position;
            Button button = CreateButton(
                "History Step " + row.Position,
                string.Empty,
                Vector2.zero,
                () => JumpToHistoryStep(position),
                _historyRowsRoot);
            ConfigureTopAnchored(
                button.GetComponent<RectTransform>(),
                new Vector2(0f, -4f - (index * rowHeight)),
                new Vector2(rowWidth, 22f));

            Text label = button.GetComponentInChildren<Text>();
            if (label == null)
            {
                continue;
            }

            label.fontSize = 12;
            label.alignment = TextAnchor.MiddleLeft;
            label.color = row.IsCurrent ? new Color(1f, 0.86f, 0.35f) : Color.black;
            string composed = HistoryPanelPresenter.ComposeRowLabel(localization, row);
            label.text = HistoryPanelPresenter.Truncate(
                composed,
                candidate => FitsHistoryRowLabel(label, candidate, rowWidth - 16f));
        }

        SetScrollContentHeight(
            _historyRowsRoot,
            _historyScroll,
            _historyScroll == null ? null : _historyScroll.viewport,
            8f + (rows.Count * rowHeight));

        if (currentIndex > 0)
        {
            ScrollHistoryRowIntoView(currentIndex - 1);
        }
    }

    /// <summary>
    /// Moves the active page's cursor to the step at the clicked one-based row position.
    /// </summary>
    /// <remarks>
    /// The row list is destroyed and rebuilt on every report, so a retained row can outlive the
    /// history it was built from; the index is clamped against the active history at click time
    /// rather than trusted from the row it was built against. A click on the step the cursor
    /// already identifies is left alone: the jump would be a no-op and could only publish an
    /// empty report. Everything else goes through the one mode-level jump, which publishes exactly
    /// one report and rebuilds the panel from the cursor that was actually reached, so a jump that
    /// stopped early is shown truthfully.
    /// </remarks>
    private void JumpToHistoryStep(int position)
    {
        EditorMode editor = Main.EditorMode;
        if (editor == null)
        {
            return;
        }

        EditCommandHistory history = ActiveHistory(editor);
        if (history == null)
        {
            return;
        }

        int target = HistoryPanelPresenter.JumpIndex(position, history.StepCount);
        if (target == history.CurrentIndex)
        {
            return;
        }

        editor.TryJumpToEditStep(target);
    }

    /// <summary>
    /// Brings one row back into the viewport after a rebuild.
    /// </summary>
    /// <remarks>
    /// <see cref="SetScrollContentHeight"/> resets the shared scroll helper to the top, so every
    /// rebuild would otherwise hide a current step below the first screen. The row is centered when
    /// there is room to scroll and clamped at the ends, which keeps the marker and its row together.
    /// </remarks>
    private void ScrollHistoryRowIntoView(int rowIndex)
    {
        if (_historyScroll == null || _historyRowsRoot == null)
        {
            return;
        }

        RectTransform viewport = _historyScroll.viewport;
        RectTransform content = _historyRowsRoot as RectTransform;
        if (viewport == null || content == null)
        {
            return;
        }

        float viewportHeight = viewport.rect.height;
        if (viewportHeight <= 0f)
        {
            return;
        }

        float maxScroll = content.sizeDelta.y - viewportHeight;
        if (maxScroll <= 0f)
        {
            _historyScroll.verticalNormalizedPosition = 1f;
            return;
        }

        const float rowHeight = 24f;
        const float rowTopOffset = 4f;
        const float rowVisibleHeight = 22f;
        float rowTop = rowTopOffset + (rowIndex * rowHeight);
        float centeredOffset = rowTop - ((viewportHeight - rowVisibleHeight) * 0.5f);
        float offset = Mathf.Clamp(centeredOffset, 0f, maxScroll);
        _historyScroll.verticalNormalizedPosition = 1f - (offset / maxScroll);
    }

    private static bool FitsHistoryRowLabel(Text text, string candidate, float width)
    {
        if (text == null || width <= 0f)
        {
            return true;
        }

        TextGenerationSettings settings = text.GetGenerationSettings(Vector2.zero);
        float preferredWidth = text.cachedTextGeneratorForLayout.GetPreferredWidth(
            candidate,
            settings) / text.pixelsPerUnit;
        return preferredWidth <= width;
    }

    private static EditCommandHistory ActiveHistory(EditorMode editor)
    {
        EditorPageController pages = editor.Pages;
        if (pages == null)
        {
            return null;
        }

        return editor.ActivePage == EditorPage.OriginalObjects
            ? pages.OriginalObjects.History
            : pages.Additions.History;
    }

    private void RefreshOriginalPage(
        EditorMode editor,
        bool preservePropertiesDraft)
    {
        if (_originalStatusText == null)
            return;

        OriginalObjectPage page = editor.Pages?.OriginalObjects;
        string room = editor.CurrentRoom == null
            ? null
            : editor.CurrentRoom.FrameworkLevelKey + editor.CurrentRoom.TargetSceneSuffix;
        string selected = page?.Selected == null
            ? null
            : page.Selected.DisplayText;
        ApplyReportSurface reportSurface = editor.ReportSurface;
        string lastReport = null;
        if (reportSurface != null && !string.IsNullOrEmpty(reportSurface.UiText))
        {
            lastReport = reportSurface.UiText;
            if (reportSurface.HasActionableMessage)
                lastReport += " " + reportSurface.ActionableMessage;
        }
        OriginalObjectStatusValues statusValues = new()
        {
            Room = room,
            SessionState = editor.Session == null ? (LevelEditSessionState?)null : editor.Session.State,
            CatalogCount = page == null ? 0 : page.CatalogCount,
            VisibleCount = page == null ? 0 : page.VisibleCount,
            CandidateCount = page == null ? 0 : page.Candidates.Count,
            SelectedDisplayText = selected,
            LastReportText = lastReport,
        };
        _originalStatusText.text = OriginalObjectStatusComposer.Compose(
            editor.Localization,
            statusValues);

        if (_originalInspectorText != null)
        {
            IEditorLocalization localization = editor.Localization;
            _originalInspectorText.text = page?.Selected == null
                ? StatusParagraphComposer.Resolve(
                    localization,
                    LocalizationKeys.OriginalInspectorEmpty)
                : StatusParagraphComposer.Format(
                    StatusParagraphComposer.Resolve(
                        localization,
                        LocalizationKeys.OriginalInspectorSummary),
                    page.Selected.DisplayText,
                    ActiveStateText(localization, page.Selected.IsActive, true),
                    ActiveStateText(localization, page.SelectedIsRuntimeActive, false),
                    page.Selected.ObjectKey,
                    FormatOriginalEditState(localization, page));
        }

        SetOriginalTransformFields(page);
        SetOriginalPropertiesEditor(page, preservePropertiesDraft);
        BuildOriginalOperations(page);
        BuildOriginalCandidates(page);
    }

    private static string ActiveStateText(
        IEditorLocalization localization,
        bool active,
        bool targetedWhenInactive)
    {
        if (active)
            return StatusParagraphComposer.Resolve(localization, LocalizationKeys.OriginalActiveYes);

        return StatusParagraphComposer.Resolve(
            localization,
            targetedWhenInactive
                ? LocalizationKeys.OriginalActiveTargeted
                : LocalizationKeys.OriginalActiveNo);
    }

    private static string FormatOriginalEditState(
        IEditorLocalization localization,
        OriginalObjectPage page)
    {
        if (page.SelectedHasConflict)
        {
            return StatusParagraphComposer.Resolve(
                localization,
                LocalizationKeys.OriginalEditConflict);
        }

        if (page.SelectedHasDeletion)
        {
            return StatusParagraphComposer.Resolve(
                localization,
                LocalizationKeys.OriginalEditDeletion);
        }

        FrameworkObjectData modification = page.SelectedModification;
        return modification == null
            ? StatusParagraphComposer.Resolve(localization, LocalizationKeys.OriginalEditBaseline)
            : StatusParagraphComposer.Format(
                StatusParagraphComposer.Resolve(
                    localization,
                    LocalizationKeys.OriginalEditModification),
                modification.Type,
                modification.Id);
    }

    private void BuildOriginalCandidates(OriginalObjectPage page)
    {
        if (_originalCandidateRoot == null)
            return;

        for (int index = _originalCandidateRoot.childCount - 1; index >= 0; index--)
            UnityEngine.Object.Destroy(_originalCandidateRoot.GetChild(index).gameObject);

        IList<OriginalObjectCandidate> candidates =
            page == null ? new OriginalObjectCandidate[0] : page.Candidates;
        if (candidates.Count == 0)
        {
            if (_originalCandidateScroll != null)
                _originalCandidateScroll.gameObject.SetActive(false);
            SetScrollContentHeight(_originalCandidateRoot, _originalCandidateScroll, _originalCandidateRoot.parent as RectTransform, 0f);
            return;
        }

        if (_originalCandidateScroll != null)
            _originalCandidateScroll.gameObject.SetActive(true);
        float contentHeight = 8f + (candidates.Count * 24f);
        for (int index = 0; index < candidates.Count; index++)
        {
            OriginalObjectCandidate candidate = candidates[index];
            Button row = CreateButton(
                "Original Candidate " + index,
                candidate.DisplayText,
                new Vector2(0f, -4f - (index * 24f)),
                () => Main.EditorMode.TryChooseOriginalCandidate(candidate.DisplayText),
                _originalCandidateRoot);
            RectTransform rowRect = row.GetComponent<RectTransform>();
            ConfigureTopAnchored(rowRect, new Vector2(0f, -4f - (index * 24f)), new Vector2(240f, 22f));
        }

        SetScrollContentHeight(
            _originalCandidateRoot,
            _originalCandidateScroll,
            _originalCandidateRoot.parent as RectTransform,
            contentHeight);
    }

    private void BuildOriginalOperations(OriginalObjectPage page)
    {
        if (_originalOperationsRoot == null)
            return;

        for (int index = _originalOperationsRoot.childCount - 1; index >= 0; index--)
            UnityEngine.Object.Destroy(_originalOperationsRoot.GetChild(index).gameObject);

        if (page == null || page.Operations.Count == 0)
        {
            Text empty = CreateLabelText(
                "Original Operations Empty",
                Vector2.zero,
                new Vector2(240f, 44f),
                10,
                TextAnchor.UpperLeft,
                LocalizationKeys.OriginalOperationsEmpty,
                _originalOperationsRoot);
            ConfigureTopAnchored(
                empty.rectTransform,
                new Vector2(0f, -4f),
                new Vector2(240f, 44f));
            SetScrollContentHeight(
                _originalOperationsRoot,
                _originalOperationsScroll,
                _originalOperationsScroll?.viewport,
                132f);
            ResolveLabels();
            return;
        }

        IEditorLocalization localization = Main.EditorMode == null
            ? null
            : Main.EditorMode.Localization;
        const float rowHeight = 56f;
        for (int index = 0; index < page.Operations.Count; index++)
        {
            OriginalObjectOperation operation = page.Operations[index];
            float y = -4f - (index * rowHeight);
            bool showKeep = operation.IsLocatable && operation.HasConflict;
            float textX = operation.IsLocatable ? (showKeep ? -55f : -30f) : 0f;
            float textWidth = operation.IsLocatable ? (showKeep ? 130f : 180f) : 230f;
            Text rowText = CreateText(
                "Original Operation " + index,
                Vector2.zero,
                new Vector2(textWidth, 48f),
                9,
                TextAnchor.UpperLeft,
                _originalOperationsRoot);
            rowText.text = FormatOriginalOperation(localization, operation);
            ConfigureTopAnchored(
                rowText.rectTransform,
                new Vector2(textX, y),
                new Vector2(textWidth, 48f));

            if (!operation.IsLocatable)
                continue;

            Button select = CreateLabelButton(
                "Select Original Operation " + index,
                LocalizationKeys.ActionSelect,
                Vector2.zero,
                () => Main.EditorMode.TrySelectOriginal(operation.DisplayIdentity),
                _originalOperationsRoot);
            ConfigureTopAnchored(
                select.GetComponent<RectTransform>(),
                new Vector2(showKeep ? 24f : 96f, y - (showKeep ? 24f : 0f)),
                new Vector2(showKeep ? 50f : 54f, 22f));
            if (!showKeep)
                continue;

            Button keep = CreateLabelButton(
                "Resolve Original Conflict " + index,
                LocalizationKeys.ActionKeep,
                Vector2.zero,
                () => Main.EditorMode.TryResolveOriginalConflict(operation),
                _originalOperationsRoot);
            ConfigureTopAnchored(
                keep.GetComponent<RectTransform>(),
                new Vector2(86f, y - 24f),
                new Vector2(50f, 22f));
        }

        ResolveLabels();
        SetScrollContentHeight(
            _originalOperationsRoot,
            _originalOperationsScroll,
            _originalOperationsScroll?.viewport,
            8f + (page.Operations.Count * rowHeight));
    }

    private static string FormatOriginalOperation(
        IEditorLocalization localization,
        OriginalObjectOperation operation)
    {
        string kind = StatusParagraphComposer.Resolve(
            localization,
            operation.Kind == OriginalObjectOperationKind.Modification
                ? LocalizationKeys.OriginalOperationModify
                : LocalizationKeys.OriginalOperationDelete);
        string state = StatusParagraphComposer.Resolve(
            localization,
            operation.IsImported
                ? LocalizationKeys.OriginalOperationImported
                : operation.IsPending
                    ? LocalizationKeys.OriginalOperationPending
                    : LocalizationKeys.OriginalOperationUnknown);
        string locatable = StatusParagraphComposer.Resolve(
            localization,
            operation.IsLocatable
                ? LocalizationKeys.OriginalOperationLocatable
                : LocalizationKeys.OriginalOperationUnlocatable);
        string conflict = operation.HasConflict
            ? " " + StatusParagraphComposer.Resolve(
                localization,
                LocalizationKeys.OriginalOperationConflict)
            : string.Empty;

        StringBuilder text = new();
        text.Append(kind)
            .Append(' ')
            .Append(operation.Source)
            .Append(' ')
            .Append(state)
            .Append(' ')
            .Append(locatable)
            .Append(conflict)
            .Append('\n')
            .Append(operation.DisplayIdentity);
        if (!string.IsNullOrEmpty(operation.Type))
        {
            text.Append(' ').Append(StatusParagraphComposer.Format(
                StatusParagraphComposer.Resolve(localization, LocalizationKeys.OriginalOperationType),
                operation.Type));
        }
        if (!string.IsNullOrEmpty(operation.Id))
        {
            text.Append(' ').Append(StatusParagraphComposer.Format(
                StatusParagraphComposer.Resolve(localization, LocalizationKeys.OriginalOperationId),
                operation.Id));
        }
        return text.ToString();
    }

    private void RefreshCandidateList(EditorMode editor)
    {
        if (_candidateRoot == null)
            return;

        RuntimePlacementManager manager = editor.Pages?.Additions ?? editor.PlacementManager;
        IList<PlacementCandidate> candidates =
            manager == null ? new PlacementCandidate[0] : manager.Candidates;
        string signature = BuildCandidateSignature(candidates);
        if (string.Equals(signature, _candidateSignature, StringComparison.Ordinal))
            return;

        _candidateSignature = signature;
        for (int index = _candidateRoot.childCount - 1; index >= 0; index--)
            UnityEngine.Object.Destroy(_candidateRoot.GetChild(index).gameObject);

        bool hasCandidates = candidates.Count > 0;
        _candidateRoot.gameObject.SetActive(hasCandidates);
        if (_catalogRoot != null)
            _catalogRoot.gameObject.SetActive(!hasCandidates);
        if (!hasCandidates)
            return;

        CreateLabelText(
            "Overlap Candidates Header",
            new Vector2(-195f, 98f),
            new Vector2(230f, 24f),
            14,
            TextAnchor.MiddleLeft,
            LocalizationKeys.InspectorOverlapAdditions,
            _candidateRoot);
        ResolveLabels();
        for (int index = 0; index < candidates.Count; index++)
        {
            PlacementCandidate candidate = candidates[index];
            Button row = CreateButton(
                "Candidate " + candidate.Identity,
                candidate.DisplayText,
                new Vector2(-195f, 70f - (index * 30f)),
                () => Main.EditorMode.TryChooseAdditionCandidate(candidate.Identity),
                _candidateRoot);
            row.GetComponent<RectTransform>().sizeDelta = new Vector2(230f, 26f);
        }
    }

    private static string BuildCandidateSignature(IList<PlacementCandidate> candidates)
    {
        StringBuilder signature = new();
        for (int index = 0; index < candidates.Count; index++)
        {
            if (index > 0)
                signature.Append('|');
            signature.Append(candidates[index].Identity);
        }
        return signature.ToString();
    }

    private string ComposeStatusText(
        ApplyReportSurface reportSurface,
        string statusText,
        IEditorLocalization localization)
    {
        string baseText = reportSurface.HasActionableMessage
            ? statusText + "\n" + reportSurface.ActionableMessage
            : statusText;

        int fontSize = StatusFontSize;
        while (fontSize > StatusMinimumFontSize && !FitsStatusText(baseText, fontSize))
            fontSize--;
        _statusText.fontSize = fontSize;

        return ApplyReportStatusText.AppendCodeGroups(
            statusText,
            reportSurface.ActionableMessage,
            reportSurface.LastReport,
            localization,
            candidate => FitsStatusText(candidate, fontSize));
    }

    private bool FitsStatusText(string text, int fontSize)
    {
        Rect rect = _statusText.rectTransform.rect;
        TextGenerationSettings settings = _statusText.GetGenerationSettings(rect.size);
        settings.fontSize = fontSize;
        float preferredHeight = _statusText.cachedTextGeneratorForLayout.GetPreferredHeight(text, settings)
            / _statusText.pixelsPerUnit;
        return preferredHeight <= rect.height;
    }

    private static bool IsInputFieldFocused()
    {
        GameObject selected = EventSystem.current?.currentSelectedGameObject;
        return selected != null && selected.GetComponentInParent<InputField>() != null;
    }

    private InputField[] CreateTransformFields(string group, float x)
    {
        InputField[] fields = new InputField[3];
        string[] axes = ["X", "Y", "Z"];
        for (int index = 0; index < fields.Length; index++)
        {
            fields[index] = CreateInputField(
                group + " " + axes[index],
                new Vector2(x, 50f - (index * 30f)),
                _additionsPageRoot);
        }

        return fields;
    }

    private void SetTransformFields(PlacementRecord placement)
    {
        if (placement == null)
        {
            ClearFieldValues(_positionFields);
            ClearFieldValues(_rotationFields);
            ClearFieldValues(_scaleFields);
            return;
        }

        TransformInspectorValues values = TransformInspectorValues.FromTransform(placement.Transform);
        TransformInspectorFieldMapping.WriteValues(
            values,
            (index, text) => SetFieldValue(_positionFields, index, text),
            (index, text) => SetFieldValue(_rotationFields, index, text),
            (index, text) => SetFieldValue(_scaleFields, index, text));
    }

    private void SetOriginalTransformFields(OriginalObjectPage page)
    {
        PlacementTransform transform = page == null ? null : page.SelectedTransform;
        if (transform == null)
        {
            ClearFieldValues(_originalPositionFields);
            ClearFieldValues(_originalRotationFields);
            ClearFieldValues(_originalScaleFields);
            return;
        }

        TransformInspectorValues values = TransformInspectorValues.FromTransform(transform);
        TransformInspectorFieldMapping.WriteValues(
            values,
            (index, text) => SetFieldValue(_originalPositionFields, index, text),
            (index, text) => SetFieldValue(_originalRotationFields, index, text),
            (index, text) => SetFieldValue(_originalScaleFields, index, text));
    }

    private static void ClearFieldValues(InputField[] fields)
    {
        if (fields == null)
        {
            return;
        }

        foreach (InputField field in fields)
        {
            if (field != null)
            {
                field.text = string.Empty;
            }
        }
    }

    private static void SetFieldValue(InputField[] fields, int index, string text)
    {
        if (fields == null || index >= fields.Length || fields[index] == null)
        {
            return;
        }

        fields[index].text = text;
    }

    private void ApplyTransform()
    {
        if (Main.EditorMode == null)
        {
            return;
        }

        bool original = Main.EditorMode.ActivePage == EditorPage.OriginalObjects;
        TransformInspectorValues values = TransformInspectorFieldMapping.ReadValues(
            index => ReadFieldValue(
                original ? _originalPositionFields : _positionFields,
                index),
            index => ReadFieldValue(
                original ? _originalRotationFields : _rotationFields,
                index),
            index => ReadFieldValue(
                original ? _originalScaleFields : _scaleFields,
                index));
        Main.EditorMode.TryApplySelectedTransform(values);
    }

    private static string ReadFieldValue(InputField[] fields, int index)
    {
        return fields == null || index >= fields.Length || fields[index] == null
            ? string.Empty
            : fields[index].text;
    }

    private void CreatePropertiesEditor()
    {
        _propertyRoot = new GameObject("Properties Section").transform;
        _propertyRoot.SetParent(_additionsPageRoot, false);
        _propertyRoot.localScale = Vector3.one;

        CreateLabelText(
            "Properties Heading",
            new Vector2(66f, -62f),
            new Vector2(80f, 16f),
            13,
            TextAnchor.MiddleLeft,
            LocalizationKeys.InspectorProperties,
            _propertyRoot);
        _propertiesWarning = CreateText(
            "Properties Warning",
            new Vector2(190f, -62f),
            new Vector2(160f, 14f),
            8,
            TextAnchor.MiddleRight,
            _propertyRoot);
        _propertiesWarning.color = new Color(1f, 0.75f, 0.35f, 1f);
        _propertiesWarning.gameObject.SetActive(false);
        _propertiesField = CreatePropertiesInputField(
            "Properties Field",
            new Vector2(100f, -108f),
            new Vector2(230f, 72f),
            _propertyRoot,
            out RectTransform propertiesViewport,
            out RectTransform propertiesContent,
            OnPropertiesTextChanged);
        _propertiesScroll.Viewport = propertiesViewport;
        _propertiesScroll.Content = propertiesContent;
        _propertiesApplyButton = CreateLabelButton(
            "Apply Properties",
            LocalizationKeys.ActionApply,
            new Vector2(282f, -108f),
            ApplyProperties,
            _propertyRoot);
        _propertiesApplyButton.interactable = false;
    }

    private void SetPropertiesEditor(PlacementRecord placement, bool preservePropertiesDraft)
    {
        RawPropertiesText properties = RawPropertiesText.Create(placement?.Properties);
        bool textChanged = _propertiesDraft.Reload(
            placement?.Id,
            properties.Text,
            preservePropertiesDraft);
        bool editable = placement != null && !properties.ContainsLineBreak;

        _propertiesField.readOnly = !editable;
        if (textChanged)
        {
            SetPropertiesFieldText(properties.Text);
            ResetPropertiesScrollView(_propertiesField, _propertiesScroll);
        }
        _propertiesWarning.text = properties.ContainsLineBreak
            ? ResolveText(LocalizationKeys.InspectorReadOnly)
            : string.Empty;
        _propertiesWarning.gameObject.SetActive(properties.ContainsLineBreak);
        _propertiesApplyButton.interactable = editable;
    }

    private void SetOriginalPropertiesEditor(
        OriginalObjectPage page,
        bool preservePropertiesDraft)
    {
        RawPropertiesText properties = page == null
            ? RawPropertiesText.Create([])
            : page.SelectedPropertiesText;
        string selectedIdentity = page?.Selected?.Identity.DisplayText;
        bool textChanged = _originalPropertiesDraft.Reload(
            selectedIdentity,
            properties.Text,
            preservePropertiesDraft);
        bool editable = page != null && page.CanEditSelectedProperties;

        _originalPropertiesField.readOnly = !editable;
        if (textChanged)
        {
            SetOriginalPropertiesFieldText(properties.Text);
            ResetPropertiesScrollView(_originalPropertiesField, _originalPropertiesScroll);
        }
        _originalPropertiesWarning.text = properties.ContainsLineBreak
            ? ResolveText(LocalizationKeys.InspectorReadOnly)
            : string.Empty;
        _originalPropertiesWarning.gameObject.SetActive(properties.ContainsLineBreak);
        _originalPropertiesApplyButton.interactable = editable;
    }

    private void SetOriginalPropertiesFieldText(string text)
    {
        _settingOriginalPropertiesText = true;
        try
        {
            _originalPropertiesField.text = text;
        }
        finally
        {
            _settingOriginalPropertiesText = false;
        }
    }

    private void OnOriginalPropertiesTextChanged(string text)
    {
        if (_settingOriginalPropertiesText)
            return;
        if (!_originalPropertiesDraft.Edit(text) || Main.EditorMode == null)
            return;

        Main.EditorMode.OnRawPropertiesEditStarted();
    }

    private void ApplyOriginalProperties()
    {
        if (Main.EditorMode == null || _originalPropertiesField == null)
            return;

        Main.EditorMode.TryApplySelectedProperties(_originalPropertiesField.text);
    }

    private void SetPropertiesFieldText(string text)
    {
        _settingPropertiesText = true;
        try
        {
            _propertiesField.text = text;
        }
        finally
        {
            _settingPropertiesText = false;
        }
    }

    private void OnPropertiesTextChanged(string text)
    {
        if (_settingPropertiesText)
        {
            return;
        }

        if (!_propertiesDraft.Edit(text) || Main.EditorMode == null)
        {
            return;
        }

        Main.EditorMode.OnRawPropertiesEditStarted();
    }

    private void ApplyProperties()
    {
        if (Main.EditorMode == null)
        {
            return;
        }

        Main.EditorMode.TryApplySelectedProperties(_propertiesField.text);
    }

    private void ResetPropertiesScrollView(
        InputField field,
        PropertiesScrollViewState scroll)
    {
        field.caretPosition = 0;
        field.ForceLabelUpdate();
        scroll.SizedText = null;
        scroll.SizedFieldWidth = float.NaN;
        scroll.SizedFieldHeight = float.NaN;
        scroll.SizedPixelsPerUnit = float.NaN;
        scroll.GeneratorText = null;
        scroll.GeneratorPixelsPerUnit = float.NaN;
        ClearPropertiesFollowCache(scroll);
        SetPropertiesHorizontalOffset(scroll, 0f);
        RefreshPropertiesLayout(field, scroll);
    }

    private void RefreshPropertiesLayout(
        InputField field,
        PropertiesScrollViewState scroll)
    {
        if (field == null || field.textComponent == null)
            return;

        Text text = field.textComponent;
        string displayedText = text.text ?? string.Empty;
        TextGenerator generator = PreparePropertiesGenerator(scroll, text, displayedText);
        UpdatePropertiesLayout(field, scroll, text, displayedText, generator);
    }

    private InputField CreatePropertiesInputField(
        string name,
        Vector2 position,
        Vector2 size,
        Transform parent,
        out RectTransform viewport,
        out RectTransform content,
        UnityAction<string> onChanged)
    {
        GameObject obj = new(name)
        {
            layer = LayerMask.NameToLayer("UI")
        };
        obj.transform.SetParent(parent, false);
        RectTransform rect = obj.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        Image image = obj.AddComponent<Image>();
        image.color = Color.white;

        GameObject viewportObject = new("Viewport")
        {
            layer = LayerMask.NameToLayer("UI")
        };
        viewportObject.transform.SetParent(obj.transform, false);
        viewport = viewportObject.AddComponent<RectTransform>();
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.offsetMin = new Vector2(4f, 4f);
        viewport.offsetMax = new Vector2(-4f, -4f);
        Image viewportImage = viewportObject.AddComponent<Image>();
        viewportImage.color = Color.white;
        Mask mask = viewportObject.AddComponent<Mask>();
        mask.showMaskGraphic = false;

        GameObject contentObject = new("Content")
        {
            layer = LayerMask.NameToLayer("UI")
        };
        contentObject.transform.SetParent(viewportObject.transform, false);
        content = contentObject.AddComponent<RectTransform>();
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(0f, 1f);
        content.pivot = new Vector2(0f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = new Vector2(size.x - 8f, size.y - 8f);

        GameObject textObject = new("Text")
        {
            layer = LayerMask.NameToLayer("UI")
        };
        textObject.transform.SetParent(contentObject.transform, false);
        RectTransform textRect = textObject.AddComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;
        Text text = textObject.AddComponent<Text>();
        text.font = EditorTextFont();
        text.fontSize = 12;
        text.alignment = TextAnchor.UpperLeft;
        text.color = Color.black;
        text.raycastTarget = false;
        text.supportRichText = false;

        InputField input = obj.AddComponent<InputField>();
        input.targetGraphic = image;
        input.contentType = InputField.ContentType.Standard;
        input.lineType = InputField.LineType.MultiLineNewline;
        input.textComponent = text;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.lineSpacing = 1f;
        input.readOnly = true;
        input.caretWidth = 1;
        input.onValueChanged.AddListener(onChanged);
        return input;
    }

    private void BuildCatalog(CreatorCatalogController controller)
    {
        if (_catalogController != null)
        {
            for (int index = _catalogRoot.childCount - 1; index >= 0; index--)
                Destroy(_catalogRoot.GetChild(index).gameObject);
        }

        _catalogController = controller;
        _catalogBuilt = true;
        _catalogRows = new CatalogRowView[CreatorCatalogController.PageSize];

        for (int index = 0; index < CreatorCatalogController.PageSize; index++)
        {
            int rowIndex = index;
            Button row = CreateButton(
                "Catalog Row " + index,
                string.Empty,
                new Vector2(-165f, 82f - (index * 24f)),
                () => OnCatalogRowClicked(rowIndex),
                _catalogRoot);
            RectTransform rowRect = row.transform as RectTransform;
            rowRect.sizeDelta = new Vector2(300f, 20f);
            Text label = row.GetComponentInChildren<Text>();
            label.fontSize = 8;
            label.alignment = TextAnchor.MiddleLeft;
            label.rectTransform.offsetMin = new Vector2(6f, 0f);
            _catalogRows[index] = new CatalogRowView(row, label);
        }

        _catalogPreviousButton = CreateLabelButton(
            "Catalog Previous",
            LocalizationKeys.UiPagePrevious,
            new Vector2(-275f, -36f),
            OnCatalogPrevious,
            _catalogRoot);
        (_catalogPreviousButton.transform as RectTransform).sizeDelta = new Vector2(56f, 18f);
        _catalogPreviousButton.GetComponentInChildren<Text>().fontSize = 9;

        _catalogPageText = CreateText(
            "Catalog Page",
            new Vector2(-170f, -36f),
            new Vector2(130f, 18f),
            9,
            TextAnchor.MiddleCenter,
            _catalogRoot);

        _catalogNextButton = CreateLabelButton(
            "Catalog Next",
            LocalizationKeys.UiPageNext,
            new Vector2(-65f, -36f),
            OnCatalogNext,
            _catalogRoot);
        (_catalogNextButton.transform as RectTransform).sizeDelta = new Vector2(56f, 18f);
        _catalogNextButton.GetComponentInChildren<Text>().fontSize = 9;

        CreateLabelText(
            "Catalog Details Header",
            new Vector2(-165f, -50f),
            new Vector2(300f, 12f),
            9,
            TextAnchor.MiddleLeft,
            LocalizationKeys.CatalogSelected,
            _catalogRoot);
        _catalogDetailsText = CreateText(
            "Catalog Details",
            new Vector2(-165f, -91f),
            new Vector2(300f, 70f),
            8,
            TextAnchor.UpperLeft,
            _catalogRoot);
        _catalogDetailsText.horizontalOverflow = HorizontalWrapMode.Wrap;
        _catalogDetailsText.verticalOverflow = VerticalWrapMode.Truncate;
        _catalogDetailsText.lineSpacing = 0.9f;

        _catalogPreviewButton = CreateLabelButton(
            "Catalog Preview",
            LocalizationKeys.CatalogPreviewAction,
            new Vector2(-235f, -136f),
            () => Main.EditorMode?.TryPreviewSelectedCreator(),
            _catalogRoot);
        (_catalogPreviewButton.transform as RectTransform).sizeDelta = new Vector2(90f, 18f);
        _catalogPreviewButton.GetComponentInChildren<Text>().fontSize = 10;
        _catalogPlaceButton = CreateLabelButton(
            "Catalog Place",
            LocalizationKeys.CatalogPlaceAction,
            new Vector2(-140f, -136f),
            () => Main.EditorMode?.TryPlaceSelectedCreator(),
            _catalogRoot);
        (_catalogPlaceButton.transform as RectTransform).sizeDelta = new Vector2(90f, 18f);
        _catalogPlaceButton.GetComponentInChildren<Text>().fontSize = 10;
    }

    private void RefreshCatalog()
    {
        if (_catalogController == null)
            return;

        CreatorCatalogSnapshot snapshot = _catalogController.CreateSnapshot();
        IEditorLocalization localization = Main.EditorMode == null
            ? null
            : Main.EditorMode.Localization;
        string rowTemplate = StatusParagraphComposer.Resolve(localization, LocalizationKeys.CatalogRow);
        string pageTemplate = StatusParagraphComposer.Resolve(localization, LocalizationKeys.UiPageCounter);
        for (int index = 0; index < _catalogRows.Length; index++)
        {
            bool visible = index < snapshot.Rows.Count;
            CatalogRowView view = _catalogRows[index];
            view.Button.gameObject.SetActive(visible);
            if (!visible)
            {
                view.Type = null;
                continue;
            }

            CreatorCatalogRowSnapshot row = snapshot.Rows[index];
            view.Type = row.Metadata.Type;
            view.Label.text = StatusParagraphComposer.Format(
                rowTemplate,
                row.Metadata.DisplayName,
                row.Metadata.Type,
                row.Status);
            view.Button.GetComponent<Image>().color = row.IsSelected
                ? new Color(1f, 0.78f, 0.2f, 0.95f)
                : new Color(1f, 1f, 1f, 0.75f);
        }

        _catalogPreviousButton.interactable = snapshot.HasPreviousPage;
        _catalogNextButton.interactable = snapshot.HasNextPage;
        _catalogPageText.text = StatusParagraphComposer.Format(
            pageTemplate,
            snapshot.PageCount == 0 ? 0 : snapshot.PageIndex + 1,
            snapshot.PageCount,
            snapshot.EntryCount);
        _catalogDetailsText.text = snapshot.DetailsText;
        _catalogPreviewButton.interactable = snapshot.Preview.Available;
        _catalogPlaceButton.interactable = snapshot.Place.Available;
    }

    private void OnCatalogRowClicked(int index)
    {
        if (_catalogRows == null
            || index < 0
            || index >= _catalogRows.Length
            || string.IsNullOrEmpty(_catalogRows[index].Type))
            return;

        Main.EditorMode?.TrySelectCatalogCreator(_catalogRows[index].Type);
    }

    private void OnCatalogPrevious()
    {
        if (_catalogController != null && _catalogController.PreviousPage())
            RefreshCatalog();
    }

    private void OnCatalogNext()
    {
        if (_catalogController != null && _catalogController.NextPage())
            RefreshCatalog();
    }

    private void BuildOriginalPageShell()
    {
        CreateLabelText(
            "Original Objects Header",
            new Vector2(-195f, 108f),
            new Vector2(230f, 28f),
            18,
            TextAnchor.MiddleLeft,
            LocalizationKeys.OriginalTitle,
            _originalPageRoot);
        CreateLabelText(
            "Original Inspector Header",
            new Vector2(150f, 108f),
            new Vector2(250f, 28f),
            18,
            TextAnchor.MiddleLeft,
            LocalizationKeys.InspectorOriginal,
            _originalPageRoot);
        _originalStatusText = CreateText(
            "Original Objects Status",
            new Vector2(0f, 148f),
            new Vector2(560f, 62f),
            StatusFontSize,
            TextAnchor.UpperLeft,
            _originalPageRoot);
        _originalStatusText.verticalOverflow = VerticalWrapMode.Truncate;
        _originalInspectorText = CreateText(
            "Original Inspector",
            new Vector2(165f, 67f),
            new Vector2(250f, 40f),
            10,
            TextAnchor.UpperLeft,
            _originalPageRoot);
        CreateLabelText(
            "Original Position Label",
            new Vector2(90f, 37f),
            new Vector2(64f, 18f),
            10,
            TextAnchor.MiddleCenter,
            LocalizationKeys.InspectorPosition,
            _originalPageRoot);
        CreateLabelText(
            "Original Rotation Label",
            new Vector2(165f, 37f),
            new Vector2(64f, 18f),
            10,
            TextAnchor.MiddleCenter,
            LocalizationKeys.InspectorRotation,
            _originalPageRoot);
        CreateLabelText(
            "Original Scale Label",
            new Vector2(240f, 37f),
            new Vector2(64f, 18f),
            10,
            TextAnchor.MiddleCenter,
            LocalizationKeys.InspectorScale,
            _originalPageRoot);
        _originalPositionFields = CreateOriginalTransformFields("Original Position", 90f);
        _originalRotationFields = CreateOriginalTransformFields("Original Rotation", 165f);
        _originalScaleFields = CreateOriginalTransformFields("Original Scale", 240f);
        Button apply = CreateLabelButton(
            "Apply Original Modification",
            LocalizationKeys.OriginalApplyModify,
            new Vector2(112f, -56f),
            ApplyTransform,
            _originalPageRoot);
        apply.GetComponent<RectTransform>().sizeDelta = new Vector2(110f, 26f);
        Button remove = CreateLabelButton(
            "Remove Original Edit",
            LocalizationKeys.OriginalRemoveEdit,
            new Vector2(238f, -56f),
            () => Main.EditorMode.TryRemoveSelectedOriginalEdit(),
            _originalPageRoot);
        remove.GetComponent<RectTransform>().sizeDelta = new Vector2(86f, 26f);
        CreateLabelText(
            "Original Properties Heading",
            new Vector2(95f, -76f),
            new Vector2(90f, 10f),
            11,
            TextAnchor.MiddleLeft,
            LocalizationKeys.InspectorProperties,
            _originalPageRoot);
        _originalPropertiesWarning = CreateText(
            "Original Properties Warning",
            new Vector2(225f, -76f),
            new Vector2(130f, 10f),
            8,
            TextAnchor.MiddleRight,
            _originalPageRoot);
        _originalPropertiesWarning.color = new Color(1f, 0.75f, 0.35f, 1f);
        _originalPropertiesWarning.gameObject.SetActive(false);
        _originalPropertiesField = CreatePropertiesInputField(
            "Original Properties Field",
            new Vector2(130f, -105f),
            new Vector2(200f, 46f),
            _originalPageRoot,
            out RectTransform originalPropertiesViewport,
            out RectTransform originalPropertiesContent,
            OnOriginalPropertiesTextChanged);
        _originalPropertiesScroll.Viewport = originalPropertiesViewport;
        _originalPropertiesScroll.Content = originalPropertiesContent;
        _originalPropertiesApplyButton = CreateLabelButton(
            "Apply Original Properties",
            LocalizationKeys.ActionApply,
            new Vector2(262f, -105f),
            ApplyOriginalProperties,
            _originalPageRoot);
        _originalPropertiesApplyButton.GetComponent<RectTransform>().sizeDelta = new Vector2(54f, 40f);
        _originalPropertiesApplyButton.interactable = false;
        CreateLabelText(
            "Original Candidate Header",
            new Vector2(-190f, 86f),
            new Vector2(250f, 22f),
            13,
            TextAnchor.MiddleLeft,
            LocalizationKeys.OriginalCandidatesHeader,
            _originalPageRoot);
        _originalCandidateRoot = CreateScrollView(
            "Original Candidates",
            _originalPageRoot,
            new Vector2(-190f, -20f),
            new Vector2(250f, 190f),
            out _originalCandidateScroll);
        _originalCandidateScroll.gameObject.SetActive(false);
        CreateLabelText(
            "Original Operations Header",
            new Vector2(165f, -135f),
            new Vector2(250f, 12f),
            10,
            TextAnchor.MiddleLeft,
            LocalizationKeys.OriginalOperationsHeader,
            _originalPageRoot);
        _originalOperationsRoot = CreateScrollView(
            "Original Operations",
            _originalPageRoot,
            new Vector2(165f, -158f),
            new Vector2(250f, 32f),
            out _originalOperationsScroll);
        SetScrollContentHeight(_originalOperationsRoot, _originalOperationsScroll, _originalOperationsScroll.viewport, 32f);
        Button originalHistoryButton = CreateButton(
            "Original History",
            string.Empty,
            new Vector2(-190f, -145f),
            OpenHistoryPanel,
            _originalPageRoot);
        originalHistoryButton.GetComponent<RectTransform>().sizeDelta = new Vector2(110f, 26f);
        _labels.Register(
            new UnityTextLabelTarget(originalHistoryButton.GetComponentInChildren<Text>()),
            LocalizationKeys.HistoryOpen);
        CreateLabelButton(
            "Original Import",
            LocalizationKeys.ActionImport,
            new Vector2(-228f, -190f),
            () => Main.EditorMode.TryBeginImportCurrentRoom(),
            _originalPageRoot);
        CreateLabelButton(
            "Original Export",
            LocalizationKeys.ActionExport,
            new Vector2(-152f, -190f),
            () => Main.EditorMode.ExportCurrentRoom(),
            _originalPageRoot);
        CreateLabelButton(
            "Original Undo",
            LocalizationKeys.ActionUndo,
            new Vector2(-76f, -190f),
            () => Main.EditorMode.TryUndo(),
            _originalPageRoot);
        CreateLabelButton(
            "Original Redo",
            LocalizationKeys.ActionRedo,
            new Vector2(0f, -190f),
            () => Main.EditorMode.TryRedo(),
            _originalPageRoot);
        CreateLabelButton(
            "Original Delete",
            LocalizationKeys.ActionDelete,
            new Vector2(76f, -190f),
            () => Main.EditorMode.TryDeleteSelectedOriginal(),
            _originalPageRoot);
        CreateLabelButton(
            "Original Reset",
            LocalizationKeys.ActionReset,
            new Vector2(152f, -190f),
            () => Main.EditorMode.TryReset(),
            _originalPageRoot);
        CreateLabelButton(
            "Original Exit",
            LocalizationKeys.ActionExit,
            new Vector2(228f, -190f),
            () => Main.EditorMode.ExitFromUi(),
            _originalPageRoot);
    }

    private InputField[] CreateOriginalTransformFields(string group, float x)
    {
        InputField[] fields = new InputField[3];
        string[] axes = ["X", "Y", "Z"];
        for (int index = 0; index < fields.Length; index++)
        {
            InputField field = CreateInputField(
                group + " " + axes[index],
                new Vector2(x, 17f - (index * 24f)),
                _originalPageRoot);
            field.GetComponent<RectTransform>().sizeDelta = new Vector2(64f, 22f);
            fields[index] = field;
        }

        return fields;
    }

    private Transform CreateScrollView(
        string name,
        Transform parent,
        Vector2 position,
        Vector2 size,
        out ScrollRect scroll)
    {
        GameObject viewportObject = new(name + " Viewport")
        {
            layer = LayerMask.NameToLayer("UI")
        };
        viewportObject.transform.SetParent(parent, false);
        RectTransform viewport = viewportObject.AddComponent<RectTransform>();
        viewport.anchorMin = new Vector2(0.5f, 0.5f);
        viewport.anchorMax = new Vector2(0.5f, 0.5f);
        viewport.pivot = new Vector2(0.5f, 0.5f);
        viewport.anchoredPosition = position;
        viewport.sizeDelta = size;

        Image background = viewportObject.AddComponent<Image>();
        background.color = new Color(0f, 0f, 0f, 0.12f);
        background.raycastTarget = true;
        viewportObject.AddComponent<RectMask2D>();

        scroll = viewportObject.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 20f;
        scroll.viewport = viewport;

        GameObject contentObject = new(name + " Content")
        {
            layer = LayerMask.NameToLayer("UI")
        };
        contentObject.transform.SetParent(viewportObject.transform, false);
        RectTransform content = contentObject.AddComponent<RectTransform>();
        content.anchorMin = new Vector2(0.5f, 1f);
        content.anchorMax = new Vector2(0.5f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = size;
        scroll.content = content;
        return content.transform;
    }

    private static void ConfigureTopAnchored(
        RectTransform rect,
        Vector2 position,
        Vector2 size)
    {
        if (rect == null)
            return;

        rect.anchorMin = new Vector2(0.5f, 1f);
        rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void SetScrollContentHeight(
        Transform content,
        ScrollRect scroll,
        RectTransform viewport,
        float height)
    {
        RectTransform contentRect = content as RectTransform;
        if (contentRect == null)
            return;

        float viewportHeight = viewport == null ? height : viewport.rect.height;
        contentRect.sizeDelta = new Vector2(contentRect.sizeDelta.x, Mathf.Max(height, viewportHeight));
        if (scroll != null)
            scroll.verticalNormalizedPosition = 1f;
    }

    private Transform CreatePageRoot(string name)
    {
        GameObject obj = new(name)
        {
            layer = LayerMask.NameToLayer("UI")
        };
        obj.transform.SetParent(transform, false);
        RectTransform rect = obj.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return obj.transform;
    }

    private void EnsureUiInput()
    {
        if (_canvas != null)
        {
            _canvasRaycaster = _canvas.GetComponent<GraphicRaycaster>();
            if (_canvasRaycaster == null)
            {
                _canvasRaycaster = _canvas.gameObject.AddComponent<GraphicRaycaster>();
                _addedCanvasRaycaster = true;
            }

            _canvasRaycasterWasEnabled = _canvasRaycaster.enabled;
            _canvasRaycaster.enabled = true;
        }

        EventSystem eventSystem = EventSystem.current;
        bool createdFallbackEventSystem = eventSystem == null;
        if (createdFallbackEventSystem)
        {
            if (_fallbackEventSystem == null)
            {
                _fallbackEventSystem = new GameObject("Editor Mode Event System");
                _fallbackEventSystem.transform.SetParent(transform, false);
                _fallbackEventSystem.SetActive(false);
                _fallbackEventSystem.AddComponent<EventSystem>();
                _fallbackEventSystem.AddComponent<StandaloneInputModule>();
            }

            _fallbackEventSystem.SetActive(true);
            eventSystem = _fallbackEventSystem.GetComponent<EventSystem>();
        }
        else if (_fallbackEventSystem != null && eventSystem.gameObject != _fallbackEventSystem)
        {
            _fallbackEventSystem.SetActive(false);
        }

        _inputModulesBeforeEditor = eventSystem.GetComponents<BaseInputModule>();
        _inputModulesWereEnabled = new bool[_inputModulesBeforeEditor.Length];
        string previousInputModule = null;
        for (int i = 0; i < _inputModulesBeforeEditor.Length; i++)
        {
            BaseInputModule module = _inputModulesBeforeEditor[i];
            if (module == null)
            {
                continue;
            }

            _inputModulesWereEnabled[i] = module.enabled;
            if (module.enabled && previousInputModule == null)
            {
                previousInputModule = module.GetType().Name;
            }

            if (_standaloneInputModule == null && module.GetType() == typeof(StandaloneInputModule))
            {
                _standaloneInputModule = (StandaloneInputModule)module;
            }
        }

        if (_standaloneInputModule == null)
        {
            _standaloneInputModule = eventSystem.gameObject.AddComponent<StandaloneInputModule>();
            _standaloneInputModuleWasAdded = true;
        }

        for (int i = 0; i < _inputModulesBeforeEditor.Length; i++)
        {
            BaseInputModule module = _inputModulesBeforeEditor[i];
            if (module != null && module != _standaloneInputModule)
            {
                module.enabled = false;
            }
        }

        _standaloneInputModule.enabled = true;
        ModLog.Info(string.Format(
            "Editor Mode is using the Unity StandaloneInputModule for pointer input (previous module: {0}).",
            previousInputModule ?? "none"));

        Debug.Assert(_canvas == null || (_canvasRaycaster != null && _canvasRaycaster.enabled));
        Debug.Assert(_standaloneInputModule.isActiveAndEnabled);
        for (int i = 0; i < _inputModulesBeforeEditor.Length; i++)
        {
            BaseInputModule module = _inputModulesBeforeEditor[i];
            if (module != null && module != _standaloneInputModule)
            {
                Debug.Assert(!module.isActiveAndEnabled);
            }
        }
    }

    private Text CreateText(
        string name,
        Vector2 position,
        Vector2 size,
        int fontSize,
        TextAnchor alignment,
        Transform parent = null)
    {
        GameObject obj = new(name)
        {
            layer = LayerMask.NameToLayer("UI")
        };
        obj.transform.SetParent(parent ?? _defaultParent ?? transform, false);
        RectTransform rect = obj.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        Text text = obj.AddComponent<Text>();
        text.font = EditorTextFont();
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = Color.white;
        text.raycastTarget = false;
        return text;
    }

    private Text CreateLabelText(
        string name,
        Vector2 position,
        Vector2 size,
        int fontSize,
        TextAnchor alignment,
        string key,
        Transform parent = null)
    {
        Text text = CreateText(name, position, size, fontSize, alignment, parent);
        _labels.Register(new UnityTextLabelTarget(text), key);
        return text;
    }

    private Button CreateLabelButton(
        string name,
        string key,
        Vector2 position,
        UnityAction action,
        Transform parent = null)
    {
        Button button = CreateButton(name, string.Empty, position, action, parent);
        _labels.Register(new UnityTextLabelTarget(button.GetComponentInChildren<Text>()), key);
        return button;
    }

    private InputField CreateInputField(string name, Vector2 position, Transform parent)
    {
        GameObject obj = new(name)
        {
            layer = LayerMask.NameToLayer("UI")
        };
        obj.transform.SetParent(parent, false);
        RectTransform rect = obj.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(72f, 24f);
        Image image = obj.AddComponent<Image>();
        image.color = Color.white;
        InputField input = obj.AddComponent<InputField>();
        input.targetGraphic = image;
        input.contentType = InputField.ContentType.DecimalNumber;
        input.lineType = InputField.LineType.SingleLine;
        Text text = CreateChildText(obj.transform, string.Empty);
        text.color = Color.black;
        text.alignment = TextAnchor.MiddleCenter;
        input.textComponent = text;
        return input;
    }

    private Button CreateButton(
        string name,
        string label,
        Vector2 position,
        UnityAction action,
        Transform parent = null)
    {
        GameObject obj = new(name)
        {
            layer = LayerMask.NameToLayer("UI")
        };
        obj.transform.SetParent(parent ?? _defaultParent ?? transform, false);
        RectTransform rect = obj.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(72f, 30f);
        Image image = obj.AddComponent<Image>();
        image.color = new Color(1f, 1f, 1f, 0.75f);
        Button button = obj.AddComponent<Button>();
        button.interactable = true;
        if (action != null)
        {
            button.onClick.AddListener(action);
        }

        Text text = CreateChildText(obj.transform, label);
        text.color = Color.black;
        return button;
    }

    private Text CreateChildText(Transform parent, string contents)
    {
        GameObject textObject = new("Label")
        {
            layer = LayerMask.NameToLayer("UI")
        };
        textObject.transform.SetParent(parent, false);
        RectTransform rect = textObject.AddComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        Text text = textObject.AddComponent<Text>();
        text.font = EditorTextFont();
        text.fontSize = 13;
        text.alignment = TextAnchor.MiddleCenter;
        text.text = contents;
        text.raycastTarget = false;
        return text;
    }

    /// <summary>
    /// The font a newly created text starts with: the font already selected for the current game
    /// language, so text built after a font change never starts as a mismatch, or the pixel font
    /// when nothing has been selected yet.
    /// </summary>
    private Font EditorTextFont()
    {
        return _appliedFont
            ?? UIModder.Fonts.Blasphemous
            ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
    }

    private void OnFreezeGameButtonClicked()
    {
        LogicManager logic = Core.Logic;
        if (logic == null)
        {
            return;
        }

        bool paused = UIController.instance != null
            ? UIController.instance.Paused
            : logic.IsPaused;
        if (paused)
        {
            ModLog.Info("Resuming game...");
            logic.ResumeGame();
            EditorMode editor = Main.EditorMode;
            string error = null;
            if (editor == null || !editor.TryResumeGameplay(out error))
            {
                logic.PauseGame();
                ModLog.Error(error ?? "Editor Mode is unavailable while resuming gameplay.");
            }
        }
        else
        {
            ModLog.Info("Pausing game...");
            logic.PauseGame();
        }

        RefreshFreezeButton();
    }

    private void RefreshFreezeButton()
    {
        if (freezeGameButtonObj == null || Core.Logic == null)
        {
            return;
        }

        bool paused = UIController.instance != null
            ? UIController.instance.Paused
            : Core.Logic.IsPaused;
        _labels.Register(
            _freezeLabelTarget,
            paused ? LocalizationKeys.ActionResume : LocalizationKeys.ActionFreeze);
        ResolveLabels();
    }

    private sealed class PropertiesScrollViewState
    {
        internal RectTransform Viewport;
        internal RectTransform Content;
        internal readonly TextGenerator LayoutGenerator = new();
        internal readonly TextGenerator PreferredWidthGenerator = new();
        internal string SizedText;
        internal float SizedFieldWidth = float.NaN;
        internal float SizedFieldHeight = float.NaN;
        internal float SizedPixelsPerUnit = float.NaN;
        internal string GeneratorText;
        internal float GeneratorPixelsPerUnit = float.NaN;
        internal string FollowText;
        internal int FollowCaret = -1;
        internal float FollowViewportWidth = float.NaN;
        internal float FollowContentWidth = float.NaN;

        /// <summary>
        /// Drops every cached measurement. The caches are keyed by text and pixels-per-unit only,
        /// so a font change leaves them looking valid while the measured widths and caret
        /// positions belong to the previous font.
        /// </summary>
        internal void InvalidateLayoutCache()
        {
            SizedText = null;
            SizedFieldWidth = float.NaN;
            SizedFieldHeight = float.NaN;
            SizedPixelsPerUnit = float.NaN;
            GeneratorText = null;
            GeneratorPixelsPerUnit = float.NaN;
            FollowText = null;
            FollowCaret = -1;
            FollowViewportWidth = float.NaN;
            FollowContentWidth = float.NaN;
        }

        internal void Dispose()
        {
            ((IDisposable)LayoutGenerator).Dispose();
            ((IDisposable)PreferredWidthGenerator).Dispose();
        }
    }
}
