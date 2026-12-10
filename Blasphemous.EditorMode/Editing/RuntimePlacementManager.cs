using Blasphemous.EditorMode.Components;
using Blasphemous.EditorMode.Content;
using Blasphemous.EditorMode.Diagnostics;
using Blasphemous.EditorMode.Framework;
using Blasphemous.EditorMode.Localization;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Blasphemous.EditorMode.Editing;

/// <summary>Runtime object projection owned by one Placement.</summary>
internal interface IRuntimePlacementHandle
{
    string PlacementId { get; }
    bool IsOriginal { get; }
    bool IsAlive { get; }
    bool TryApply(PlacementRecord placement, out string error);
    bool TryDestroy(out string error);
}

/// <summary>Creates a runtime projection after domain validation.</summary>
internal interface IRuntimePlacementFactory
{
    IRuntimePlacementHandle Create(PlacementRecord placement);
}

internal interface IRuntimePlacementSourceFactory
{
    IRuntimePlacementHandle Create(PlacementRecord placement, object source);
}

/// <summary>Optional runtime condition seam for Framework-compatible placements.</summary>
internal interface IRuntimePlacementConditionFilter
{
    bool ShouldProject(PlacementRecord placement, out string reason);
}

/// <summary>Optional seam for adopting objects already created by Level Framework.</summary>
internal interface IRuntimePlacementAdopter
{
    bool TryAdopt(
        PlacementRecord placement,
        out IRuntimePlacementHandle handle,
        out string error);
}

internal interface IRuntimePlacementCreatorFallback
{
    string CreatorLookupFailure { get; }
}

internal interface IRuntimePlacementAdoptionPass
{
    void BeginAdoptionPass();
    void EndAdoptionPass();
}

/// <summary>One concrete addition hit that may be selected from the active page.</summary>
internal sealed class PlacementCandidate
{
    internal PlacementCandidate(
        PlacementRecord placement,
        IRuntimePlacementHandle handle)
    {
        Placement = placement ?? throw new ArgumentNullException(nameof(placement));
        Handle = handle ?? throw new ArgumentNullException(nameof(handle));
    }

    internal EditorPage Page { get { return EditorPage.Additions; } }
    internal PlacementRecord Placement { get; }
    internal IRuntimePlacementHandle Handle { get; }
    internal string Id { get { return Placement.Id; } }
    internal string Type { get { return Placement.Type; } }
    internal string Identity { get { return Placement.Type + "/" + Placement.Id; } }
    internal string DisplayText { get { return Placement.Type + " / " + Placement.Id; } }
}

/// <summary>Creates deterministic, non-conflicting IDs for one session.</summary>
internal static class PlacementIdGenerator
{
    internal static string Next(string type, IEnumerable<string> existingIds)
    {
        string stem = Sanitize(type);
        HashSet<string> existing = new(existingIds ?? [], StringComparer.OrdinalIgnoreCase);
        for (int index = 1; ; index++)
        {
            string candidate = stem + "-" + index;
            if (!existing.Contains(candidate))
            {
                return candidate;
            }
        }
    }

    private static string Sanitize(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "placement";
        }

        char[] chars = new char[value.Length];
        int length = 0;
        foreach (char character in value.ToLowerInvariant())
        {
            if ((character >= 'a' && character <= 'z')
                || (character >= '0' && character <= '9')
                || character == '-' || character == '_')
            {
                chars[length++] = character;
            }
            else if (length == 0 || chars[length - 1] != '-')
            {
                chars[length++] = '-';
            }
        }

        if (length == 0)
        {
            return "placement";
        }

        string sanitized = new string(chars, 0, length).Trim('-');
        return sanitized.Length == 0 ? "placement" : sanitized;
    }
}

/// <summary>Projects Editable Overlay Placements into the current room.</summary>
internal sealed class RuntimePlacementManager
{
    private readonly LevelEditSession _session;
    private readonly ContentCatalog _catalog;
    private readonly IRuntimePlacementFactory _factory;
    private readonly Dictionary<string, IRuntimePlacementHandle> _projections =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly EditCommandHistory _history = new();
    private readonly List<PlacementCandidate> _candidates = [];
    private PlacementManagerSnapshot _initialSnapshot;

    internal RuntimePlacementManager(
        LevelEditSession session,
        ContentCatalog catalog,
        IRuntimePlacementFactory factory)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
        _initialSnapshot = CaptureSnapshot();
    }

    internal void CaptureInitialSnapshot()
    {
        _initialSnapshot = CaptureSnapshot();
    }

    internal ReadOnlyCollection<string> OwnedPlacementIds
    {
        get { return new ReadOnlyCollection<string>([.. _projections.Keys]); }
    }

    internal PlacementRecord Selected { get; private set; }
    internal PlacementRecord Clipboard { get; private set; }
    internal EditCommandHistory History { get { return _history; } }
    internal LevelEditSession Session { get { return _session; } }
    internal ReadOnlyCollection<PlacementCandidate> Candidates
    {
        get { return new ReadOnlyCollection<PlacementCandidate>(_candidates); }
    }

    internal bool TryPresentCandidates(
        IEnumerable<IRuntimePlacementHandle> hits,
        ApplyReport report)
    {
        if (report == null)
            throw new ArgumentNullException(nameof(report));

        Dictionary<string, PlacementCandidate> unique = new(StringComparer.OrdinalIgnoreCase);
        foreach (IRuntimePlacementHandle handle in hits ?? [])
        {
            if (handle == null
                || handle.IsOriginal
                || !handle.IsAlive
                || !_projections.ContainsKey(handle.PlacementId)
                || !_session.TryGetPlacement(handle.PlacementId, out PlacementRecord placement))
                continue;

            PlacementCandidate candidate = new(placement, handle);
            if (!unique.ContainsKey(candidate.Identity))
                unique.Add(candidate.Identity, candidate);
        }

        List<PlacementCandidate> ordered = [.. unique.Values];
        ordered.Sort(CompareCandidates);
        _candidates.Clear();
        _candidates.AddRange(ordered);

        if (ordered.Count == 0)
        {
            report.WarningKey(
                ReportCodes.SelectionNoCandidates,
                EditorPage.Additions.ToString(),
                "No overlapping Additions candidates were found at the pointer.",
                LocalizationKeys.ReportMessageNoAdditionsCandidatesAtPointer);
            return false;
        }

        if (ordered.Count == 1)
        {
            if (!TrySelect(ordered[0].Id, report, out _))
                return false;

            report.Info(
                ReportCodes.SelectionCandidateSelected,
                ordered[0].Identity,
                "Selected the only Additions candidate.");
            return true;
        }

        report.Info(
            ReportCodes.SelectionCandidatesAvailable,
            EditorPage.Additions.ToString(),
            string.Format(
                "{0} overlapping Additions candidates require a list-row choice.",
                ordered.Count));
        return true;
    }

    internal bool TryChooseCandidate(
        string identity,
        ApplyReport report,
        out PlacementRecord selected)
    {
        selected = null;
        if (report == null)
            throw new ArgumentNullException(nameof(report));

        foreach (PlacementCandidate candidate in _candidates)
        {
            if (!string.Equals(candidate.Identity, identity, StringComparison.OrdinalIgnoreCase))
                continue;

            if (!TrySelect(candidate.Id, report, out selected))
                return false;

            report.Info(
                ReportCodes.SelectionCandidateSelected,
                candidate.Identity,
                "Selected Additions candidate " + candidate.DisplayText + ".");
            return true;
        }

        report.ErrorKey(
            ReportCodes.SelectionCandidateNotFound,
            identity ?? "$",
            "The selected Additions candidate is no longer available.",
            LocalizationKeys.ReportMessageSelectedAdditionsCandidateGone);
        return false;
    }

    internal bool TryPlace(
        string type,
        PlacementTransform transform,
        IEnumerable<string> properties,
        ApplyReport report,
        out PlacementRecord placement)
    {
        return TryPlace(type, transform, properties, string.Empty, null, report, out placement);
    }

    internal bool TryPlace(
        string type,
        PlacementTransform transform,
        IEnumerable<string> properties,
        string condition,
        ApplyReport report,
        out PlacementRecord placement)
    {
        return TryPlace(type, transform, properties, condition, null, report, out placement);
    }

    internal bool TryPlace(
        string type,
        PlacementTransform transform,
        IEnumerable<string> properties,
        string condition,
        object source,
        ApplyReport report,
        out PlacementRecord placement)
    {
        return TryPlaceCore(
            type,
            transform,
            properties,
            report,
            "place",
            condition,
            source,
            true,
            out placement);
    }

    private bool TryPlaceCore(
        string type,
        PlacementTransform transform,
        IEnumerable<string> properties,
        ApplyReport report,
        string commandName,
        string condition,
        object source,
        bool validatePropertySchema,
        out PlacementRecord placement)
    {
        PlacementManagerSnapshot before = CaptureSnapshot();
        placement = null;
        if (!_catalog.TryGet(type, out CreatorMetadata creator))
        {
            report.ErrorKey(ReportCodes.CreatorUnsupported, type, "Creator is unavailable or unsupported.", LocalizationKeys.ReportMessageCreatorUnavailableUnsupported);
            return false;
        }

        string id = PlacementIdGenerator.Next(type, AllIds());
        try
        {
            placement = new PlacementRecord(
                id,
                creator.Type,
                transform,
                LevelFrameworkProperties.Normalize(properties),
                PlacementOwnership.EditableOverlayPlacement,
                false,
                condition);
        }
        catch (Exception exception)
        {
            report.Error(ReportCodes.PlacementInvalid, type, exception.Message);
            placement = null;
            return false;
        }

        bool placementValid = validatePropertySchema
            ? PlacementValidation.Validate(placement, creator, report)
                && PlacementValidation.ValidateProperties(placement, creator, report)
            : PlacementValidation.ValidateTransform(placement.Transform, creator, id, report);
        if (!placementValid)
        {
            placement = null;
            return false;
        }
        if (!PlacementValidation.ValidateCondition(condition, id, report))
        {
            placement = null;
            return false;
        }

        if (_factory is IRuntimePlacementConditionFilter conditionFilter
            && !conditionFilter.ShouldProject(placement, out string conditionReason))
        {
            report.WarningFallbackKey(
                ReportCodes.ConditionUnmet,
                id,
                "Placement condition is not active in the current runtime.",
                true,
                LocalizationKeys.ReportMessageConditionNotActiveRuntime,
                conditionReason);
            placement = null;
            return false;
        }

        IRuntimePlacementHandle handle;
        try
        {
            if (source != null)
            {
                if (_factory is not IRuntimePlacementSourceFactory sourceFactory)
                {
                    report.ErrorKey(
                        ReportCodes.RuntimeCreateFailed,
                        id,
                        "Runtime factory does not support the loaded creator source.",
                        LocalizationKeys.ReportMessageRuntimeFactorySourceUnsupported);
                    placement = null;
                    return false;
                }

                handle = sourceFactory.Create(placement, source);
            }
            else
            {
                handle = _factory.Create(placement);
            }
        }
        catch (Exception exception)
        {
            report.Error(ReportCodes.RuntimeCreateFailed, id, exception.Message);
            placement = null;
            return false;
        }

        if (handle == null
            || handle.IsOriginal
            || !handle.IsAlive
            || !string.Equals(handle.PlacementId, id, StringComparison.OrdinalIgnoreCase))
        {
            if (handle != null && !handle.IsOriginal && handle.IsAlive)
            {
                handle.TryDestroy(out _);
            }
            report.ErrorKey(ReportCodes.OwnershipRejected, id, "Runtime factory did not return an Editable Overlay Placement projection.", LocalizationKeys.ReportMessageRuntimeFactoryNoEditableProjection);
            placement = null;
            return false;
        }

        if (!_session.TryAddPlacement(placement, report))
        {
            handle.TryDestroy(out _);
            placement = null;
            return false;
        }

        _projections.Add(id, handle);
        Selected = placement;
        report.Applied();
        RecordSnapshotCommand(commandName, before, CaptureSnapshot());
        return true;
    }

    internal bool TrySelect(string id, ApplyReport report, out PlacementRecord placement)
    {
        placement = null;
        if (!_projections.TryGetValue(id, out IRuntimePlacementHandle handle)
            || handle == null
            || handle.IsOriginal
            || !handle.IsAlive
            || !_session.TryGetPlacement(id, out placement))
        {
            report.ErrorKey(ReportCodes.OwnershipRejected, id, "Only live Editable Overlay Placement projections are selectable.", LocalizationKeys.ReportMessageOnlyLiveProjectionsSelectable);
            placement = null;
            return false;
        }

        Selected = placement;
        return true;
    }

    internal bool TrySelectRuntimeObject(
        IRuntimePlacementHandle handle,
        ApplyReport report,
        out PlacementRecord placement)
    {
        placement = null;
        if (handle == null || handle.IsOriginal)
        {
            report.ErrorKey(
                ReportCodes.OwnershipRejected,
                "$",
                "Original game objects are selected and edited through the Original Objects page.",
                LocalizationKeys.ReportMessageOriginalViaOriginalPage);
            return false;
        }

        return TrySelect(handle.PlacementId, report, out placement);
    }

    internal bool TryProjectExisting(PlacementRecord placement, ApplyReport report)
    {
        if (placement == null
            || placement.Ownership != PlacementOwnership.EditableOverlayPlacement
            || !_session.TryGetPlacement(placement.Id, out PlacementRecord sessionPlacement))
        {
            report.ErrorKey(
                ReportCodes.OwnershipRejected,
                placement == null ? "$" : placement.Id,
                "Only Editable Overlay Placements from the current session can be projected.",
                LocalizationKeys.ReportMessageOnlyCurrentSessionPlacementsProjected);
            return false;
        }

        if (_factory is IRuntimePlacementConditionFilter conditionFilter
            && !conditionFilter.ShouldProject(placement, out string conditionReason))
        {
            if (_projections.TryGetValue(placement.Id, out IRuntimePlacementHandle inactiveHandle)
                && inactiveHandle != null
                && inactiveHandle.IsAlive
                && !inactiveHandle.IsOriginal)
            {
                if (!inactiveHandle.TryDestroy(out string destroyError))
                {
                    report.ErrorFallbackKey(
                        ReportCodes.RuntimeClearFailed,
                        placement.Id,
                        "Inactive projection rejected cleanup.",
                        LocalizationKeys.ReportMessageInactiveProjectionCleanupRejected,
                        destroyError);
                    return false;
                }
            }
            _projections.Remove(placement.Id);
            if (Selected != null && string.Equals(Selected.Id, placement.Id, StringComparison.OrdinalIgnoreCase))
            {
                Selected = null;
            }
            report.WarningFallbackKey(
                ReportCodes.ConditionUnmet,
                placement.Id,
                "Placement condition is not active in the current runtime.",
                true,
                LocalizationKeys.ReportMessageConditionNotActiveRuntime,
                conditionReason);
            return true;
        }

        if (_projections.TryGetValue(placement.Id, out IRuntimePlacementHandle existing))
        {
            if (existing == null || existing.IsOriginal || !existing.IsAlive)
            {
                report.ErrorKey(ReportCodes.RuntimeCreateFailed, placement.Id, "Existing runtime projection is not live.", LocalizationKeys.ReportMessageExistingProjectionNotLive);
                return false;
            }

            if (!existing.TryApply(sessionPlacement, out string existingError))
            {
                report.ErrorFallbackKey(
                    ReportCodes.RuntimeApplyFailed,
                    placement.Id,
                    "Projection rejected reconciliation.",
                    LocalizationKeys.ReportMessageProjectionRejectedReconciliation,
                    existingError);
                return false;
            }

            report.Applied();
            return true;
        }

        IRuntimePlacementHandle handle;
        if (_factory is IRuntimePlacementAdopter adopter)
        {
            if (adopter.TryAdopt(placement, out handle, out string adoptionError))
            {
                if (handle == null
                    || handle.IsOriginal
                    || !handle.IsAlive
                    || !string.Equals(handle.PlacementId, placement.Id, StringComparison.OrdinalIgnoreCase))
                {
                    if (handle != null && !handle.IsOriginal && handle.IsAlive)
                    {
                        handle.TryDestroy(out _);
                    }
                    report.ErrorKey(
                        ReportCodes.OwnershipRejected,
                        placement.Id,
                        "Runtime adopter returned an invalid reconciliation projection.",
                        LocalizationKeys.ReportMessageAdopterInvalidReconciliation);
                    return false;
                }

                ReportCreatorLookupFallback(handle, report);
                _projections.Add(placement.Id, handle);
                report.Applied();
                return true;
            }

            if (adoptionError != null)
            {
                report.Error(ReportCodes.RuntimeAdoptionFailed, placement.Id, adoptionError);
                return false;
            }
        }

        try
        {
            handle = _factory.Create(sessionPlacement);
        }
        catch (Exception exception)
        {
            report.Error(ReportCodes.RuntimeCreateFailed, placement.Id, exception.Message);
            return false;
        }

        if (handle == null
            || handle.IsOriginal
            || !handle.IsAlive
            || !string.Equals(handle.PlacementId, placement.Id, StringComparison.OrdinalIgnoreCase))
        {
            if (handle != null && !handle.IsOriginal && handle.IsAlive)
            {
                handle.TryDestroy(out _);
            }
            report.ErrorKey(ReportCodes.OwnershipRejected, placement.Id, "Runtime factory returned an invalid reconciliation projection.", LocalizationKeys.ReportMessageFactoryInvalidReconciliation);
            return false;
        }

        _projections.Add(placement.Id, handle);
        report.Applied();
        return true;
    }

    internal static void ReportCreatorLookupFallback(
        IRuntimePlacementHandle handle,
        ApplyReport report)
    {
        if (report == null
            || handle is not IRuntimePlacementCreatorFallback fallback
            || string.IsNullOrEmpty(fallback.CreatorLookupFailure))
            return;

        report.Warning(
            ReportCodes.CreatorUnsupported,
            handle.PlacementId,
            fallback.CreatorLookupFailure);
    }

    internal bool TryCopy(string id, ApplyReport report, out PlacementRecord copied)
    {
        return TryCopyCore(id, report, "copy", out copied);
    }

    private bool TryCopyCore(string id, ApplyReport report, string commandName, out PlacementRecord copied)
    {
        PlacementManagerSnapshot before = CaptureSnapshot();
        copied = null;
        if (!TrySelect(id, report, out PlacementRecord selected))
        {
            return false;
        }

        Clipboard = selected.CopyWithId(selected.Id);
        copied = Clipboard;
        report.Info(ReportCodes.PlacementCopied, id, "Placement copied to the editor cursor.");
        RecordSnapshotCommand(commandName, before, CaptureSnapshot());
        return true;
    }

    internal bool TryPick(string id, ApplyReport report, out PlacementRecord picked)
    {
        return TryCopyCore(id, report, "pick", out picked);
    }

    internal bool TryPaste(ApplyReport report, out PlacementRecord pasted)
    {
        return TryPaste(null, report, out pasted);
    }

    internal bool TryPaste(
        PlacementTransform transform,
        ApplyReport report,
        out PlacementRecord pasted)
    {
        pasted = null;
        if (Clipboard == null)
        {
            report.ErrorKey(ReportCodes.ClipboardEmpty, "$", "The editor cursor has no Placement.", LocalizationKeys.ReportMessageCursorNoPlacement);
            return false;
        }

        return TryPlaceCore(
            Clipboard.Type,
            transform ?? Clipboard.Transform,
            Clipboard.Properties,
            report,
            "paste",
            Clipboard.Condition,
            null,
            false,
            out pasted);
    }

    internal bool TrySetLocked(string id, bool locked, ApplyReport report)
    {
        PlacementManagerSnapshot before = CaptureSnapshot();
        if (!TrySelect(id, report, out PlacementRecord current))
        {
            return false;
        }

        PlacementRecord changed = current.WithLocked(locked);
        if (!_session.TryReplacePlacement(changed, report))
        {
            return false;
        }

        Selected = changed;
        report.Applied();
        RecordSnapshotCommand("lock", before, CaptureSnapshot());
        return true;
    }

    internal bool TryDelete(string id, ApplyReport report)
    {
        return TryRemove(id, report);
    }

    internal bool TryClear(ApplyReport report)
    {
        bool success = true;
        foreach (string id in new List<string>(_projections.Keys))
        {
            IRuntimePlacementHandle handle = _projections[id];
            if (handle != null && handle.IsAlive && !handle.IsOriginal)
            {
                if (!handle.TryDestroy(out string error))
                {
                    report.ErrorFallbackKey(
                        ReportCodes.RuntimeClearFailed,
                        id,
                        "Runtime projection rejected cleanup.",
                        LocalizationKeys.ReportMessageProjectionRejectedCleanup,
                        error);
                    success = false;
                    continue;
                }
            }

            _projections.Remove(id);
        }

        if (success)
        {
            Selected = null;
            _candidates.Clear();
        }
        return success;
    }

    internal bool TryMove(
        string id,
        PlacementTransform transform,
        ApplyReport report)
    {
        PlacementManagerSnapshot before = CaptureSnapshot();
        if (!TrySelect(id, report, out PlacementRecord current)
            || !_projections.TryGetValue(id, out IRuntimePlacementHandle handle)
            || !_catalog.TryGet(current.Type, out CreatorMetadata creator))
        {
            return false;
        }
        if (current.IsLocked)
        {
            report.ErrorKey(ReportCodes.PlacementLocked, id, "Locked placement cannot be moved.", LocalizationKeys.ReportMessageLockedPlacementCannotMove);
            return false;
        }
        if (!PlacementValidation.ValidateTransform(transform, creator, id, report))
        {
            return false;
        }

        PlacementRecord changed = current.WithTransform(transform);
        if (!TryCommitAndApplyPlacement(
            before,
            current,
            changed,
            id,
            handle,
            "Runtime projection rejected the transform.",
            LocalizationKeys.ReportMessageRuntimeProjectionRejectedTransform,
            "Runtime projection threw ",
            LocalizationKeys.ReportMessageRuntimeProjectionThrew,
            report))
        {
            return false;
        }

        Selected = changed;
        report.Applied();
        RecordSnapshotCommand("transform", before, CaptureSnapshot());
        return true;
    }

    internal bool TrySetProperty(
        string id,
        string key,
        string rawValue,
        ApplyReport report)
    {
        PlacementManagerSnapshot before = CaptureSnapshot();
        if (!TrySelect(id, report, out PlacementRecord current)
            || !_projections.TryGetValue(id, out IRuntimePlacementHandle handle)
            || !_catalog.TryGet(current.Type, out CreatorMetadata creator))
        {
            return false;
        }
        if (current.IsLocked)
        {
            report.ErrorKey(ReportCodes.PlacementLocked, id, "Locked placement cannot be edited.", LocalizationKeys.ReportMessageLockedPlacementCannotEdit);
            return false;
        }

        if (!creator.TryGetProperty(key, out CreatorPropertyDefinition definition))
        {
            report.ErrorKey(ReportCodes.PropertyUnsupported, id, "Property key '" + key + "' is not supported.", LocalizationKeys.ReportMessagePropertyKeyUnsupported, key);
            return false;
        }

        if (!definition.TrySerialize(rawValue, out string serialized, out string error))
        {
            report.Error(ReportCodes.PropertyInvalid, id, error);
            return false;
        }

        List<string> properties = [.. current.Properties];
        bool replaced = false;
        string prefix = definition.Key + "=";
        for (int index = 0; index < properties.Count; index++)
        {
            if (string.Equals(properties[index], definition.Key, StringComparison.OrdinalIgnoreCase)
                || (properties[index] != null
                    && properties[index].StartsWith(prefix, StringComparison.OrdinalIgnoreCase)))
            {
                properties[index] = serialized;
                replaced = true;
                break;
            }
        }
        if (!replaced)
        {
            properties.Add(serialized);
        }

        PlacementRecord changed = current.WithProperties(properties);
        if (!TryCommitAndApplyPlacement(
            before,
            current,
            changed,
            id,
            handle,
            "Runtime projection rejected the property.",
            LocalizationKeys.ReportMessageRuntimeProjectionRejectedProperty,
            "Runtime projection threw ",
            LocalizationKeys.ReportMessageRuntimeProjectionThrew,
            report))
        {
            return false;
        }

        Selected = changed;
        report.Applied();
        RecordSnapshotCommand("property", before, CaptureSnapshot());
        return true;
    }

    internal bool TryApplyProperties(
        string id,
        string rawText,
        ApplyReport report)
    {
        PlacementManagerSnapshot before = CaptureSnapshot();
        if (!TrySelect(id, report, out PlacementRecord current)
            || !_projections.TryGetValue(id, out IRuntimePlacementHandle handle))
        {
            return false;
        }
        if (current.IsLocked)
        {
            report.ErrorKey(ReportCodes.PlacementLocked, id, "Locked placement cannot be edited.", LocalizationKeys.ReportMessageLockedPlacementCannotEdit);
            return false;
        }
        if (!ValidateCommittedProperties(current, report))
        {
            return false;
        }

        List<string> properties = RawPropertiesText.Normalize(rawText);
        if (RawPropertiesText.SequenceEqual(current.Properties, properties))
        {
            report.Applied();
            return true;
        }

        PlacementRecord changed = current.WithProperties(properties);
        if (!TryCommitAndApplyPlacement(
            before,
            current,
            changed,
            id,
            handle,
            "Runtime projection rejected the properties.",
            LocalizationKeys.ReportMessageRuntimeProjectionRejectedProperties,
            "Runtime modifier threw ",
            LocalizationKeys.ReportMessageRuntimeModifierThrew,
            report))
        {
            return false;
        }

        Selected = changed;
        report.Applied();
        RecordSnapshotCommand("properties", before, CaptureSnapshot());
        return true;
    }

    internal bool TryRemove(string id, ApplyReport report)
    {
        PlacementManagerSnapshot before = CaptureSnapshot();
        if (!_projections.TryGetValue(id, out IRuntimePlacementHandle handle)
            || handle == null
            || handle.IsOriginal
            || !_session.TryGetPlacement(id, out PlacementRecord current))
        {
            report.ErrorKey(ReportCodes.OwnershipRejected, id, "Only Editable Overlay Placements can be removed.", LocalizationKeys.ReportMessageOnlyEditablePlacementsRemovable);
            return false;
        }
        if (current.IsLocked)
        {
            report.ErrorKey(ReportCodes.PlacementLocked, id, "Locked placement cannot be removed.", LocalizationKeys.ReportMessageLockedPlacementCannotRemove);
            return false;
        }
        if (_catalog.RegistryUnavailable)
        {
            report.ErrorKey(
                ReportCodes.CreatorRegistryUnavailable,
                id,
                "Placements cannot be removed while the Level Framework creator registry is unavailable; undo would require recreating the removed object.",
                LocalizationKeys.ReportMessageRegistryUnavailableCannotRemove);
            return false;
        }

        if (!handle.TryDestroy(out string error))
        {
            report.ErrorFallbackKey(
                ReportCodes.RuntimeRemoveFailed,
                id,
                "Runtime projection rejected removal.",
                LocalizationKeys.ReportMessageProjectionRejectedRemoval,
                error);
            return false;
        }

        if (!_session.TryRemovePlacement(id, report, out _))
        {
            return false;
        }

        _projections.Remove(id);
        _candidates.RemoveAll(candidate =>
            string.Equals(candidate.Id, id, StringComparison.OrdinalIgnoreCase));
        if (Selected != null && string.Equals(Selected.Id, id, StringComparison.OrdinalIgnoreCase))
        {
            Selected = null;
        }
        report.Applied();
        RecordSnapshotCommand("delete", before, CaptureSnapshot());
        return true;
    }

    internal bool TryUndo(ApplyReport report)
    {
        return _history.Undo(report);
    }

    internal bool TryRedo(ApplyReport report)
    {
        return _history.Redo(report);
    }

    /// <summary>
    /// Moves the Additions history cursor to <paramref name="index"/> as one operation that
    /// reports through one <paramref name="report"/>. A failing step stops the jump at the
    /// last successful step, leaves the recorded steps intact, and reports the failure.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <paramref name="index"/> is outside the recorded steps.
    /// </exception>
    internal bool TryJumpTo(int index, ApplyReport report)
    {
        return _history.TryJumpTo(index, report);
    }

    internal bool TryReset(ApplyReport report)
    {
        if (!RestoreSnapshot(_initialSnapshot, report))
        {
            return false;
        }

        _history.Clear();
        report.Info(
            ReportCodes.SessionReset,
            _session.Room.ExportFileKey,
            "Session reset to the imported snapshot; Original Save and source export were not written.");
        return true;
    }

    private PlacementManagerSnapshot CaptureSnapshot()
    {
        Dictionary<string, PlacementRecord> projections = new(StringComparer.OrdinalIgnoreCase);
        foreach (string id in _projections.Keys)
        {
            if (_session.TryGetPlacement(id, out PlacementRecord placement))
            {
                projections[id] = placement;
            }
        }

        return new PlacementManagerSnapshot(
            _session.Placements,
            Clipboard,
            Selected?.Id,
            _session.State,
            projections);
    }

    private void RecordSnapshotCommand(
        string name,
        PlacementManagerSnapshot before,
        PlacementManagerSnapshot after)
    {
        _history.Record(new SnapshotEditCommand(this, name, before, after));
    }

    private bool RestoreSnapshot(PlacementManagerSnapshot snapshot, ApplyReport report)
    {
        List<KeyValuePair<IRuntimePlacementHandle, PlacementRecord>> applied = [];
        Dictionary<string, IRuntimePlacementHandle> created = new(StringComparer.OrdinalIgnoreCase);
        List<KeyValuePair<string, PlacementRecord>> destroyed = [];
        HashSet<string> targetIds = new(StringComparer.OrdinalIgnoreCase);
        foreach (KeyValuePair<string, PlacementRecord> target in snapshot.Projections)
        {
            if (_factory is IRuntimePlacementConditionFilter conditionFilter
                && !conditionFilter.ShouldProject(target.Value, out string conditionReason))
            {
                report.WarningFallbackKey(
                    ReportCodes.ConditionUnmet,
                    target.Key,
                    "Placement condition is not active in the current runtime.",
                    true,
                    LocalizationKeys.ReportMessageConditionNotActiveRuntime,
                    conditionReason);
                continue;
            }

            targetIds.Add(target.Key);
        }

        foreach (KeyValuePair<string, PlacementRecord> target in snapshot.Projections)
        {
            if (!targetIds.Contains(target.Key))
            {
                continue;
            }

            if (_projections.TryGetValue(target.Key, out IRuntimePlacementHandle handle)
                && handle != null
                && !handle.IsOriginal
                && handle.IsAlive)
            {
                if (!_session.TryGetPlacement(target.Key, out PlacementRecord previous))
                {
                    report.ErrorKey(ReportCodes.HistoryRestoreFailed, target.Key, "Projection has no session Placement.", LocalizationKeys.ReportMessageProjectionNoSessionPlacement);
                    Rollback(applied, created, destroyed, report);
                    return false;
                }

                if (!handle.TryApply(target.Value, out string error))
                {
                    report.ErrorFallbackKey(
                        ReportCodes.HistoryRestoreFailed,
                        target.Key,
                        "Runtime projection rejected history restore.",
                        LocalizationKeys.ReportMessageProjectionRejectedHistoryRestore,
                        error);
                    Rollback(applied, created, destroyed, report);
                    return false;
                }

                applied.Add(new KeyValuePair<IRuntimePlacementHandle, PlacementRecord>(handle, previous));
                continue;
            }

            try
            {
                handle = _factory.Create(target.Value);
            }
            catch (Exception exception)
            {
                report.Error(ReportCodes.HistoryRestoreFailed, target.Key, exception.Message);
                Rollback(applied, created, destroyed, report);
                return false;
            }

            if (handle == null
                || handle.IsOriginal
                || !handle.IsAlive
                || !string.Equals(handle.PlacementId, target.Key, StringComparison.OrdinalIgnoreCase))
            {
                if (handle != null && !handle.IsOriginal && handle.IsAlive)
                {
                    if (!handle.TryDestroy(out string cleanupError))
                    {
                        report.ErrorFallbackKey(
                            ReportCodes.HistoryRollbackFailed,
                            target.Key,
                            "Invalid runtime projection could not be removed.",
                            LocalizationKeys.ReportMessageInvalidProjectionNotRemoved,
                            cleanupError);
                    }
                }

                report.ErrorKey(ReportCodes.HistoryRestoreFailed, target.Key, "Runtime factory returned an invalid projection.", LocalizationKeys.ReportMessageFactoryInvalidProjection);
                Rollback(applied, created, destroyed, report);
                return false;
            }

            created.Add(target.Key, handle);
        }

        foreach (string id in new List<string>(_projections.Keys))
        {
            if (targetIds.Contains(id))
            {
                continue;
            }

            IRuntimePlacementHandle handle = _projections[id];
            if (handle == null || !handle.IsAlive || handle.IsOriginal)
            {
                continue;
            }

            if (!_session.TryGetPlacement(id, out PlacementRecord previous))
            {
                report.ErrorKey(ReportCodes.HistoryRestoreFailed, id, "Projection has no session Placement.", LocalizationKeys.ReportMessageProjectionNoSessionPlacement);
                Rollback(applied, created, destroyed, report);
                return false;
            }

            string error;
            bool destroySucceeded;
            try
            {
                destroySucceeded = handle.TryDestroy(out error);
            }
            catch (Exception exception)
            {
                error = exception.Message;
                destroySucceeded = false;
            }

            if (!destroySucceeded)
            {
                report.ErrorFallbackKey(
                    ReportCodes.HistoryRestoreFailed,
                    id,
                    "Runtime projection rejected removal.",
                    LocalizationKeys.ReportMessageProjectionRejectedRemoval,
                    error);
                if (!handle.IsAlive)
                {
                    destroyed.Add(new KeyValuePair<string, PlacementRecord>(id, previous));
                }
                Rollback(applied, created, destroyed, report);
                return false;
            }

            destroyed.Add(new KeyValuePair<string, PlacementRecord>(id, previous));
        }

        _session.RestorePlacements(snapshot.Placements, snapshot.State, report);
        foreach (string id in new List<string>(_projections.Keys))
        {
            if (!targetIds.Contains(id))
            {
                _projections.Remove(id);
            }
        }
        foreach (KeyValuePair<string, IRuntimePlacementHandle> createdProjection in created)
            _projections[createdProjection.Key] = createdProjection.Value;

        Clipboard = snapshot.Clipboard;
        _candidates.RemoveAll(candidate =>
            !snapshot.Projections.ContainsKey(candidate.Id));
        Selected = null;
        if (snapshot.SelectedId != null)
        {
            if (_session.TryGetPlacement(snapshot.SelectedId, out PlacementRecord selected))
            {
                Selected = selected;
            }
        }
        report.Applied();
        return true;
    }

    private void Rollback(
        IEnumerable<KeyValuePair<IRuntimePlacementHandle, PlacementRecord>> applied,
        IEnumerable<KeyValuePair<string, IRuntimePlacementHandle>> created,
        IEnumerable<KeyValuePair<string, PlacementRecord>> destroyed,
        ApplyReport report)
    {
        foreach (KeyValuePair<IRuntimePlacementHandle, PlacementRecord> change in applied)
        {
            try
            {
                if (!change.Key.TryApply(change.Value, out string error))
                {
                    report.ErrorFallbackKey(
                        ReportCodes.HistoryRollbackFailed,
                        change.Value.Id,
                        "Runtime projection could not be restored.",
                        LocalizationKeys.ReportMessageProjectionNotRestored,
                        error);
                }
            }
            catch (Exception exception)
            {
                report.Error(ReportCodes.HistoryRollbackFailed, change.Value.Id, exception.Message);
            }
        }

        foreach (KeyValuePair<string, IRuntimePlacementHandle> projection in created)
        {
            try
            {
                if (!projection.Value.TryDestroy(out string error))
                {
                    report.ErrorFallbackKey(
                        ReportCodes.HistoryRollbackFailed,
                        projection.Key,
                        "Created runtime projection could not be removed.",
                        LocalizationKeys.ReportMessageCreatedProjectionNotRemoved,
                        error);
                }
            }
            catch (Exception exception)
            {
                report.Error(ReportCodes.HistoryRollbackFailed, projection.Key, exception.Message);
            }
        }

        foreach (KeyValuePair<string, PlacementRecord> projection in destroyed)
        {
            IRuntimePlacementHandle handle;
            try
            {
                handle = _factory.Create(projection.Value);
            }
            catch (Exception exception)
            {
                _projections.Remove(projection.Key);
                report.Error(ReportCodes.HistoryRollbackFailed, projection.Key, exception.Message);
                continue;
            }

            if (handle == null
                || handle.IsOriginal
                || !handle.IsAlive
                || !string.Equals(handle.PlacementId, projection.Key, StringComparison.OrdinalIgnoreCase))
            {
                if (handle != null && !handle.IsOriginal && handle.IsAlive)
                {
                    try
                    {
                        if (!handle.TryDestroy(out string cleanupError))
                        {
                            report.ErrorFallbackKey(
                                ReportCodes.HistoryRollbackFailed,
                                projection.Key,
                                "Invalid restored projection could not be removed.",
                                LocalizationKeys.ReportMessageInvalidRestoredProjectionNotRemoved,
                                cleanupError);
                        }
                    }
                    catch (Exception exception)
                    {
                        report.Error(ReportCodes.HistoryRollbackFailed, projection.Key, exception.Message);
                    }
                }

                _projections.Remove(projection.Key);
                report.ErrorKey(
                    ReportCodes.HistoryRollbackFailed,
                    projection.Key,
                    "Previously destroyed runtime projection could not be restored.",
                    LocalizationKeys.ReportMessagePreviouslyDestroyedProjectionUnrestorable);
                continue;
            }

            _projections[projection.Key] = handle;
        }
    }

    private bool TryCommitAndApplyPlacement(
        PlacementManagerSnapshot before,
        PlacementRecord current,
        PlacementRecord changed,
        string location,
        IRuntimePlacementHandle handle,
        string rejectionMessage,
        string rejectionMessageKey,
        string exceptionMessagePrefix,
        string exceptionMessageKey,
        ApplyReport report)
    {
        if (!_session.TryReplacePlacement(changed, report))
            return false;

        bool applied;
        string error;
        try
        {
            applied = handle.TryApply(changed, out error);
        }
        catch (Exception exception)
        {
            RestoreFailedPlacementMutation(before, current, handle, report);
            report.ErrorKey(
                ReportCodes.RuntimeApplyFailed,
                location,
                exceptionMessagePrefix + exception.GetType().Name + ": " + exception.Message,
                exceptionMessageKey,
                exception.GetType().Name,
                exception.Message);
            return false;
        }

        if (!applied)
        {
            RestoreFailedPlacementMutation(before, current, handle, report);
            report.ErrorFallbackKey(
                ReportCodes.RuntimeApplyFailed,
                location,
                rejectionMessage,
                rejectionMessageKey,
                error);
            return false;
        }

        return true;
    }

    private void RestoreFailedPlacementMutation(
        PlacementManagerSnapshot before,
        PlacementRecord current,
        IRuntimePlacementHandle handle,
        ApplyReport report)
    {
        _session.RestorePlacements(before.Placements, before.State, report);
        _session.SetState(before.State, report);
        Selected = null;
        if (before.SelectedId != null
            && _session.TryGetPlacement(before.SelectedId, out PlacementRecord selected))
        {
            Selected = selected;
        }

        RestoreRuntime(handle, current, report);
    }

    private static void RestoreRuntime(
        IRuntimePlacementHandle handle,
        PlacementRecord placement,
        ApplyReport report)
    {
        try
        {
            if (handle.TryApply(placement, out string error))
            {
                return;
            }

            report.ErrorFallbackKey(
                ReportCodes.RuntimeRollbackFailed,
                placement.Id,
                "Runtime projection could not be restored.",
                LocalizationKeys.ReportMessageProjectionNotRestored,
                error);
        }
        catch (Exception exception)
        {
            report.ErrorKey(
                ReportCodes.RuntimeRollbackFailed,
                placement.Id,
                "Runtime rollback threw " + exception.GetType().Name + ": " + exception.Message,
                LocalizationKeys.ReportMessageRuntimeRollbackThrew,
                exception.GetType().Name,
                exception.Message);
        }
    }

    private static List<string> NormalizeRawProperties(string rawText)
    {
        List<string> properties = [];
        string[] lines = (rawText ?? string.Empty).Split(
            ["\r\n", "\n", "\r"],
            StringSplitOptions.None);
        foreach (string line in lines)
        {
            string property = line.Trim();
            if (property.Length > 0)
            {
                properties.Add(property);
            }
        }

        return properties;
    }

    private static bool ValidateCommittedProperties(
        PlacementRecord placement,
        ApplyReport report)
    {
        bool valid = true;
        for (int index = 0; index < placement.Properties.Count; index++)
        {
            string property = placement.Properties[index];
            if (property == null || property.IndexOfAny(['\r', '\n']) < 0)
            {
                continue;
            }

            report.ErrorKey(
                ReportCodes.PropertyInvalid,
                "additions[" + placement.Id + "].properties[" + index + "]",
                "Committed property contains an embedded CR or LF and cannot be replaced as raw text.",
                LocalizationKeys.ReportMessageCommittedPropertyEmbeddedCrLfRaw);
            valid = false;
        }

        return valid;
    }

    private static bool PropertiesEqual(
        IList<string> left,
        IList<string> right)
    {
        if (left.Count != right.Count)
        {
            return false;
        }

        for (int index = 0; index < left.Count; index++)
        {
            if (!string.Equals(left[index], right[index], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private sealed class PlacementManagerSnapshot
    {
        internal PlacementManagerSnapshot(
            IEnumerable<PlacementRecord> placements,
            PlacementRecord clipboard,
            string selectedId,
            LevelEditSessionState state,
            IDictionary<string, PlacementRecord> projections)
        {
            Placements = [.. placements ?? []];
            Clipboard = clipboard;
            SelectedId = selectedId;
            State = state;
            Projections = new Dictionary<string, PlacementRecord>(
                projections ?? new Dictionary<string, PlacementRecord>(),
                StringComparer.OrdinalIgnoreCase);
        }

        internal IList<PlacementRecord> Placements { get; }
        internal PlacementRecord Clipboard { get; }
        internal string SelectedId { get; }
        internal LevelEditSessionState State { get; }
        internal IDictionary<string, PlacementRecord> Projections { get; }
    }

    private sealed class SnapshotEditCommand : IReversibleEditCommand
    {
        private readonly RuntimePlacementManager _owner;
        private readonly PlacementManagerSnapshot _before;
        private readonly PlacementManagerSnapshot _after;

        internal SnapshotEditCommand(
            RuntimePlacementManager owner,
            string name,
            PlacementManagerSnapshot before,
            PlacementManagerSnapshot after)
        {
            _owner = owner;
            Name = name;
            _before = before;
            _after = after;
        }

        public string Name { get; }

        public bool Undo(ApplyReport report)
        {
            return _owner.RestoreSnapshot(_before, report);
        }

        public bool Redo(ApplyReport report)
        {
            return _owner.RestoreSnapshot(_after, report);
        }
    }

    private IEnumerable<string> AllIds()
    {
        foreach (string id in _session.IssuedIds())
            yield return id;
        foreach (PlacementRecord placement in _session.Placements)
            yield return placement.Id;
        foreach (string id in _projections.Keys)
            yield return id;
        foreach (FrameworkObjectData modification in _session.Modifications)
        {
            if (modification != null && !string.IsNullOrEmpty(modification.Id))
                yield return modification.Id;
        }
        foreach (FrameworkObjectData addition in _session.ImportedDocument.Additions)
            yield return addition.Id;
    }

    private static int CompareCandidates(PlacementCandidate left, PlacementCandidate right)
    {
        int type = StringComparer.Ordinal.Compare(left.Type, right.Type);
        return type != 0
            ? type
            : StringComparer.Ordinal.Compare(left.Id, right.Id);
    }
}