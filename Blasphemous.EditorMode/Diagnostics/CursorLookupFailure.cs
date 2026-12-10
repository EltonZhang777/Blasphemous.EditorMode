using Blasphemous.EditorMode.Localization;
using System;

namespace Blasphemous.EditorMode.Diagnostics;

/// <summary>
/// One failed Placement hit test at the editor cursor, in the form the report draws.
/// </summary>
/// <remarks>
/// <para>
/// The readiness guard belongs to the editor, so its drawn body is the shipped keyed sentence and
/// its diagnostic detail is kept only for the log. A detail produced by the runtime hit test is
/// data from another component: it stays exactly as produced, but the drawn body is a translated
/// frame that carries that detail as a positional slot instead of drawing the detail as the whole
/// sentence.
/// </para>
/// <para>
/// A failure adds its entry under the report code and location the cursor action already uses, so
/// report identity does not change with the wording.
/// </para>
/// </remarks>
internal readonly struct CursorLookupFailure
{
    private CursorLookupFailure(string detail, bool notReady)
    {
        Detail = detail;
        IsNotReady = notReady;
    }

    /// <summary>Diagnostic detail the report logs, or null when the hit test failed without one.</summary>
    internal string Detail { get; }

    /// <summary>Whether the detail is the editor-authored readiness guard rather than runtime text.</summary>
    internal bool IsNotReady { get; }

    /// <summary>Whether the hit test produced a diagnostic the report should record.</summary>
    internal bool HasDetail { get { return !string.IsNullOrEmpty(Detail); } }

    /// <summary>Records that the runtime factory or the placement manager is missing.</summary>
    internal static CursorLookupFailure NotReady()
    {
        return new CursorLookupFailure("Placement editing is not ready.", true);
    }

    /// <summary>Records the runtime hit test's own diagnostic detail.</summary>
    /// <param name="detail">Detail exactly as the runtime hit test produced it.</param>
    internal static CursorLookupFailure Runtime(string detail)
    {
        return new CursorLookupFailure(detail, false);
    }

    /// <summary>
    /// Adds this failure to <paramref name="report"/> under <paramref name="code"/> and
    /// <paramref name="location"/>.
    /// </summary>
    /// <remarks>
    /// The readiness guard draws the keyed sentence that already ships and never draws its English
    /// detail. A runtime detail is drawn as the single slot of the translated frame, so a
    /// translated sentence owns the wording while the detail stays exactly as the code produced
    /// it. A failure with no detail records nothing.
    /// </remarks>
    internal void AddTo(ApplyReport report, string code, string location)
    {
        if (report == null)
            throw new ArgumentNullException(nameof(report));

        if (IsNotReady)
        {
            report.ErrorKey(code, location, Detail, LocalizationKeys.ReportMessagePlacementNotReady);
            return;
        }

        if (HasDetail)
        {
            report.ErrorKey(
                code,
                location,
                Detail,
                LocalizationKeys.ReportMessageCursorLookupFailed,
                Detail);
        }
    }
}