using Blasphemous.EditorMode.Framework;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace Blasphemous.EditorMode.Diagnostics;

/// <summary>Severity used by import, edit, runtime, and export reports.</summary>
internal enum ApplySeverity
{
    Info,
    Warning,
    Error
}

/// <summary>One actionable result entry.</summary>
internal sealed class ApplyReportEntry
{
    internal ApplyReportEntry(
        ApplySeverity severity,
        string code,
        string location,
        string message,
        bool skipped)
        : this(severity, code, location, message, skipped, null, null)
    {
    }

    internal ApplyReportEntry(
        ApplySeverity severity,
        string code,
        string location,
        string message,
        bool skipped,
        string messageKey,
        object[] messageArguments)
    {
        Severity = severity;
        Code = code;
        Location = location;
        Message = message;
        Skipped = skipped;
        MessageKey = messageKey;
        MessageArguments = messageArguments ?? [];
    }

    internal ApplySeverity Severity { get; }
    internal string Code { get; }
    internal string Location { get; }
    internal string Message { get; }

    /// <summary>
    /// Localization key of the editor-authored message body, or null when <see cref="Message"/> is
    /// framework, dependency, or pure-logic text that stays untranslated.
    /// </summary>
    internal string MessageKey { get; }

    /// <summary>Positional arguments the message template supplies, in placeholder order.</summary>
    /// <remarks>
    /// An argument is either authored data drawn as its own text (a count, a room key, a framework
    /// diagnostic) or a <see cref="ReportTextArgument"/> slot that resolves through the
    /// localization seam when the sentence is drawn, so an identity value never reaches the player
    /// as its enum or stable-id spelling.
    /// </remarks>
    internal object[] MessageArguments { get; }

    internal bool Skipped { get; }
}

/// <summary>Shared report surface for nonfatal editor operations.</summary>
internal sealed class ApplyReport
{
    private readonly List<ApplyReportEntry> _entries = [];

    internal ReadOnlyCollection<ApplyReportEntry> Entries
    {
        get { return new ReadOnlyCollection<ApplyReportEntry>(_entries); }
    }

    internal int AppliedCount { get; private set; }
    internal int SkippedCount { get; private set; }

    internal int FailedCount
    {
        get
        {
            int count = 0;
            foreach (ApplyReportEntry entry in _entries)
            {
                if (entry.Severity == ApplySeverity.Error)
                {
                    count++;
                }
            }

            return count;
        }
    }

    internal int DiagnosticCount { get { return _entries.Count; } }

    internal bool HasErrors
    {
        get { return FailedCount > 0; }
    }

    internal bool IsPartial
    {
        get { return SkippedCount > 0 || _entries.Exists(entry => entry.Severity == ApplySeverity.Warning); }
    }

    internal void Applied()
    {
        AppliedCount++;
    }

    internal void Info(string code, string location, string message)
    {
        Add(ApplySeverity.Info, code, location, message, false);
    }

    internal void Warning(string code, string location, string message, bool skipped = false)
    {
        Add(ApplySeverity.Warning, code, location, message, skipped);
    }

    internal void Error(string code, string location, string message, bool skipped = true)
    {
        Add(ApplySeverity.Error, code, location, message, skipped);
    }

    /// <summary>
    /// Adds an informational entry whose drawn body resolves from a key at render time.
    /// </summary>
    /// <remarks>
    /// The English <paramref name="message"/> is retained for logs and for
    /// <see cref="ToSummary"/>, so a keyed entry does not change the domain result. Framework
    /// diagnostics, dependency text, and pure-logic <c>out string error</c> results keep using the
    /// string helpers above and stay untranslated by contract.
    /// </remarks>
    internal void InfoKey(
        string code,
        string location,
        string message,
        string messageKey,
        params object[] messageArguments)
    {
        Add(ApplySeverity.Info, code, location, message, false, messageKey, messageArguments);
    }

    /// <summary>Adds a warning entry whose drawn body resolves from a key at render time.</summary>
    internal void WarningKey(
        string code,
        string location,
        string message,
        string messageKey,
        params object[] messageArguments)
    {
        Add(ApplySeverity.Warning, code, location, message, false, messageKey, messageArguments);
    }

    /// <summary>Adds a warning entry with an explicit skipped flag and a keyed drawn body.</summary>
    internal void WarningKey(
        string code,
        string location,
        string message,
        bool skipped,
        string messageKey,
        params object[] messageArguments)
    {
        Add(ApplySeverity.Warning, code, location, message, skipped, messageKey, messageArguments);
    }

    /// <summary>Adds an error entry whose drawn body resolves from a key at render time.</summary>
    internal void ErrorKey(
        string code,
        string location,
        string message,
        string messageKey,
        params object[] messageArguments)
    {
        Add(ApplySeverity.Error, code, location, message, true, messageKey, messageArguments);
    }

    /// <summary>Adds an error entry with an explicit skipped flag and a keyed drawn body.</summary>
    internal void ErrorKey(
        string code,
        string location,
        string message,
        bool skipped,
        string messageKey,
        params object[] messageArguments)
    {
        Add(ApplySeverity.Error, code, location, message, skipped, messageKey, messageArguments);
    }

    /// <summary>
    /// Adds a warning whose body is a keyed editor sentence only when the runtime supplied no
    /// diagnostic of its own.
    /// </summary>
    /// <remarks>
    /// A runtime diagnostic is data from another component, so it stays exactly as produced. The
    /// editor-authored fallback is prose and resolves from <paramref name="messageKey"/> at render
    /// time; the English <paramref name="message"/> remains the log text.
    /// </remarks>
    internal void WarningFallbackKey(
        string code,
        string location,
        string message,
        string messageKey,
        string runtimeMessage)
    {
        if (string.IsNullOrEmpty(runtimeMessage))
        {
            WarningKey(code, location, message, messageKey);
        }
        else
        {
            Warning(code, location, runtimeMessage);
        }
    }

    /// <summary>Adds an error whose body is a keyed editor sentence only when runtime text is absent.</summary>
    internal void ErrorFallbackKey(
        string code,
        string location,
        string message,
        string messageKey,
        string runtimeMessage)
    {
        if (string.IsNullOrEmpty(runtimeMessage))
        {
            ErrorKey(code, location, message, messageKey);
        }
        else
        {
            Error(code, location, runtimeMessage);
        }
    }

    /// <summary>Adds a warning with an explicit skipped flag and a keyed editor fallback.</summary>
    internal void WarningFallbackKey(
        string code,
        string location,
        string message,
        bool skipped,
        string messageKey,
        string runtimeMessage)
    {
        if (string.IsNullOrEmpty(runtimeMessage))
        {
            WarningKey(code, location, message, skipped, messageKey);
        }
        else
        {
            Warning(code, location, runtimeMessage, skipped);
        }
    }

    /// <summary>Adds an error with an explicit skipped flag and a keyed editor fallback.</summary>
    internal void ErrorFallbackKey(
        string code,
        string location,
        string message,
        bool skipped,
        string messageKey,
        string runtimeMessage)
    {
        if (string.IsNullOrEmpty(runtimeMessage))
        {
            ErrorKey(code, location, message, skipped, messageKey);
        }
        else
        {
            Error(code, location, runtimeMessage, skipped);
        }
    }

    internal void MergeFrameworkDiagnostics(IEnumerable<FrameworkDiagnostic> diagnostics)
    {
        foreach (FrameworkDiagnostic diagnostic in diagnostics ?? [])
        {
            string code = ClassifyFrameworkDiagnostic(diagnostic.Message);
            if (diagnostic.Severity == FrameworkDiagnosticSeverity.Error)
            {
                Error(code, diagnostic.Location, diagnostic.Message);
            }
            else
            {
                Warning(code, diagnostic.Location, diagnostic.Message);
            }
        }
    }

    internal void MergeRetainedAdditionDiagnostics(IEnumerable<FrameworkDiagnostic> diagnostics)
    {
        foreach (FrameworkDiagnostic diagnostic in diagnostics ?? [])
        {
            string code = ClassifyFrameworkDiagnostic(diagnostic.Message);
            if (diagnostic.Severity == FrameworkDiagnosticSeverity.Error)
                Warning(code, diagnostic.Location, diagnostic.Message, skipped: true);
            else
                Info(code, diagnostic.Location, diagnostic.Message);
        }
    }

    internal void Merge(ApplyReport other)
    {
        if (other == null)
        {
            return;
        }

        foreach (ApplyReportEntry entry in other.Entries)
            Add(
                entry.Severity,
                entry.Code,
                entry.Location,
                entry.Message,
                entry.Skipped,
                entry.MessageKey,
                entry.MessageArguments);
        AppliedCount += other.AppliedCount;
    }

    internal void MergeDependencyDiagnostics(IEnumerable<DependencyDiagnostic> diagnostics)
    {
        foreach (DependencyDiagnostic diagnostic in diagnostics ?? [])
        {
            Error(
                diagnostic.Reason == DependencyFailureReason.Missing
                    ? ReportCodes.DependencyMissing
                    : ReportCodes.DependencyVersion,
                diagnostic.Id,
                diagnostic.Message);
        }
    }

    internal string ToSummary(string operation)
    {
        string status = HasErrors ? "failed" : IsPartial ? "partial" : "passed";
        return string.Format(
            "{0} {1}: Applied={2} successful items/operations; Skipped={3} entries; Failed={4} entries; Diagnostic={5} entries.",
            operation,
            status,
            AppliedCount,
            SkippedCount,
            FailedCount,
            DiagnosticCount);
    }

    private void Add(
        ApplySeverity severity,
        string code,
        string location,
        string message,
        bool skipped,
        string messageKey = null,
        object[] messageArguments = null)
    {
        _entries.Add(new ApplyReportEntry(
            severity,
            code ?? ReportCodes.Unknown,
            location ?? "$",
            message ?? string.Empty,
            skipped,
            messageKey,
            messageArguments));
        if (skipped)
        {
            SkippedCount++;
        }
    }

    private static string ClassifyFrameworkDiagnostic(string message)
    {
        if (message == null)
        {
            return ReportCodes.FrameworkJson;
        }
        if (message.IndexOf("syntax", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return ReportCodes.JsonSyntax;
        }
        if (message.IndexOf("does not match Room Identity", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return ReportCodes.RoomScope;
        }
        if (message.IndexOf("Required top-level array", StringComparison.OrdinalIgnoreCase) >= 0
            || message.IndexOf("Top-level field", StringComparison.OrdinalIgnoreCase) >= 0
            || message.IndexOf("Required string field", StringComparison.OrdinalIgnoreCase) >= 0
            || message.IndexOf("path", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return ReportCodes.JsonSchema;
        }
        if (message.IndexOf("Atomic Level Export", StringComparison.OrdinalIgnoreCase) >= 0
            || message.IndexOf("export", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return ReportCodes.ExportIo;
        }
        if (message.IndexOf("file could not be read", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return ReportCodes.FileIo;
        }
        if (message.IndexOf("condition", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return ReportCodes.ConditionInvalid;
        }
        if (message.IndexOf("transform", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return ReportCodes.TransformInvalid;
        }
        if (message.IndexOf("property", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return ReportCodes.PropertyInvalid;
        }
        if (message.IndexOf("Duplicate object id", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return ReportCodes.PlacementDuplicateId;
        }
        if (message.IndexOf("Unknown", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return ReportCodes.JsonUnknownField;
        }
        return ReportCodes.FrameworkJson;
    }
}