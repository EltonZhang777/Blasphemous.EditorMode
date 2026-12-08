namespace Blasphemous.EditorMode.Components;

/// <summary>
/// One font the editor may use, named so the pure selection policy can probe it and the Unity
/// provider can map the winner back to its font asset.
/// </summary>
internal sealed class EditorFontCandidate
{
    internal EditorFontCandidate(EditorFontSourceKind kind, string familyName)
    {
        Kind = kind;
        FamilyName = familyName;
    }

    /// <summary>Which source supplied this candidate.</summary>
    internal EditorFontSourceKind Kind { get; }

    /// <summary>Family or asset name used for probing and for the selection log.</summary>
    internal string FamilyName { get; }
}