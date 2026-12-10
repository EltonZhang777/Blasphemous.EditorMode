using Blasphemous.EditorMode.Content;
using Blasphemous.EditorMode.Diagnostics;
using Blasphemous.EditorMode.Framework;
using Blasphemous.EditorMode.Lifecycle;
using Blasphemous.EditorMode.Localization;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;

namespace Blasphemous.EditorMode.Editing;

/// <summary>Observable state of a current Room Overlay editing session.</summary>
internal enum LevelEditSessionState
{
    Clean,
    Partial,
    Dirty,
    Failed
}

/// <summary>Result of importing a room-scoped Level Export.</summary>
internal sealed class LevelEditSessionImportResult
{
    internal LevelEditSessionImportResult(
        LevelEditSession session,
        LevelEditSessionState state,
        ApplyReport report,
        string sourceText)
    {
        Session = session;
        State = state;
        Report = report;
        SourceText = sourceText;
    }

    internal LevelEditSession Session { get; }
    internal LevelEditSessionState State { get; }
    internal ApplyReport Report { get; }
    internal string SourceText { get; }
    internal bool Succeeded { get { return Session != null && State != LevelEditSessionState.Failed; } }
    internal string StatusMessage { get { return Report.ToSummary("Level import"); } }
}

/// <summary>Result of exporting the current Room Overlay.</summary>
internal sealed class LevelEditSessionExportResult
{
    internal LevelEditSessionExportResult(
        FrameworkExportResult frameworkResult,
        ApplyReport report,
        FrameworkLevelEdit document)
    {
        FrameworkResult = frameworkResult;
        Report = report;
        Document = document;
    }

    internal FrameworkExportResult FrameworkResult { get; }
    internal ApplyReport Report { get; }
    internal FrameworkLevelEdit Document { get; }
    internal LevelFrameworkReloadResult FrameworkReload { get; private set; }
    internal bool Succeeded { get { return FrameworkResult != null && FrameworkResult.Succeeded; } }
    internal string StatusMessage { get { return Report.ToSummary("Level export"); } }

    internal void AttachFrameworkReload(LevelFrameworkReloadResult result)
    {
        FrameworkReload = result;
    }
}

/// <summary>Domain seam for importing and editing one current Room Overlay.</summary>
internal sealed class LevelEditSession
{
    private readonly List<PlacementRecord> _placements;
    private readonly List<FrameworkObjectData> _modifications;
    private readonly List<FrameworkObjectData> _deletions;
    private readonly HashSet<string> _issuedOriginalObjectIds;
    private readonly Dictionary<OriginalObjectIdentity, FrameworkObjectData> _resolvedImportedEdits = [];
    private readonly HashSet<OriginalObjectIdentity> _removedImportedEdits = [];
    private readonly HashSet<FrameworkObjectData> _preservedAdditions;

    private LevelEditSession(
        RoomIdentity room,
        FrameworkLevelEdit importedDocument,
        string sourceText,
        IEnumerable<PlacementRecord> placements,
        IEnumerable<FrameworkObjectData> modifications,
        IEnumerable<FrameworkObjectData> deletions,
        IEnumerable<FrameworkObjectData> preservedAdditions,
        LevelEditSessionState state,
        ApplyReport report)
    {
        Room = room;
        ImportedDocument = importedDocument;
        OriginalSourceText = sourceText;
        _placements = [.. placements ?? []];
        _preservedAdditions = new HashSet<FrameworkObjectData>(
            preservedAdditions ?? []);
        State = state;
        ImportedState = state;
        LastReport = report;
        _modifications = [.. modifications ?? []];
        _deletions = [.. deletions ?? []];
        _issuedOriginalObjectIds = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase);
        foreach (FrameworkObjectData addition in importedDocument.Additions)
            _issuedOriginalObjectIds.Add(addition.Id);
        foreach (FrameworkObjectData modification in _modifications)
            _issuedOriginalObjectIds.Add(modification.Id);
    }

    internal RoomIdentity Room { get; }
    internal FrameworkLevelEdit ImportedDocument { get; }
    internal string OriginalSourceText { get; }
    internal LevelEditSessionState State { get; private set; }
    internal LevelEditSessionState ImportedState { get; private set; }
    internal ApplyReport LastReport { get; private set; }

    internal ReadOnlyCollection<PlacementRecord> Placements
    {
        get { return new ReadOnlyCollection<PlacementRecord>(_placements); }
    }

    internal ReadOnlyCollection<FrameworkObjectData> Modifications
    {
        get { return new ReadOnlyCollection<FrameworkObjectData>(_modifications); }
    }

    internal ReadOnlyCollection<FrameworkObjectData> Deletions
    {
        get { return new ReadOnlyCollection<FrameworkObjectData>(_deletions); }
    }

    internal ReadOnlyCollection<OriginalObjectIdentity> RemovedImportedEdits
    {
        get { return new ReadOnlyCollection<OriginalObjectIdentity>([.. _removedImportedEdits]); }
    }

    internal static LevelEditSessionImportResult Import(
        RoomIdentity room,
        FrameworkFileResult file,
        IEnumerable<CreatorMetadata> supportedCreators,
        Func<string, string> sourceFailure = null)
    {
        ApplyReport report = new();
        if (room == null)
        {
            report.ErrorKey(ReportCodes.RoomRequired, "$", "Current Room Identity is required.", LocalizationKeys.ReportMessageRoomIdentityRequired);
            return Failed(report, null);
        }

        if (file == null)
        {
            report.ErrorKey(ReportCodes.FileRequired, "$", "A Level Export file is required.", LocalizationKeys.ReportMessageLevelExportFileRequired);
            return Failed(report, null);
        }

        if (!string.Equals(
            Path.GetFileNameWithoutExtension(file.Path),
            room.ExportFileKey,
            StringComparison.OrdinalIgnoreCase))
        {
            report.ErrorKey(
                ReportCodes.RoomScope,
                file.Path,
                "Level Export does not match the current Room Identity.",
                LocalizationKeys.ReportMessageLevelExportRoomMismatch);
            return Failed(report, file.OriginalText);
        }

        if (file.Document == null || HasFatalFrameworkDiagnostic(file.Diagnostics))
        {
            MergePreservedAdditionAwareDiagnostics(
                report,
                file.Diagnostics,
                file.Document?.Additions);
            report.ErrorKey(
                ReportCodes.ImportInvalid,
                file.Path,
                "Level Export cannot be imported; the source remains unchanged.",
                LocalizationKeys.ReportMessageLevelExportNotImportable);
            return Failed(report, file.OriginalText);
        }

        Dictionary<string, CreatorMetadata> creators = new(StringComparer.Ordinal);
        foreach (CreatorMetadata creator in supportedCreators ?? [])
        {
            if (creator != null && !creators.ContainsKey(creator.Type))
            {
                creators.Add(creator.Type, creator);
            }
        }

        List<PlacementRecord> placements = [];
        List<FrameworkObjectData> importedAdditions = [];
        HashSet<string> sourceIds = new(StringComparer.OrdinalIgnoreCase);
        HashSet<FrameworkObjectData> preservedAdditions = new();
        foreach (FrameworkObjectData data in file.Document.Additions)
        {
            if (data.PreserveOriginalAddition)
            {
                string location = "additions[" + (string.IsNullOrEmpty(data.Id) ? "unknown" : data.Id) + "]";
                sourceIds.Add(data.Id);
                importedAdditions.Add(data);
                ReportPreservedAddition(report, location);
                preservedAdditions.Add(data);
                continue;
            }

            if (!creators.TryGetValue(data.Type, out CreatorMetadata creator))
            {
                string location = "additions[" + data.Id + "]";
                FrameworkObjectData preserved = data.WithPreservedOriginalAddition();
                sourceIds.Add(data.Id);
                importedAdditions.Add(preserved);
                preservedAdditions.Add(preserved);
                ReportPreservedAddition(report, location);
                continue;
            }

            string sourceFailureReason = sourceFailure?.Invoke(data.Type);
            if (!string.IsNullOrEmpty(sourceFailureReason))
            {
                string location = "additions[" + data.Id + "]";
                report.ErrorKey(
                    ReportCodes.CreatorSourceFailed,
                    location,
                    "Creator '" + data.Type + "' source is unavailable; the source addition was retained unchanged. "
                        + sourceFailureReason,
                    LocalizationKeys.ReportMessageCreatorSourceUnavailableRetained,
                    data.Type,
                    sourceFailureReason);
                FrameworkObjectData preserved = data.WithPreservedOriginalAddition();
                sourceIds.Add(data.Id);
                importedAdditions.Add(preserved);
                preservedAdditions.Add(preserved);
                continue;
            }

            if (!creator.HasLoader)
            {
                report.ErrorKey(
                    ReportCodes.CreatorLoaderMissing,
                    "additions[" + data.Id + "]",
                    "Creator '" + data.Type + "' has no loader; the source addition was retained unchanged.",
                    LocalizationKeys.ReportMessageCreatorLoaderMissingRetained,
                    data.Type);
                FrameworkObjectData preserved = data.WithPreservedOriginalAddition();
                importedAdditions.Add(preserved);
                preservedAdditions.Add(preserved);
                continue;
            }

            if (!PlacementValidation.Validate(PlacementRecord.FromFramework(data), creator, report))
            {
                string location = "additions[" + data.Id + "]";
                ReportPreservedAddition(report, location);
                FrameworkObjectData preserved = data.WithPreservedOriginalAddition();
                sourceIds.Add(data.Id);
                importedAdditions.Add(preserved);
                preservedAdditions.Add(preserved);
                continue;
            }

            if (!string.IsNullOrEmpty(data.Id)
                && !sourceIds.Add(data.Id))
            {
                string location = "additions[" + data.Id + "]";
                report.WarningKey(
                    ReportCodes.PlacementDuplicateId,
                    location,
                    "Placement id is duplicated in the session; the source addition was retained unchanged.",
                    true,
                    LocalizationKeys.ReportMessagePlacementIdDuplicatedRetained);
                ReportPreservedAddition(report, location);
                FrameworkObjectData preserved = data.WithPreservedOriginalAddition();
                importedAdditions.Add(preserved);
                preservedAdditions.Add(preserved);
                continue;
            }

            importedAdditions.Add(data);
            placements.Add(PlacementRecord.FromFramework(data));
            report.Applied();
        }
        MergePreservedAdditionAwareDiagnostics(
            report,
            file.Diagnostics,
            importedAdditions);
        ReportLegacyOriginalObjectModifications(
            report,
            file.Document.Modifications);

        FrameworkLevelEdit importedDocument = new(
            importedAdditions,
            file.Document.Modifications,
            file.Document.Deletions);
        LevelEditSessionState state = report.IsPartial
            ? LevelEditSessionState.Partial
            : LevelEditSessionState.Clean;
        LevelEditSession session = new(
            room,
            importedDocument,
            file.OriginalText,
            placements,
            file.Document.Modifications,
            file.Document.Deletions,
            preservedAdditions,
            state,
            report);
        return new LevelEditSessionImportResult(session, state, report, file.OriginalText);
    }

    private static void ReportLegacyOriginalObjectModifications(
        ApplyReport report,
        IList<FrameworkObjectData> modifications)
    {
        for (int index = 0; index < modifications.Count; index++)
        {
            FrameworkObjectData modification = modifications[index];
            if (modification == null
                || !OriginalObjectEditor.IsLegacyEmptyModificationType(modification.Type))
                continue;

            report.WarningKey(
                ReportCodes.OriginalObjectLegacyType,
                LevelFrameworkContract.ModificationsField + "[" + index + "]",
                "Legacy Original Object modification type '"
                    + OriginalObjectEditor.LegacyEmptyModificationType
                    + "' is preserved without conversion; new modifications use '"
                    + OriginalObjectEditor.EmptyModificationType
                    + "'.",
                LocalizationKeys.ReportMessageLegacyOriginalTypePreserved,
                OriginalObjectEditor.LegacyEmptyModificationType,
                OriginalObjectEditor.EmptyModificationType);
        }
    }

    private static void MergePreservedAdditionAwareDiagnostics(
        ApplyReport report,
        IEnumerable<FrameworkDiagnostic> diagnostics,
        IList<FrameworkObjectData> additions)
    {
        List<FrameworkDiagnostic> retained = [];
        List<FrameworkDiagnostic> other = [];
        foreach (FrameworkDiagnostic diagnostic in diagnostics ?? [])
        {
            if (IsRetainedAdditionDiagnostic(diagnostic, additions))
                retained.Add(diagnostic);
            else
                other.Add(diagnostic);
        }

        report.MergeRetainedAdditionDiagnostics(retained);
        report.MergeFrameworkDiagnostics(other);
    }

    private static bool IsRetainedAdditionDiagnostic(
        FrameworkDiagnostic diagnostic,
        IList<FrameworkObjectData> additions)
    {
        string prefix = LevelFrameworkContract.AdditionsField + "[";
        if (additions == null
            || !diagnostic.Location.StartsWith(prefix, StringComparison.Ordinal)
            || diagnostic.Message.IndexOf(
                "Duplicate object id",
                StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return false;
        }

        int close = diagnostic.Location.IndexOf(']', prefix.Length);
        if (close <= prefix.Length
            || !int.TryParse(
                diagnostic.Location.Substring(prefix.Length, close - prefix.Length),
                out int index)
            || index < 0
            || index >= additions.Count)
        {
            return false;
        }

        return additions[index] != null && additions[index].PreserveOriginalAddition;
    }

    private static void ReportPreservedAddition(ApplyReport report, string location)
    {
        report.Info(
            ReportCodes.AdditionUneditablePreserved,
            location,
            "The source addition cannot be represented by this editor profile and was retained unchanged.");
    }

    internal static ReadOnlyCollection<string> GetReferencedCreatorTypes(
        FrameworkFileResult file,
        IEnumerable<CreatorMetadata> supportedCreators)
    {
        List<string> types = [];
        if (file == null || file.Document == null)
            return new ReadOnlyCollection<string>(types);

        Dictionary<string, CreatorMetadata> supported = new(StringComparer.Ordinal);
        foreach (CreatorMetadata creator in supportedCreators ?? [])
        {
            if (creator != null && !supported.ContainsKey(creator.Type))
                supported.Add(creator.Type, creator);
        }

        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (FrameworkObjectData data in file.Document.Additions)
        {
            if (data == null || data.PreserveOriginalAddition)
                continue;
            if (string.IsNullOrEmpty(data.Type)
                || !supported.TryGetValue(data.Type, out CreatorMetadata creator)
                || !creator.HasLoader)
                continue;
            if (seen.Add(data.Type))
                types.Add(data.Type);
        }

        return new ReadOnlyCollection<string>(types);
    }

    internal bool TryGetPlacement(string id, out PlacementRecord placement)
    {
        placement = null;
        foreach (PlacementRecord candidate in _placements)
        {
            if (string.Equals(candidate.Id, id, StringComparison.OrdinalIgnoreCase))
            {
                placement = candidate;
                return true;
            }
        }

        return false;
    }

    internal bool TryAddPlacement(PlacementRecord placement, ApplyReport report)
    {
        if (placement == null)
        {
            report.ErrorKey(ReportCodes.PlacementRequired, "$", "Placement is required.", LocalizationKeys.ReportMessagePlacementRequired);
            return false;
        }
        if (placement.Ownership != PlacementOwnership.EditableOverlayPlacement)
        {
            report.ErrorKey(ReportCodes.OwnershipRejected, placement.Id, "Only Editable Overlay Placements can be edited.", LocalizationKeys.ReportMessageOnlyEditablePlacementsEditable);
            return false;
        }
        if (TryGetPlacement(placement.Id, out _)
            || IsIdIssued(placement.Id))
        {
            report.ErrorKey(ReportCodes.PlacementDuplicateId, placement.Id, "Placement id already exists.", LocalizationKeys.ReportMessagePlacementIdExists);
            return false;
        }

        _placements.Add(placement);
        MarkOriginalObjectModificationIdIssued(placement.Id);
        MarkDirty(report);
        return true;
    }

    internal bool TryReplacePlacement(PlacementRecord placement, ApplyReport report)
    {
        if (placement == null || placement.Ownership != PlacementOwnership.EditableOverlayPlacement)
        {
            report.ErrorKey(ReportCodes.OwnershipRejected, placement == null ? "$" : placement.Id, "Placement is not editable.", LocalizationKeys.ReportMessagePlacementNotEditable);
            return false;
        }

        for (int index = 0; index < _placements.Count; index++)
        {
            if (!string.Equals(_placements[index].Id, placement.Id, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            _placements[index] = placement;
            MarkDirty(report);
            return true;
        }

        report.ErrorKey(ReportCodes.PlacementNotFound, placement.Id, "Placement is not present in the session.", LocalizationKeys.ReportMessagePlacementNotInSession);
        return false;
    }

    internal bool TryRemovePlacement(string id, ApplyReport report, out PlacementRecord removed)
    {
        removed = null;
        for (int index = 0; index < _placements.Count; index++)
        {
            PlacementRecord placement = _placements[index];
            if (!string.Equals(placement.Id, id, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            if (placement.Ownership != PlacementOwnership.EditableOverlayPlacement)
            {
                report.ErrorKey(ReportCodes.OwnershipRejected, id, "Original objects cannot be removed.", LocalizationKeys.ReportMessageOriginalNotRemovable);
                return false;
            }

            removed = placement;
            _placements.RemoveAt(index);
            MarkDirty(report);
            return true;
        }

        report.ErrorKey(ReportCodes.PlacementNotFound, id, "Placement is not present in the session.", LocalizationKeys.ReportMessagePlacementNotInSession);
        return false;
    }

    internal string NextOriginalObjectModificationId()
    {
        return PlacementIdGenerator.Next(
            OriginalObjectEditor.EmptyModificationType,
            _issuedOriginalObjectIds);
    }

    internal void MarkOriginalObjectModificationIdIssued(string id)
    {
        if (!string.IsNullOrEmpty(id))
            _issuedOriginalObjectIds.Add(id);
    }

    internal bool IsIdIssued(string id)
    {
        return !string.IsNullOrEmpty(id)
            && _issuedOriginalObjectIds.Contains(id);
    }

    internal IEnumerable<string> IssuedIds()
    {
        foreach (string id in _issuedOriginalObjectIds)
            yield return id;
    }

    internal bool TryUpsertOriginalObjectModification(
        FrameworkObjectData modification,
        ApplyReport report)
    {
        if (report == null)
            throw new ArgumentNullException(nameof(report));
        if (!ValidateOriginalObjectModification(modification, report))
            return false;

        int modificationIndex = FindModificationIndex(modification.Scene, modification.Path);
        int deletionIndex = FindDeletionIndex(modification.Scene, modification.Path);
        int operationCount = CountMatchingOperations(modification.Scene, modification.Path);
        if (operationCount > 1)
        {
            report.ErrorKey(
                ReportCodes.OriginalObjectEditConflict,
                modification.Scene + ":" + modification.Path,
                "Multiple imported operations target this identity; resolve the conflict before editing.",
                LocalizationKeys.ReportMessageOriginalConflictResolveBeforeEdit);
            return false;
        }

        if (modificationIndex >= 0)
        {
            _modifications[modificationIndex] = modification;
        }
        else
        {
            if (deletionIndex >= 0)
                _deletions.RemoveAt(deletionIndex);
            _modifications.Add(modification);
        }

        MarkOriginalObjectModificationIdIssued(modification.Id);
        MarkDirty(report);
        return true;
    }

    internal bool TryUpsertOriginalObjectDeletion(
        OriginalObjectIdentity identity,
        ApplyReport report)
    {
        if (report == null)
            throw new ArgumentNullException(nameof(report));
        if (!ValidateOriginalObjectDeletion(identity, report))
            return false;

        int modificationIndex = FindModificationIndex(identity.Scene, identity.Path);
        int deletionIndex = FindDeletionIndex(identity.Scene, identity.Path);
        int operationCount = CountMatchingOperations(identity.Scene, identity.Path);
        if (operationCount > 1)
        {
            report.ErrorKey(
                ReportCodes.OriginalObjectEditConflict,
                identity.DisplayText,
                "Multiple imported operations target this identity; resolve the conflict before editing.",
                LocalizationKeys.ReportMessageOriginalConflictResolveBeforeEdit);
            return false;
        }

        FrameworkObjectData deletion = OriginalObjectEditor.CreateDeletion(identity);
        if (deletionIndex >= 0)
        {
            _deletions[deletionIndex] = deletion;
        }
        else
        {
            if (modificationIndex >= 0)
                _modifications.RemoveAt(modificationIndex);
            _deletions.Add(deletion);
        }

        MarkDirty(report);
        return true;
    }

    internal bool TryRestoreImportedOriginalObjectEdit(
        OriginalObjectIdentity identity,
        ApplyReport report)
    {
        if (report == null)
            throw new ArgumentNullException(nameof(report));
        if (identity == null)
        {
            report.ErrorKey(
                ReportCodes.OriginalObjectIdentityInvalid,
                "$",
                "Original Object identity is required.",
                LocalizationKeys.ReportMessageOriginalIdentityRequired);
            return false;
        }

        if (CountMatchingOperations(identity.Scene, identity.Path) > 1)
        {
            report.ErrorKey(
                ReportCodes.OriginalObjectEditConflict,
                identity.DisplayText,
                "Multiple operations target this identity and cannot be restored as one operation.",
                LocalizationKeys.ReportMessageOriginalConflictCannotRestore);
            return false;
        }

        FrameworkObjectData restored = null;
        if (_resolvedImportedEdits.TryGetValue(identity, out FrameworkObjectData resolved)
            && IsImportedReference(resolved))
        {
            restored = resolved;
        }
        else
        {
            _resolvedImportedEdits.Remove(identity);
            List<FrameworkObjectData> importedModifications =
                FindMatching(ImportedDocument.Modifications, identity);
            List<FrameworkObjectData> importedDeletions =
                FindMatching(ImportedDocument.Deletions, identity);
            if (importedModifications.Count + importedDeletions.Count > 1)
            {
                report.ErrorKey(
                    ReportCodes.OriginalObjectEditConflict,
                    identity.DisplayText,
                    "Multiple imported operations target this identity and cannot be restored as one operation.",
                    LocalizationKeys.ReportMessageOriginalConflictCannotRestoreImported);
                return false;
            }
            if (importedModifications.Count == 1)
                restored = importedModifications[0];
            else if (importedDeletions.Count == 1)
                restored = importedDeletions[0];
        }

        if (restored == null)
        {
            report.ErrorKey(
                ReportCodes.OriginalObjectEditNotFound,
                identity.DisplayText,
                "No imported Original Object operation remains for this identity.",
                LocalizationKeys.ReportMessageOriginalImportedRemainingMissing);
            return false;
        }

        RemoveMatching(_modifications, identity);
        RemoveMatching(_deletions, identity);
        _removedImportedEdits.Remove(identity);
        if (IsImportedModification(restored))
        {
            int index = ImportedModificationInsertionIndex(identity, restored);
            _modifications.Insert(Math.Min(index, _modifications.Count), restored);
        }
        else
        {
            int index = ImportedDeletionInsertionIndex(identity, restored);
            _deletions.Insert(Math.Min(index, _deletions.Count), restored);
        }

        SetState(ResolveRestoredState(State), report);
        return true;
    }

    internal bool TryRemoveOriginalObjectEdit(
        OriginalObjectIdentity identity,
        ApplyReport report)
    {
        if (report == null)
            throw new ArgumentNullException(nameof(report));
        if (!ValidateOriginalObjectDeletion(identity, report))
            return false;

        int operationCount = CountMatchingOperations(identity.Scene, identity.Path);
        if (operationCount == 0)
        {
            report.ErrorKey(
                ReportCodes.OriginalObjectEditNotFound,
                identity.DisplayText,
                "No Original Object operation targets this identity.",
                LocalizationKeys.ReportMessageOriginalOperationMissing);
            return false;
        }
        if (operationCount > 1)
        {
            report.ErrorKey(
                ReportCodes.OriginalObjectEditConflict,
                identity.DisplayText,
                "Multiple operations target this identity and must be resolved before removal.",
                LocalizationKeys.ReportMessageOriginalConflictResolveBeforeRemoval);
            return false;
        }

        bool removedImported = IsCurrentOperationImportedReference(
            identity.Scene,
            identity.Path);
        RemoveMatching(_modifications, identity);
        RemoveMatching(_deletions, identity);
        if (removedImported)
        {
            _removedImportedEdits.Add(identity);
            _resolvedImportedEdits.Remove(identity);
        }
        SetState(ResolveRestoredState(State), report);
        return true;
    }

    internal bool ShouldRestoreImportedOriginalObjectEdit(OriginalObjectIdentity identity)
    {
        return identity != null
            && !IsCurrentOperationImportedReference(identity.Scene, identity.Path)
            && HasRestorableImportedOriginalObjectOperation(identity);
    }

    private bool HasRestorableImportedOriginalObjectOperation(OriginalObjectIdentity identity)
    {
        return !_removedImportedEdits.Contains(identity)
            && IsImportedOriginalObjectOperation(identity.Scene, identity.Path);
    }

    internal bool TryResolveOriginalObjectConflict(
        FrameworkObjectData chosen,
        OriginalObjectOperationKind kind,
        ApplyReport report)
    {
        if (report == null)
            throw new ArgumentNullException(nameof(report));
        if (chosen == null)
        {
            report.ErrorKey(
                ReportCodes.OriginalObjectIdentityInvalid,
                "$",
                "The chosen Original Object operation is required.",
                LocalizationKeys.ReportMessageOriginalChosenOperationRequired);
            return false;
        }
        if (!OriginalObjectIdentity.TryCreate(
            chosen.Scene,
            chosen.Path,
            out OriginalObjectIdentity identity,
            out string identityError))
        {
            report.Error(
                ReportCodes.OriginalObjectIdentityInvalid,
                chosen.Scene + ":" + chosen.Path,
                identityError);
            return false;
        }
        if (kind == OriginalObjectOperationKind.Modification
            && !ValidateOriginalObjectModification(chosen, report))
            return false;
        if (kind == OriginalObjectOperationKind.Deletion
            && !ValidateOriginalObjectDeletion(identity, report))
            return false;

        bool present = false;
        List<FrameworkObjectData> retained = kind == OriginalObjectOperationKind.Modification
            ? _modifications
            : _deletions;
        foreach (FrameworkObjectData operation in retained)
        {
            if (ReferenceEquals(operation, chosen))
            {
                present = true;
                break;
            }
        }
        if (!present)
        {
            report.ErrorKey(
                ReportCodes.OriginalObjectEditNotFound,
                identity.DisplayText,
                "The chosen Original Object operation is not present in the session.",
                LocalizationKeys.ReportMessageOriginalChosenOperationMissing);
            return false;
        }

        int operationCount = CountMatchingOperations(identity.Scene, identity.Path);
        if (operationCount <= 1)
        {
            report.ErrorKey(
                ReportCodes.OriginalObjectEditConflict,
                identity.DisplayText,
                "No unresolved conflict exists for this Original Object identity.",
                LocalizationKeys.ReportMessageOriginalNoUnresolvedConflict);
            return false;
        }
        if (!IsImportedReference(chosen))
        {
            report.ErrorKey(
                ReportCodes.OriginalObjectEditNotFound,
                identity.DisplayText,
                "The chosen Original Object operation is not an imported conflict entry.",
                LocalizationKeys.ReportMessageOriginalNotImportedConflict);
            return false;
        }

        _resolvedImportedEdits[identity] = chosen;
        RemoveMatchingExcept(
            _modifications,
            identity,
            kind == OriginalObjectOperationKind.Modification ? chosen : null);
        RemoveMatchingExcept(
            _deletions,
            identity,
            kind == OriginalObjectOperationKind.Deletion ? chosen : null);
        MarkDirty(report);
        return true;
    }

    internal void RestoreOriginalObjectEdits(
        IEnumerable<FrameworkObjectData> modifications,
        IEnumerable<FrameworkObjectData> deletions,
        IEnumerable<OriginalObjectIdentity> removedImportedEdits,
        LevelEditSessionState state,
        ApplyReport report)
    {
        _modifications.Clear();
        _modifications.AddRange(modifications ?? []);
        _deletions.Clear();
        _deletions.AddRange(deletions ?? []);
        _removedImportedEdits.Clear();
        foreach (OriginalObjectIdentity identity in removedImportedEdits ?? [])
        {
            if (identity != null)
                _removedImportedEdits.Add(identity);
        }
        ReconcileResolvedImportedEdits();
        SetState(ResolveRestoredState(state), report);
    }

    internal void SetState(LevelEditSessionState state, ApplyReport report)
    {
        State = state;
        LastReport = report;
    }

    internal void SetImportedState(LevelEditSessionState state)
    {
        ImportedState = state;
    }

    internal void MarkDirty(ApplyReport report)
    {
        State = LevelEditSessionState.Dirty;
        LastReport = report;
    }

    internal void RestorePlacements(
        IEnumerable<PlacementRecord> placements,
        LevelEditSessionState state,
        ApplyReport report)
    {
        _placements.Clear();
        _placements.AddRange(placements ?? []);
        SetState(ResolveRestoredState(state), report);
    }

    internal FrameworkLevelEdit BuildExportDocument()
    {
        List<FrameworkObjectData> additions = [];
        Dictionary<string, PlacementRecord> currentById = new(StringComparer.OrdinalIgnoreCase);
        foreach (PlacementRecord placement in _placements)
        {
            if (placement.Ownership == PlacementOwnership.EditableOverlayPlacement)
            {
                currentById.Add(placement.Id, placement);
            }
        }

        HashSet<string> importedIds = new(StringComparer.OrdinalIgnoreCase);
        foreach (FrameworkObjectData sourceAddition in ImportedDocument.Additions)
        {
            importedIds.Add(sourceAddition.Id);
            if (sourceAddition.PreserveOriginalAddition
                || _preservedAdditions.Contains(sourceAddition))
            {
                additions.Add(sourceAddition.WithPreservedOriginalAddition());
                continue;
            }

            if (currentById.TryGetValue(sourceAddition.Id, out PlacementRecord placement))
            {
                additions.Add(placement.ToFrameworkData());
            }
        }

        foreach (PlacementRecord placement in _placements)
        {
            if (placement.Ownership == PlacementOwnership.EditableOverlayPlacement
                && !importedIds.Contains(placement.Id))
            {
                additions.Add(placement.ToFrameworkData());
            }
        }

        return new FrameworkLevelEdit(
            additions,
            _modifications,
            _deletions);
    }

    internal LevelEditSessionExportResult Export(string path)
    {
        ApplyReport report = new();
        if (State == LevelEditSessionState.Failed)
        {
            report.ErrorKey(ReportCodes.ExportSessionFailed, path, "A failed session cannot be exported.", LocalizationKeys.ReportMessageFailedSessionCannotExport);
            return new LevelEditSessionExportResult(null, report, null);
        }

        FrameworkLevelEdit document = BuildExportDocument();
        FrameworkExportResult frameworkResult = LevelFrameworkAdapter.ExportFile(
            path,
            Room.ExportFileKey,
            document);
        MergePreservedAdditionAwareDiagnostics(
            report,
            frameworkResult.Diagnostics,
            document.Additions);
        if (!frameworkResult.Succeeded)
        {
            report.ErrorKey(
                ReportCodes.ExportFailed,
                path,
                "Export failed; the previous valid file remains available.",
                LocalizationKeys.ReportMessageExportFailedPreviousKept);
            LastReport = report;
            return new LevelEditSessionExportResult(frameworkResult, report, document);
        }

        foreach (FrameworkObjectData addition in ImportedDocument.Additions)
        {
            if (addition.PreserveOriginalAddition
                || _preservedAdditions.Contains(addition))
            {
                report.Info(
                    ReportCodes.UneditableAdditionPreserved,
                    addition.Id,
                    "A Preserved Addition was retained unchanged.");
            }
        }

        State = report.IsPartial ? LevelEditSessionState.Partial : LevelEditSessionState.Clean;
        LastReport = report;
        report.Applied();
        report.Info(ReportCodes.ExportSucceeded, path, "Framework-compatible Level Export written; Original Save was not changed.");
        return new LevelEditSessionExportResult(frameworkResult, report, document);
    }

    private static bool HasFatalFrameworkDiagnostic(IEnumerable<FrameworkDiagnostic> diagnostics)
    {
        foreach (FrameworkDiagnostic diagnostic in diagnostics ?? [])
        {
            if (diagnostic.Severity != FrameworkDiagnosticSeverity.Error)
            {
                continue;
            }
            if (diagnostic.Location == "$"
                || diagnostic.Location == LevelFrameworkContract.AdditionsField
                || diagnostic.Location == LevelFrameworkContract.ModificationsField
                || diagnostic.Location == LevelFrameworkContract.DeletionsField
                || diagnostic.Location.StartsWith(LevelFrameworkContract.ModificationsField + "[", StringComparison.Ordinal)
                || diagnostic.Location.StartsWith(LevelFrameworkContract.DeletionsField + "[", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private int CountMatchingOperations(string scene, string path)
    {
        int count = 0;
        foreach (FrameworkObjectData modification in _modifications)
        {
            if (SameIdentity(modification, scene, path))
                count++;
        }
        foreach (FrameworkObjectData deletion in _deletions)
        {
            if (SameIdentity(deletion, scene, path))
                count++;
        }

        return count;
    }

    private int FindModificationIndex(string scene, string path)
    {
        for (int index = 0; index < _modifications.Count; index++)
        {
            if (SameIdentity(_modifications[index], scene, path))
                return index;
        }

        return -1;
    }

    private int FindDeletionIndex(string scene, string path)
    {
        for (int index = 0; index < _deletions.Count; index++)
        {
            if (SameIdentity(_deletions[index], scene, path))
                return index;
        }

        return -1;
    }

    private int ImportedModificationInsertionIndex(
        OriginalObjectIdentity identity,
        FrameworkObjectData operation)
    {
        int index = 0;
        int precedingMatches = 0;
        foreach (FrameworkObjectData candidate in ImportedDocument.Modifications)
        {
            if (ReferenceEquals(candidate, operation))
                return index - precedingMatches;
            if (SameIdentity(candidate, identity.Scene, identity.Path))
                precedingMatches++;
            index++;
        }

        return index - precedingMatches;
    }

    private int ImportedDeletionInsertionIndex(
        OriginalObjectIdentity identity,
        FrameworkObjectData operation)
    {
        int index = 0;
        int precedingMatches = 0;
        foreach (FrameworkObjectData candidate in ImportedDocument.Deletions)
        {
            if (ReferenceEquals(candidate, operation))
                return index - precedingMatches;
            if (SameIdentity(candidate, identity.Scene, identity.Path))
                precedingMatches++;
            index++;
        }

        return index - precedingMatches;
    }

    private static List<FrameworkObjectData> FindMatching(
        IEnumerable<FrameworkObjectData> operations,
        OriginalObjectIdentity identity)
    {
        List<FrameworkObjectData> matching = [];
        foreach (FrameworkObjectData operation in operations ?? [])
        {
            if (SameIdentity(operation, identity.Scene, identity.Path))
                matching.Add(operation);
        }

        return matching;
    }

    private bool IsImportedOriginalObjectOperation(string scene, string path)
    {
        foreach (FrameworkObjectData operation in ImportedDocument.Modifications)
        {
            if (SameIdentity(operation, scene, path))
                return true;
        }
        foreach (FrameworkObjectData operation in ImportedDocument.Deletions)
        {
            if (SameIdentity(operation, scene, path))
                return true;
        }

        return false;
    }

    private bool IsCurrentOperationImportedReference(string scene, string path)
    {
        foreach (FrameworkObjectData operation in _modifications)
        {
            if (SameIdentity(operation, scene, path))
                return IsImportedModification(operation);
        }
        foreach (FrameworkObjectData operation in _deletions)
        {
            if (SameIdentity(operation, scene, path))
                return IsImportedDeletion(operation);
        }

        return false;
    }

    private bool IsImportedReference(FrameworkObjectData operation)
    {
        return IsImportedModification(operation) || IsImportedDeletion(operation);
    }

    private bool IsImportedModification(FrameworkObjectData operation)
    {
        foreach (FrameworkObjectData imported in ImportedDocument.Modifications)
        {
            if (ReferenceEquals(imported, operation))
                return true;
        }

        return false;
    }

    private bool IsImportedDeletion(FrameworkObjectData operation)
    {
        foreach (FrameworkObjectData imported in ImportedDocument.Deletions)
        {
            if (ReferenceEquals(imported, operation))
                return true;
        }

        return false;
    }

    private void ReconcileResolvedImportedEdits()
    {
        List<OriginalObjectIdentity> identities = [.. _resolvedImportedEdits.Keys];
        AddImportedOperationIdentities(ImportedDocument.Modifications, identities);
        AddImportedOperationIdentities(ImportedDocument.Deletions, identities);
        Dictionary<OriginalObjectIdentity, FrameworkObjectData> next = [];
        foreach (OriginalObjectIdentity identity in identities)
        {
            List<FrameworkObjectData> importedModifications =
                FindMatching(ImportedDocument.Modifications, identity);
            List<FrameworkObjectData> importedDeletions =
                FindMatching(ImportedDocument.Deletions, identity);
            if (importedModifications.Count + importedDeletions.Count <= 1)
                continue;
            if (CountMatchingOperations(identity.Scene, identity.Path) != 1)
                continue;

            FrameworkObjectData current = FindSingleOperation(identity.Scene, identity.Path);
            if (current == null)
                continue;
            if (IsImportedReference(current))
            {
                next[identity] = current;
            }
            else if (_resolvedImportedEdits.TryGetValue(identity, out FrameworkObjectData resolved))
            {
                next[identity] = resolved;
            }
        }

        _resolvedImportedEdits.Clear();
        foreach (KeyValuePair<OriginalObjectIdentity, FrameworkObjectData> entry in next)
            _resolvedImportedEdits[entry.Key] = entry.Value;
    }

    private static void AddImportedOperationIdentities(
        IEnumerable<FrameworkObjectData> operations,
        List<OriginalObjectIdentity> identities)
    {
        foreach (FrameworkObjectData operation in operations ?? [])
        {
            if (operation != null
                && OriginalObjectIdentity.TryCreate(
                    operation.Scene,
                    operation.Path,
                    out OriginalObjectIdentity identity,
                    out _)
                && !identities.Contains(identity))
                identities.Add(identity);
        }
    }

    private FrameworkObjectData FindSingleOperation(string scene, string path)
    {
        foreach (FrameworkObjectData operation in _modifications)
        {
            if (SameIdentity(operation, scene, path))
                return operation;
        }
        foreach (FrameworkObjectData operation in _deletions)
        {
            if (SameIdentity(operation, scene, path))
                return operation;
        }

        return null;
    }

    private static void RemoveMatching(
        List<FrameworkObjectData> operations,
        OriginalObjectIdentity identity)
    {
        for (int index = operations.Count - 1; index >= 0; index--)
        {
            if (SameIdentity(operations[index], identity.Scene, identity.Path))
                operations.RemoveAt(index);
        }
    }

    private static void RemoveMatchingExcept(
        List<FrameworkObjectData> operations,
        OriginalObjectIdentity identity,
        FrameworkObjectData retained)
    {
        for (int index = operations.Count - 1; index >= 0; index--)
        {
            FrameworkObjectData operation = operations[index];
            if (!ReferenceEquals(operation, retained)
                && SameIdentity(operation, identity.Scene, identity.Path))
                operations.RemoveAt(index);
        }
    }

    private LevelEditSessionState ResolveRestoredState(LevelEditSessionState requested)
    {
        if (HasPendingChanges())
            return LevelEditSessionState.Dirty;
        return requested == LevelEditSessionState.Failed
            ? requested
            : ImportedState;
    }

    private bool HasPendingChanges()
    {
        return HasPendingOriginalObjectChanges()
            || HasPendingPlacementChanges();
    }

    private bool HasPendingOriginalObjectChanges()
    {
        return !OperationsMatch(_modifications, ImportedDocument.Modifications)
            || !OperationsMatch(_deletions, ImportedDocument.Deletions);
    }

    private bool HasPendingPlacementChanges()
    {
        HashSet<string> importedIds = new(StringComparer.OrdinalIgnoreCase);
        int importedCount = 0;
        foreach (FrameworkObjectData addition in ImportedDocument.Additions)
        {
            if (addition == null
                || addition.PreserveOriginalAddition)
                continue;

            importedIds.Add(addition.Id);
            importedCount++;
            PlacementRecord expected;
            try
            {
                expected = PlacementRecord.FromFramework(addition);
            }
            catch (ArgumentException)
            {
                return true;
            }

            if (!TryGetPlacement(addition.Id, out PlacementRecord current)
                || !PlacementsMatch(current, expected))
                return true;
        }

        foreach (PlacementRecord placement in _placements)
        {
            if (!importedIds.Contains(placement.Id))
                return true;
        }

        return _placements.Count != importedCount;
    }

    private static bool OperationsMatch(
        IList<FrameworkObjectData> actual,
        IList<FrameworkObjectData> expected)
    {
        if (actual.Count != expected.Count)
            return false;

        for (int index = 0; index < actual.Count; index++)
        {
            if (!OperationMatches(actual[index], expected[index]))
                return false;
        }

        return true;
    }

    private static bool OperationMatches(
        FrameworkObjectData actual,
        FrameworkObjectData expected)
    {
        if (ReferenceEquals(actual, expected))
            return true;
        if (actual == null || expected == null)
            return false;

        return string.Equals(actual.Scene, expected.Scene, StringComparison.Ordinal)
            && string.Equals(actual.Path, expected.Path, StringComparison.Ordinal)
            && string.Equals(actual.Type, expected.Type, StringComparison.Ordinal)
            && string.Equals(actual.Id, expected.Id, StringComparison.Ordinal)
            && VectorsMatch(actual.Position, expected.Position)
            && VectorsMatch(actual.Rotation, expected.Rotation)
            && VectorsMatch(actual.Scale, expected.Scale)
            && string.Equals(actual.Condition, expected.Condition, StringComparison.Ordinal)
            && StringsMatch(actual.Properties, expected.Properties);
    }

    private static bool PlacementsMatch(
        PlacementRecord actual,
        PlacementRecord expected)
    {
        return string.Equals(actual.Id, expected.Id, StringComparison.OrdinalIgnoreCase)
            && string.Equals(actual.Type, expected.Type, StringComparison.Ordinal)
            && actual.Transform.Equals(expected.Transform)
            && string.Equals(actual.Condition, expected.Condition, StringComparison.Ordinal)
            && actual.IsLocked == expected.IsLocked
            && actual.Ownership == expected.Ownership
            && StringsMatch(actual.Properties, expected.Properties);
    }

    private static bool VectorsMatch(FrameworkVector left, FrameworkVector right)
    {
        return left != null
            && right != null
            && left.X == right.X
            && left.Y == right.Y
            && left.Z == right.Z;
    }

    private static bool StringsMatch(
        IList<string> left,
        IList<string> right)
    {
        if (left == null || right == null || left.Count != right.Count)
            return false;

        for (int index = 0; index < left.Count; index++)
        {
            if (!string.Equals(left[index], right[index], StringComparison.Ordinal))
                return false;
        }

        return true;
    }

    private static bool SameIdentity(FrameworkObjectData operation, string scene, string path)
    {
        return operation != null
            && string.Equals(operation.Scene, scene, StringComparison.Ordinal)
            && string.Equals(operation.Path, path, StringComparison.Ordinal);
    }

    private static bool ValidateOriginalObjectModification(
        FrameworkObjectData modification,
        ApplyReport report)
    {
        if (modification == null)
        {
            report.ErrorKey(
                ReportCodes.OriginalObjectModificationInvalid,
                "$",
                "Original Object modification is required.",
                LocalizationKeys.ReportMessageOriginalModificationRequired);
            return false;
        }
        if (!OriginalObjectIdentity.TryCreate(
            modification.Scene,
            modification.Path,
            out _,
            out string identityError))
        {
            report.Error(
                ReportCodes.OriginalObjectIdentityInvalid,
                "$",
                identityError);
            return false;
        }
        if (string.IsNullOrEmpty(modification.Type)
            || string.IsNullOrEmpty(modification.Id))
        {
            report.ErrorKey(
                ReportCodes.OriginalObjectModificationInvalid,
                modification.Scene + ":" + modification.Path,
                "Original Object modification type and id are required.",
                LocalizationKeys.ReportMessageOriginalModificationTypeAndIdRequired);
            return false;
        }

        return true;
    }

    private static bool ValidateOriginalObjectDeletion(
        OriginalObjectIdentity identity,
        ApplyReport report)
    {
        if (identity == null)
        {
            report.ErrorKey(
                ReportCodes.OriginalObjectDeletionInvalid,
                "$",
                "Original Object deletion identity is required.",
                LocalizationKeys.ReportMessageOriginalDeletionIdentityRequired);
            return false;
        }
        if (!OriginalObjectIdentity.TryCreate(
            identity.Scene,
            identity.Path,
            out _,
            out string identityError))
        {
            report.Error(
                ReportCodes.OriginalObjectIdentityInvalid,
                "$",
                identityError);
            return false;
        }

        return true;
    }

    private static LevelEditSessionImportResult Failed(ApplyReport report, string sourceText)
    {
        return new LevelEditSessionImportResult(
            null,
            LevelEditSessionState.Failed,
            report,
            sourceText);
    }
}