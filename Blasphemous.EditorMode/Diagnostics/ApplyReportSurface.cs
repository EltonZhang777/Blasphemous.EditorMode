using Blasphemous.EditorMode.Localization;
using System;

namespace Blasphemous.EditorMode.Diagnostics;

/// <summary>Last report exposed to the editor UI without changing the domain result.</summary>
internal sealed class ApplyReportSurface
{
    private readonly IEditorLocalization _localization;

    /// <summary>Creates a surface without a localization seam; the UI text degrades to the placeholder.</summary>
    internal ApplyReportSurface()
        : this(null)
    {
    }

    /// <summary>Creates a surface whose UI text resolves through <paramref name="localization"/>.</summary>
    internal ApplyReportSurface(IEditorLocalization localization)
    {
        _localization = localization;
    }

    internal ApplyReport LastReport { get; private set; }
    internal string LastOperation { get; private set; }

    /// <summary>
    /// Localized last-report line, composed on every read so a language change redraws the same
    /// report instead of leaving text captured when it was published.
    /// </summary>
    internal string UiText
    {
        get
        {
            return LastReport == null
                ? string.Empty
                : ApplyReportUiTextComposer.Compose(_localization, LastOperation, LastReport);
        }
    }

    internal string ActionableMessage { get; private set; }
    internal bool HasActionableMessage { get { return !string.IsNullOrEmpty(ActionableMessage); } }

    internal void Clear()
    {
        LastReport = null;
        LastOperation = null;
        ActionableMessage = null;
    }

    internal bool ClearOperation(string operation)
    {
        if (!string.Equals(LastOperation, operation, StringComparison.Ordinal))
        {
            return false;
        }

        Clear();
        return true;
    }

    internal void Publish(string operation, ApplyReport report)
    {
        LastReport = report ?? throw new ArgumentNullException(nameof(report));
        LastOperation = operation;
        ActionableMessage = null;
        string warningMessage = null;
        foreach (ApplyReportEntry entry in report.Entries)
        {
            if (entry.Severity == ApplySeverity.Info)
            {
                continue;
            }

            string message = "[" + entry.Code + "] " + entry.Message;
            if (entry.Severity == ApplySeverity.Error)
            {
                ActionableMessage = message;
                break;
            }

            warningMessage ??= message;
        }

        ActionableMessage ??= warningMessage;
    }
}

/// <summary>Publishes one exact report to both the log and UI surfaces.</summary>
internal sealed class ApplyReportPublisher
{
    private readonly ApplyReportSurface _surface;
    private readonly Action<ApplySeverity, string> _log;

    internal ApplyReportPublisher(
        ApplyReportSurface surface,
        Action<ApplySeverity, string> log)
    {
        _surface = surface ?? throw new ArgumentNullException(nameof(surface));
        _log = log;
    }

    internal ApplyReportSurface Surface { get { return _surface; } }

    internal void Publish(string operation, ApplyReport report)
    {
        _surface.Publish(operation, report);
        if (_log == null)
        {
            return;
        }

        _log(
            report.HasErrors ? ApplySeverity.Error : report.IsPartial ? ApplySeverity.Warning : ApplySeverity.Info,
            report.ToSummary(operation));

        foreach (ApplyReportEntry entry in report.Entries)
        {
            _log(entry.Severity, string.Format(
                "[{0}] {1} {2}: {3}",
                entry.Severity,
                entry.Code,
                entry.Location,
                entry.Message));
        }
    }
}