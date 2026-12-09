using Blasphemous.EditorMode.Diagnostics;
using Blasphemous.EditorMode.Framework;
using Blasphemous.EditorMode.Localization;
using System;

namespace Blasphemous.EditorMode.Editing;

/// <summary>One type-specific modifier resolved for an Original Object edit.</summary>
internal interface IOriginalObjectModifier
{
    void Apply(FrameworkObjectData modification);
}

/// <summary>Resolves a Framework creator's type-specific modifier.</summary>
internal interface IOriginalObjectModifierSource
{
    bool TryCreate(
        string type,
        out IOriginalObjectModifier modifier,
        out string error);
}

/// <summary>Applies and restores one live Original Object projection.</summary>
internal interface IOriginalObjectModifierTarget
{
    OriginalObjectLiveState CaptureState();
    void ApplyBase(FrameworkObjectData modification);
    void ApplyType(
        IOriginalObjectModifier modifier,
        FrameworkObjectData modification);
    void RestoreState(OriginalObjectLiveState state);
}

/// <summary>Validates the modifier before applying BaseModifier and that modifier.</summary>
internal static class OriginalObjectModifierPipeline
{
    internal static bool TryApply(
        FrameworkObjectData modification,
        IOriginalObjectModifierSource source,
        IOriginalObjectModifierTarget target,
        ApplyReport report)
    {
        if (report == null)
            throw new ArgumentNullException(nameof(report));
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
        if (source == null || target == null)
        {
            report.ErrorKey(
                ReportCodes.OriginalObjectApplyFailed,
                location,
                "Original Object live projection is unavailable.",
                LocalizationKeys.ReportMessageOriginalLiveProjectionUnavailable);
            return false;
        }

        IOriginalObjectModifier modifier;
        string resolutionError;
        try
        {
            if (!source.TryCreate(modification.Type, out modifier, out resolutionError))
            {
                if (!string.IsNullOrEmpty(resolutionError))
                {
                    report.ErrorKey(
                        ReportCodes.OriginalObjectModifierUnavailable,
                        location,
                        "Modifier '" + modification.Type + "' is unavailable: "
                            + resolutionError
                            + "; the Original Object modification was not applied.",
                        LocalizationKeys.ReportMessageOriginalModifierUnavailableWithReason,
                        modification.Type,
                        resolutionError);
                }
                else
                {
                    report.ErrorKey(
                        ReportCodes.OriginalObjectModifierUnavailable,
                        location,
                        "Modifier '" + modification.Type
                            + "' is unavailable; the Original Object modification was not applied.",
                        LocalizationKeys.ReportMessageOriginalModifierUnavailable,
                        modification.Type);
                }
                return false;
            }
        }
        catch (Exception exception)
        {
            report.ErrorKey(
                ReportCodes.OriginalObjectModifierUnavailable,
                location,
                "Modifier '" + modification.Type + "' could not be resolved: "
                    + exception.Message
                    + "; the Original Object modification was not applied.",
                LocalizationKeys.ReportMessageOriginalModifierUnresolved,
                modification.Type,
                exception.Message);
            return false;
        }

        if (modifier == null)
        {
            report.ErrorKey(
                ReportCodes.OriginalObjectModifierUnavailable,
                location,
                "Modifier '" + modification.Type
                    + "' is unavailable; the Original Object modification was not applied.",
                LocalizationKeys.ReportMessageOriginalModifierUnavailable,
                modification.Type);
            return false;
        }

        OriginalObjectLiveState before;
        try
        {
            before = target.CaptureState();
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

        try
        {
            target.ApplyBase(modification);
        }
        catch (Exception exception)
        {
            report.ErrorKey(
                ReportCodes.OriginalObjectApplyFailed,
                location,
                "BaseModifier failed; the transform was rolled back: " + exception.Message,
                LocalizationKeys.ReportMessageOriginalBaseModifierFailed,
                exception.Message);
            Restore(before, target, report, location);
            return false;
        }

        try
        {
            target.ApplyType(modifier, modification);
            return true;
        }
        catch (Exception exception)
        {
            report.ErrorKey(
                ReportCodes.OriginalObjectModifierFailed,
                location,
                "Modifier '" + modification.Type + "' failed; the live state was rolled back: " + exception.Message,
                LocalizationKeys.ReportMessageOriginalModifierFailed,
                modification.Type,
                exception.Message);
            Restore(before, target, report, location);
            return false;
        }
    }

    private static void Restore(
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
}