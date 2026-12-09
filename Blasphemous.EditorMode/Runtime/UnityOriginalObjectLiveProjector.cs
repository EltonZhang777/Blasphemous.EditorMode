using Blasphemous.EditorMode.Diagnostics;
using Blasphemous.EditorMode.Editing;
using Blasphemous.EditorMode.Framework;
using Blasphemous.EditorMode.Localization;
using Blasphemous.Framework.Levels;
using Blasphemous.Framework.Levels.Loaders;
using Blasphemous.Framework.Levels.Modifiers;
using System;
using System.Collections;
using UnityEngine;

namespace Blasphemous.EditorMode.Runtime;

/// <summary>Legacy loader placeholder for imported modification-only operations.</summary>
internal sealed class EditorModeLegacyEmptyLoader : ILoader
{
    public GameObject Result { get { return null; } }

    public IEnumerator Apply()
    {
        yield break;
    }
}

/// <summary>Legacy no-op modifier that leaves the object's name and components untouched.</summary>
internal sealed class EditorModeLegacyEmptyFrameworkModifier :
    IModifier,
    IOriginalObjectModifier
{
    public void Apply(GameObject obj, ObjectData data)
    {
    }

    public void Apply(FrameworkObjectData modification)
    {
    }
}

/// <summary>Projects Original Object modifications onto live room GameObjects.</summary>
internal sealed class UnityOriginalObjectLiveProjector : IOriginalObjectLiveProjector
{
    public bool IsModifierAvailable(string type)
    {
        return RuntimeOriginalObjectModifierSource.IsModifierAvailable(type);
    }

    public bool TryValidateTarget(
        string frameworkLevelKey,
        OriginalObjectTarget target,
        ApplyReport report)
    {
        if (report == null)
            throw new ArgumentNullException(nameof(report));
        if (target == null)
        {
            report.ErrorKey(
                ReportCodes.OriginalObjectIdentityInvalid,
                "$",
                "Original Object baseline target is required.",
                LocalizationKeys.ReportMessageOriginalBaselineTargetRequired);
            return false;
        }

        return TryResolve(
            frameworkLevelKey,
            target,
            out _,
            report);
    }

    public bool TryApplyModification(
        string frameworkLevelKey,
        OriginalObjectTarget target,
        FrameworkObjectData modification,
        ApplyReport report,
        out OriginalObjectLiveState appliedState)
    {
        appliedState = null;
        if (report == null)
            throw new ArgumentNullException(nameof(report));
        if (target == null)
        {
            report.ErrorKey(
                ReportCodes.OriginalObjectIdentityInvalid,
                "$",
                "Original Object baseline target is required.",
                LocalizationKeys.ReportMessageOriginalBaselineTargetRequired);
            return false;
        }
        if (modification == null)
        {
            report.ErrorKey(
                ReportCodes.OriginalObjectModificationInvalid,
                "$",
                "Original Object modification is required.",
                LocalizationKeys.ReportMessageOriginalModificationRequired);
            return false;
        }

        string location = modification.Scene + ":" + modification.Path;
        if (!string.Equals(modification.Scene, target.Identity.Scene, StringComparison.Ordinal)
            || !string.Equals(modification.Path, target.Identity.Path, StringComparison.Ordinal))
        {
            report.ErrorKey(
                ReportCodes.OriginalObjectIdentityInvalid,
                target.DisplayText,
                "The Original Object modification does not match the baseline target.",
                LocalizationKeys.ReportMessageOriginalModificationBaselineMismatch);
            return false;
        }
        if (!TryResolve(
            frameworkLevelKey,
            target,
            out GameObject gameObject,
            report))
            return false;

        UnityOriginalObjectModifierTarget modifierTarget = new(gameObject);
        RuntimeOriginalObjectModifierSource source = new(gameObject);
        OriginalObjectLiveState before;
        try
        {
            before = modifierTarget.CaptureState();
        }
        catch (Exception exception)
        {
            report.ErrorKey(
                ReportCodes.OriginalObjectApplyFailed,
                location,
                "Original Object state could not be captured: " + exception.Message,
                LocalizationKeys.ReportMessageOriginalStateCaptureFailed,
                exception.Message);
            return false;
        }

        if (!OriginalObjectModifierPipeline.TryApply(
            modification,
            source,
            modifierTarget,
            report))
            return false;

        try
        {
            appliedState = modifierTarget.CaptureState();
            return true;
        }
        catch (Exception exception)
        {
            report.ErrorKey(
                ReportCodes.OriginalObjectApplyFailed,
                location,
                "Original Object state could not be captured after modification: " + exception.Message,
                LocalizationKeys.ReportMessageOriginalStateCaptureAfterModificationFailed,
                exception.Message);
            RestoreAfterFailedApply(before, modifierTarget, report, location);
            return false;
        }
    }

    public bool TryApplyDeletion(
        string frameworkLevelKey,
        OriginalObjectTarget target,
        OriginalObjectLiveState authoredState,
        ApplyReport report,
        out OriginalObjectLiveState appliedState)
    {
        appliedState = null;
        if (report == null)
            throw new ArgumentNullException(nameof(report));
        if (target == null)
        {
            report.ErrorKey(
                ReportCodes.OriginalObjectIdentityInvalid,
                "$",
                "Original Object identity is required.",
                LocalizationKeys.ReportMessageOriginalIdentityRequired);
            return false;
        }
        if (authoredState == null)
        {
            report.ErrorKey(
                ReportCodes.OriginalObjectDeletionInvalid,
                target.DisplayText,
                "Original Object recoverable authored state is required for deletion.",
                LocalizationKeys.ReportMessageOriginalDeletionRecoverableStateRequired);
            return false;
        }
        if (!string.Equals(authoredState.ObjectKey, target.ObjectKey, StringComparison.Ordinal))
        {
            report.ErrorKey(
                ReportCodes.OriginalObjectIdentityInvalid,
                target.DisplayText,
                "The recoverable deletion state belongs to a different Original Object.",
                LocalizationKeys.ReportMessageOriginalDeletionStateOtherObject);
            return false;
        }
        if (!TryResolve(
            frameworkLevelKey,
            target,
            out GameObject gameObject,
            report))
            return false;

        UnityOriginalObjectModifierTarget modifierTarget = new(gameObject);
        OriginalObjectLiveState before = null;
        try
        {
            before = modifierTarget.CaptureState();
            modifierTarget.RestoreState(new OriginalObjectLiveState(
                authoredState.ObjectKey,
                false,
                authoredState.Transform,
                authoredState.Name));
            appliedState = modifierTarget.CaptureState();
            return true;
        }
        catch (Exception exception)
        {
            report.ErrorKey(
                ReportCodes.OriginalObjectApplyFailed,
                target.DisplayText,
                "Original Object deletion preview failed: " + exception.Message,
                LocalizationKeys.ReportMessageOriginalDeletionPreviewFailed,
                exception.Message);
            if (before != null)
            {
                try
                {
                    modifierTarget.RestoreState(before);
                }
                catch (Exception restoreException)
                {
                    report.ErrorKey(
                        ReportCodes.OriginalObjectLiveRestoreFailed,
                        target.DisplayText,
                        "The previous live state could not be restored: " + restoreException.Message,
                        LocalizationKeys.ReportMessageOriginalLiveStateRestoreFailed,
                        restoreException.Message);
                }
            }
            return false;
        }
    }

    private static void RestoreAfterFailedApply(
        OriginalObjectLiveState state,
        IOriginalObjectModifierTarget target,
        ApplyReport report,
        string location)
    {
        try
        {
            target.RestoreState(state);
        }
        catch (Exception exception)
        {
            report.ErrorKey(
                ReportCodes.OriginalObjectLiveRestoreFailed,
                location,
                "The previous live state could not be restored: " + exception.Message,
                LocalizationKeys.ReportMessageOriginalLiveStateRestoreFailed,
                exception.Message);
        }
    }

    public bool TryRestore(
        string frameworkLevelKey,
        OriginalObjectTarget target,
        OriginalObjectLiveState state,
        ApplyReport report)
    {
        if (report == null)
            throw new ArgumentNullException(nameof(report));
        if (target == null || state == null)
        {
            report.ErrorKey(
                ReportCodes.OriginalObjectLiveRestoreFailed,
                target == null ? "$" : target.DisplayText,
                "Original Object identity and recoverable live state are required.",
                LocalizationKeys.ReportMessageOriginalIdentityAndLiveStateRequired);
            return false;
        }
        if (!string.Equals(state.ObjectKey, target.ObjectKey, StringComparison.Ordinal))
        {
            report.ErrorKey(
                ReportCodes.OriginalObjectIdentityInvalid,
                target.DisplayText,
                "The recoverable live state belongs to a different Original Object.",
                LocalizationKeys.ReportMessageOriginalLiveStateOtherObject);
            return false;
        }
        if (!TryResolve(
            frameworkLevelKey,
            target,
            out GameObject gameObject,
            report))
            return false;

        try
        {
            new UnityOriginalObjectModifierTarget(gameObject).RestoreState(state);
            return true;
        }
        catch (Exception exception)
        {
            report.ErrorKey(
                ReportCodes.OriginalObjectLiveRestoreFailed,
                target.DisplayText,
                "Original Object live state could not be restored: " + exception.Message,
                LocalizationKeys.ReportMessageOriginalLiveStateRestoreFailedGeneric,
                exception.Message);
            return false;
        }
    }

    private static bool TryResolve(
        string frameworkLevelKey,
        OriginalObjectTarget target,
        out GameObject gameObject,
        ApplyReport report)
    {
        gameObject = null;
        string error = null;
        try
        {
            if (!UnityOriginalObjectPaths.TryResolveGameObject(
                frameworkLevelKey,
                target.Identity.Scene,
                target.Identity.Path,
                out gameObject,
                out error))
            {
                report.ErrorFallbackKey(
                    ReportCodes.OriginalObjectApplyFailed,
                    target.DisplayText,
                    "Original Object target could not be resolved.",
                    LocalizationKeys.ReportMessageOriginalTargetNotResolved,
                    error);
                return false;
            }

            if (string.Equals(
                UnityOriginalObjectPaths.GetObjectKey(gameObject),
                target.ObjectKey,
                StringComparison.Ordinal))
                return true;

            gameObject = null;
            report.ErrorKey(
                ReportCodes.OriginalObjectUnaddressable,
                target.DisplayText,
                "The scene/path resolves to a different object than the Original Object captured in the baseline.",
                LocalizationKeys.ReportMessageOriginalScenePathDifferentObject);
            return false;
        }
        catch (Exception exception)
        {
            error = "Framework scene/path resolution failed: " + exception.Message;
        }

        report.ErrorFallbackKey(
            ReportCodes.OriginalObjectApplyFailed,
            target.DisplayText,
            "Original Object target could not be resolved.",
            LocalizationKeys.ReportMessageOriginalTargetNotResolved,
            error);
        return false;
    }
}

internal sealed class RuntimeOriginalObjectModifierSource : IOriginalObjectModifierSource
{
    private readonly GameObject _target;

    internal RuntimeOriginalObjectModifierSource(GameObject target)
    {
        _target = target;
    }

    internal static bool IsModifierAvailable(string type)
    {
        if (!RuntimeCreatorRegistry.TryGet(type, out ObjectCreator creator, out _))
            return false;
        if (creator == null || creator.Modifier == null)
            return false;

        return !OriginalObjectEditor.IsLegacyEmptyModificationType(type)
            || creator.Modifier is IOriginalObjectModifier;
    }

    public bool TryCreate(
        string type,
        out IOriginalObjectModifier modifier,
        out string error)
    {
        modifier = null;
        error = null;
        if (!RuntimeCreatorRegistry.TryGet(type, out ObjectCreator creator, out error))
            return false;
        if (creator == null || creator.Modifier == null)
        {
            error = "Creator '" + type + "' has no modifier.";
            return false;
        }
        if (OriginalObjectEditor.IsLegacyEmptyModificationType(type))
        {
            modifier = creator.Modifier as IOriginalObjectModifier;
            if (modifier == null)
            {
                error = "Legacy modifier '" + type + "' is not the Editor Mode empty modifier.";
                return false;
            }
            return true;
        }

        modifier = new UnityFrameworkOriginalObjectModifier(_target, creator.Modifier);
        return true;
    }
}

internal sealed class UnityFrameworkOriginalObjectModifier : IOriginalObjectModifier
{
    private readonly GameObject _target;
    private readonly IModifier _modifier;

    internal UnityFrameworkOriginalObjectModifier(
        GameObject target,
        IModifier modifier)
    {
        _target = target;
        _modifier = modifier;
    }

    public void Apply(FrameworkObjectData modification)
    {
        _modifier.Apply(_target, RuntimeObjectData.Create(modification));
    }
}

internal sealed class UnityOriginalObjectModifierTarget : IOriginalObjectModifierTarget
{
    private readonly GameObject _target;
    private readonly BaseModifier _baseModifier = new();

    internal UnityOriginalObjectModifierTarget(GameObject target)
    {
        _target = target;
    }

    public OriginalObjectLiveState CaptureState()
    {
        return new OriginalObjectLiveState(
            UnityOriginalObjectPaths.GetObjectKey(_target),
            _target.activeSelf,
            new PlacementTransform(
                _target.transform.position.x,
                _target.transform.position.y,
                _target.transform.position.z,
                _target.transform.eulerAngles.x,
                _target.transform.eulerAngles.y,
                _target.transform.eulerAngles.z,
                _target.transform.localScale.x,
                _target.transform.localScale.y,
                _target.transform.localScale.z),
            _target.name);
    }

    public void ApplyBase(FrameworkObjectData modification)
    {
        _baseModifier.Apply(_target, RuntimeObjectData.Create(modification));
    }

    public void ApplyType(
        IOriginalObjectModifier modifier,
        FrameworkObjectData modification)
    {
        modifier.Apply(modification);
    }

    public void RestoreState(OriginalObjectLiveState state)
    {
        _target.name = state.Name ?? string.Empty;
        _target.transform.position = new Vector3(
            state.Transform.PositionX,
            state.Transform.PositionY,
            state.Transform.PositionZ);
        _target.transform.eulerAngles = new Vector3(
            state.Transform.RotationX,
            state.Transform.RotationY,
            state.Transform.RotationZ);
        _target.transform.localScale = new Vector3(
            state.Transform.ScaleX,
            state.Transform.ScaleY,
            state.Transform.ScaleZ);
        _target.SetActive(state.IsActiveSelf);
    }
}