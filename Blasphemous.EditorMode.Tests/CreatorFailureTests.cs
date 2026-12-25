using Blasphemous.EditorMode.Content;
using Blasphemous.EditorMode.Diagnostics;
using Blasphemous.EditorMode.Localization;
using System;
using Xunit;

namespace Blasphemous.EditorMode.Tests;

/// <summary>
/// Coverage of the keyed bodies the creator load, preview, and place paths draw.
/// </summary>
/// <remarks>
/// <para>
/// Every expected sentence is read from the shipped localization file through
/// <see cref="LocalizationFileFixture"/>, so no test keeps a key-to-English table of its own. The
/// tests assert report identity beside the drawn wording: severity, report code, location, and the
/// message key.
/// </para>
/// <para>
/// The reports are published through the real <see cref="ApplyReportSurface"/> and
/// <see cref="ApplyReportUiTextComposer"/>, so the fallback cases exercise the same handler chain
/// the widget uses.
/// </para>
/// </remarks>
public sealed class CreatorFailureTests
{
    private const string Location = "creator";
    private const string RuntimeDetail = "host unavailable.";

    [Theory]
    [InlineData(LocalizationFileFixture.EnglishLanguage, "no-loader", LocalizationKeys.CatalogReasonLoader)]
    [InlineData(LocalizationFileFixture.EnglishLanguage, "could-not-start", LocalizationKeys.ReportMessageCreatorSourceLoadCouldNotStart)]
    [InlineData(LocalizationFileFixture.EnglishLanguage, "no-enumerator", LocalizationKeys.ReportMessageCreatorSourceLoadNoEnumerator)]
    [InlineData(LocalizationFileFixture.EnglishLanguage, "failed-detail", LocalizationKeys.ReportMessageCreatorSourceLoadFailedDetail)]
    [InlineData(LocalizationFileFixture.EnglishLanguage, "failed-no-detail", LocalizationKeys.CatalogReasonLoadFailure)]
    [InlineData(LocalizationFileFixture.EnglishLanguage, "interrupted", LocalizationKeys.ReportMessageCreatorSourceLoadInterrupted)]
    [InlineData(LocalizationFileFixture.EnglishLanguage, "unreadable", LocalizationKeys.CatalogReasonReadFailure)]
    [InlineData(LocalizationFileFixture.EnglishLanguage, "unreadable-no-detail", LocalizationKeys.ReportMessageCreatorSourceReadFailed)]
    [InlineData(LocalizationFileFixture.EnglishLanguage, "no-object", LocalizationKeys.ReportMessageCreatorSourceNoObject)]
    [InlineData(LocalizationFileFixture.ChineseLanguage, "no-loader", LocalizationKeys.CatalogReasonLoader)]
    [InlineData(LocalizationFileFixture.ChineseLanguage, "could-not-start", LocalizationKeys.ReportMessageCreatorSourceLoadCouldNotStart)]
    [InlineData(LocalizationFileFixture.ChineseLanguage, "no-enumerator", LocalizationKeys.ReportMessageCreatorSourceLoadNoEnumerator)]
    [InlineData(LocalizationFileFixture.ChineseLanguage, "failed-detail", LocalizationKeys.ReportMessageCreatorSourceLoadFailedDetail)]
    [InlineData(LocalizationFileFixture.ChineseLanguage, "failed-no-detail", LocalizationKeys.CatalogReasonLoadFailure)]
    [InlineData(LocalizationFileFixture.ChineseLanguage, "interrupted", LocalizationKeys.ReportMessageCreatorSourceLoadInterrupted)]
    [InlineData(LocalizationFileFixture.ChineseLanguage, "unreadable", LocalizationKeys.CatalogReasonReadFailure)]
    [InlineData(LocalizationFileFixture.ChineseLanguage, "unreadable-no-detail", LocalizationKeys.ReportMessageCreatorSourceReadFailed)]
    [InlineData(LocalizationFileFixture.ChineseLanguage, "no-object", LocalizationKeys.ReportMessageCreatorSourceNoObject)]
    public void AnEditorAuthoredSourceFailureDrawsTheShippedSentence(
        string language,
        string kind,
        string expectedKey)
    {
        CreatorFailure failure = CreateSourceFailure(kind);

        Assert.Equal(expectedKey, failure.Key);
        Assert.False(failure.IsExternal);
        Assert.True(failure.HasFailure);

        ApplyReport report = new();
        failure.AddTo(report, ReportCodes.RuntimeCreateFailed, Location);

        ApplyReportEntry entry = Assert.Single(report.Entries);
        Assert.Equal(ApplySeverity.Error, entry.Severity);
        Assert.Equal(ReportCodes.RuntimeCreateFailed, entry.Code);
        Assert.Equal(Location, entry.Location);
        Assert.Equal(expectedKey, entry.MessageKey);
        Assert.Equal(failure.Message, entry.Message);
        Assert.Equal(failure.Detail, OnlyArgument(entry));

        AssertDrawnBody(language, expectedKey, entry, report, ReportCodes.RuntimeCreateFailed);
    }

    [Theory]
    [InlineData(LocalizationFileFixture.EnglishLanguage, "inventory", LocalizationKeys.ReportMessageCreatorPreviewInventoryMissing)]
    [InlineData(LocalizationFileFixture.EnglishLanguage, "source-factory", LocalizationKeys.ReportMessageCreatorPreviewSourceFactoryUnavailable)]
    [InlineData(LocalizationFileFixture.EnglishLanguage, "not-isolated", LocalizationKeys.ReportMessageCreatorPreviewNotIsolated)]
    [InlineData(LocalizationFileFixture.EnglishLanguage, "gameplay-affecting", LocalizationKeys.ReportMessageCreatorPreviewGameplayAffecting)]
    [InlineData(LocalizationFileFixture.EnglishLanguage, "creation-failed", LocalizationKeys.ReportMessageCreatorPreviewCreationFailed)]
    [InlineData(LocalizationFileFixture.ChineseLanguage, "inventory", LocalizationKeys.ReportMessageCreatorPreviewInventoryMissing)]
    [InlineData(LocalizationFileFixture.ChineseLanguage, "source-factory", LocalizationKeys.ReportMessageCreatorPreviewSourceFactoryUnavailable)]
    [InlineData(LocalizationFileFixture.ChineseLanguage, "not-isolated", LocalizationKeys.ReportMessageCreatorPreviewNotIsolated)]
    [InlineData(LocalizationFileFixture.ChineseLanguage, "gameplay-affecting", LocalizationKeys.ReportMessageCreatorPreviewGameplayAffecting)]
    [InlineData(LocalizationFileFixture.ChineseLanguage, "creation-failed", LocalizationKeys.ReportMessageCreatorPreviewCreationFailed)]
    public void AnEditorAuthoredPreviewFailureDrawsTheShippedSentence(
        string language,
        string kind,
        string expectedKey)
    {
        CreatorFailure failure = CreatePreviewFailure(kind);

        Assert.Equal(expectedKey, failure.Key);
        Assert.False(failure.IsExternal);

        ApplyReport report = new();
        failure.AddTo(report, ReportCodes.PreviewFailed, "preview");

        ApplyReportEntry entry = Assert.Single(report.Entries);
        Assert.Equal(ApplySeverity.Error, entry.Severity);
        Assert.Equal(ReportCodes.PreviewFailed, entry.Code);
        Assert.Equal("preview", entry.Location);
        Assert.Equal(expectedKey, entry.MessageKey);
        Assert.Equal(failure.Detail, OnlyArgument(entry));

        AssertDrawnBody(language, expectedKey, entry, report, ReportCodes.PreviewFailed);
    }

    [Fact]
    public void AnExternalRegistryFailureKeepsItsTextAndStaysUnkeyed()
    {
        CreatorFailure failure = CreatorFailure.External("Registry lookup failed.", true);

        Assert.Null(failure.Key);
        Assert.True(failure.IsExternal);
        Assert.True(failure.RegistryFailure);

        ApplyReport report = new();
        failure.AddTo(report, ReportCodes.CreatorUnsupported, Location);

        ApplyReportEntry entry = Assert.Single(report.Entries);
        Assert.Equal(ApplySeverity.Error, entry.Severity);
        Assert.Null(entry.MessageKey);
        Assert.Empty(entry.MessageArguments);
        Assert.Equal("Registry lookup failed.", entry.Message);

        ApplyReportSurface surface = new(
            LocalizationFileFixture.Seam(LocalizationFileFixture.ChineseLanguage));
        surface.Publish("Creator source", report);
        Assert.Equal(
            "[" + ReportCodes.CreatorUnsupported + "] Registry lookup failed.",
            surface.ActionableMessage);
    }

    [Theory]
    [InlineData("no-loader")]
    [InlineData("could-not-start")]
    [InlineData("failed-detail")]
    [InlineData("interrupted")]
    [InlineData("unreadable")]
    [InlineData("no-object")]
    public void TheCatalogStoresTheSameKeyAndDetailTheReportDraws(string kind)
    {
        CreatorFailure failure = CreateSourceFailure(kind);
        CatalogReason reason = failure.ToCatalogReason();

        Assert.Equal(failure.Key, reason.Key);
        Assert.Equal(failure.Detail, reason.Detail);
        Assert.Null(reason.Text);
        Assert.False(reason.IsEmpty);
    }

    [Fact]
    public void AnExternalFailureBecomesCatalogText()
    {
        CatalogReason reason = CreatorFailure
            .External("Registry lookup failed.", true)
            .ToCatalogReason();

        Assert.Null(reason.Key);
        Assert.Equal("Registry lookup failed.", reason.Text);
        Assert.Null(reason.Detail);
    }

    [Fact]
    public void AKeyedFailureRedrawsInTheNewLanguageWithoutRepublishing()
    {
        SwitchingSeam seam = new(LocalizationFileFixture.EnglishLanguage);
        ApplyReportSurface surface = new(seam);

        ApplyReport report = new();
        CreatorFailure.ResultUnreadable(RuntimeDetail).AddTo(
            report,
            ReportCodes.RuntimeCreateFailed,
            Location);
        surface.Publish("Creator source", report);

        LocalizationDocument document = LocalizationFileFixture.ParseShipped();
        string english = surface.ActionableMessage;
        seam.Language = LocalizationFileFixture.ChineseLanguage;
        string chinese = surface.ActionableMessage;

        Assert.Equal(
            "[" + ReportCodes.RuntimeCreateFailed + "] " + string.Format(
                document.Text(
                    LocalizationFileFixture.EnglishLanguage,
                    LocalizationKeys.CatalogReasonReadFailure),
                RuntimeDetail),
            english);
        Assert.Equal(
            "[" + ReportCodes.RuntimeCreateFailed + "] " + string.Format(
                document.Text(
                    LocalizationFileFixture.ChineseLanguage,
                    LocalizationKeys.CatalogReasonReadFailure),
                RuntimeDetail),
            chinese);
        Assert.NotEqual(english, chinese);
    }

    [Fact]
    public void AMissingSeamDrawsThePlaceholderInsteadOfTheRawKey()
    {
        ApplyReportSurface surface = new();
        ApplyReport report = new();
        CreatorFailure.LoadInterrupted().AddTo(
            report,
            ReportCodes.RuntimeCreateFailed,
            Location);
        surface.Publish("Creator source", report);

        Assert.Equal(
            "[" + ReportCodes.RuntimeCreateFailed + "] "
                + EditorLocalizationFallback.MissingText,
            surface.ActionableMessage);
        Assert.DoesNotContain(
            LocalizationKeys.ReportMessageCreatorSourceLoadInterrupted,
            surface.ActionableMessage);
    }

    [Fact]
    public void AMissingKeyDrawsThePlaceholderInsteadOfTheRawKey()
    {
        ApplyReportSurface surface = new(new MissingKeySeam());
        ApplyReport report = new();
        CreatorFailure.NoObject().AddTo(
            report,
            ReportCodes.RuntimeCreateFailed,
            Location);
        surface.Publish("Creator source", report);

        Assert.Equal(
            "[" + ReportCodes.RuntimeCreateFailed + "] "
                + EditorLocalizationFallback.MissingText,
            surface.ActionableMessage);
        Assert.DoesNotContain(
            LocalizationKeys.ReportMessageCreatorSourceNoObject,
            surface.ActionableMessage);
    }

    [Fact]
    public void AThrowingLookupDrawsThePlaceholderInsteadOfThrowing()
    {
        ApplyReportSurface surface = new(new ThrowingSeam());
        ApplyReport report = new();
        CreatorFailure.NoObject().AddTo(
            report,
            ReportCodes.RuntimeCreateFailed,
            Location);
        surface.Publish("Creator source", report);

        Assert.Equal(
            "[" + ReportCodes.RuntimeCreateFailed + "] "
                + EditorLocalizationFallback.MissingText,
            surface.ActionableMessage);
    }

    [Fact]
    public void AMalformedTemplateDrawsThePlaceholderInsteadOfThrowing()
    {
        ApplyReportSurface surface = new(new MalformedTemplateSeam());
        ApplyReport report = new();
        CreatorFailure.ResultUnreadable(RuntimeDetail).AddTo(
            report,
            ReportCodes.RuntimeCreateFailed,
            Location);
        surface.Publish("Creator source", report);

        Assert.Equal(
            "[" + ReportCodes.RuntimeCreateFailed + "] "
                + EditorLocalizationFallback.MissingText,
            surface.ActionableMessage);
        Assert.DoesNotContain(RuntimeDetail, surface.ActionableMessage);
    }

    [Theory]
    [InlineData(LocalizationFileFixture.EnglishLanguage)]
    [InlineData(LocalizationFileFixture.ChineseLanguage)]
    public void PreviewSourceFailureThroughTheRouterDrawsTheShippedSentence(string language)
    {
        RuntimeCreatorInventory inventory = RuntimeCreatorInventory.FromRegistryEntries(
            new[]
            {
                new RuntimeCreatorRegistryEntry("broken", true, true),
                new RuntimeCreatorRegistryEntry("healthy", true, true)
            });
        int brokenProbeCount = 0;
        CreatorCatalogController controller = new(
            inventory,
            type =>
            {
                if (!string.Equals(type, "broken", StringComparison.Ordinal))
                    return CreatorSourceProbe.Inspect(() => new object());

                brokenProbeCount++;
                return brokenProbeCount == 1
                    ? CreatorSourceProbeResult.NotLoaded()
                    : CreatorSourceProbe.Inspect(
                        () => throw new InvalidOperationException("Creator source getter failed."));
            },
            localization: LocalizationFileFixture.Seam(language));
        Assert.True(controller.TrySetSourceState(
            "broken",
            CreatorCatalogSourceState.Ready,
            null));
        ContentCatalog catalog = ContentCatalog.FromInventory(
            inventory,
            metadata => new PreviewInstance(metadata, null));
        CreatorCatalogActionRouter router = new(
            controller,
            catalog,
            (_, _) => throw new InvalidOperationException("Place must not run."));
        Assert.True(router.TrySelect("broken", out _));

        Assert.False(router.TryPreviewSelected(out ApplyReport report));

        ApplyReportEntry entry = Assert.Single(report.Entries);
        Assert.Equal(ApplySeverity.Error, entry.Severity);
        Assert.Equal(ReportCodes.PreviewFailed, entry.Code);
        Assert.Equal(LocalizationKeys.CatalogReasonReadFailure, entry.MessageKey);
        Assert.Equal("Creator source getter failed.", OnlyArgument(entry));
        AssertDrawnBody(
            language,
            LocalizationKeys.CatalogReasonReadFailure,
            entry,
            report,
            ReportCodes.PreviewFailed);
    }

    [Fact]
    public void PlaceSourceFailureThroughTheRouterDrawsTheShippedSentence()
    {
        RuntimeCreatorInventory inventory = RuntimeCreatorInventory.FromRegistryEntries(
            new[]
            {
                new RuntimeCreatorRegistryEntry("broken", true, true),
                new RuntimeCreatorRegistryEntry("healthy", true, true)
            });
        int brokenProbeCount = 0;
        CreatorCatalogController controller = new(
            inventory,
            type =>
            {
                if (!string.Equals(type, "broken", StringComparison.Ordinal))
                    return CreatorSourceProbe.Inspect(() => new object());

                brokenProbeCount++;
                return brokenProbeCount == 1
                    ? CreatorSourceProbeResult.NotLoaded()
                    : CreatorSourceProbe.Inspect(
                        () => throw new InvalidOperationException(
                            "Creator source object was destroyed."));
            },
            localization: LocalizationFileFixture.Seam(
                LocalizationFileFixture.ChineseLanguage));
        Assert.True(controller.TrySetSourceState(
            "broken",
            CreatorCatalogSourceState.Ready,
            null));
        controller.SetPlacementReady(true);
        CreatorCatalogActionRouter router = new(
            controller,
            ContentCatalog.FromInventory(inventory),
            (_, _) => throw new InvalidOperationException("Place must not run."));
        Assert.True(router.TrySelect("broken", out _));

        Assert.False(router.TryPlaceSelected(out ApplyReport report));

        ApplyReportEntry entry = Assert.Single(report.Entries);
        Assert.Equal(ApplySeverity.Error, entry.Severity);
        Assert.Equal(ReportCodes.RuntimeCreateFailed, entry.Code);
        Assert.Equal(LocalizationKeys.CatalogReasonReadFailure, entry.MessageKey);
        Assert.Equal("Creator source object was destroyed.", OnlyArgument(entry));
        AssertDrawnBody(
            LocalizationFileFixture.ChineseLanguage,
            LocalizationKeys.CatalogReasonReadFailure,
            entry,
            report,
            ReportCodes.RuntimeCreateFailed);
    }

    [Fact]
    public void PreviewCreationFailureThroughTheRouterDrawsTheShippedSentence()
    {
        RuntimeCreatorInventory inventory = RuntimeCreatorInventory.FromRegistryEntries(
            new[] { new RuntimeCreatorRegistryEntry("creator", true, true) });
        object source = new();
        CreatorCatalogController controller = new(
            inventory,
            _ => CreatorSourceProbe.Inspect(() => source),
            localization: LocalizationFileFixture.Seam(
                LocalizationFileFixture.ChineseLanguage));
        Assert.True(controller.TrySetSourceState(
            "creator",
            CreatorCatalogSourceState.Ready,
            null));
        ContentCatalog catalog = ContentCatalog.FromInventory(
            inventory,
            sourcePreviewFactory: (metadata, captured) => null);
        CreatorCatalogActionRouter router = new(
            controller,
            catalog,
            (_, _) => true);
        Assert.True(router.TrySelect("creator", out _));

        Assert.False(router.TryPreviewSelected(out ApplyReport report));

        ApplyReportEntry entry = Assert.Single(report.Entries);
        Assert.Equal(ApplySeverity.Error, entry.Severity);
        Assert.Equal(ReportCodes.PreviewFailed, entry.Code);
        Assert.Equal(
            LocalizationKeys.ReportMessageCreatorPreviewNotIsolated,
            entry.MessageKey);

        string expected = "[" + ReportCodes.PreviewFailed + "] "
            + LocalizationFileFixture.ParseShipped().Text(
                LocalizationFileFixture.ChineseLanguage,
                LocalizationKeys.ReportMessageCreatorPreviewNotIsolated);
        ApplyReportSurface surface = new(
            LocalizationFileFixture.Seam(LocalizationFileFixture.ChineseLanguage));
        surface.Publish("Preview", report);
        Assert.Equal(expected, surface.ActionableMessage);
    }

    [Fact]
    public void AnUnavailablePreviewWarningDrawsTheKeyedCatalogSentence()
    {
        RuntimeCreatorInventory inventory = RuntimeCreatorInventory.FromRegistryEntries(
            new[] { new RuntimeCreatorRegistryEntry("no-loader", false, true) });
        CreatorCatalogController controller = new(
            inventory,
            localization: LocalizationFileFixture.Seam(
                LocalizationFileFixture.ChineseLanguage));
        CreatorCatalogActionRouter router = new(
            controller,
            ContentCatalog.FromInventory(inventory),
            (_, _) => true);
        Assert.True(router.TrySelect("no-loader", out _));

        Assert.False(router.TryPreviewSelected(out ApplyReport report));

        ApplyReportEntry entry = Assert.Single(report.Entries);
        Assert.Equal(ApplySeverity.Warning, entry.Severity);
        Assert.Equal(ReportCodes.PreviewFailed, entry.Code);
        Assert.Equal(LocalizationKeys.CatalogReasonLoader, entry.MessageKey);

        LocalizationDocument document = LocalizationFileFixture.ParseShipped();
        string expected = "[" + ReportCodes.PreviewFailed + "] "
            + document.Text(
                LocalizationFileFixture.ChineseLanguage,
                LocalizationKeys.CatalogReasonLoader);
        ApplyReportSurface surface = new(
            LocalizationFileFixture.Seam(LocalizationFileFixture.ChineseLanguage));
        surface.Publish("Preview", report);
        Assert.Equal(expected, surface.ActionableMessage);
    }

    private static void AssertDrawnBody(
        string language,
        string expectedKey,
        ApplyReportEntry entry,
        ApplyReport report,
        string reportCode)
    {
        LocalizationDocument document = LocalizationFileFixture.ParseShipped();
        string expected = "[" + reportCode + "] " + string.Format(
            document.Text(language, expectedKey),
            entry.MessageArguments);
        ApplyReportSurface surface = new(LocalizationFileFixture.Seam(language));
        surface.Publish("Creator source", report);

        Assert.Equal(expected, surface.ActionableMessage);
        Assert.DoesNotContain(EditorLocalizationFallback.MissingText, surface.ActionableMessage);
        Assert.DoesNotContain(expectedKey, surface.ActionableMessage);
    }

    private static object OnlyArgument(ApplyReportEntry entry)
    {
        return entry.MessageArguments.Length == 0
            ? null
            : entry.MessageArguments[0];
    }

    private static CreatorFailure CreateSourceFailure(string kind)
    {
        switch (kind)
        {
            case "no-loader":
                return CreatorFailure.NoRuntimeLoader();
            case "could-not-start":
                return CreatorFailure.LoadCouldNotStart(RuntimeDetail);
            case "no-enumerator":
                return CreatorFailure.LoadReturnedNoEnumerator();
            case "failed-detail":
                return CreatorFailure.LoadFailed(RuntimeDetail);
            case "failed-no-detail":
                return CreatorFailure.LoadFailed(null);
            case "interrupted":
                return CreatorFailure.LoadInterrupted();
            case "unreadable":
                return CreatorFailure.ResultUnreadable(RuntimeDetail);
            case "unreadable-no-detail":
                return CreatorFailure.ResultUnreadable(null);
            case "no-object":
                return CreatorFailure.NoObject();
            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown source failure kind.");
        }
    }

    private static CreatorFailure CreatePreviewFailure(string kind)
    {
        switch (kind)
        {
            case "inventory":
                return CreatorFailure.PreviewInventoryMissing("bell-iron");
            case "source-factory":
                return CreatorFailure.PreviewSourceFactoryUnavailable();
            case "not-isolated":
                return CreatorFailure.PreviewNotIsolated();
            case "gameplay-affecting":
                return CreatorFailure.PreviewGameplayAffecting();
            case "creation-failed":
                return CreatorFailure.PreviewCreationFailed(RuntimeDetail);
            default:
                throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown preview failure kind.");
        }
    }

    /// <summary>Seam whose answer follows the language currently selected.</summary>
    private sealed class SwitchingSeam : IEditorLocalization
    {
        private readonly LocalizationDocument _document;

        internal SwitchingSeam(string language)
        {
            _document = LocalizationFileFixture.ParseShipped();
            Language = language;
        }

        internal string Language { get; set; }

        public string Localize(string key)
        {
            return _document.Text(Language, key);
        }
    }

    /// <summary>Seam that answers with the requested key, the shape a broken registration produces.</summary>
    private sealed class MissingKeySeam : IEditorLocalization
    {
        public string Localize(string key)
        {
            return key;
        }
    }

    private sealed class ThrowingSeam : IEditorLocalization
    {
        public string Localize(string key)
        {
            throw new InvalidOperationException("Lookup failed.");
        }
    }

    /// <summary>Seam whose answer declares two slots for a one-argument template.</summary>
    private sealed class MalformedTemplateSeam : IEditorLocalization
    {
        public string Localize(string key)
        {
            return "{0} {1}";
        }
    }
}