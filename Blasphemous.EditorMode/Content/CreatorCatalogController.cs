using Blasphemous.EditorMode.Diagnostics;
using Blasphemous.EditorMode.Localization;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Blasphemous.EditorMode.Content;

internal enum CreatorCatalogSourceState
{
    Unavailable,
    NotRequested,
    Loading,
    Ready,
    Failed
}

/// <summary>
/// One availability or source reason that is either editor-authored text or data.
/// </summary>
/// <remarks>
/// The catalog panel shows two kinds of reason. An editor-authored sentence such as "source is
/// loading" is written by this editor, so it is stored as a localization key and resolved every
/// time the panel composes its text; a language change then re-renders it without the caller
/// acting again. A data reason - a Level Framework diagnostic, a probe failure, an exception
/// message - describes content this editor did not author and is stored as literal text that is
/// never passed to the localization handler. Exactly one of <see cref="Key"/> and
/// <see cref="Text"/> is set, and the key form is the only form this type ever resolves.
/// </remarks>
internal readonly struct CatalogReason
{
    private CatalogReason(string key, string text, string detail)
    {
        Key = key;
        Text = text;
        Detail = detail;
    }

    internal string Key { get; }

    internal string Text { get; }

    /// <summary>Data formatted into a keyed sentence's single placeholder, when there is any.</summary>
    internal string Detail { get; }

    internal static CatalogReason FromKey(string key)
    {
        return new CatalogReason(key, null, null);
    }

    /// <summary>
    /// Editor-authored sentence with one data hole, such as an exception message the editor did not
    /// author and must not translate.
    /// </summary>
    internal static CatalogReason FromKeyWithDetail(string key, string detail)
    {
        return new CatalogReason(key, null, detail);
    }

    internal static CatalogReason FromText(string text)
    {
        return new CatalogReason(null, text ?? string.Empty, null);
    }

    /// <summary>True when neither a key nor literal text was supplied.</summary>
    internal bool IsEmpty
    {
        get { return string.IsNullOrEmpty(Key) && string.IsNullOrEmpty(Text); }
    }
}

/// <summary>Whether one catalog action can run, with the reason when it cannot.</summary>
internal sealed class CreatorCatalogActionAvailability
{
    private CreatorCatalogActionAvailability(bool available, string unavailableReason)
    {
        Available = available;
        UnavailableReason = unavailableReason ?? string.Empty;
    }

    internal bool Available { get; }
    internal string UnavailableReason { get; }

    internal static CreatorCatalogActionAvailability Enabled()
    {
        return new CreatorCatalogActionAvailability(true, string.Empty);
    }

    internal static CreatorCatalogActionAvailability Disabled(string reason)
    {
        return new CreatorCatalogActionAvailability(false, reason);
    }
}

/// <summary>One visible creator row and its current source state.</summary>
internal sealed class CreatorCatalogRowSnapshot
{
    internal CreatorCatalogRowSnapshot(
        CreatorMetadata metadata,
        CreatorCatalogSourceState sourceState,
        string status,
        string reason,
        bool isSelected)
    {
        Metadata = metadata;
        SourceState = sourceState;
        Status = status ?? string.Empty;
        Reason = reason ?? string.Empty;
        IsSelected = isSelected;
    }

    internal CreatorMetadata Metadata { get; }
    internal CreatorCatalogSourceState SourceState { get; }

    /// <summary>Localized caption of <see cref="SourceState"/>; never an enum name.</summary>
    internal string Status { get; }
    internal string Reason { get; }
    internal bool IsSelected { get; }
}

/// <summary>Immutable view of the current creator catalog page and selection.</summary>
internal sealed class CreatorCatalogSnapshot
{
    internal CreatorCatalogSnapshot(
        RuntimeCreatorInventoryState registryState,
        string registryMessage,
        IEnumerable<CreatorInventoryDiagnostic> diagnostics,
        IEnumerable<CreatorCatalogRowSnapshot> rows,
        int pageIndex,
        int pageCount,
        int entryCount,
        CreatorMetadata selectedEntry,
        CreatorCatalogSourceState selectedSourceState,
        CreatorCatalogActionAvailability preview,
        CreatorCatalogActionAvailability place,
        string detailsText)
    {
        RegistryState = registryState;
        RegistryMessage = registryMessage ?? string.Empty;
        Diagnostics = new ReadOnlyCollection<CreatorInventoryDiagnostic>(
            [.. diagnostics ?? []]);
        Rows = new ReadOnlyCollection<CreatorCatalogRowSnapshot>(
            [.. rows ?? []]);
        PageIndex = pageIndex;
        PageCount = pageCount;
        EntryCount = entryCount;
        SelectedEntry = selectedEntry;
        SelectedSourceState = selectedSourceState;
        Preview = preview ?? throw new ArgumentNullException(nameof(preview));
        Place = place ?? throw new ArgumentNullException(nameof(place));
        DetailsText = detailsText ?? string.Empty;
    }

    internal RuntimeCreatorInventoryState RegistryState { get; }
    internal string RegistryMessage { get; }
    internal ReadOnlyCollection<CreatorInventoryDiagnostic> Diagnostics { get; }
    internal ReadOnlyCollection<CreatorCatalogRowSnapshot> Rows { get; }
    internal int PageIndex { get; }
    internal int PageCount { get; }
    internal int EntryCount { get; }
    internal bool HasPreviousPage { get { return PageIndex > 0; } }
    internal bool HasNextPage { get { return PageCount > 0 && PageIndex + 1 < PageCount; } }
    internal CreatorMetadata SelectedEntry { get; }
    internal CreatorCatalogSourceState SelectedSourceState { get; }
    internal CreatorCatalogActionAvailability Preview { get; }
    internal CreatorCatalogActionAvailability Place { get; }
    internal string DetailsText { get; }
}

/// <summary>A creator source probe failure waiting for the report boundary.</summary>
internal readonly struct CreatorSourceProbeFailure
{
    internal CreatorSourceProbeFailure(string type, CreatorFailure failure)
    {
        Type = type;
        Failure = failure;
    }

    internal string Type { get; }

    /// <summary>Keyed-or-external description the report draws and the catalog stores.</summary>
    internal CreatorFailure Failure { get; }

    /// <summary>English identity text kept for diagnostics that read a plain reason.</summary>
    internal string Reason { get { return Failure.Message; } }

    internal bool RegistryFailure { get { return Failure.RegistryFailure; } }
}

/// <summary>Unity-independent state boundary for browsing and selecting creators.</summary>
internal sealed class CreatorCatalogController
{
    internal const int PageSize = 5;

    private sealed class SourceState
    {
        internal SourceState(CreatorCatalogSourceState state, CatalogReason reason)
        {
            State = state;
            Reason = reason;
        }

        internal CreatorCatalogSourceState State { get; }
        internal CatalogReason Reason { get; }
    }

    private readonly RuntimeCreatorInventory _inventory;
    private readonly IEditorLocalization _localization;
    private readonly Dictionary<string, SourceState> _sourceStates =
        new(StringComparer.Ordinal);
    private readonly List<CreatorSourceProbeFailure> _probeFailures = new();
    private readonly Func<string, CreatorSourceProbeResult> _probeLoadedSource;
    private readonly Queue<string> _requiredSourceLoads = new();
    private readonly HashSet<string> _requiredSourceLoadSet =
        new(StringComparer.Ordinal);
    private readonly HashSet<string> _invalidatedLoadedSourceTypes =
        new(StringComparer.Ordinal);
    private int _pageIndex;
    private string _selectedType;
    private string _requestedSourceLoad;
    private string _activeSourceLoadType;
    private int _sourceLoadGeneration;
    private bool _placementReady;
    private string _placementUnavailableReasonKey = LocalizationKeys.CatalogReasonPlacement;

    internal CreatorCatalogController(
        RuntimeCreatorInventory inventory,
        Func<string, CreatorSourceProbeResult> probeLoadedSource = null,
        IEnumerable<string> invalidatedLoadedSourceTypes = null,
        IEditorLocalization localization = null)
    {
        _inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
        _localization = localization;
        _probeLoadedSource = probeLoadedSource;
        if (invalidatedLoadedSourceTypes != null)
        {
            foreach (string type in invalidatedLoadedSourceTypes)
            {
                if (!string.IsNullOrEmpty(type))
                    _invalidatedLoadedSourceTypes.Add(type);
            }
        }
        foreach (CreatorMetadata metadata in inventory.Entries)
            _sourceStates[metadata.Type] = CreateInitialSourceState(metadata);
    }

    internal CreatorMetadata SelectedEntry
    {
        get
        {
            CreatorMetadata metadata;
            return _inventory.TryGetExact(_selectedType, out metadata) ? metadata : null;
        }
    }

    internal string SelectedType
    {
        get { return SelectedEntry == null ? null : SelectedEntry.Type; }
    }

    internal int PageIndex { get { return _pageIndex; } }

    internal int PageCount
    {
        get
        {
            int count = _inventory.Entries.Count;
            return count == 0 ? 0 : ((count - 1) / PageSize) + 1;
        }
    }

    internal bool TrySelect(string type)
    {
        CreatorMetadata metadata;
        if (!_inventory.TryGetExact(type, out metadata))
            return false;

        _selectedType = metadata.Type;
        RequestSelectedSourceLoad(metadata);
        return true;
    }

    internal void RequireSourceLoad(string type)
    {
        CreatorMetadata metadata;
        if (!_inventory.TryGetExact(type, out metadata) || !metadata.HasLoader)
            return;

        CreatorCatalogSourceState state = GetSourceState(metadata.Type);
        if (!NeedsSourceLoad(state))
            return;
        if (!_requiredSourceLoadSet.Add(metadata.Type))
            return;

        _requiredSourceLoads.Enqueue(metadata.Type);
    }

    internal bool TryBeginNextSourceLoad(out string type, out int generation)
    {
        type = null;
        generation = _sourceLoadGeneration;
        if (_activeSourceLoadType != null)
            return false;

        while (true)
        {
            string candidate;
            if (_requiredSourceLoads.Count > 0)
            {
                candidate = _requiredSourceLoads.Dequeue();
                _requiredSourceLoadSet.Remove(candidate);
            }
            else if (_requestedSourceLoad != null)
            {
                candidate = _requestedSourceLoad;
                _requestedSourceLoad = null;
            }
            else
            {
                return false;
            }

            if (string.Equals(candidate, _requestedSourceLoad, StringComparison.Ordinal))
                _requestedSourceLoad = null;

            CreatorMetadata metadata;
            if (!_inventory.TryGetExact(candidate, out metadata))
                continue;

            CreatorCatalogSourceState state = GetSourceState(metadata.Type);
            if (!NeedsSourceLoad(state))
                continue;
            if (!metadata.HasLoader)
            {
                TrySetSourceState(metadata.Type, CreatorCatalogSourceState.Unavailable, null);
                continue;
            }
            if (!_invalidatedLoadedSourceTypes.Contains(metadata.Type))
            {
                CreatorSourceProbeResult probe = ProbeLoadedSource(metadata.Type);
                if (probe.State == CreatorSourceProbeState.Failed)
                {
                    TrySetSourceState(
                        metadata.Type,
                        CreatorCatalogSourceState.Failed,
                        probe.Failure);
                    continue;
                }
                if (probe.State == CreatorSourceProbeState.Ready)
                {
                    TrySetSourceState(metadata.Type, CreatorCatalogSourceState.Ready, null);
                    continue;
                }
            }

            if (!TrySetSourceState(
                metadata.Type,
                CreatorCatalogSourceState.Loading,
                CatalogReason.FromKey(LocalizationKeys.CatalogReasonLoading)))
                continue;

            _activeSourceLoadType = metadata.Type;
            type = metadata.Type;
            generation = _sourceLoadGeneration;
            return true;
        }
    }

    internal bool TryFailNextSourceLoad(string reason, out string type)
    {
        if (!TryBeginNextSourceLoad(out type, out int generation))
            return false;

        return CompleteSourceLoad(type, generation, false, CatalogReason.FromText(reason));
    }

    internal bool TryFailNextSourceLoad(CreatorFailure failure, out string type)
    {
        if (!TryBeginNextSourceLoad(out type, out int generation))
            return false;

        return CompleteSourceLoad(type, generation, false, failure);
    }

    internal bool CompleteSourceLoad(
        string type,
        int generation,
        bool succeeded,
        string reason)
    {
        return CompleteSourceLoad(type, generation, succeeded, CatalogReason.FromText(reason));
    }

    internal bool CompleteSourceLoad(
        string type,
        int generation,
        bool succeeded,
        CreatorFailure failure)
    {
        return CompleteSourceLoad(type, generation, succeeded, failure.ToCatalogReason());
    }

    internal bool CompleteSourceLoad(
        string type,
        int generation,
        bool succeeded,
        CatalogReason reason)
    {
        if (!string.Equals(_activeSourceLoadType, type, StringComparison.Ordinal))
            return false;

        bool currentGeneration = generation == _sourceLoadGeneration;
        _activeSourceLoadType = null;
        if (!currentGeneration)
            return false;

        return TrySetSourceState(
            type,
            succeeded
                ? CreatorCatalogSourceState.Ready
                : CreatorCatalogSourceState.Failed,
            reason);
    }

    internal void InvalidateActiveSourceLoad()
    {
        _requestedSourceLoad = null;
        if (_activeSourceLoadType == null)
            return;

        string active = _activeSourceLoadType;
        _sourceLoadGeneration++;
        _invalidatedLoadedSourceTypes.Add(active);
        _sourceStates[active] = new SourceState(
            CreatorCatalogSourceState.NotRequested,
            CatalogReason.FromKey(LocalizationKeys.CatalogReasonCancelled));
    }

    internal ReadOnlyCollection<string> GetInvalidatedLoadedSourceTypes()
    {
        return new ReadOnlyCollection<string>([.. _invalidatedLoadedSourceTypes]);
    }

    /// <summary>
    /// Drops cached source state at a room or catalog boundary. Every creator
    /// with a loader is invalidated so an earlier context's result cannot stay Ready.
    /// </summary>
    internal void ResetSourceStates()
    {
        _sourceLoadGeneration++;
        _requestedSourceLoad = null;
        _requiredSourceLoads.Clear();
        _requiredSourceLoadSet.Clear();
        if (_activeSourceLoadType != null)
            _invalidatedLoadedSourceTypes.Add(_activeSourceLoadType);

        foreach (CreatorMetadata metadata in _inventory.Entries)
        {
            if (metadata.HasLoader)
                _invalidatedLoadedSourceTypes.Add(metadata.Type);
            _sourceStates[metadata.Type] = CreateInitialSourceState(metadata);
        }
    }

    internal bool PreviousPage()
    {
        if (_pageIndex <= 0)
            return false;

        _pageIndex--;
        return true;
    }

    internal bool NextPage()
    {
        if (_pageIndex + 1 >= PageCount)
            return false;

        _pageIndex++;
        return true;
    }

    internal bool TrySetSourceState(
        string type,
        CreatorCatalogSourceState state,
        string reason)
    {
        return TrySetSourceState(type, state, CatalogReason.FromText(reason));
    }

    internal bool TrySetSourceState(
        string type,
        CreatorCatalogSourceState state,
        CreatorFailure reason)
    {
        return TrySetSourceState(type, state, reason.ToCatalogReason());
    }

    internal bool TrySetSourceState(
        string type,
        CreatorCatalogSourceState state,
        CatalogReason reason)
    {
        CreatorMetadata metadata;
        if (!_inventory.TryGetExact(type, out metadata))
            return false;
        if (state == CreatorCatalogSourceState.Ready && !metadata.HasLoader)
            return false;

        if (state == CreatorCatalogSourceState.Ready)
            _invalidatedLoadedSourceTypes.Remove(metadata.Type);
        else if (state == CreatorCatalogSourceState.Failed)
            _invalidatedLoadedSourceTypes.Add(metadata.Type);

        _sourceStates[metadata.Type] = new SourceState(
            state,
            NormalizeReason(metadata, state, reason));
        return true;
    }

    /// <summary>
    /// Records whether Place can run, and the key of the reason when it cannot.
    /// </summary>
    /// <param name="ready">Whether placement editing is ready.</param>
    /// <param name="unavailableReasonKey">
    /// A <see cref="LocalizationKeys"/> constant, never a display sentence: the panel resolves it at
    /// composition time, so changing the game language re-renders the reason without another call.
    /// Omit it to keep the controller's own "placement editing is not ready" key.
    /// </param>
    internal void SetPlacementReady(bool ready, string unavailableReasonKey = null)
    {
        _placementReady = ready;
        _placementUnavailableReasonKey = string.IsNullOrEmpty(unavailableReasonKey)
            ? LocalizationKeys.CatalogReasonPlacement
            : unavailableReasonKey;
    }

    internal CreatorCatalogSourceState GetSourceState(string type)
    {
        SourceState sourceState;
        return _sourceStates.TryGetValue(type ?? string.Empty, out sourceState)
            ? sourceState.State
            : CreatorCatalogSourceState.Unavailable;
    }

    internal string GetSourceReason(string type)
    {
        return ResolveReason(GetSourceReasonValue(type));
    }

    internal CatalogReason GetSourceReasonValue(string type)
    {
        SourceState sourceState;
        return _sourceStates.TryGetValue(type ?? string.Empty, out sourceState)
            ? sourceState.Reason
            : CatalogReason.FromKey(LocalizationKeys.CatalogReasonInventory);
    }

    internal string GetFailedSourceReason(string type)
    {
        return GetSourceState(type) == CreatorCatalogSourceState.Failed
            ? GetSourceReason(type)
            : null;
    }

    internal CreatorSourceProbeResult ReadSelectedSource()
    {
        CreatorMetadata selected = SelectedEntry;
        if (!_inventory.IsRegistryAvailable)
        {
            return CreatorSourceProbeResult.Failed(
                CreatorFailure.External(RegistryFailureReason(), true));
        }
        if (selected == null)
        {
            return CreatorSourceProbeResult.Failed(DescribeSourceFailure(
                CatalogReason.FromKey(LocalizationKeys.CatalogReasonSelect)));
        }
        if (!selected.HasLoader)
        {
            return CreatorSourceProbeResult.Failed(
                DescribeSourceFailure(GetSourceReasonValue(selected.Type)));
        }

        return ProbeLoadedSource(selected.Type, false);
    }

    /// <summary>
    /// Turns one stored catalog reason into the report form without resolving away its key.
    /// </summary>
    /// <remarks>
    /// An editor-authored reason keeps its key and detail so the report re-resolves on a language
    /// change; the resolved text is the log identity the call site already produced. A text reason
    /// is another component's diagnostic and stays as written.
    /// </remarks>
    private CreatorFailure DescribeSourceFailure(CatalogReason reason)
    {
        if (string.IsNullOrEmpty(reason.Key))
            return CreatorFailure.External(reason.Text ?? string.Empty);

        return CreatorFailure.Keyed(
            reason.Key,
            ResolveReason(reason),
            reason.Detail);
    }

    internal bool FailSelectedSource(string reason)
    {
        return FailSelectedSource(CatalogReason.FromText(reason));
    }

    internal bool FailSelectedSource(CreatorFailure failure)
    {
        return FailSelectedSource(failure.ToCatalogReason());
    }

    internal bool FailSelectedSource(CatalogReason reason)
    {
        CreatorMetadata selected = SelectedEntry;
        return selected != null
            && TrySetSourceState(
                selected.Type,
                CreatorCatalogSourceState.Failed,
                reason);
    }

    internal CreatorSourceProbeFailure[] DrainProbeFailures()
    {
        if (_probeFailures.Count == 0)
            return new CreatorSourceProbeFailure[0];

        CreatorSourceProbeFailure[] failures = _probeFailures.ToArray();
        _probeFailures.Clear();
        return failures;
    }

    internal bool PreviewAvailable
    {
        get { return string.IsNullOrEmpty(PreviewUnavailableReason); }
    }

    internal string PreviewUnavailableReason
    {
        get { return ResolveReason(PreviewUnavailableReasonValue); }
    }

    /// <summary>Keyed-or-external preview reason the report can re-resolve at render time.</summary>
    internal CatalogReason PreviewUnavailableReasonValue
    {
        get
        {
            if (!_inventory.IsRegistryAvailable)
                return CatalogReason.FromText(RegistryFailureReason());

            CreatorMetadata selected = SelectedEntry;
            if (selected == null)
                return CatalogReason.FromKey(LocalizationKeys.CatalogReasonSelect);
            if (!selected.HasLoader)
                return GetSourceReasonValue(selected.Type);

            CreatorCatalogSourceState state = GetSourceState(selected.Type);
            return state == CreatorCatalogSourceState.Ready
                ? default
                : GetSourceReasonValue(selected.Type);
        }
    }

    internal bool PlaceAvailable
    {
        get { return string.IsNullOrEmpty(PlaceUnavailableReason); }
    }

    internal string PlaceUnavailableReason
    {
        get { return ResolveReason(PlaceUnavailableReasonValue); }
    }

    /// <summary>Keyed-or-external place reason the report can re-resolve at render time.</summary>
    internal CatalogReason PlaceUnavailableReasonValue
    {
        get
        {
            CatalogReason preview = PreviewUnavailableReasonValue;
            if (!preview.IsEmpty)
                return preview;

            CreatorMetadata selected = SelectedEntry;
            if (!selected.HasModifier)
                return CatalogReason.FromKey(LocalizationKeys.CatalogReasonModifier);
            if (!_placementReady)
                return CatalogReason.FromKey(_placementUnavailableReasonKey);

            return default;
        }
    }

    internal CreatorCatalogSnapshot CreateSnapshot()
    {
        List<CreatorCatalogRowSnapshot> rows = [];
        int first = _pageIndex * PageSize;
        for (int index = first; index < _inventory.Entries.Count && index < first + PageSize; index++)
        {
            CreatorMetadata metadata = _inventory.Entries[index];
            CreatorCatalogSourceState state = GetSourceState(metadata.Type);
            rows.Add(new CreatorCatalogRowSnapshot(
                metadata,
                state,
                StatusText(state),
                GetSourceReason(metadata.Type),
                string.Equals(metadata.Type, _selectedType, StringComparison.Ordinal)));
        }

        CreatorMetadata selected = SelectedEntry;
        CreatorCatalogActionAvailability preview = PreviewAvailability;
        CreatorCatalogActionAvailability place = PlaceAvailability;
        return new CreatorCatalogSnapshot(
            _inventory.State,
            _inventory.Message,
            _inventory.Diagnostics,
            rows,
            _pageIndex,
            PageCount,
            _inventory.Entries.Count,
            selected,
            selected == null
                ? CreatorCatalogSourceState.Unavailable
                : GetSourceState(selected.Type),
            preview,
            place,
            BuildDetailsText());
    }

    private CreatorCatalogActionAvailability PreviewAvailability
    {
        get
        {
            string reason = PreviewUnavailableReason;
            return string.IsNullOrEmpty(reason)
                ? CreatorCatalogActionAvailability.Enabled()
                : CreatorCatalogActionAvailability.Disabled(reason);
        }
    }

    private CreatorCatalogActionAvailability PlaceAvailability
    {
        get
        {
            string reason = PlaceUnavailableReason;
            return string.IsNullOrEmpty(reason)
                ? CreatorCatalogActionAvailability.Enabled()
                : CreatorCatalogActionAvailability.Disabled(reason);
        }
    }

    private string BuildDetailsText()
    {
        if (!_inventory.IsRegistryAvailable)
        {
            return ResolveKey(LocalizationKeys.CatalogRegistryUnavailable)
                + "\n" + FirstDiagnosticMessage();
        }
        if (_inventory.Entries.Count == 0)
        {
            string details = ResolveKey(LocalizationKeys.CatalogRegistryEmpty)
                + "\n" + ResolveInventoryMessage();
            string diagnostics = DiagnosticSummary();
            return string.IsNullOrEmpty(diagnostics)
                ? details
                : details + "\n" + diagnostics;
        }

        CreatorMetadata selected = SelectedEntry;
        if (selected == null)
        {
            string details = ResolveKey(LocalizationKeys.CatalogDetailsEmpty);
            string diagnostics = DiagnosticSummary();
            if (!string.IsNullOrEmpty(diagnostics))
                details += "\n" + diagnostics;
            return details;
        }

        CreatorCatalogActionAvailability preview = PreviewAvailability;
        CreatorCatalogActionAvailability place = PlaceAvailability;
        CreatorCatalogSourceState selectedState = GetSourceState(selected.Type);
        string detailsText = FormatText(
            ResolveKey(LocalizationKeys.CatalogDetails),
            selected.DisplayName,
            selected.Type,
            StatusText(selectedState),
            selectedState == CreatorCatalogSourceState.Failed
                ? ResolveKey(LocalizationKeys.CatalogDetailsRetry)
                : string.Empty,
            selected.Category,
            selected.Source,
            selected.SourceScene,
            selected.SourcePath,
            selected.TransformCapabilities,
            DescribeAction(preview),
            DescribeAction(place));
        string diagnosticSummary = DiagnosticSummary();
        return string.IsNullOrEmpty(diagnosticSummary)
            ? detailsText
            : detailsText + "\n" + diagnosticSummary;
    }

    private string RegistryFailureReason()
    {
        return FirstDiagnosticMessage();
    }

    private string FirstDiagnosticMessage()
    {
        foreach (CreatorInventoryDiagnostic diagnostic in _inventory.Diagnostics)
        {
            if (diagnostic.Severity == ApplySeverity.Error)
                return ResolveDiagnostic(diagnostic);
        }

        if (_inventory.Diagnostics.Count > 0)
            return ResolveDiagnostic(_inventory.Diagnostics[0]);

        return string.IsNullOrEmpty(_inventory.Message)
            ? ResolveKey(LocalizationKeys.CatalogReasonRegistry)
            : ResolveInventoryMessage();
    }

    /// <summary>
    /// Resolves one inventory diagnostic on every read, so a language change reaches the panel.
    /// </summary>
    /// <remarks>
    /// A keyed diagnostic is editor-authored prose and draws its translated template with the
    /// runtime detail as the slot. An external diagnostic is content the editor did not author -
    /// a Level Framework or runtime message - and passes through untouched.
    /// </remarks>
    private string ResolveDiagnostic(CreatorInventoryDiagnostic diagnostic)
    {
        if (string.IsNullOrEmpty(diagnostic.MessageKey))
            return diagnostic.Message;

        return string.IsNullOrEmpty(diagnostic.Detail)
            ? ResolveKey(diagnostic.MessageKey)
            : FormatText(ResolveKey(diagnostic.MessageKey), diagnostic.Detail);
    }

    /// <summary>Resolves the inventory's aggregate sentence, or returns external text as written.</summary>
    private string ResolveInventoryMessage()
    {
        if (string.IsNullOrEmpty(_inventory.MessageKey))
            return _inventory.Message;

        return FormatText(ResolveKey(_inventory.MessageKey), _inventory.MessageArguments);
    }

    private string DiagnosticSummary()
    {
        if (_inventory.Diagnostics.Count == 0)
            return string.Empty;

        return FormatText(
            ResolveKey(LocalizationKeys.CatalogDiagnostics),
            _inventory.Diagnostics.Count,
            FirstDiagnosticMessage());
    }

    private string DescribeAction(CreatorCatalogActionAvailability availability)
    {
        return availability.Available
            ? ResolveKey(LocalizationKeys.CatalogActionAvailable)
            : FormatText(
                ResolveKey(LocalizationKeys.CatalogActionDisabled),
                availability.UnavailableReason);
    }

    /// <summary>
    /// Maps a source state onto its localized caption. The enum name never reaches the panel, so a
    /// translated catalog does not draw an internal identifier such as "NotRequested".
    /// </summary>
    private string StatusText(CreatorCatalogSourceState state)
    {
        switch (state)
        {
            case CreatorCatalogSourceState.Unavailable:
                return ResolveKey(LocalizationKeys.CatalogStatusUnavailable);
            case CreatorCatalogSourceState.NotRequested:
                return ResolveKey(LocalizationKeys.CatalogStatusNotRequested);
            case CreatorCatalogSourceState.Loading:
                return ResolveKey(LocalizationKeys.CatalogStatusLoading);
            case CreatorCatalogSourceState.Ready:
                return ResolveKey(LocalizationKeys.CatalogStatusReady);
            case CreatorCatalogSourceState.Failed:
                return ResolveKey(LocalizationKeys.CatalogStatusFailed);
            default:
                return ResolveKey(LocalizationKeys.CatalogStatusUnavailable);
        }
    }

    /// <summary>
    /// Resolves one reason through the string-only localization seam.
    /// </summary>
    /// <remarks>
    /// A keyed reason is editor-authored prose and is looked up on every call, so the panel follows a
    /// language change. A text reason is content the editor did not author - a Level Framework
    /// diagnostic, a probe failure, or an exception message - and passes through untouched. A
    /// missing or failing seam degrades to <see cref="EditorLocalizationFallback.MissingText"/>
    /// instead of throwing, so composing a catalog snapshot can never fail on localization.
    /// </remarks>
    private string ResolveReason(CatalogReason reason)
    {
        if (!string.IsNullOrEmpty(reason.Key))
        {
            return string.IsNullOrEmpty(reason.Detail)
                ? ResolveKey(reason.Key)
                : FormatText(ResolveKey(reason.Key), reason.Detail);
        }

        return reason.Text ?? string.Empty;
    }

    private string ResolveKey(string key)
    {
        if (_localization == null)
            return EditorLocalizationFallback.MissingText;

        try
        {
            return EditorLocalizationFallback.Sanitize(key, _localization.Localize(key));
        }
        catch (Exception)
        {
            return EditorLocalizationFallback.MissingText;
        }
    }

    /// <summary>
    /// Substitutes arguments into one translated template by replacing its numbered placeholders.
    /// </summary>
    /// <remarks>
    /// A translation is data. Calling <see cref="string.Format(string, object[])"/> on it directly
    /// would throw a <see cref="FormatException"/> out of a UI refresh when a translator renumbered a
    /// placeholder, and would drop an argument the template never addresses. Replacement keeps every
    /// addressable argument exactly as supplied, so creator content metadata always reaches the
    /// panel untouched; the shipped file's placeholder order is asserted by the file tests instead.
    /// </remarks>
    private static string FormatText(string template, params object[] arguments)
    {
        string text = template ?? string.Empty;
        if (arguments == null || arguments.Length == 0)
            return text;

        List<string> unplaced = [];
        for (int index = 0; index < arguments.Length; index++)
        {
            string value = Convert.ToString(
                arguments[index],
                System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty;
            string placeholder = "{" + index + "}";
            if (text.IndexOf(placeholder, StringComparison.Ordinal) < 0)
            {
                unplaced.Add(value);
                continue;
            }

            text = text.Replace(placeholder, value);
        }

        for (int index = 0; index < unplaced.Count; index++)
            text = text + " | " + unplaced[index];

        return text;
    }

    private void RequestSelectedSourceLoad(CreatorMetadata metadata)
    {
        CreatorCatalogSourceState state = GetSourceState(metadata.Type);
        _requestedSourceLoad =
            NeedsSourceLoad(state)
                ? metadata.Type
                : null;
    }

    private static bool NeedsSourceLoad(CreatorCatalogSourceState state)
    {
        return state == CreatorCatalogSourceState.NotRequested
            || state == CreatorCatalogSourceState.Failed;
    }

    private SourceState CreateInitialSourceState(CreatorMetadata metadata)
    {
        if (!metadata.HasLoader)
        {
            return new SourceState(
                CreatorCatalogSourceState.Unavailable,
                CatalogReason.FromKey(LocalizationKeys.CatalogReasonLoader));
        }

        if (_invalidatedLoadedSourceTypes.Contains(metadata.Type))
        {
            return new SourceState(
                CreatorCatalogSourceState.NotRequested,
                CatalogReason.FromKey(LocalizationKeys.CatalogReasonNotLoaded));
        }

        CreatorSourceProbeResult probe = ProbeLoadedSource(metadata.Type);
        if (probe.State == CreatorSourceProbeState.Failed)
        {
            return new SourceState(
                CreatorCatalogSourceState.Failed,
                probe.Failure.ToCatalogReason());
        }
        if (probe.State == CreatorSourceProbeState.Ready)
        {
            return new SourceState(
                CreatorCatalogSourceState.Ready,
                CatalogReason.FromText(string.Empty));
        }

        return new SourceState(
            CreatorCatalogSourceState.NotRequested,
            CatalogReason.FromKey(LocalizationKeys.CatalogReasonNotLoaded));
    }

    private CreatorSourceProbeResult ProbeLoadedSource(
        string type,
        bool recordFailure = true)
    {
        if (_probeLoadedSource == null)
            return CreatorSourceProbeResult.NotLoaded();

        CreatorSourceProbeResult result;
        try
        {
            result = _probeLoadedSource(type);
        }
        catch (Exception exception)
        {
            result = CreatorSourceProbeResult.Failed(
                CreatorFailure.ResultUnreadable(exception.Message));
        }

        if (recordFailure && result.State == CreatorSourceProbeState.Failed)
        {
            _probeFailures.Add(new CreatorSourceProbeFailure(type, result.Failure));
        }
        return result;
    }

    private static CatalogReason NormalizeReason(
        CreatorMetadata metadata,
        CreatorCatalogSourceState state,
        CatalogReason reason)
    {
        if (!reason.IsEmpty)
            return reason;

        switch (state)
        {
            case CreatorCatalogSourceState.Unavailable:
                return CatalogReason.FromKey(
                    metadata.HasLoader
                        ? LocalizationKeys.CatalogReasonSource
                        : LocalizationKeys.CatalogReasonLoader);
            case CreatorCatalogSourceState.NotRequested:
                return CatalogReason.FromKey(LocalizationKeys.CatalogReasonNotLoaded);
            case CreatorCatalogSourceState.Loading:
                return CatalogReason.FromKey(LocalizationKeys.CatalogReasonLoading);
            case CreatorCatalogSourceState.Ready:
                return CatalogReason.FromText(string.Empty);
            case CreatorCatalogSourceState.Failed:
                return CatalogReason.FromKey(LocalizationKeys.CatalogReasonLoadFailure);
            default:
                return CatalogReason.FromKey(LocalizationKeys.CatalogReasonSource);
        }
    }
}