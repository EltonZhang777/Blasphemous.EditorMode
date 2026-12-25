namespace Blasphemous.EditorMode.Components;

/// <summary>
/// Answers whether one font candidate can actually draw a sample of characters.
/// </summary>
/// <remarks>
/// The probe is expressed without a Unity font type so the selection order and its fallback
/// branches can be tested through a fake. The Unity implementation lives in
/// <see cref="EditorFontProvider"/> and asks the engine font asset itself.
/// </remarks>
internal interface IFontCoverageProbe
{
    /// <summary>True when the named candidate covers every character of the sample.</summary>
    bool Covers(string familyName, string characters);
}