using Blasphemous.EditorMode.Content;
using Blasphemous.EditorMode.Diagnostics;
using Blasphemous.EditorMode.Framework;
using Blasphemous.EditorMode.Lifecycle;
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
    internal bool Succeeded { get { return FrameworkResult != null && FrameworkResult.Succeeded; } }
    internal string StatusMessage { get { return Report.ToSummary("Level export"); } }
}

/// <summary>Domain seam for importing and editing one current Room Overlay.</summary>
internal sealed class LevelEditSession
{
    private readonly List<PlacementRecord> _placements;
    private readonly HashSet<FrameworkObjectData> _preservedAdditions;

    private LevelEditSession(
        RoomIdentity room,
        FrameworkLevelEdit importedDocument,
        string sourceText,
        IEnumerable<PlacementRecord> placements,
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
        LastReport = report;
    }

    internal RoomIdentity Room { get; }
    internal FrameworkLevelEdit ImportedDocument { get; }
    internal string OriginalSourceText { get; }
    internal LevelEditSessionState State { get; private set; }
    internal ApplyReport LastReport { get; private set; }

    internal ReadOnlyCollection<PlacementRecord> Placements
    {
        get { return new ReadOnlyCollection<PlacementRecord>(_placements); }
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
            report.Error(ReportCodes.RoomRequired, "$", "Current Room Identity is required.");
            return Failed(report, null);
        }

        if (file == null)
        {
            report.Error(ReportCodes.FileRequired, "$", "A Level Export file is required.");
            return Failed(report, null);
        }

        if (!string.Equals(
            Path.GetFileNameWithoutExtension(file.Path),
            room.ExportFileKey,
            StringComparison.OrdinalIgnoreCase))
        {
            report.Error(
                ReportCodes.RoomScope,
                file.Path,
                "Level Export does not match the current Room Identity.");
            return Failed(report, file.OriginalText);
        }

        if (file.Document == null || HasFatalFrameworkDiagnostic(file.Diagnostics))
        {
            report.MergeFrameworkDiagnostics(file.Diagnostics);
            report.Error(
                ReportCodes.ImportInvalid,
                file.Path,
                "Level Export cannot be imported; the source remains unchanged.");
            return Failed(report, file.OriginalText);
        }

        report.MergeFrameworkDiagnostics(file.Diagnostics);
        Dictionary<string, CreatorMetadata> creators = new(StringComparer.Ordinal);
        foreach (CreatorMetadata creator in supportedCreators ?? [])
        {
            if (creator != null && !creators.ContainsKey(creator.Type))
            {
                creators.Add(creator.Type, creator);
            }
        }

        List<PlacementRecord> placements = [];
        HashSet<string> ids = new(StringComparer.OrdinalIgnoreCase);
        HashSet<FrameworkObjectData> preservedAdditions = new();
        foreach (FrameworkObjectData data in file.Document.Additions)
        {
            if (data.PreserveOriginalAddition)
            {
                string location = "additions[" + (string.IsNullOrEmpty(data.Id) ? "unknown" : data.Id) + "]";
                CreatorMetadata originalCreator = null;
                if (!string.IsNullOrEmpty(data.Type)
                    && !creators.TryGetValue(data.Type, out originalCreator))
                {
                    report.Error(
                        ReportCodes.CreatorUnsupported,
                        location,
                        "Creator '" + data.Type + "' is unavailable in the current profile.");
                }
                else
                {
                    if (originalCreator != null)
                    {
                        if (!originalCreator.HasLoader)
                        {
                            report.Error(
                                ReportCodes.CreatorLoaderMissing,
                                location,
                                "Creator '" + data.Type + "' has no loader; the source addition was retained unchanged.");
                        }
                        else
                        {
                            PlacementValidation.Validate(data, originalCreator, report);
                        }
                    }
                    report.Error(
                        ReportCodes.AdditionUneditablePreserved,
                        location,
                        "The source addition cannot be represented by this editor profile and was retained unchanged.");
                }
                preservedAdditions.Add(data);
                continue;
            }

            if (!creators.TryGetValue(data.Type, out CreatorMetadata creator))
            {
                report.Error(
                    ReportCodes.CreatorUnsupported,
                    "additions[" + data.Id + "]",
                    "Creator '" + data.Type + "' is unavailable in the current profile.");
                preservedAdditions.Add(data);
                continue;
            }

            string sourceFailureReason = sourceFailure?.Invoke(data.Type);
            if (!string.IsNullOrEmpty(sourceFailureReason))
            {
                report.Error(
                    ReportCodes.CreatorSourceFailed,
                    "additions[" + data.Id + "]",
                    "Creator '" + data.Type + "' source is unavailable; the source addition was retained unchanged. "
                        + sourceFailureReason);
                preservedAdditions.Add(data);
                continue;
            }

            if (!creator.HasLoader)
            {
                report.Error(
                    ReportCodes.CreatorLoaderMissing,
                    "additions[" + data.Id + "]",
                    "Creator '" + data.Type + "' has no loader; the source addition was retained unchanged.");
                preservedAdditions.Add(data);
                continue;
            }

            if (!PlacementValidation.Validate(data, creator, report))
            {
                preservedAdditions.Add(data);
                continue;
            }

            if (!ids.Add(data.Id))
            {
                report.Error(
                    ReportCodes.PlacementDuplicateId,
                    "additions[" + data.Id + "]",
                    "Placement id is duplicated in the session.");
                preservedAdditions.Add(data);
                continue;
            }

            placements.Add(PlacementRecord.FromFramework(data));
            report.Applied();
        }

        if (file.Document.Modifications.Count > 0 || file.Document.Deletions.Count > 0)
        {
            report.Warning(
                ReportCodes.OriginalObjectReadOnly,
                "$",
                "Original-object modifications and deletions were retained for round-trip but are not editable.");
        }

        LevelEditSessionState state = report.IsPartial
            ? LevelEditSessionState.Partial
            : LevelEditSessionState.Clean;
        LevelEditSession session = new(
            room,
            file.Document,
            file.OriginalText,
            placements,
            preservedAdditions,
            state,
            report);
        return new LevelEditSessionImportResult(session, state, report, file.OriginalText);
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
            report.Error(ReportCodes.PlacementRequired, "$", "Placement is required.");
            return false;
        }
        if (placement.Ownership != PlacementOwnership.EditableOverlayPlacement)
        {
            report.Error(ReportCodes.OwnershipRejected, placement.Id, "Only Editable Overlay Placements can be edited.");
            return false;
        }
        if (TryGetPlacement(placement.Id, out _))
        {
            report.Error(ReportCodes.PlacementDuplicateId, placement.Id, "Placement id already exists.");
            return false;
        }

        _placements.Add(placement);
        MarkDirty(report);
        return true;
    }

    internal bool TryReplacePlacement(PlacementRecord placement, ApplyReport report)
    {
        if (placement == null || placement.Ownership != PlacementOwnership.EditableOverlayPlacement)
        {
            report.Error(ReportCodes.OwnershipRejected, placement == null ? "$" : placement.Id, "Placement is not editable.");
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

        report.Error(ReportCodes.PlacementNotFound, placement.Id, "Placement is not present in the session.");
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
                report.Error(ReportCodes.OwnershipRejected, id, "Original objects cannot be removed.");
                return false;
            }

            removed = placement;
            _placements.RemoveAt(index);
            MarkDirty(report);
            return true;
        }

        report.Error(ReportCodes.PlacementNotFound, id, "Placement is not present in the session.");
        return false;
    }

    internal void SetState(LevelEditSessionState state, ApplyReport report)
    {
        State = state;
        LastReport = report;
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
        SetState(state, report);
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
            ImportedDocument.Modifications,
            ImportedDocument.Deletions);
    }

    internal LevelEditSessionExportResult Export(string path)
    {
        ApplyReport report = new();
        if (State == LevelEditSessionState.Failed)
        {
            report.Error(ReportCodes.ExportSessionFailed, path, "A failed session cannot be exported.");
            return new LevelEditSessionExportResult(null, report, null);
        }

        FrameworkLevelEdit document = BuildExportDocument();
        FrameworkExportResult frameworkResult = LevelFrameworkAdapter.ExportFile(
            path,
            Room.ExportFileKey,
            document);
        report.MergeFrameworkDiagnostics(frameworkResult.Diagnostics);
        if (!frameworkResult.Succeeded)
        {
            report.Error(
                ReportCodes.ExportFailed,
                path,
                "Export failed; the previous valid file remains available.");
            LastReport = report;
            return new LevelEditSessionExportResult(frameworkResult, report, document);
        }

        foreach (FrameworkObjectData addition in ImportedDocument.Additions)
        {
            if (addition.PreserveOriginalAddition
                || _preservedAdditions.Contains(addition))
            {
                report.Warning(
                    ReportCodes.UneditableAdditionPreserved,
                    addition.Id,
                    "An uneditable source addition was retained unchanged.",
                    true);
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

    private static LevelEditSessionImportResult Failed(ApplyReport report, string sourceText)
    {
        return new LevelEditSessionImportResult(
            null,
            LevelEditSessionState.Failed,
            report,
            sourceText);
    }
}