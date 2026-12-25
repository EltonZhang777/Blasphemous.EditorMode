namespace Blasphemous.EditorMode.Components;

/// <summary>
/// A place one label text can be written, expressed without any Unity type.
/// </summary>
/// <remarks>
/// The widget registers its labels as a key plus a target instead of capturing the text while it
/// builds them, so a refresh pass can write the text again after the game language changes. Keeping
/// this interface free of engine types is what lets the registry be tested without Unity.
/// </remarks>
internal interface ITextLabelTarget
{
    /// <summary>Writes the resolved text into the target.</summary>
    void SetLabelText(string text);
}