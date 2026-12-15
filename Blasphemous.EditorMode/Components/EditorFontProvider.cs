using Blasphemous.Framework.UI;
using Blasphemous.ModdingAPI;
using Framework.Managers;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Blasphemous.EditorMode.Components;

/// <summary>
/// Probes, selects, and caches the editor font for the game's current language.
/// </summary>
/// <remarks>
/// For Chinese the candidates are probed in the documented order: the UI framework's Arial font, a
/// dynamic font built from operating-system Chinese families, then the game's own
/// <c>MSJhengHei</c> asset with an error logged. Every other language keeps the Blasphemous pixel
/// font. The last applied language is remembered so a language switch re-runs selection, and the
/// last applied font is reused so a steady language never re-probes. A missing framework font, a
/// failed dynamic font, or a failed game lookup degrades to the next candidate and is logged; none
/// of them throws.
/// </remarks>
internal sealed class EditorFontProvider : IEditorFontProvider
{
    private const int DynamicFontSize = 16;
    private const string PixelFontFamily = "Blasphemous";
    private const string ArialFontFamily = "Arial";
    private const string DynamicFontFamily = "Microsoft YaHei";
    private const string GameChineseFontFamily = "MSJhengHei";
    private const string GameChineseLanguageName = "Chinese";

    private static readonly string[] ChineseOperatingSystemFamilies =
    [
        "Microsoft YaHei",
        "SimSun",
        "SimHei",
        "NSimSun",
    ];

    private Font _dynamicFont;
    private Font _selectedFont;
    private string _selectedLanguage;
    private bool _languageReadFailureLogged;

    /// <inheritdoc />
    public string CurrentLanguageCode
    {
        get
        {
            try
            {
                LocalizationManager localization = Core.Localization;
                return localization == null ? null : localization.GetCurrentLanguageCode();
            }
            catch (Exception exception)
            {
                if (!_languageReadFailureLogged)
                {
                    _languageReadFailureLogged = true;
                    ModLog.Warn(
                        "The game language could not be read for editor text: "
                        + exception.GetType().Name + ": " + exception.Message);
                }

                return null;
            }
        }
    }

    /// <inheritdoc />
    public Font ResolveCurrentFont()
    {
        string language = CurrentLanguageCode;
        if (_selectedFont != null
            && string.Equals(language, _selectedLanguage, StringComparison.Ordinal))
        {
            return _selectedFont;
        }

        Font font = SelectFont(language);
        if (font == null)
            return null;

        _selectedLanguage = language;
        _selectedFont = font;
        return font;
    }

    private Font SelectFont(string language)
    {
        List<EditorFontCandidate> candidates = [];
        Dictionary<string, Font> fonts = new(StringComparer.Ordinal);
        if (EditorFontSelectionPolicy.IsChineseLanguage(language))
        {
            AddCandidate(
                candidates,
                fonts,
                EditorFontSourceKind.FrameworkArialFont,
                ArialFontFamily,
                TryFrameworkArialFont());
            AddCandidate(
                candidates,
                fonts,
                EditorFontSourceKind.DynamicOperatingSystemFont,
                DynamicFontFamily,
                TryDynamicOperatingSystemFont());
            AddCandidate(
                candidates,
                fonts,
                EditorFontSourceKind.GameChineseFont,
                GameChineseFontFamily,
                TryGameChineseFont());
        }
        else
        {
            AddCandidate(
                candidates,
                fonts,
                EditorFontSourceKind.PixelFont,
                PixelFontFamily,
                TryPixelFont());
        }

        EditorFontSelection selection = EditorFontSelectionPolicy.Select(
            language,
            candidates,
            new FontCoverageProbe(fonts));
        if (selection == null)
        {
            ModLog.Error(
                "Editor Mode found no font for language '" + (language ?? "<none>")
                + "'; the widget keeps the font it already uses.");
            return null;
        }

        for (int index = 0; index < selection.Diagnostics.Count; index++)
            ModLog.Warn(selection.Diagnostics[index]);

        if (selection.IsFallback)
        {
            ModLog.Error(
                "Editor Mode fell back to the game's own font '" + selection.Candidate.FamilyName
                + "' for language '" + language
                + "'; Chinese editor text may render with missing glyphs.");
        }

        fonts.TryGetValue(selection.Candidate.FamilyName, out Font selected);
        return selected;
    }

    private static void AddCandidate(
        IList<EditorFontCandidate> candidates,
        IDictionary<string, Font> fonts,
        EditorFontSourceKind kind,
        string familyName,
        Font font)
    {
        if (font == null)
            return;

        candidates.Add(new EditorFontCandidate(kind, familyName));
        fonts[familyName] = font;
    }

    private static Font TryPixelFont()
    {
        Fonts frameworkFonts = ReadFrameworkFonts();
        Font font = frameworkFonts == null ? null : frameworkFonts.Blasphemous;
        return font ?? BuiltInFont();
    }

    private static Font TryFrameworkArialFont()
    {
        Fonts frameworkFonts = ReadFrameworkFonts();
        Font font = frameworkFonts == null ? null : frameworkFonts.Arial;
        if (font == null)
        {
            ModLog.Warn(
                "The UI framework Arial font is unavailable; Chinese editor text tries the next "
                + "candidate.");
        }

        return font;
    }

    private static Fonts ReadFrameworkFonts()
    {
        try
        {
            return UIModder.Fonts;
        }
        catch (Exception exception)
        {
            ModLog.Warn(
                "The UI framework fonts are unavailable: "
                + exception.GetType().Name + ": " + exception.Message);
            return null;
        }
    }

    private static Font BuiltInFont()
    {
        try
        {
            return Resources.GetBuiltinResource<Font>("Arial.ttf");
        }
        catch (Exception exception)
        {
            ModLog.Error(
                "The built-in Arial font is unavailable: "
                + exception.GetType().Name + ": " + exception.Message);
            return null;
        }
    }

    private Font TryDynamicOperatingSystemFont()
    {
        if (_dynamicFont != null)
            return _dynamicFont;

        try
        {
            _dynamicFont = Font.CreateDynamicFontFromOSFont(
                ChineseOperatingSystemFamilies,
                DynamicFontSize);
        }
        catch (Exception exception)
        {
            ModLog.Warn(
                "A dynamic Chinese font could not be created: "
                + exception.GetType().Name + ": " + exception.Message);
            _dynamicFont = null;
        }

        if (_dynamicFont == null)
        {
            ModLog.Warn(
                "No operating-system Chinese font is available; Chinese editor text tries the "
                + "game's own font.");
        }

        return _dynamicFont;
    }

    private static Font TryGameChineseFont()
    {
        try
        {
            LocalizationManager localization = Core.Localization;
            return localization == null
                ? null
                : localization.GetFontByLanguageName(GameChineseLanguageName);
        }
        catch (Exception exception)
        {
            ModLog.Warn(
                "The game's own Chinese font could not be resolved: "
                + exception.GetType().Name + ": " + exception.Message);
            return null;
        }
    }

    private sealed class FontCoverageProbe : IFontCoverageProbe
    {
        private readonly IDictionary<string, Font> _fonts;

        internal FontCoverageProbe(IDictionary<string, Font> fonts)
        {
            _fonts = fonts;
        }

        public bool Covers(string familyName, string characters)
        {
            if (string.IsNullOrEmpty(familyName) || string.IsNullOrEmpty(characters))
                return false;

            if (_fonts == null
                || !_fonts.TryGetValue(familyName, out Font font)
                || font == null)
            {
                return false;
            }

            if (font.dynamic)
                font.RequestCharactersInTexture(characters, DynamicFontSize);

            for (int index = 0; index < characters.Length; index++)
            {
                if (!font.HasCharacter(characters[index]))
                    return false;
            }

            return true;
        }
    }
}