using Blasphemous.EditorMode.Diagnostics;
using Blasphemous.EditorMode.Localization;

namespace Blasphemous.EditorMode.Editing;

/// <summary>Drawn names of the provenance classes an Original Object snapshot can carry.</summary>
/// <remarks>
/// <para>
/// Provenance stays identity: the report code, the location, and the English log message keep naming
/// the enum member. Only the sentence the player reads draws a name, and that name resolves from the
/// localization seam when the sentence is composed, so a language change redraws the same report in
/// the new language instead of leaving the name captured at publish time.
/// </para>
/// <para>
/// Every member owns one key. A member this mapping does not know keeps no key, so the slot draws
/// <see cref="EditorLocalizationFallback.MissingText"/> instead of the enum spelling.
/// </para>
/// </remarks>
internal static class OriginalObjectProvenanceText
{
    /// <summary>Localization key of the drawn name of <paramref name="provenance"/>, or null.</summary>
    internal static string KeyOf(OriginalObjectProvenance provenance)
    {
        switch (provenance)
        {
            case OriginalObjectProvenance.Baseline:
                return LocalizationKeys.ReportProvenanceBaseline;
            case OriginalObjectProvenance.LevelFramework:
                return LocalizationKeys.ReportProvenanceLevelFramework;
            case OriginalObjectProvenance.EditorMode:
                return LocalizationKeys.ReportProvenanceEditorMode;
            case OriginalObjectProvenance.LevelFrameworkExtended:
                return LocalizationKeys.ReportProvenanceLevelFrameworkExtended;
            case OriginalObjectProvenance.ThirdParty:
                return LocalizationKeys.ReportProvenanceThirdParty;
            case OriginalObjectProvenance.PostBaseline:
                return LocalizationKeys.ReportProvenancePostBaseline;
            case OriginalObjectProvenance.Clone:
                return LocalizationKeys.ReportProvenanceClone;
            case OriginalObjectProvenance.Unknown:
                return LocalizationKeys.ReportProvenanceUnknown;
            default:
                return null;
        }
    }

    /// <summary>Report slot that draws the name of <paramref name="provenance"/> when composed.</summary>
    internal static ReportTextArgument DrawnName(OriginalObjectProvenance provenance)
    {
        return ReportTextArgument.Keyed(KeyOf(provenance));
    }
}