using Blasphemous.EditorMode.Diagnostics;
using Blasphemous.EditorMode.Localization;
using Blasphemous.Framework.Levels;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Reflection;

namespace Blasphemous.EditorMode.Content;

internal enum RuntimeCreatorInventoryState
{
    Ready,
    Empty,
    Unavailable
}

/// <summary>One inventory diagnostic in the form the report and the catalog draw.</summary>
/// <remarks>
/// <para>
/// <see cref="Message"/> is the English identity text the log and the report summary keep.
/// <see cref="MessageKey"/> is the editor-authored sentence the player reads, and
/// <see cref="Detail"/> is runtime text formatted into that sentence's single slot. When
/// <see cref="MessageKey"/> is null the whole message came from the Level Framework creator
/// registry or a runtime lookup and stays exactly as written.
/// </para>
/// </remarks>
internal sealed class CreatorInventoryDiagnostic
{
    internal CreatorInventoryDiagnostic(
        ApplySeverity severity,
        string code,
        string location,
        string message)
    {
        Severity = severity;
        Code = code ?? ReportCodes.Unknown;
        Location = location ?? "$";
        Message = message ?? string.Empty;
    }

    internal ApplySeverity Severity { get; }
    internal string Code { get; }
    internal string Location { get; }

    /// <summary>English identity text kept for the log and the domain summary.</summary>
    internal string Message { get; }

    /// <summary>
    /// Localization key of the editor-authored sentence, or null when <see cref="Message"/> is
    /// external diagnostic text that stays untranslated.
    /// </summary>
    internal string MessageKey { get; private set; }

    /// <summary>Runtime detail formatted into the sentence's slot, or null when there is none.</summary>
    internal string Detail { get; private set; }

    /// <summary>Arguments the keyed sentence draws, in template order.</summary>
    internal object[] MessageArguments { get; private set; } = [];

    /// <summary>Records an editor-authored diagnostic with an optional runtime detail slot.</summary>
    internal static CreatorInventoryDiagnostic Keyed(
        ApplySeverity severity,
        string code,
        string location,
        string messageKey,
        string message,
        string detail = null)
    {
        return new CreatorInventoryDiagnostic(severity, code, location, message)
        {
            MessageKey = messageKey,
            Detail = detail,
            MessageArguments = string.IsNullOrEmpty(detail)
                ? new object[0]
                : new object[] { detail }
        };
    }
}

internal sealed class RuntimeCreatorRegistryEntry
{
    internal RuntimeCreatorRegistryEntry(string type, bool hasLoader, bool hasModifier)
    {
        Type = type;
        HasLoader = hasLoader;
        HasModifier = hasModifier;
    }

    internal string Type { get; }
    internal bool HasLoader { get; }
    internal bool HasModifier { get; }
}

/// <summary>
/// Unity-independent snapshot of every creator registered by the current Level Framework runtime.
/// </summary>
/// <remarks>
/// <see cref="Message"/> is the English identity text the log keeps. <see cref="MessageKey"/> and
/// <see cref="MessageArguments"/> are the editor-authored aggregate sentence the catalog draws,
/// resolved on every snapshot so a language change reaches the panel. A null key marks text
/// another component produced, which stays exactly as written.
/// </remarks>
internal sealed class RuntimeCreatorInventory
{
    private const string RegistryLocation = "<registry>";
    private const string UnavailableText = "Level Framework creator registry is unavailable.";

    private RuntimeCreatorInventory(
        RuntimeCreatorInventoryState state,
        IEnumerable<CreatorMetadata> entries,
        IEnumerable<CreatorInventoryDiagnostic> diagnostics,
        string message,
        string messageKey = null,
        object[] messageArguments = null)
    {
        State = state;
        Entries = new ReadOnlyCollection<CreatorMetadata>(
            [.. entries ?? []]);
        Diagnostics = new ReadOnlyCollection<CreatorInventoryDiagnostic>(
            [.. diagnostics ?? []]);
        Message = message ?? string.Empty;
        MessageKey = messageKey;
        MessageArguments = messageArguments ?? [];
    }

    internal RuntimeCreatorInventoryState State { get; }
    internal ReadOnlyCollection<CreatorMetadata> Entries { get; }
    internal ReadOnlyCollection<CreatorInventoryDiagnostic> Diagnostics { get; }

    /// <summary>English identity text kept for the log.</summary>
    internal string Message { get; }

    /// <summary>Localization key of the aggregate sentence, or null for external text.</summary>
    internal string MessageKey { get; }

    /// <summary>Arguments the aggregate sentence draws, in template order.</summary>
    internal object[] MessageArguments { get; }

    internal bool IsRegistryAvailable { get { return State != RuntimeCreatorInventoryState.Unavailable; } }

    internal bool TryGetExact(string type, out CreatorMetadata metadata)
    {
        metadata = null;
        if (string.IsNullOrEmpty(type))
            return false;

        foreach (CreatorMetadata entry in Entries)
        {
            if (string.Equals(entry.Type, type, StringComparison.Ordinal))
            {
                metadata = entry;
                return true;
            }
        }

        return false;
    }

    internal static RuntimeCreatorInventory FromRegistryEntries(
        IEnumerable<RuntimeCreatorRegistryEntry> registryEntries)
    {
        if (registryEntries == null)
            return RegistryNoEntryCollection();

        List<CreatorMetadata> entries = [];
        List<CreatorInventoryDiagnostic> diagnostics = [];
        foreach (RuntimeCreatorRegistryEntry registryEntry in registryEntries)
        {
            if (registryEntry == null || IsBlank(registryEntry.Type))
            {
                diagnostics.Add(CreatorInventoryDiagnostic.Keyed(
                    ApplySeverity.Warning,
                    ReportCodes.CreatorRegistryEntryInvalid,
                    RegistryLocation,
                    LocalizationKeys.ReportMessageCreatorRegistryEntryInvalid,
                    "A Level Framework creator registry entry had no usable key and was skipped."));
                continue;
            }

            CreatorMetadata metadata = new(
                registryEntry.Type,
                registryEntry.Type,
                "Registered",
                CreatorOrigin.BaseFramework,
                "Not declared",
                "Not declared",
                TransformCapabilities.Position
                    | TransformCapabilities.Rotation
                    | TransformCapabilities.Scale,
                new CreatorPropertyDefinition[0],
                "Level Framework",
                registryEntry.HasLoader,
                registryEntry.HasModifier);
            entries.Add(metadata);

            if (!registryEntry.HasLoader)
            {
                diagnostics.Add(CreatorInventoryDiagnostic.Keyed(
                    ApplySeverity.Warning,
                    ReportCodes.CreatorLoaderMissing,
                    registryEntry.Type,
                    LocalizationKeys.ReportMessageCreatorLoaderMissing,
                    "Creator '" + registryEntry.Type + "' has no loader; Preview and Place are unavailable.",
                    registryEntry.Type));
            }
            if (!registryEntry.HasModifier)
            {
                diagnostics.Add(CreatorInventoryDiagnostic.Keyed(
                    ApplySeverity.Warning,
                    ReportCodes.CreatorModifierMissing,
                    registryEntry.Type,
                    LocalizationKeys.ReportMessageCreatorModifierMissing,
                    "Creator '" + registryEntry.Type + "' has no modifier; Place is unavailable.",
                    registryEntry.Type));
            }
        }

        entries.Sort(CompareEntries);
        RuntimeCreatorInventoryState state = entries.Count == 0
            ? RuntimeCreatorInventoryState.Empty
            : RuntimeCreatorInventoryState.Ready;
        if (state == RuntimeCreatorInventoryState.Empty)
        {
            return new RuntimeCreatorInventory(
                state,
                entries,
                diagnostics,
                "Level Framework creator registry is available but contains no creators.",
                LocalizationKeys.ReportMessageCreatorInventoryEmpty);
        }

        return new RuntimeCreatorInventory(
            state,
            entries,
            diagnostics,
            string.Format(
                "Level Framework creator registry contains {0} creator(s) and {1} diagnostic(s).",
                entries.Count,
                diagnostics.Count),
            LocalizationKeys.ReportMessageCreatorInventorySummary,
            new object[] { entries.Count, diagnostics.Count });
    }

    /// <summary>
    /// Records registry unavailability another component reported; the text stays exactly as
    /// written.
    /// </summary>
    internal static RuntimeCreatorInventory RegistryUnavailable(string message)
    {
        string detail = message ?? UnavailableText;
        return CreateUnavailable(
            new CreatorInventoryDiagnostic(
                ApplySeverity.Error,
                ReportCodes.CreatorRegistryUnavailable,
                RegistryLocation,
                detail),
            detail);
    }

    /// <summary>Records an editor-authored unavailable state with an optional runtime detail slot.</summary>
    internal static RuntimeCreatorInventory RegistryUnavailable(
        string messageKey,
        string message,
        string detail = null)
    {
        return CreateUnavailable(
            CreatorInventoryDiagnostic.Keyed(
                ApplySeverity.Error,
                ReportCodes.CreatorRegistryUnavailable,
                RegistryLocation,
                messageKey,
                message,
                detail),
            message,
            messageKey,
            string.IsNullOrEmpty(detail)
                ? new object[0]
                : new object[] { detail });
    }

    /// <summary>The registry type does not expose its Creators collection.</summary>
    internal static RuntimeCreatorInventory RegistryMissingCollection()
    {
        return RegistryUnavailable(
            LocalizationKeys.ReportMessageCreatorInventoryMissingCollection,
            "Level Framework creator registry does not expose its Creators collection.");
    }

    /// <summary>The registry property returned no enumerable entry collection.</summary>
    internal static RuntimeCreatorInventory RegistryNoEntryCollection()
    {
        return RegistryUnavailable(
            LocalizationKeys.ReportMessageCreatorInventoryNoEntryCollection,
            "Level Framework creator registry returned no entry collection.");
    }

    /// <summary>The caller supplied no registry reader.</summary>
    internal static RuntimeCreatorInventory RegistryReaderNotSupplied()
    {
        return RegistryUnavailable(
            LocalizationKeys.ReportMessageCreatorInventoryReaderNotSupplied,
            "Level Framework creator registry reader was not supplied.");
    }

    /// <summary>Reading the registry threw; the exception text is the drawn slot.</summary>
    internal static RuntimeCreatorInventory RegistryUnavailableFailed(string detail)
    {
        string slot = detail ?? string.Empty;
        return RegistryUnavailable(
            LocalizationKeys.ReportMessageCreatorInventoryFailed,
            "Level Framework creator inventory failed safely: " + slot,
            slot);
    }

    private static RuntimeCreatorInventory CreateUnavailable(
        CreatorInventoryDiagnostic diagnostic,
        string message,
        string messageKey = null,
        object[] messageArguments = null)
    {
        return new RuntimeCreatorInventory(
            RuntimeCreatorInventoryState.Unavailable,
            new CreatorMetadata[0],
            new[] { diagnostic },
            message,
            messageKey,
            messageArguments);
    }

    private static int CompareEntries(CreatorMetadata left, CreatorMetadata right)
    {
        int insensitive = StringComparer.OrdinalIgnoreCase.Compare(left.Type, right.Type);
        return insensitive != 0
            ? insensitive
            : StringComparer.Ordinal.Compare(left.Type, right.Type);
    }

    private static bool IsBlank(string value)
    {
        return string.IsNullOrEmpty(value) || value.Trim().Length == 0;
    }
}

internal static class RuntimeCreatorInventoryReader
{
    private const BindingFlags StaticNonPublic = BindingFlags.Static | BindingFlags.NonPublic;

    internal static RuntimeCreatorInventory Read()
    {
        return ReadRegisteredInventory();
    }

    internal static RuntimeCreatorInventory Read(
        Func<IEnumerable<RuntimeCreatorRegistryEntry>> registryEntries)
    {
        try
        {
            if (registryEntries == null)
                return RuntimeCreatorInventory.RegistryReaderNotSupplied();

            return RuntimeCreatorInventory.FromRegistryEntries(registryEntries());
        }
        catch (Exception exception)
        {
            return RuntimeCreatorInventory.RegistryUnavailableFailed(Describe(exception));
        }
    }

    private static RuntimeCreatorInventory ReadRegisteredInventory()
    {
        try
        {
            PropertyInfo creatorsProperty = typeof(LevelRegister).GetProperty("Creators", StaticNonPublic);
            if (creatorsProperty == null)
                return RuntimeCreatorInventory.RegistryMissingCollection();

            if (creatorsProperty.GetValue(null, null) is not IEnumerable creators)
                return RuntimeCreatorInventory.RegistryNoEntryCollection();

            return RuntimeCreatorInventory.FromRegistryEntries(ReadRegisteredEntries(creators));
        }
        catch (Exception exception)
        {
            return RuntimeCreatorInventory.RegistryUnavailableFailed(Describe(exception));
        }
    }

    private static string Describe(Exception exception)
    {
        if (!string.IsNullOrEmpty(exception.Message))
            return exception.Message;

        Type exceptionType = exception.GetType();
        return string.IsNullOrEmpty(exceptionType.FullName)
            ? exceptionType.Name
            : exceptionType.FullName;
    }

    private static IEnumerable<RuntimeCreatorRegistryEntry> ReadRegisteredEntries(IEnumerable creators)
    {
        foreach (object entry in creators)
        {
            if (entry == null)
            {
                yield return null;
                continue;
            }

            Type entryType = entry.GetType();
            PropertyInfo keyProperty = entryType.GetProperty("Key");
            PropertyInfo valueProperty = entryType.GetProperty("Value");
            string type = keyProperty == null
                ? null
                : keyProperty.GetValue(entry, null) as string;
            ObjectCreator creator = valueProperty == null
                ? null
                : valueProperty.GetValue(entry, null) as ObjectCreator;
            yield return new RuntimeCreatorRegistryEntry(
                type,
                creator?.Loader != null,
                creator?.Modifier != null);
        }
    }
}