using System;

namespace Blasphemous.EditorMode.Localization;

/// <summary>
/// The single rule that turns a failed lookup into display text a player may see.
/// </summary>
/// <remarks>
/// ADR-0009 (<c>docs/adr/0009-localize-editor-gui-through-moddingapi.md</c>) fixes the terminal
/// behaviour of the chain: a missing key degrades through the handler - current language, then the
/// registered default language - the handler logs an error, and the drawn text is its literal
/// <c>LOC_ERROR</c>; the seam never throws. This type therefore owns exactly one placeholder
/// constant, and that constant is the handler's own failure literal, so the screen and the error
/// log an operator reads agree. The handler's <c>LOC_ERROR</c> answer is already the placeholder and
/// passes through untouched; a null or empty answer, an answer that repeats the key, and a lookup
/// that throws are normalized to the same literal, so no path can draw a raw key.
/// </remarks>
internal static class EditorLocalizationFallback
{
    /// <summary>
    /// Text drawn when a key cannot be resolved: the ModdingAPI handler's own failure literal.
    /// </summary>
    internal const string MissingText = "LOC_ERROR";

    /// <summary>Normalizes one lookup answer into text that is safe to draw.</summary>
    internal static string Sanitize(string key, string text)
    {
        if (string.IsNullOrEmpty(text))
            return MissingText;

        if (!string.IsNullOrEmpty(key) && string.Equals(text, key, StringComparison.Ordinal))
            return MissingText;

        return text;
    }
}