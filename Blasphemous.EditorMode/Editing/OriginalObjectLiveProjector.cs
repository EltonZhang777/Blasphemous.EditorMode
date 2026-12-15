using Blasphemous.EditorMode.Diagnostics;
using Blasphemous.EditorMode.Framework;
using System;

namespace Blasphemous.EditorMode.Editing;

/// <summary>Editor-owned constants and helpers for Original Object Edits.</summary>
internal static class OriginalObjectEditor
{
    internal const string EmptyModificationType = "empty";
    internal const string LegacyEmptyModificationType = "editor-mode-empty";

    internal static bool IsLegacyEmptyModificationType(string type)
    {
        return string.Equals(type, LegacyEmptyModificationType, StringComparison.Ordinal);
    }

    internal static FrameworkObjectData CreateDeletion(OriginalObjectIdentity identity)
    {
        if (identity == null)
            throw new ArgumentNullException(nameof(identity));

        return new FrameworkObjectData(
            identity.Scene,
            identity.Path,
            null,
            null,
            FrameworkVector.Zero,
            FrameworkVector.Zero,
            FrameworkVector.One,
            string.Empty,
            []);
    }
}

/// <summary>Recoverable runtime state captured for one Original Object.</summary>
internal sealed class OriginalObjectLiveState
{
    internal OriginalObjectLiveState(
        string objectKey,
        bool activeSelf,
        PlacementTransform transform,
        string name)
    {
        ObjectKey = objectKey ?? string.Empty;
        IsActiveSelf = activeSelf;
        Transform = transform ?? PlacementTransform.Default;
        Name = name ?? string.Empty;
    }

    internal string ObjectKey { get; }
    internal bool IsActiveSelf { get; }
    internal PlacementTransform Transform { get; }
    internal string Name { get; }
}

/// <summary>Baseline identity and runtime object expected by a live projection.</summary>
internal sealed class OriginalObjectTarget
{
    internal OriginalObjectTarget(
        OriginalObjectIdentity identity,
        string objectKey)
    {
        Identity = identity ?? throw new ArgumentNullException(nameof(identity));
        ObjectKey = objectKey ?? throw new ArgumentNullException(nameof(objectKey));
    }

    internal OriginalObjectIdentity Identity { get; }
    internal string ObjectKey { get; }
    internal string DisplayText { get { return Identity.DisplayText; } }
}

/// <summary>Applies and restores Original Object live projections.</summary>
internal interface IOriginalObjectLiveProjector
{
    bool IsModifierAvailable(string type);

    bool TryValidateTarget(
        string frameworkLevelKey,
        OriginalObjectTarget target,
        ApplyReport report);

    bool TryApplyModification(
        string frameworkLevelKey,
        OriginalObjectTarget target,
        FrameworkObjectData modification,
        ApplyReport report,
        out OriginalObjectLiveState appliedState);

    bool TryApplyDeletion(
        string frameworkLevelKey,
        OriginalObjectTarget target,
        OriginalObjectLiveState authoredState,
        ApplyReport report,
        out OriginalObjectLiveState appliedState);

    bool TryRestore(
        string frameworkLevelKey,
        OriginalObjectTarget target,
        OriginalObjectLiveState state,
        ApplyReport report);
}