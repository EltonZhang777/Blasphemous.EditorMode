namespace Blasphemous.EditorMode.Components;

/// <summary>Where one candidate editor font comes from.</summary>
internal enum EditorFontSourceKind
{
    /// <summary>The Blasphemous pixel font, used by every non-Chinese language.</summary>
    PixelFont = 0,

    /// <summary>The UI framework's Arial font, the first Chinese candidate.</summary>
    FrameworkArialFont = 1,

    /// <summary>A dynamic font built from operating-system Chinese families.</summary>
    DynamicOperatingSystemFont = 2,

    /// <summary>The game's own Chinese font asset, the recorded last resort.</summary>
    GameChineseFont = 3,
}