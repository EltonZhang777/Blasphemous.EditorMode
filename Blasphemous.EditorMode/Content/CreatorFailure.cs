using Blasphemous.EditorMode.Diagnostics;
using Blasphemous.EditorMode.Localization;
using System;

namespace Blasphemous.EditorMode.Content;

/// <summary>
/// One failed creator source load, source read, or preview creation, in the form the report and the
/// catalog draw.
/// </summary>
/// <remarks>
/// <para>
/// A failure keeps three things apart. <see cref="Message"/> is the English identity text the log
/// and <see cref="ApplyReport.ToSummary"/> keep. <see cref="Key"/> is the editor-authored sentence
/// the player reads, and <see cref="Detail"/> is runtime text formatted into its single slot; the
/// slot is drawn exactly as produced and is never translated. When <see cref="Key"/> is null the
/// whole message came from another component - the Level Framework creator registry or a runtime
/// lookup - and stays exactly as written.
/// </para>
/// <para>
/// The catalog stores the same key and detail through <see cref="ToCatalogReason"/>, so the panel
/// re-resolves the reason on a language change instead of showing text captured at publish time.
/// A missing key degrades through the localization handler to
/// <see cref="EditorLocalizationFallback.MissingText"/>; this type adds no second fallback policy
/// and never throws.
/// </para>
/// </remarks>
internal readonly struct CreatorFailure
{
    private CreatorFailure(
        string key,
        string detail,
        string message,
        bool registryFailure)
    {
        Key = key;
        Detail = detail;
        Message = message;
        RegistryFailure = registryFailure;
    }

    /// <summary>
    /// Localization key of the editor-authored sentence, or null when <see cref="Message"/> is
    /// external diagnostic text that stays untranslated.
    /// </summary>
    internal string Key { get; }

    /// <summary>Runtime detail formatted into the sentence's single slot, or null when there is none.</summary>
    internal string Detail { get; }

    /// <summary>English identity text kept for the log and the domain summary.</summary>
    internal string Message { get; }

    /// <summary>Whether the Level Framework creator registry supplied the failure.</summary>
    internal bool RegistryFailure { get; }

    /// <summary>Whether this value describes a failure.</summary>
    internal bool HasFailure
    {
        get { return !string.IsNullOrEmpty(Message); }
    }

    /// <summary>Whether the text was produced outside the editor and must stay untranslated.</summary>
    internal bool IsExternal
    {
        get { return string.IsNullOrEmpty(Key); }
    }

    /// <summary>Records a diagnostic another component produced; it stays exactly as written.</summary>
    internal static CreatorFailure External(
        string message,
        bool registryFailure = false)
    {
        return new CreatorFailure(null, null, message, registryFailure);
    }

    /// <summary>Records an editor-authored sentence with an optional runtime detail slot.</summary>
    internal static CreatorFailure Keyed(
        string key,
        string message,
        string detail = null)
    {
        return new CreatorFailure(key, detail, message, false);
    }

    /// <summary>The creator has no runtime loader; the shipped catalog sentence names that state.</summary>
    internal static CreatorFailure NoRuntimeLoader()
    {
        return Keyed(
            LocalizationKeys.CatalogReasonLoader,
            "Creator has no runtime loader.");
    }

    /// <summary>The loader's <c>Apply</c> call threw before it produced an enumerator.</summary>
    internal static CreatorFailure LoadCouldNotStart(string detail)
    {
        return Keyed(
            LocalizationKeys.ReportMessageCreatorSourceLoadCouldNotStart,
            "Creator source load could not start: " + detail,
            detail);
    }

    /// <summary>The loader produced no enumerator.</summary>
    internal static CreatorFailure LoadReturnedNoEnumerator()
    {
        return Keyed(
            LocalizationKeys.ReportMessageCreatorSourceLoadNoEnumerator,
            "Creator source load returned no enumerator.");
    }

    /// <summary>The load enumerator threw; the exception text is the drawn slot.</summary>
    internal static CreatorFailure LoadFailed(string detail)
    {
        if (string.IsNullOrEmpty(detail))
        {
            return Keyed(
                LocalizationKeys.CatalogReasonLoadFailure,
                "Creator source load failed.");
        }

        return Keyed(
            LocalizationKeys.ReportMessageCreatorSourceLoadFailedDetail,
            "Creator source load failed: " + detail,
            detail);
    }

    /// <summary>The load coroutine was interrupted before its completion was recorded.</summary>
    internal static CreatorFailure LoadInterrupted()
    {
        return Keyed(
            LocalizationKeys.ReportMessageCreatorSourceLoadInterrupted,
            "Creator source load was interrupted.");
    }

    /// <summary>The loaded result could not be read; a runtime detail is the drawn slot.</summary>
    internal static CreatorFailure ResultUnreadable(string detail)
    {
        if (string.IsNullOrEmpty(detail))
        {
            return Keyed(
                LocalizationKeys.ReportMessageCreatorSourceReadFailed,
                "Creator source result could not be read.");
        }

        return Keyed(
            LocalizationKeys.CatalogReasonReadFailure,
            "Creator source result could not be read: " + detail,
            detail);
    }

    /// <summary>The load finished without producing an object.</summary>
    internal static CreatorFailure NoObject()
    {
        return Keyed(
            LocalizationKeys.ReportMessageCreatorSourceNoObject,
            "Creator source load returned no object.");
    }

    /// <summary>The catalog has no creator with the exact requested type.</summary>
    internal static CreatorFailure PreviewInventoryMissing(string type)
    {
        string detail = type ?? "<null>";
        return Keyed(
            LocalizationKeys.ReportMessageCreatorPreviewInventoryMissing,
            "Creator '" + detail + "' is not present in the runtime creator inventory.",
            detail);
    }

    /// <summary>The preview factory the catalog was built with is missing.</summary>
    internal static CreatorFailure PreviewSourceFactoryUnavailable()
    {
        return Keyed(
            LocalizationKeys.ReportMessageCreatorPreviewSourceFactoryUnavailable,
            "Preview source-aware factory is unavailable.");
    }

    /// <summary>The factory returned no isolated preview.</summary>
    internal static CreatorFailure PreviewNotIsolated()
    {
        return Keyed(
            LocalizationKeys.ReportMessageCreatorPreviewNotIsolated,
            "Preview factory returned no isolated preview.");
    }

    /// <summary>The factory returned a preview that would affect gameplay.</summary>
    internal static CreatorFailure PreviewGameplayAffecting()
    {
        return Keyed(
            LocalizationKeys.ReportMessageCreatorPreviewGameplayAffecting,
            "Preview factory returned a gameplay-affecting instance.");
    }

    /// <summary>The preview factory threw; the exception text is the drawn slot.</summary>
    internal static CreatorFailure PreviewCreationFailed(string detail)
    {
        return Keyed(
            LocalizationKeys.ReportMessageCreatorPreviewCreationFailed,
            "Preview creation failed: " + detail,
            detail);
    }

    /// <summary>Converts the failure into the catalog panel's keyed-or-text reason.</summary>
    /// <remarks>
    /// A keyed failure keeps its key and detail so the panel resolves the sentence on every read. An
    /// external failure keeps its own text, because translating another component's diagnostic would
    /// corrupt the value the operator needs to read.
    /// </remarks>
    internal CatalogReason ToCatalogReason()
    {
        if (IsExternal)
            return CatalogReason.FromText(Message);

        return string.IsNullOrEmpty(Detail)
            ? CatalogReason.FromKey(Key)
            : CatalogReason.FromKeyWithDetail(Key, Detail);
    }

    /// <summary>Adds this failure as a report entry under the caller's code and location.</summary>
    /// <remarks>
    /// An external failure is the only shape that reaches the unkeyed helper: the Level Framework
    /// creator registry and runtime lookups author that text, not the editor, so it stays exactly as
    /// produced. Every editor-authored outcome goes through <c>ErrorKey</c> and draws its translated
    /// template with <see cref="Detail"/> as the slot.
    /// </remarks>
    internal void AddTo(ApplyReport report, string code, string location)
    {
        if (report == null)
            throw new ArgumentNullException(nameof(report));

        if (!HasFailure)
            return;

        if (IsExternal)
        {
            // External diagnostic text: the Level Framework creator registry or a runtime lookup
            // authored it, so the editor draws it exactly as produced instead of translating it.
            report.Error(code, location, Message);
            return;
        }

        if (string.IsNullOrEmpty(Detail))
        {
            report.ErrorKey(code, location, Message, Key);
            return;
        }

        report.ErrorKey(code, location, Message, Key, Detail);
    }
}