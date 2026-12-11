using System;
using System.Collections.Generic;

namespace Blasphemous.EditorMode.Diagnostics;

internal enum P0AcceptanceCheck
{
    Seam,
    Dependency,
    RoomSafety,
    OriginalSave,
    Recovery,
    NoDuplicate
}

internal static class ReportCodes
{
    internal const string Unknown = "UNKNOWN";

    internal const string DependencyMissing = "DEPENDENCY_MISSING";
    internal const string DependencyVersion = "DEPENDENCY_VERSION";

    internal const string FrameworkJson = "FRAMEWORK_JSON";
    internal const string JsonSyntax = "JSON_SYNTAX";
    internal const string JsonSchema = "JSON_SCHEMA";
    internal const string ExportIo = "EXPORT_IO";
    internal const string FileIo = "FILE_IO";
    internal const string JsonUnknownField = "JSON_UNKNOWN_FIELD";

    internal const string FlowFailed = "FLOW_FAILED";
    internal const string FlowRecoveryFailed = "FLOW_RECOVERY_FAILED";
    internal const string FlowRecovered = "FLOW_RECOVERED";

    internal const string RoomRequired = "ROOM_REQUIRED";
    internal const string FileRequired = "FILE_REQUIRED";
    internal const string RoomScope = "ROOM_SCOPE";
    internal const string ImportInvalid = "IMPORT_INVALID";
    internal const string CreatorUnsupported = "CREATOR_UNSUPPORTED";
    internal const string CreatorRegistryUnavailable = "CREATOR_REGISTRY_UNAVAILABLE";
    internal const string CreatorRegistryEntryInvalid = "CREATOR_REGISTRY_ENTRY_INVALID";
    internal const string CreatorLoaderMissing = "CREATOR_LOADER_MISSING";
    internal const string CreatorSourceFailed = "CREATOR_SOURCE_FAILED";
    internal const string CreatorModifierMissing = "CREATOR_MODIFIER_MISSING";
    internal const string AdditionUneditablePreserved = "ADDITION_UNEDITABLE_PRESERVED";
    internal const string PlacementDuplicateId = "PLACEMENT_DUPLICATE_ID";
    internal const string PlacementRequired = "PLACEMENT_REQUIRED";
    internal const string OwnershipRejected = "OWNERSHIP_REJECTED";
    internal const string PlacementNotFound = "PLACEMENT_NOT_FOUND";
    internal const string ExportSessionFailed = "EXPORT_SESSION_FAILED";
    internal const string ExportFailed = "EXPORT_FAILED";
    internal const string UneditableAdditionPreserved = "UNEDITABLE_ADDITION_PRESERVED";
    internal const string ExportSucceeded = "EXPORT_SUCCEEDED";
    internal const string FrameworkReloadSucceeded = "FRAMEWORK_RELOAD_SUCCEEDED";
    internal const string FrameworkReloadUnsupported = "FRAMEWORK_RELOAD_UNSUPPORTED";
    internal const string FrameworkReloadCaptureFailed = "FRAMEWORK_RELOAD_CAPTURE_FAILED";
    internal const string FrameworkReloadFailed = "FRAMEWORK_RELOAD_FAILED";
    internal const string FrameworkReloadValidationFailed = "FRAMEWORK_RELOAD_VALIDATION_FAILED";
    internal const string FrameworkReloadRolledBack = "FRAMEWORK_RELOAD_ROLLED_BACK";
    internal const string FrameworkRestartRequired = "FRAMEWORK_RESTART_REQUIRED";

    internal const string PlacementInvalid = "PLACEMENT_INVALID";
    internal const string TransformUnsupported = "TRANSFORM_UNSUPPORTED";
    internal const string PropertyUnsupported = "PROPERTY_UNSUPPORTED";
    internal const string TransformInvalid = "TRANSFORM_INVALID";
    internal const string ConditionInvalid = "CONDITION_INVALID";

    internal const string RuntimeCreateFailed = "RUNTIME_CREATE_FAILED";
    internal const string RuntimeApplyFailed = "RUNTIME_APPLY_FAILED";
    internal const string RuntimeAdoptionFailed = "RUNTIME_ADOPTION_FAILED";
    internal const string PlacementCopied = "PLACEMENT_COPIED";
    internal const string ClipboardEmpty = "CLIPBOARD_EMPTY";
    internal const string RuntimeClearFailed = "RUNTIME_CLEAR_FAILED";
    internal const string PlacementLocked = "PLACEMENT_LOCKED";
    internal const string PropertyInvalid = "PROPERTY_INVALID";
    internal const string RuntimeRemoveFailed = "RUNTIME_REMOVE_FAILED";
    internal const string SessionReset = "SESSION_RESET";
    internal const string HistoryRestoreFailed = "HISTORY_RESTORE_FAILED";
    internal const string HistoryRollbackFailed = "HISTORY_ROLLBACK_FAILED";
    internal const string RuntimeRollbackFailed = "RUNTIME_ROLLBACK_FAILED";
    internal const string ConditionUnmet = "CONDITION_UNMET";

    internal const string UndoEmpty = "UNDO_EMPTY";
    internal const string RedoEmpty = "REDO_EMPTY";

    internal const string RoundTripInvalid = "ROUND_TRIP_INVALID";
    internal const string RoundTripScope = "ROUND_TRIP_SCOPE";
    internal const string RoundTripCount = "ROUND_TRIP_COUNT";
    internal const string RoundTripId = "ROUND_TRIP_ID";
    internal const string RoundTripState = "ROUND_TRIP_STATE";
    internal const string RoundTripMatch = "ROUND_TRIP_MATCH";

    internal const string RoomEffectsStoreMissing = "ROOM_EFFECTS_STORE_MISSING";
    internal const string PlaceNotReady = "PLACE_NOT_READY";
    internal const string PickNotReady = "PICK_NOT_READY";
    internal const string PickNoSelection = "PICK_NO_SELECTION";
    internal const string PickNoTarget = "PICK_NO_TARGET";
    internal const string PickFailed = "PICK_FAILED";
    internal const string PickPointerOverEditor = "PICK_POINTER_OVER_EDITOR";
    internal const string SelectionFailed = "SELECTION_FAILED";
    internal const string PreviewFailed = "PREVIEW_FAILED";
    internal const string PreviewCreated = "PREVIEW_CREATED";
    internal const string PreviewDisposed = "PREVIEW_DISPOSED";
    internal const string SelectionNoCandidates = "SELECTION_NO_CANDIDATES";
    internal const string SelectionCandidatesAvailable = "SELECTION_CANDIDATES_AVAILABLE";
    internal const string SelectionCandidateSelected = "SELECTION_CANDIDATE_SELECTED";
    internal const string SelectionCandidateNotFound = "SELECTION_CANDIDATE_NOT_FOUND";
    internal const string PageChanged = "PAGE_CHANGED";
    internal const string PageCommandUnavailable = "PAGE_COMMAND_UNAVAILABLE";
    internal const string OriginalObjectBaselineMissing = "ORIGINAL_OBJECT_BASELINE_MISSING";
    internal const string OriginalObjectCatalogReady = "ORIGINAL_OBJECT_CATALOG_READY";
    internal const string OriginalObjectProvenanceRejected = "ORIGINAL_OBJECT_PROVENANCE_REJECTED";
    internal const string OriginalObjectUnaddressable = "ORIGINAL_OBJECT_UNADDRESSABLE";
    internal const string OriginalObjectOperationUnlocatable = "ORIGINAL_OBJECT_OPERATION_UNLOCATABLE";
    internal const string OriginalObjectIdentityInvalid = "ORIGINAL_OBJECT_IDENTITY_INVALID";
    internal const string OriginalObjectModificationInvalid = "ORIGINAL_OBJECT_MODIFICATION_INVALID";
    internal const string OriginalObjectDeletionInvalid = "ORIGINAL_OBJECT_DELETION_INVALID";
    internal const string OriginalObjectEditConflict = "ORIGINAL_OBJECT_EDIT_CONFLICT";
    internal const string OriginalObjectEditNotFound = "ORIGINAL_OBJECT_EDIT_NOT_FOUND";
    internal const string OriginalObjectEditReadOnly = "ORIGINAL_OBJECT_EDIT_READ_ONLY";
    internal const string OriginalObjectLegacyType = "ORIGINAL_OBJECT_LEGACY_TYPE";
    internal const string OriginalObjectModifierUnavailable = "ORIGINAL_OBJECT_MODIFIER_UNAVAILABLE";
    internal const string OriginalObjectModifierFailed = "ORIGINAL_OBJECT_MODIFIER_FAILED";
    internal const string OriginalObjectLiveRestoreFailed = "ORIGINAL_OBJECT_LIVE_RESTORE_FAILED";
    internal const string OriginalObjectApplyFailed = "ORIGINAL_OBJECT_APPLY_FAILED";
    internal const string OriginalObjectModificationApplied = "ORIGINAL_OBJECT_MODIFICATION_APPLIED";
    internal const string OriginalObjectDeletionApplied = "ORIGINAL_OBJECT_DELETION_APPLIED";
    internal const string OriginalObjectEditRemoved = "ORIGINAL_OBJECT_EDIT_REMOVED";

    internal const string SeamPassed = "SEAM_PASSED";
    internal const string SeamFailed = "SEAM_FAILED";
    internal const string DependencyPassed = "DEPENDENCY_PASSED";
    internal const string DependencyFailed = "DEPENDENCY_FAILED";
    internal const string RoomSafetyPassed = "ROOM_SAFETY_PASSED";
    internal const string RoomSafetyFailed = "ROOM_SAFETY_FAILED";
    internal const string OriginalSavePassed = "ORIGINAL_SAVE_PASSED";
    internal const string OriginalSaveFailed = "ORIGINAL_SAVE_FAILED";
    internal const string RecoveryPassed = "RECOVERY_PASSED";
    internal const string RecoveryFailed = "RECOVERY_FAILED";
    internal const string NoDuplicatePassed = "NO_DUPLICATE_PASSED";
    internal const string NoDuplicateFailed = "NO_DUPLICATE_FAILED";

    internal const string RealGamePending = "REAL_GAME_PENDING";
    internal const string RealGamePassed = "REAL_GAME_PASSED";

    internal static KeyValuePair<string, string> P0Code(
        P0AcceptanceCheck check,
        bool passed)
    {
        return check switch
        {
            P0AcceptanceCheck.Seam => new KeyValuePair<string, string>(
                passed ? SeamPassed : SeamFailed,
                "SEAM"),
            P0AcceptanceCheck.Dependency => new KeyValuePair<string, string>(
                passed ? DependencyPassed : DependencyFailed,
                "DEPENDENCY"),
            P0AcceptanceCheck.RoomSafety => new KeyValuePair<string, string>(
                passed ? RoomSafetyPassed : RoomSafetyFailed,
                "ROOM_SAFETY"),
            P0AcceptanceCheck.OriginalSave => new KeyValuePair<string, string>(
                passed ? OriginalSavePassed : OriginalSaveFailed,
                "ORIGINAL_SAVE"),
            P0AcceptanceCheck.Recovery => new KeyValuePair<string, string>(
                passed ? RecoveryPassed : RecoveryFailed,
                "RECOVERY"),
            P0AcceptanceCheck.NoDuplicate => new KeyValuePair<string, string>(
                passed ? NoDuplicatePassed : NoDuplicateFailed,
                "NO_DUPLICATE"),
            _ => throw new ArgumentOutOfRangeException(nameof(check), check, "Unknown P0 acceptance check.")
        };
    }
}