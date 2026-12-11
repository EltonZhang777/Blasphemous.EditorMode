using System;

namespace Blasphemous.EditorMode.Components;

/// <summary>
/// Tracks the language code the widget last rendered and decides when an observed change requires
/// the widget's composition refresh.
/// </summary>
/// <remarks>
/// <para>
/// Registered labels resolve on every refresh pass, but the status paragraph, the catalog details,
/// the availability reason, the page counter, and the Original Objects surface are composed from
/// live editor state inside <c>RefreshCore</c>. A language change therefore becomes visible on those
/// surfaces only when that composition runs again, which is why the change is detected here and
/// handled by one refresh rather than by a label pass alone.
/// </para>
/// <para>
/// The comparison is ordinal, because language codes are identifiers and a casing difference is a
/// different code. The state is marked only by the render pass that actually resolved text, so the
/// second observation of a code that was already applied answers false: a repeated refresh is a
/// no-op and cannot recurse through itself. This type carries no Unity type, so the decision is
/// exercised by the test project without an engine reference.
/// </para>
/// </remarks>
internal sealed class EditorLanguageRefreshState
{
    private string _appliedLanguageCode;

    /// <summary>The language code the last render pass applied, or null before the first pass.</summary>
    internal string AppliedLanguageCode => _appliedLanguageCode;

    /// <summary>Whether the observed code differs from the code the last render pass applied.</summary>
    internal bool RequiresRefresh(string currentLanguageCode)
    {
        return !string.Equals(currentLanguageCode, _appliedLanguageCode, StringComparison.Ordinal);
    }

    /// <summary>Records the code a render pass resolved, so the same code no longer refreshes.</summary>
    internal void MarkApplied(string currentLanguageCode)
    {
        _appliedLanguageCode = currentLanguageCode;
    }
}