using UnityEngine;

namespace Blasphemous.EditorMode.Components;

/// <summary>
/// Chooses the one font every editor text component uses for the game's current language.
/// </summary>
/// <remarks>
/// This is the only seam that carries a Unity font type, which is why it is separate from
/// <see cref="Blasphemous.EditorMode.Localization.IEditorLocalization"/>: the test project keeps no
/// engine reference, and the selection order behind this seam is tested through
/// <see cref="IFontCoverageProbe"/> instead.
/// </remarks>
internal interface IEditorFontProvider
{
    /// <summary>The game's current language code, as the font and text decisions see it.</summary>
    string CurrentLanguageCode { get; }

    /// <summary>
    /// Returns the font the widget should use now, re-probing when the language changed, or null
    /// when no candidate is obtainable at all.
    /// </summary>
    Font ResolveCurrentFont();
}