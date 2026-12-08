using System.Collections.Generic;

namespace Blasphemous.EditorMode.Components;

/// <summary>Outcome of one font-selection pass: the winner and what must be logged about it.</summary>
internal sealed class EditorFontSelection
{
    internal EditorFontSelection(
        EditorFontCandidate candidate,
        bool isFallback,
        IList<string> diagnostics)
    {
        Candidate = candidate;
        IsFallback = isFallback;
        Diagnostics = diagnostics ?? [];
    }

    /// <summary>The font the widget should apply.</summary>
    internal EditorFontCandidate Candidate { get; }

    /// <summary>
    /// True when the candidate is the recorded last resort rather than a candidate whose coverage
    /// probe succeeded.
    /// </summary>
    internal bool IsFallback { get; }

    /// <summary>
    /// Messages the caller must log, in probe order. Empty means the first probed candidate covered
    /// the sample, so nothing was skipped or forced.
    /// </summary>
    internal IList<string> Diagnostics { get; }
}