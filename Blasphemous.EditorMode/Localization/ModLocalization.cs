using System;

namespace Blasphemous.EditorMode.Localization;

/// <summary>
/// Adapts the ModdingAPI localization handler to <see cref="IEditorLocalization"/>.
/// </summary>
/// <remarks>
/// The mod binds <c>BlasMod.LocalizationHandler.Localize</c> here when it initializes its editor.
/// The handler's own answer for a key it cannot resolve is the literal <c>LOC_ERROR</c>, and
/// ADR-0009 makes that literal the drawn placeholder, so it passes through unchanged. A null
/// function means the handler is unavailable because the mod ran without ModdingAPI; the adapter
/// then answers with that same <see cref="EditorLocalizationFallback.MissingText"/> literal instead
/// of throwing, so a missing handler and a missing key look the same on screen. Binding the handler
/// as a function rather than as a handler reference keeps this adapter free of the ModdingAPI and
/// engine assemblies, so the test project can construct and fake it directly.
/// </remarks>
internal sealed class ModLocalization : IEditorLocalization
{
    /// <summary>Language section the localization file registers as its default.</summary>
    /// <remarks>
    /// The handler loads this section as the fallback for every language that has no entry, so it
    /// must name the complete section that ships in <c>resources/localization/Editor Mode.txt</c>.
    /// </remarks>
    internal const string DefaultLanguage = "en";

    private readonly Func<string, string> _localize;

    /// <summary>Adapts one localization function; null means the handler is unavailable.</summary>
    internal ModLocalization(Func<string, string> localize)
    {
        _localize = localize;
    }

    /// <inheritdoc />
    public string Localize(string key)
    {
        if (_localize == null || string.IsNullOrEmpty(key))
            return EditorLocalizationFallback.MissingText;

        try
        {
            return EditorLocalizationFallback.Sanitize(key, _localize(key));
        }
        catch (Exception)
        {
            return EditorLocalizationFallback.MissingText;
        }
    }
}