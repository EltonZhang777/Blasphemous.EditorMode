using Blasphemous.EditorMode.Editing;

namespace Blasphemous.EditorMode.Diagnostics;

/// <summary>
/// One report template argument whose drawn text is in the player's language.
/// </summary>
/// <remarks>
/// <para>
/// A report entry records what happened, so it keeps the stable operation id and the page enum as
/// identity. The drawn body, however, may not format either of those values into a translated
/// sentence. A call site therefore passes this argument: it carries the key of the drawn name from
/// the single mapping in <see cref="ApplyReportUiTextComposer"/>, and the key is resolved through
/// the localization seam when the body is composed. A language change redraws the same entry in
/// the new language instead of leaving text captured when it was published.
/// </para>
/// <para>
/// An operation id with no display key keeps the fallback the last-report line already uses and is
/// drawn as its own text, so an ad-hoc label still composes a whole sentence. A page with no
/// display key has no authored label to fall back to and draws the placeholder a missing key
/// draws; the enum name is never drawn.
/// </para>
/// </remarks>
internal readonly struct ReportTextArgument
{
    private ReportTextArgument(string key, string untranslatedText)
    {
        Key = key;
        UntranslatedText = untranslatedText;
    }

    /// <summary>Drawn-name key, or null when the value has no mapped name.</summary>
    internal string Key { get; }

    /// <summary>Authored text drawn when no key maps the value, or null when none is safe.</summary>
    internal string UntranslatedText { get; }

    /// <summary>Drawn name of a stable operation id.</summary>
    /// <param name="operation">Stable operation id; kept only when it has no display name.</param>
    internal static ReportTextArgument Operation(string operation)
    {
        return new ReportTextArgument(
            ApplyReportUiTextComposer.OperationDisplayKey(operation),
            operation);
    }

    /// <summary>Drawn name of a value whose name is a shipped key and nothing else.</summary>
    /// <param name="key">Name key, or null when the value has no drawn name.</param>
    internal static ReportTextArgument Keyed(string key)
    {
        return new ReportTextArgument(key, null);
    }
    /// <summary>Drawn name of an editor page; the enum name is never used as text.</summary>
    /// <param name="page">Page whose shipped caption names it.</param>
    internal static ReportTextArgument Page(EditorPage page)
    {
        return new ReportTextArgument(ApplyReportUiTextComposer.PageDisplayKey(page), null);
    }
}