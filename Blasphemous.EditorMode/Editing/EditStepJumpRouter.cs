using Blasphemous.EditorMode.Diagnostics;
using System;

namespace Blasphemous.EditorMode.Editing;

/// <summary>
/// Routes one jump to an edit step as one reported operation: exactly one
/// <see cref="ApplyReport"/> is created here, routed once through the active page, and published
/// once, so a long jump does not publish one report per step.
/// </summary>
internal sealed class EditStepJumpRouter
{
    internal const string Operation = "Jump to edit step";

    private readonly Func<EditorPageController> _pages;
    private readonly Action<string, ApplyReport> _publish;

    internal EditStepJumpRouter(
        Func<EditorPageController> pages,
        Action<string, ApplyReport> publish)
    {
        _pages = pages ?? throw new ArgumentNullException(nameof(pages));
        _publish = publish ?? throw new ArgumentNullException(nameof(publish));
    }

    /// <summary>
    /// Moves the active page's edit history cursor to <paramref name="index"/> and publishes the
    /// one report that describes the whole jump. A failing step stops the jump at the last
    /// successful step, leaves the recorded steps intact, and reports the failure in that same
    /// report; the state restored across the steps that ran is best effort rather than atomic.
    /// </summary>
    internal bool TryJumpTo(int index)
    {
        EditorPageController pages = _pages();
        ApplyReport report = new();
        bool result = pages != null && pages.TryJumpTo(index, report);
        _publish(Operation, report);
        return result;
    }
}