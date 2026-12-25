using Blasphemous.EditorMode.Content;
using Blasphemous.EditorMode.Diagnostics;
using Blasphemous.EditorMode.Localization;

namespace Blasphemous.EditorMode.Editing;

/// <summary>Shared validation rules for import and runtime edits.</summary>
internal static class PlacementValidation
{
    internal static bool Validate(
        PlacementRecord placement,
        CreatorMetadata creator,
        ApplyReport report)
    {
        if (placement == null || creator == null)
        {
            report.ErrorKey(ReportCodes.PlacementInvalid, placement == null ? "$" : placement.Id, "Placement or creator is invalid.", LocalizationKeys.ReportMessagePlacementOrCreatorInvalid);
            return false;
        }

        bool valid = true;
        if (!HasTransform(creator.TransformCapabilities, TransformCapabilities.Position)
            && !IsZero(placement.Transform.PositionX, placement.Transform.PositionY, placement.Transform.PositionZ))
        {
            report.ErrorKey(ReportCodes.TransformUnsupported, placement.Id, "Creator does not support position editing.", LocalizationKeys.ReportMessageCreatorNoPositionEditing);
            valid = false;
        }
        if (!HasTransform(creator.TransformCapabilities, TransformCapabilities.Rotation)
            && !IsZero(placement.Transform.RotationX, placement.Transform.RotationY, placement.Transform.RotationZ))
        {
            report.ErrorKey(ReportCodes.TransformUnsupported, placement.Id, "Creator does not support rotation editing.", LocalizationKeys.ReportMessageCreatorNoRotationEditing);
            valid = false;
        }
        if (!HasTransform(creator.TransformCapabilities, TransformCapabilities.Scale)
            && !IsOne(placement.Transform.ScaleX, placement.Transform.ScaleY, placement.Transform.ScaleZ))
        {
            report.ErrorKey(ReportCodes.TransformUnsupported, placement.Id, "Creator does not support scale editing.", LocalizationKeys.ReportMessageCreatorNoScaleEditing);
            valid = false;
        }

        return valid;
    }

    internal static bool ValidateTransform(
        PlacementTransform transform,
        CreatorMetadata creator,
        string location,
        ApplyReport report)
    {
        if (!ValidateFiniteTransform(transform, location, report))
            return false;

        return Validate(
            new PlacementRecord(
                "validation",
                creator.Type,
                transform,
                [],
                PlacementOwnership.EditableOverlayPlacement),
            creator,
            report);
    }

    internal static bool ValidateFiniteTransform(
        PlacementTransform transform,
        string location,
        ApplyReport report)
    {
        if (transform == null)
        {
            report.ErrorKey(ReportCodes.TransformInvalid, location, "Transform is required.", LocalizationKeys.ReportMessageTransformRequired);
            return false;
        }

        if (!AreFinite(
            transform.PositionX,
            transform.PositionY,
            transform.PositionZ,
            transform.RotationX,
            transform.RotationY,
            transform.RotationZ,
            transform.ScaleX,
            transform.ScaleY,
            transform.ScaleZ))
        {
            report.ErrorKey(ReportCodes.TransformInvalid, location, "Transform values must be finite.", LocalizationKeys.ReportMessageTransformFiniteRequired);
            return false;
        }

        return true;
    }

    internal static bool ValidateCondition(
        string condition,
        string location,
        ApplyReport report)
    {
        if (string.IsNullOrEmpty(condition) || condition.Trim().Length == 0)
        {
            return true;
        }

        int colon = condition.IndexOf(':');
        if (colon <= 0 || colon == condition.Length - 1)
        {
            report.ErrorKey(ReportCodes.ConditionInvalid, location, "Condition must use flag:<id>, penitence:<id>, or gamemode:<id>.", LocalizationKeys.ReportMessageConditionFormat);
            return false;
        }

        string kind = condition.Substring(0, colon);
        if (kind != "flag" && kind != "penitence" && kind != "gamemode")
        {
            report.ErrorKey(ReportCodes.ConditionInvalid, location, "Unsupported condition kind: " + kind, LocalizationKeys.ReportMessageConditionKindUnsupported, kind);
            return false;
        }
        if (condition.Substring(colon + 1).Trim().Length == 0)
        {
            report.ErrorKey(ReportCodes.ConditionInvalid, location, "Condition value cannot be blank.", LocalizationKeys.ReportMessageConditionValueBlank);
            return false;
        }

        return true;
    }

    internal static bool ValidateProperties(
        PlacementRecord placement,
        CreatorMetadata creator,
        ApplyReport report)
    {
        bool valid = true;
        foreach (string property in placement.Properties)
        {
            if (creator.TryValidateProperty(property, out string error))
                continue;

            report.ErrorKey(
                ReportCodes.PropertyUnsupported,
                placement.Id,
                "Creator does not support property '" + property + "': " + error,
                LocalizationKeys.ReportMessageCreatorPropertyUnsupported,
                property,
                error);
            valid = false;
        }

        return valid;
    }

    private static bool HasTransform(TransformCapabilities value, TransformCapabilities flag)
    {
        return (value & flag) == flag;
    }

    private static bool IsZero(float x, float y, float z)
    {
        return x == 0f && y == 0f && z == 0f;
    }

    private static bool IsOne(float x, float y, float z)
    {
        return x == 1f && y == 1f && z == 1f;
    }

    private static bool AreFinite(params float[] values)
    {
        foreach (float value in values)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                return false;
            }
        }

        return true;
    }
}