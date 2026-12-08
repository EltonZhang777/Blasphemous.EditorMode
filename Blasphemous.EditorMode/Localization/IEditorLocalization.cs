namespace Blasphemous.EditorMode.Localization;

/// <summary>
/// Resolves one Editor UI Text key into the text the widget should draw right now.
/// </summary>
/// <remarks>
/// This seam carries no Unity type: it only turns a key into display text. Keeping it that way is
/// what lets the widget resolve text during a refresh pass instead of capturing it while it builds
/// its components, and what lets a test fake it without referencing an engine assembly.
/// Implementations must never throw and must never answer with a null, empty, or raw-key result;
/// <see cref="EditorLocalizationFallback"/> is the single rule every answer is written through, and
/// the placeholder it draws is the ModdingAPI handler's own <c>LOC_ERROR</c> literal, so a missing
/// key looks the same on screen as it does in the handler's error log.
/// </remarks>
internal interface IEditorLocalization
{
    /// <summary>Resolves one localization key into the text to draw.</summary>
    string Localize(string key);
}