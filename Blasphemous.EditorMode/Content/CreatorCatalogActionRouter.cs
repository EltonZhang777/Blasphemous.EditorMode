using Blasphemous.EditorMode.Diagnostics;
using Blasphemous.EditorMode.Localization;
using System;

namespace Blasphemous.EditorMode.Content;

/// <summary>Coordinates catalog selection, Preview ownership, and Place actions.</summary>
internal sealed class CreatorCatalogActionRouter
{
    private readonly CreatorCatalogController _controller;
    private readonly ContentCatalog _catalog;
    private readonly Func<string, object, bool> _placeSelected;
    private readonly IEditorLocalization _localization;
    private PreviewInstance _preview;

    internal CreatorCatalogActionRouter(
        CreatorCatalogController controller,
        ContentCatalog catalog,
        Func<string, object, bool> placeSelected,
        IEditorLocalization localization = null)
    {
        _controller = controller ?? throw new ArgumentNullException(nameof(controller));
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _placeSelected = placeSelected ?? throw new ArgumentNullException(nameof(placeSelected));
        _localization = localization;
    }

    internal PreviewInstance Preview { get { return _preview; } }

    /// <summary>
    /// Status sentence for the preview line: the creator's display name and an editor-authored suffix.
    /// </summary>
    /// <remarks>
    /// The display name is creator content metadata, so it keeps the language the framework or the
    /// supplying mod declared it in; the editor does not translate content it did not author. The
    /// suffix is editor prose, so it comes from a key and is resolved on every read.
    /// </remarks>
    internal string PreviewStatus
    {
        get
        {
            return _preview == null
                ? NoPreviewSentinel
                : _preview.Metadata.DisplayName
                    + " " + ResolveKey(LocalizationKeys.CatalogPreviewSuffix);
        }
    }

    /// <summary>
    /// Domain sentinel for "no preview is shown", which the status surface maps to its own key.
    /// </summary>
    /// <remarks>
    /// This is a sentinel, not prose: resolving it here would make the status composer compare
    /// already-localized text against a fixed domain value and stop recognising it in every language
    /// but English.
    /// </remarks>
    internal const string NoPreviewSentinel = "none";

    internal bool TrySelect(string type, out ApplyReport report)
    {
        report = null;
        CreatorMetadata previous = _controller.SelectedEntry;
        if (!_controller.TrySelect(type))
            return false;

        CreatorMetadata current = _controller.SelectedEntry;
        if (previous != null
            && string.Equals(previous.Type, current.Type, StringComparison.Ordinal))
            return true;

        Exception error = ClearPreview();
        if (error == null)
            return true;

        report = new ApplyReport();
        report.ErrorKey(
            ReportCodes.PreviewFailed,
            previous == null ? type ?? "$" : previous.Type,
            "Changing the selected creator could not discard the previous Preview: "
                + error.Message,
            LocalizationKeys.ReportMessageChangingCreatorPreviewFailed,
            error.Message);
        return true;
    }

    internal bool TryPreviewSelected(out ApplyReport report)
    {
        report = null;
        if (!_controller.PreviewAvailable)
        {
            report = Unavailable(
                ReportCodes.PreviewFailed,
                "preview",
                _controller.PreviewUnavailableReasonValue,
                _controller.PreviewUnavailableReason);
            return false;
        }

        Exception error = ClearPreview();
        if (error != null)
        {
            report = new ApplyReport();
            report.ErrorKey(
                ReportCodes.PreviewFailed,
                _controller.SelectedType,
                "The previous Preview could not be discarded: " + error.Message,
                LocalizationKeys.ReportMessagePreviousPreviewNotDiscarded,
                error.Message);
            return false;
        }

        if (!TryReadSelectedSource(out object source, out CreatorFailure sourceFailure))
        {
            _controller.FailSelectedSource(sourceFailure);
            report = new ApplyReport();
            sourceFailure.AddTo(
                report,
                ReportCodes.PreviewFailed,
                _controller.SelectedType);
            return false;
        }

        if (!_catalog.TryCreatePreview(
            _controller.SelectedType,
            source,
            out PreviewInstance preview,
            out CreatorFailure previewFailure))
        {
            report = new ApplyReport();
            previewFailure.AddTo(
                report,
                ReportCodes.PreviewFailed,
                _controller.SelectedType ?? "$");
            return false;
        }

        _preview = preview;
        report = new ApplyReport();
        report.Info(
            ReportCodes.PreviewCreated,
            _controller.SelectedType,
            "Preview follows the pointer through the level view; Clear removes it. It is not part of the Room Overlay.");
        return true;
    }

    private bool TryReadSelectedSource(out object source, out CreatorFailure failure)
    {
        CreatorSourceProbeResult result = _controller.ReadSelectedSource();
        if (result.State == CreatorSourceProbeState.Ready && result.Source != null)
        {
            source = result.Source;
            failure = default;
            return true;
        }

        source = null;
        failure = result.State == CreatorSourceProbeState.Failed
            ? result.Failure
            : CreatorFailure.Keyed(
                LocalizationKeys.CatalogReasonSourceRetry,
                ResolveKey(LocalizationKeys.CatalogReasonSourceRetry));
        return false;
    }

    internal bool TryPlaceSelected(out ApplyReport report)
    {
        report = null;
        if (!_controller.PlaceAvailable)
        {
            report = Unavailable(
                ReportCodes.PlaceNotReady,
                "place",
                _controller.PlaceUnavailableReasonValue,
                _controller.PlaceUnavailableReason);
            return false;
        }

        if (!TryReadSelectedSource(out object source, out CreatorFailure sourceFailure))
        {
            _controller.FailSelectedSource(sourceFailure);
            report = new ApplyReport();
            sourceFailure.AddTo(
                report,
                ReportCodes.RuntimeCreateFailed,
                _controller.SelectedType);
            return false;
        }

        return _placeSelected(_controller.SelectedType, source);
    }

    internal void FollowPreview()
    {
        if (_preview != null)
            _preview.FollowCursor();
    }

    internal Exception ClearPreview()
    {
        PreviewInstance preview = _preview;
        if (preview == null)
            return null;

        try
        {
            preview.Dispose();
            _preview = null;
            return null;
        }
        catch (Exception exception)
        {
            return exception;
        }
    }

    private ApplyReport Unavailable(
        string code,
        string location,
        CatalogReason reason,
        string message)
    {
        ApplyReport report = new();
        if (reason.IsEmpty)
        {
            report.WarningKey(
                code,
                location,
                ResolveKey(LocalizationKeys.CatalogActionUnavailable),
                LocalizationKeys.CatalogActionUnavailable);
            return report;
        }

        if (string.IsNullOrEmpty(reason.Key))
        {
            // The controller had no editor-authored sentence for this state, so the reason is data
            // from the Level Framework registry or the runtime catalog and stays as written.
            report.Warning(code, location, message);
            return report;
        }

        if (string.IsNullOrEmpty(reason.Detail))
            report.WarningKey(code, location, message, reason.Key);
        else
            report.WarningKey(code, location, message, reason.Key, reason.Detail);
        return report;
    }

    private string ResolveKey(string key)
    {
        if (_localization == null)
            return EditorLocalizationFallback.MissingText;

        try
        {
            return EditorLocalizationFallback.Sanitize(key, _localization.Localize(key));
        }
        catch (Exception)
        {
            return EditorLocalizationFallback.MissingText;
        }
    }
}