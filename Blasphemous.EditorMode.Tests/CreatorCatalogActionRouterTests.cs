using Blasphemous.EditorMode.Content;
using Blasphemous.EditorMode.Diagnostics;
using Blasphemous.EditorMode.Localization;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Blasphemous.EditorMode.Tests;

public sealed class CreatorCatalogActionRouterTests
{
    [Fact]
    public void Selecting_another_creator_clears_the_previous_preview()
    {
        int disposed = 0;
        CreatorCatalogActionRouter router = CreateRouter(
            out CreatorCatalogController controller,
            out _,
            out _,
            () => disposed++);
        controller.TrySetSourceState("first", CreatorCatalogSourceState.Ready, null);
        Assert.True(router.TrySelect("first", out ApplyReport selectReport), selectReport?.ToSummary("select"));
        Assert.True(router.TryPreviewSelected(out ApplyReport previewReport), previewReport?.ToSummary("preview"));
        PreviewInstance preview = router.Preview;
        Assert.NotNull(preview);

        Assert.True(router.TrySelect("second", out selectReport), selectReport?.ToSummary("select"));

        Assert.True(preview.IsDisposed);
        Assert.Null(router.Preview);
        Assert.Equal(1, disposed);
    }

    [Fact]
    public void Failed_preview_cleanup_keeps_ownership_and_a_later_clear_retries()
    {
        RuntimeCreatorInventory inventory = RuntimeCreatorInventory.FromRegistryEntries(
            new[]
            {
                new RuntimeCreatorRegistryEntry("first", true, true),
                new RuntimeCreatorRegistryEntry("second", true, true)
            });
        object source = new();
        CreatorCatalogController controller = new(
            inventory,
            _ => CreatorSourceProbe.Inspect(() => source));
        int cleanupAttempts = 0;
        int followAttempts = 0;
        ContentCatalog catalog = ContentCatalog.FromInventory(
            inventory,
            sourcePreviewFactory: (metadata, _) => new PreviewInstance(
                metadata,
                () =>
                {
                    cleanupAttempts++;
                    if (cleanupAttempts == 1)
                        throw new InvalidOperationException("Preview cleanup failed.");
                },
                () => followAttempts++));
        CreatorCatalogActionRouter router = new(
            controller,
            catalog,
            (_, _) => true);
        Assert.True(router.TrySelect("first", out _));
        Assert.True(router.TryPreviewSelected(out ApplyReport previewReport), previewReport?.ToSummary("preview"));
        PreviewInstance preview = router.Preview;
        Assert.NotNull(preview);
        router.FollowPreview();
        Assert.Equal(1, followAttempts);

        Assert.True(router.TrySelect("second", out ApplyReport selectReport), selectReport?.ToSummary("select"));

        Assert.Contains(selectReport.Entries, entry => entry.Code == ReportCodes.PreviewFailed);
        Assert.Same(preview, router.Preview);
        Assert.False(preview.IsDisposed);
        router.FollowPreview();
        Assert.Equal(2, followAttempts);
        Assert.Equal(1, cleanupAttempts);

        Assert.Null(router.ClearPreview());

        Assert.Null(router.Preview);
        Assert.True(preview.IsDisposed);
        Assert.Equal(2, cleanupAttempts);
        router.FollowPreview();
        Assert.Equal(2, followAttempts);
    }

    [Fact]
    public void Place_without_preview_places_the_selected_creator()
    {
        CreatorCatalogActionRouter router = CreateRouter(
            out CreatorCatalogController controller,
            out _,
            out List<string> placedTypes,
            null);
        controller.TrySetSourceState("creator", CreatorCatalogSourceState.Ready, null);
        controller.SetPlacementReady(true);
        Assert.True(router.TrySelect("creator", out _));

        Assert.True(router.TryPlaceSelected(out ApplyReport report), report?.ToSummary("place"));

        Assert.Null(report);
        Assert.Equal("creator", Assert.Single(placedTypes));
        Assert.Null(router.Preview);
    }

    [Fact]
    public void Successful_place_preserves_the_current_preview()
    {
        int disposed = 0;
        CreatorCatalogActionRouter router = CreateRouter(
            out CreatorCatalogController controller,
            out _,
            out List<string> placedTypes,
            () => disposed++);
        controller.TrySetSourceState("creator", CreatorCatalogSourceState.Ready, null);
        controller.SetPlacementReady(true);
        Assert.True(router.TrySelect("creator", out _));
        Assert.True(router.TryPreviewSelected(out ApplyReport previewReport), previewReport?.ToSummary("preview"));
        PreviewInstance preview = router.Preview;

        Assert.True(router.TryPlaceSelected(out ApplyReport placeReport), placeReport?.ToSummary("place"));

        Assert.Equal("creator", Assert.Single(placedTypes));
        Assert.Same(preview, router.Preview);
        Assert.False(preview.IsDisposed);
        Assert.Equal(0, disposed);
    }

    [Fact]
    public void Unavailable_place_reports_the_reason_without_invoking_placement()
    {
        CreatorCatalogActionRouter router = CreateRouter(
            out CreatorCatalogController controller,
            out _,
            out List<string> placedTypes,
            null,
            hasModifier: false);
        controller.TrySetSourceState("creator", CreatorCatalogSourceState.Ready, null);
        controller.SetPlacementReady(true);
        Assert.True(router.TrySelect("creator", out _));

        Assert.False(router.TryPlaceSelected(out ApplyReport report));

        Assert.Empty(placedTypes);
        Assert.Contains(report.Entries, entry => entry.Code == ReportCodes.PlaceNotReady);
        Assert.Contains(
            report.Entries,
            entry => entry.Message.IndexOf(
                LocalizationKeys.CatalogReasonModifier,
                StringComparison.Ordinal) >= 0);
        Assert.Equal(
            LocalizationKeys.CatalogReasonModifier,
            Assert.Single(report.Entries).MessageKey);
    }

    [Fact]
    public void Preview_source_read_failure_marks_the_selected_creator_and_skips_preview_creation()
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
            localization: Localization);
        Assert.True(controller.TrySetSourceState(
            "broken",
            CreatorCatalogSourceState.Ready,
            null));
        int previewCreations = 0;
        ContentCatalog catalog = ContentCatalog.FromInventory(
            inventory,
            metadata =>
            {
                previewCreations++;
                return new PreviewInstance(metadata, null);
            });
        CreatorCatalogActionRouter router = new(
            controller,
            catalog,
            (_, _) => throw new InvalidOperationException("Place must not run."));
        Assert.True(router.TrySelect("broken", out _));

        Assert.False(router.TryPreviewSelected(out ApplyReport report));

        Assert.Equal(0, previewCreations);
        Assert.Equal(CreatorCatalogSourceState.Failed, controller.GetSourceState("broken"));
        Assert.Equal(CreatorCatalogSourceState.Ready, controller.GetSourceState("healthy"));
        ApplyReportEntry entry = Assert.Single(report.Entries);
        Assert.Equal(ReportCodes.PreviewFailed, entry.Code);
        Assert.Equal(ApplySeverity.Error, entry.Severity);
        Assert.Equal(LocalizationKeys.CatalogReasonReadFailure, entry.MessageKey);
        Assert.Contains(
            "Creator source getter failed.",
            entry.Message,
            StringComparison.Ordinal);

        LocalizationDocument document = LocalizationFileFixture.ParseShipped();
        ApplyReportSurface surface = new(
            LocalizationFileFixture.Seam(LocalizationFileFixture.ChineseLanguage));
        new ApplyReportPublisher(surface, null).Publish("Preview", report);
        string drawnFrame = string.Format(
            document.Text(
                LocalizationFileFixture.ChineseLanguage,
                LocalizationKeys.CatalogReasonReadFailure),
            "Creator source getter failed.");
        Assert.Contains(ReportCodes.PreviewFailed, surface.ActionableMessage);
        Assert.Contains(drawnFrame, surface.ActionableMessage);
        Assert.DoesNotContain(
            report.Entries,
            item => item.Code == ReportCodes.PreviewCreated);
        CreatorCatalogSnapshot snapshot = controller.CreateSnapshot();
        Assert.Contains("Creator source getter failed.", snapshot.DetailsText);
        Assert.Contains(LocalizationKeys.CatalogDetailsRetry, snapshot.DetailsText);
        Assert.False(controller.PreviewAvailable);
        Assert.False(controller.PlaceAvailable);

        controller.SetPlacementReady(true);
        Assert.True(router.TrySelect("healthy", out _));
        Assert.Equal(CreatorCatalogSourceState.Failed, controller.GetSourceState("broken"));
        Assert.True(controller.PreviewAvailable);
        Assert.True(controller.PlaceAvailable);
    }

    [Fact]
    public void Place_source_read_failure_marks_the_selected_creator_and_skips_runtime_placement()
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
                        () => throw new InvalidOperationException("Creator source object was destroyed."));
            },
            localization: Localization);
        Assert.True(controller.TrySetSourceState(
            "broken",
            CreatorCatalogSourceState.Ready,
            null));
        controller.SetPlacementReady(true);
        ContentCatalog catalog = ContentCatalog.FromInventory(inventory);
        int placements = 0;
        CreatorCatalogActionRouter router = new(
            controller,
            catalog,
            (_, _) =>
            {
                placements++;
                return true;
            });
        Assert.True(router.TrySelect("broken", out _));

        Assert.False(router.TryPlaceSelected(out ApplyReport report));

        Assert.Equal(0, placements);
        Assert.Equal(CreatorCatalogSourceState.Failed, controller.GetSourceState("broken"));
        Assert.Equal(CreatorCatalogSourceState.Ready, controller.GetSourceState("healthy"));
        Assert.Contains(
            report.Entries,
            entry => entry.Message.IndexOf(
                "Creator source object was destroyed.",
                StringComparison.Ordinal) >= 0);
        Assert.True(report.HasErrors);
        Assert.DoesNotContain(
            report.Entries,
            entry => entry.Severity == ApplySeverity.Info);
        CreatorCatalogSnapshot snapshot = controller.CreateSnapshot();
        Assert.Contains("Creator source object was destroyed.", snapshot.DetailsText);
        Assert.Contains(LocalizationKeys.CatalogDetailsRetry, snapshot.DetailsText);
        Assert.False(controller.PreviewAvailable);
        Assert.False(controller.PlaceAvailable);
    }

    [Fact]
    public void Preview_and_place_each_read_the_selected_source_once()
    {
        RuntimeCreatorInventory inventory = RuntimeCreatorInventory.FromRegistryEntries(
            new[] { new RuntimeCreatorRegistryEntry("creator", true, true) });
        object source = new();
        int sourceReads = 0;
        CreatorCatalogController controller = new(
            inventory,
            _ =>
            {
                sourceReads++;
                return CreatorSourceProbe.Inspect(() => source);
            });
        sourceReads = 0;
        object previewSource = null;
        object placeSource = null;
        ContentCatalog catalog = ContentCatalog.FromInventory(
            inventory,
            sourcePreviewFactory: (metadata, capturedSource) =>
            {
                previewSource = capturedSource;
                return new PreviewInstance(metadata, null);
            });
        CreatorCatalogActionRouter router = new(
            controller,
            catalog,
            (_, capturedSource) =>
            {
                placeSource = capturedSource;
                return true;
            });
        controller.SetPlacementReady(true);
        Assert.True(router.TrySelect("creator", out _));

        Assert.True(router.TryPreviewSelected(out ApplyReport previewReport), previewReport?.ToSummary("preview"));
        Assert.Same(source, previewSource);
        Assert.Equal(1, sourceReads);

        Assert.True(router.TryPlaceSelected(out _));
        Assert.Same(source, placeSource);
        Assert.Equal(2, sourceReads);
    }

    [Fact]
    public void Failed_action_source_retries_only_after_explicit_reselection()
    {
        RuntimeCreatorRegistryEntry[] entries = Enumerable.Range(0, 7)
            .Select(index => new RuntimeCreatorRegistryEntry(
                index == 0 ? "broken" : "creator-" + index,
                true,
                true))
            .ToArray();
        RuntimeCreatorInventory inventory = RuntimeCreatorInventory.FromRegistryEntries(entries);
        int brokenReads = 0;
        object source = new();
        CreatorCatalogController controller = new(
            inventory,
            type =>
            {
                if (!string.Equals(type, "broken", StringComparison.Ordinal))
                    return CreatorSourceProbe.Inspect(() => source);

                brokenReads++;
                return brokenReads == 1
                    ? CreatorSourceProbeResult.NotLoaded()
                    : CreatorSourceProbeResult.Failed("Action-time source read failed.");
            });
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

        Assert.False(router.TryPreviewSelected(out ApplyReport report));
        Assert.Contains(
            report.Entries,
            entry => entry.Message.IndexOf(
                "Action-time source read failed.",
                StringComparison.Ordinal) >= 0);

        Assert.True(controller.NextPage());
        Assert.True(controller.PreviousPage());
        Assert.False(controller.TryBeginNextSourceLoad(out _, out _));

        Assert.True(router.TrySelect("broken", out _));
        Assert.True(controller.TryBeginNextSourceLoad(out string type, out int generation));
        Assert.Equal("broken", type);
        Assert.Equal(CreatorCatalogSourceState.Loading, controller.GetSourceState(type));
        Assert.True(controller.CompleteSourceLoad(type, generation, true, null));
        Assert.Equal(CreatorCatalogSourceState.Ready, controller.GetSourceState(type));
        Assert.True(controller.PreviewAvailable);
        Assert.True(controller.PlaceAvailable);
    }

    [Fact]
    public void Preview_rejects_an_action_time_source_that_the_availability_check_rejects()
    {
        object source = new();
        int reads = 0;
        CreatorCatalogController controller = new(
            RuntimeCreatorInventory.FromRegistryEntries(
                new[] { new RuntimeCreatorRegistryEntry("creator", true, true) }),
            _ =>
            {
                reads++;
                return reads == 1
                    ? CreatorSourceProbeResult.NotLoaded()
                    : CreatorSourceProbe.Inspect(
                        () => source,
                        _ => true);
            });
        Assert.True(controller.TrySetSourceState(
            "creator",
            CreatorCatalogSourceState.Ready,
            null));
        int previewCreations = 0;
        ContentCatalog catalog = ContentCatalog.FromInventory(
            RuntimeCreatorInventory.FromRegistryEntries(
                new[] { new RuntimeCreatorRegistryEntry("creator", true, true) }),
            metadata =>
            {
                previewCreations++;
                return new PreviewInstance(metadata, null);
            });
        CreatorCatalogActionRouter router = new(
            controller,
            catalog,
            (_, _) => throw new InvalidOperationException("Place must not run."));
        Assert.True(router.TrySelect("creator", out _));

        Assert.False(router.TryPreviewSelected(out ApplyReport report));

        Assert.Equal(0, previewCreations);
        Assert.Equal(CreatorCatalogSourceState.Failed, controller.GetSourceState("creator"));
        Assert.Contains(
            report.Entries,
            entry => string.Equals(entry.Code, ReportCodes.PreviewFailed, StringComparison.Ordinal)
                && entry.Severity == ApplySeverity.Error);
    }

    [Fact]
    public void Preview_status_suffix_comes_from_a_key_and_the_display_name_is_not_translated()
    {
        RuntimeCreatorInventory inventory = RuntimeCreatorInventory.FromRegistryEntries(
            new[] { new RuntimeCreatorRegistryEntry("creator", true, true) });
        object source = new();
        CreatorCatalogController controller = new(
            inventory,
            _ => CreatorSourceProbe.Inspect(() => source),
            localization: Localization);
        ContentCatalog catalog = ContentCatalog.FromInventory(
            inventory,
            sourcePreviewFactory: (metadata, _) => new PreviewInstance(metadata, null));
        CreatorCatalogActionRouter router = new(
            controller,
            catalog,
            (_, _) => true,
            Localization);

        Assert.Equal(
            CreatorCatalogActionRouter.NoPreviewSentinel,
            router.PreviewStatus);

        Assert.True(router.TrySelect("creator", out _));
        Assert.True(router.TryPreviewSelected(out ApplyReport report), report?.ToSummary("preview"));
        CreatorMetadata metadata = inventory.Entries.Single();

        string status = router.PreviewStatus;

        Assert.Contains(Localization.Localize(LocalizationKeys.CatalogPreviewSuffix), status);
        Assert.Contains(metadata.DisplayName, status);
        Assert.DoesNotContain(LocalizationKeys.CatalogPreviewSuffix, metadata.DisplayName);
        Assert.DoesNotContain("<", metadata.DisplayName);
    }

    [Fact]
    public void Preview_unavailable_warning_resolves_again_when_the_language_changes()
    {
        LanguageSwitchingLocalization localization = new("en");
        RuntimeCreatorInventory inventory = RuntimeCreatorInventory.FromRegistryEntries(
            new[] { new RuntimeCreatorRegistryEntry("creator", true, true) });
        CreatorCatalogController controller = new(inventory, localization: localization);
        CreatorCatalogActionRouter router = new(
            controller,
            ContentCatalog.FromInventory(inventory),
            (_, _) => throw new InvalidOperationException("Place must not run."),
            localization);
        Assert.True(router.TrySelect("creator", out _));

        Assert.False(router.TryPreviewSelected(out ApplyReport report));

        ApplyReportEntry entry = Assert.Single(report.Entries);
        Assert.Equal(ApplySeverity.Warning, entry.Severity);
        Assert.Equal(ReportCodes.PreviewFailed, entry.Code);
        Assert.Equal("preview", entry.Location);
        Assert.Equal(LocalizationKeys.CatalogReasonNotLoaded, entry.MessageKey);
        AssertActionableBodyFollowsTheLanguage("Preview", localization, report, entry.MessageKey);
    }

    [Fact]
    public void Place_unavailable_warning_resolves_again_when_the_language_changes()
    {
        LanguageSwitchingLocalization localization = new("en");
        RuntimeCreatorInventory inventory = RuntimeCreatorInventory.FromRegistryEntries(
            new[] { new RuntimeCreatorRegistryEntry("creator", true, true) });
        CreatorCatalogController controller = new(
            inventory,
            _ => CreatorSourceProbe.Inspect(() => new object()),
            localization: localization);
        CreatorCatalogActionRouter router = new(
            controller,
            ContentCatalog.FromInventory(inventory),
            (_, _) => throw new InvalidOperationException("Place must not run."),
            localization);
        Assert.True(router.TrySelect("creator", out _));

        Assert.False(router.TryPlaceSelected(out ApplyReport report));

        ApplyReportEntry entry = Assert.Single(report.Entries);
        Assert.Equal(ApplySeverity.Warning, entry.Severity);
        Assert.Equal(ReportCodes.PlaceNotReady, entry.Code);
        Assert.Equal("place", entry.Location);
        Assert.Equal(LocalizationKeys.CatalogReasonPlacement, entry.MessageKey);
        AssertActionableBodyFollowsTheLanguage("Place", localization, report, entry.MessageKey);
    }

    [Fact]
    public void Source_retry_error_resolves_again_when_the_language_changes()
    {
        LanguageSwitchingLocalization localization = new("en");
        RuntimeCreatorInventory inventory = RuntimeCreatorInventory.FromRegistryEntries(
            new[] { new RuntimeCreatorRegistryEntry("creator", true, true) });
        CreatorCatalogController controller = new(
            inventory,
            _ => CreatorSourceProbeResult.NotLoaded(),
            localization: localization);
        Assert.True(controller.TrySetSourceState(
            "creator",
            CreatorCatalogSourceState.Ready,
            null));
        CreatorCatalogActionRouter router = new(
            controller,
            ContentCatalog.FromInventory(inventory),
            (_, _) => throw new InvalidOperationException("Place must not run."),
            localization);
        Assert.True(router.TrySelect("creator", out _));

        Assert.False(router.TryPreviewSelected(out ApplyReport report));

        ApplyReportEntry entry = Assert.Single(report.Entries);
        Assert.Equal(ApplySeverity.Error, entry.Severity);
        Assert.Equal(ReportCodes.PreviewFailed, entry.Code);
        Assert.Equal("creator", entry.Location);
        Assert.Equal(LocalizationKeys.CatalogReasonSourceRetry, entry.MessageKey);
        AssertActionableBodyFollowsTheLanguage("Preview", localization, report, entry.MessageKey);
    }

    /// <summary>
    /// Publishes one report, then reads the actionable body before and after a language switch with
    /// no new player action, and proves a missing key still degrades to the handler's placeholder.
    /// </summary>
    private static void AssertActionableBodyFollowsTheLanguage(
        string operation,
        LanguageSwitchingLocalization localization,
        ApplyReport report,
        string expectedKey)
    {
        ApplyReportEntry entry = Assert.Single(report.Entries);
        ApplyReportSurface surface = new(localization);
        new ApplyReportPublisher(surface, null).Publish(operation, report);

        Assert.Equal(
            "[" + entry.Code + "] <en:" + expectedKey + ">",
            surface.ActionableMessage);

        localization.Language = "zh";

        Assert.Equal(
            "[" + entry.Code + "] <zh:" + expectedKey + ">",
            surface.ActionableMessage);
        Assert.DoesNotContain("<en:", surface.ActionableMessage);

        ApplyReportSurface missingSeam = new();
        new ApplyReportPublisher(missingSeam, null).Publish(operation, report);
        Assert.Equal(
            "[" + entry.Code + "] " + EditorLocalizationFallback.MissingText,
            missingSeam.ActionableMessage);
        Assert.DoesNotContain(expectedKey, missingSeam.ActionableMessage);
    }

    /// <summary>
    /// Mechanical localization for the router's own composed sentences.
    /// </summary>
    /// <remarks>
    /// The answer is the key in angle brackets plus every placeholder the catalog composes, so an
    /// assertion can prove which key was used and which data was passed without pinning prose.
    /// </remarks>
    private sealed class MechanicalEditorLocalization : IEditorLocalization
    {
        public string Localize(string key)
        {
            return "<" + key + ">{0}{1}{2}{3}{4}{5}{6}{7}{8}{9}{10}";
        }
    }

    /// <summary>Seam whose drawn answer carries the language active when the report is read.</summary>
    private sealed class LanguageSwitchingLocalization : IEditorLocalization
    {
        internal LanguageSwitchingLocalization(string language)
        {
            Language = language;
        }

        internal string Language { get; set; }

        public string Localize(string key)
        {
            return "<" + Language + ":" + key + ">";
        }
    }

    private static IEditorLocalization Localization { get; } = new MechanicalEditorLocalization();

    private static CreatorCatalogActionRouter CreateRouter(
        out CreatorCatalogController controller,
        out ContentCatalog catalog,
        out List<string> placedTypes,
        Action onDispose,
        bool hasModifier = true)
    {
        RuntimeCreatorInventory inventory = RuntimeCreatorInventory.FromRegistryEntries(
            new[]
            {
                new RuntimeCreatorRegistryEntry("first", true, true),
                new RuntimeCreatorRegistryEntry("second", true, true),
                new RuntimeCreatorRegistryEntry("creator", true, hasModifier)
            });
        object source = new();
        controller = new CreatorCatalogController(
            inventory,
            _ => CreatorSourceProbe.Inspect(() => source),
            localization: Localization);
        catalog = ContentCatalog.FromInventory(
            inventory,
            sourcePreviewFactory: (metadata, _) => new PreviewInstance(metadata, onDispose));
        List<string> capturedTypes = new();
        CreatorCatalogActionRouter router = new(
            controller,
            catalog,
            (type, _) =>
            {
                capturedTypes.Add(type);
                return true;
            });
        placedTypes = capturedTypes;
        return router;
    }
}