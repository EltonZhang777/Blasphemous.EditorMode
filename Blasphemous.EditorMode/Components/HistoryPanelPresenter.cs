using Blasphemous.EditorMode.Diagnostics;
using Blasphemous.EditorMode.Localization;
using System;
using System.Collections.Generic;

namespace Blasphemous.EditorMode.Components;

/// <summary>Stable kind of a recorded edit step, independent of its recorded command name.</summary>
internal enum HistoryStepKind
{
    Place,
    Paste,
    Copy,
    Pick,
    Lock,
    Transform,
    Property,
    Properties,
    Delete,
    ModifyOriginalObject,
    EditOriginalObjectProperties,
    DeleteOriginalObject,
    ResolveOriginalObjectConflict,
    RemoveOriginalObjectEdit,
    Other
}

/// <summary>State the history panel's marker element describes without depending on any row.</summary>
internal enum HistoryMarkerKind
{
    Empty,
    BeforeFirst,
    Current
}

/// <summary>Marker state plus the ordinal a mid-list marker draws.</summary>
internal readonly struct HistoryMarker
{
    internal HistoryMarker(HistoryMarkerKind kind, int ordinal)
    {
        Kind = kind;
        Ordinal = ordinal;
    }

    internal HistoryMarkerKind Kind { get; }

    /// <summary>One-based position of the current step, or zero for the other marker states.</summary>
    internal int Ordinal { get; }
}

/// <summary>One display row of the active page's edit history.</summary>
internal sealed class HistoryPanelRow
{
    internal HistoryPanelRow(int position, string commandName, HistoryStepKind kind, bool isCurrent)
    {
        Position = position;
        CommandName = commandName;
        Kind = kind;
        IsCurrent = isCurrent;
    }

    /// <summary>One-based positional sequence number, not a stable identity.</summary>
    internal int Position { get; }

    /// <summary>Recorded command name; identity data only, never drawn.</summary>
    internal string CommandName { get; }

    internal HistoryStepKind Kind { get; }

    internal bool IsCurrent { get; }
}

/// <summary>
/// Turns one page's recorded edit history into the rows, labels, and marker the History panel draws.
/// </summary>
/// <remarks>
/// <para>
/// This helper has no Unity dependency so the display rules can be exercised without an engine.
/// A recorded command name is an identity string, never a label: <see cref="Classify"/> maps the
/// name to a stable <see cref="HistoryStepKind"/> by ordinal comparison, and the widget draws the
/// localized <c>editor.history.step.*</c> text for that kind. An unknown name falls back to the
/// generic other key rather than echoing the name.
/// </para>
/// <para>
/// Row positions are positional: step 1 is the oldest recorded step, whether or not it is currently
/// applied. The row model also identifies which row is current, which is the row the page cursor
/// points at; a cursor before the first step identifies no row.
/// </para>
/// <para>
/// Label composition and truncation happen after the seam has resolved the text, so a translated
/// label is measured and shortened by its own length rather than an English prototype. The widget
/// supplies the width predicate; this helper only owns the fallback ellipsis rule.
/// </para>
/// </remarks>
internal static class HistoryPanelPresenter
{
    private const string PlaceCommand = "place";
    private const string PasteCommand = "paste";
    private const string CopyCommand = "copy";
    private const string PickCommand = "pick";
    private const string LockCommand = "lock";
    private const string TransformCommand = "transform";
    private const string PropertyCommand = "property";
    private const string PropertiesCommand = "properties";
    private const string DeleteCommand = "delete";
    private const string ModifyOriginalCommand = "Modify Original Object";
    private const string EditOriginalPropertiesCommand = "Edit Original Object Properties";
    private const string DeleteOriginalCommand = "Delete Original Object";
    private const string ResolveOriginalConflictCommand = "Resolve Original Object Conflict";
    private const string RemoveOriginalEditCommand = "Remove Original Object Edit";

    /// <summary>Maps a recorded command name to its stable display kind.</summary>
    internal static HistoryStepKind Classify(string commandName)
    {
        switch (commandName)
        {
            case PlaceCommand:
                return HistoryStepKind.Place;
            case PasteCommand:
                return HistoryStepKind.Paste;
            case CopyCommand:
                return HistoryStepKind.Copy;
            case PickCommand:
                return HistoryStepKind.Pick;
            case LockCommand:
                return HistoryStepKind.Lock;
            case TransformCommand:
                return HistoryStepKind.Transform;
            case PropertyCommand:
                return HistoryStepKind.Property;
            case PropertiesCommand:
                return HistoryStepKind.Properties;
            case DeleteCommand:
                return HistoryStepKind.Delete;
            case ModifyOriginalCommand:
                return HistoryStepKind.ModifyOriginalObject;
            case EditOriginalPropertiesCommand:
                return HistoryStepKind.EditOriginalObjectProperties;
            case DeleteOriginalCommand:
                return HistoryStepKind.DeleteOriginalObject;
            case ResolveOriginalConflictCommand:
                return HistoryStepKind.ResolveOriginalObjectConflict;
            case RemoveOriginalEditCommand:
                return HistoryStepKind.RemoveOriginalObjectEdit;
            default:
                return HistoryStepKind.Other;
        }
    }

    /// <summary>Localization key that draws the supplied kind.</summary>
    internal static string StepKey(HistoryStepKind kind)
    {
        switch (kind)
        {
            case HistoryStepKind.Place:
                return LocalizationKeys.HistoryStepPlace;
            case HistoryStepKind.Paste:
                return LocalizationKeys.HistoryStepPaste;
            case HistoryStepKind.Copy:
                return LocalizationKeys.HistoryStepCopy;
            case HistoryStepKind.Pick:
                return LocalizationKeys.HistoryStepPick;
            case HistoryStepKind.Lock:
                return LocalizationKeys.HistoryStepLock;
            case HistoryStepKind.Transform:
                return LocalizationKeys.HistoryStepTransform;
            case HistoryStepKind.Property:
                return LocalizationKeys.HistoryStepProperty;
            case HistoryStepKind.Properties:
                return LocalizationKeys.HistoryStepProperties;
            case HistoryStepKind.Delete:
                return LocalizationKeys.HistoryStepDelete;
            case HistoryStepKind.ModifyOriginalObject:
                return LocalizationKeys.HistoryStepModifyOriginal;
            case HistoryStepKind.EditOriginalObjectProperties:
                return LocalizationKeys.HistoryStepEditOriginalProperties;
            case HistoryStepKind.DeleteOriginalObject:
                return LocalizationKeys.HistoryStepDeleteOriginal;
            case HistoryStepKind.ResolveOriginalObjectConflict:
                return LocalizationKeys.HistoryStepResolveConflict;
            case HistoryStepKind.RemoveOriginalObjectEdit:
                return LocalizationKeys.HistoryStepRemoveOriginalEdit;
            default:
                return LocalizationKeys.HistoryStepOther;
        }
    }

    /// <summary>Builds the display rows, oldest first, with positional numbering and the current row.</summary>
    internal static IList<HistoryPanelRow> BuildRows(
        IList<string> stepNames,
        int currentIndex)
    {
        List<HistoryPanelRow> rows = [];
        if (stepNames == null)
            return rows;

        for (int index = 0; index < stepNames.Count; index++)
        {
            string commandName = stepNames[index] ?? string.Empty;
            int position = index + 1;
            rows.Add(new HistoryPanelRow(
                position,
                commandName,
                Classify(commandName),
                position == currentIndex));
        }

        return rows;
    }

    /// <summary>
    /// Cursor index a click on the one-based row position <paramref name="position"/> requests.
    /// </summary>
    /// <remarks>
    /// The cursor counts applied steps, so position <c>k</c> is the state after applying step
    /// <c>k</c> and maps to cursor index <c>k</c>, not <c>k - 1</c>. The result is clamped into
    /// <c>0..stepCount</c> because the jump seam throws on an out-of-range index and a retained
    /// row list can outlive the history it was built from.
    /// </remarks>
    internal static int JumpIndex(int position, int stepCount)
    {
        if (stepCount <= 0 || position <= 0)
            return 0;

        return position >= stepCount ? stepCount : position;
    }

    /// <summary>Describes the cursor position independently of the rows.</summary>
    internal static HistoryMarker Marker(int stepCount, int currentIndex)
    {
        if (stepCount <= 0)
            return new HistoryMarker(HistoryMarkerKind.Empty, 0);

        if (currentIndex <= 0)
            return new HistoryMarker(HistoryMarkerKind.BeforeFirst, 0);

        int ordinal = currentIndex > stepCount ? stepCount : currentIndex;
        return new HistoryMarker(HistoryMarkerKind.Current, ordinal);
    }

    /// <summary>Localization key that draws the supplied marker state.</summary>
    internal static string MarkerKey(HistoryMarkerKind kind)
    {
        switch (kind)
        {
            case HistoryMarkerKind.Empty:
                return LocalizationKeys.HistoryMarkerEmpty;
            case HistoryMarkerKind.BeforeFirst:
                return LocalizationKeys.HistoryMarkerBeforeFirst;
            default:
                return LocalizationKeys.HistoryMarkerCurrent;
        }
    }

    /// <summary>Composes the marker text from the seam, substituting the ordinal for the current state.</summary>
    internal static string ComposeMarker(
        IEditorLocalization localization,
        int stepCount,
        int currentIndex)
    {
        HistoryMarker marker = Marker(stepCount, currentIndex);
        string template = StatusParagraphComposer.Resolve(localization, MarkerKey(marker.Kind));
        return marker.Kind == HistoryMarkerKind.Current
            ? StatusParagraphComposer.Format(template, marker.Ordinal)
            : template;
    }

    /// <summary>Composes one row label from resolved template and step text.</summary>
    internal static string ComposeRowLabel(IEditorLocalization localization, HistoryPanelRow row)
    {
        if (row == null)
            return string.Empty;

        string template = StatusParagraphComposer.Resolve(
            localization,
            LocalizationKeys.HistoryStepRow);
        string step = StatusParagraphComposer.Resolve(localization, StepKey(row.Kind));
        return StatusParagraphComposer.Format(template, row.Position, step);
    }

    /// <summary>Shortens already-resolved text until the supplied width predicate accepts it.</summary>
    internal static string Truncate(string text, Func<string, bool> fits)
    {
        if (string.IsNullOrEmpty(text) || fits == null || fits(text))
            return text ?? string.Empty;

        for (int length = text.Length - 1; length >= 0; length--)
        {
            string prefix = text.Substring(0, length).TrimEnd();
            string candidate = prefix.Length == 0 ? "…" : prefix + "…";
            if (fits(candidate))
                return candidate;
        }

        return "…";
    }
}