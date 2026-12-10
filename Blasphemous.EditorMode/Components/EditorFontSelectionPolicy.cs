using System;
using System.Collections.Generic;

namespace Blasphemous.EditorMode.Components;

/// <summary>
/// Decides which font source serves the editor widget for one game language.
/// </summary>
/// <remarks>
/// Non-Chinese languages keep the Blasphemous pixel font. A Chinese language is probed in the
/// documented order - the UI framework's Arial font, then a dynamic font built from
/// operating-system families - and the game's own Chinese font is the last resort, chosen only when
/// nothing better covers the sample and recorded as a fallback instead of being used silently. The
/// sample deliberately contains characters the game's subset font lacks, so a font that cannot draw
/// the editor wording is never treated as a coverage success. This class carries no Unity type.
/// </remarks>
internal static class EditorFontSelectionPolicy
{
    /// <summary>
    /// Characters every Chinese candidate must draw. They come from words the editor wording needs
    /// and out of the game's own subset, so a probe against it separates a real CJK face from the
    /// pixel font and from the subset asset.
    /// </summary>
    internal const string CoverageSample = "撤销检查诊断详情重叠兼容剪贴板鼠标筛选注册";

    /// <summary>True when the game language code selects Chinese text.</summary>
    internal static bool IsChineseLanguage(string languageCode)
    {
        if (string.IsNullOrEmpty(languageCode))
            return false;

        return languageCode.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Selects the font candidate for a language, or null when the language has no usable
    /// candidate at all.
    /// </summary>
    internal static EditorFontSelection Select(
        string languageCode,
        IList<EditorFontCandidate> candidates,
        IFontCoverageProbe probe)
    {
        if (!IsChineseLanguage(languageCode))
        {
            EditorFontCandidate pixelFont = Find(candidates, EditorFontSourceKind.PixelFont);
            return pixelFont == null
                ? null
                : new EditorFontSelection(pixelFont, false, []);
        }

        List<string> diagnostics = [];
        EditorFontCandidate lastResort = null;
        if (candidates != null)
        {
            for (int index = 0; index < candidates.Count; index++)
            {
                EditorFontCandidate candidate = candidates[index];
                if (candidate == null || candidate.Kind == EditorFontSourceKind.PixelFont)
                    continue;

                if (candidate.Kind == EditorFontSourceKind.GameChineseFont)
                {
                    lastResort = candidate;
                    continue;
                }

                if (Covers(probe, candidate, diagnostics))
                    return new EditorFontSelection(candidate, false, diagnostics);
            }
        }

        if (lastResort == null)
            return null;

        diagnostics.Add(
            "No font candidate covers the Chinese editor sample; falling back to the game's own font '"
            + lastResort.FamilyName + "'.");
        return new EditorFontSelection(lastResort, true, diagnostics);
    }

    private static bool Covers(
        IFontCoverageProbe probe,
        EditorFontCandidate candidate,
        IList<string> diagnostics)
    {
        if (probe == null)
        {
            diagnostics.Add(
                "Font '" + candidate.FamilyName + "' was not probed because no coverage probe exists.");
            return false;
        }

        try
        {
            if (probe.Covers(candidate.FamilyName, CoverageSample))
                return true;

            diagnostics.Add(
                "Font '" + candidate.FamilyName
                + "' does not cover the Chinese editor sample; trying the next candidate.");
            return false;
        }
        catch (Exception exception)
        {
            diagnostics.Add(
                "Font '" + candidate.FamilyName + "' coverage probe failed with "
                + exception.GetType().Name + ": " + exception.Message);
            return false;
        }
    }

    private static EditorFontCandidate Find(
        IList<EditorFontCandidate> candidates,
        EditorFontSourceKind kind)
    {
        if (candidates == null)
            return null;

        for (int index = 0; index < candidates.Count; index++)
        {
            EditorFontCandidate candidate = candidates[index];
            if (candidate != null && candidate.Kind == kind)
                return candidate;
        }

        return null;
    }
}