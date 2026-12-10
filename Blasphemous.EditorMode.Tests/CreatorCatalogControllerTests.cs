using Blasphemous.EditorMode.Content;
using Blasphemous.EditorMode.Diagnostics;
using Blasphemous.EditorMode.Localization;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Blasphemous.EditorMode.Tests;

public sealed class CreatorCatalogControllerTests
{
    [Fact]
    public void Fixed_pages_expose_five_rows_and_boundary_controls()
    {
        CreatorCatalogController controller = CreateController(12);

        CreatorCatalogSnapshot first = controller.CreateSnapshot();
        Assert.Equal(5, first.Rows.Count);
        Assert.Equal(0, first.PageIndex);
        Assert.Equal(3, first.PageCount);
        Assert.False(first.HasPreviousPage);
        Assert.True(first.HasNextPage);

        Assert.True(controller.NextPage());
        CreatorCatalogSnapshot second = controller.CreateSnapshot();
        Assert.Equal(1, second.PageIndex);
        Assert.True(second.HasPreviousPage);
        Assert.True(second.HasNextPage);

        Assert.True(controller.NextPage());
        CreatorCatalogSnapshot last = controller.CreateSnapshot();
        Assert.Equal(2, last.PageIndex);
        Assert.Equal(2, last.Rows.Count);
        Assert.True(last.HasPreviousPage);
        Assert.False(last.HasNextPage);
        Assert.False(controller.NextPage());

        Assert.True(controller.PreviousPage());
        Assert.True(controller.PreviousPage());
        Assert.False(controller.PreviousPage());
        Assert.Equal(0, controller.PageIndex);
    }

    [Fact]
    public void Selection_persists_across_pages_without_changing_source_state()
    {
        CreatorCatalogController controller = CreateController(7);
        Assert.True(controller.TrySelect("creator-01"));
        CreatorCatalogSourceState stateBefore = controller.GetSourceState("creator-01");

        Assert.True(controller.NextPage());
        CreatorCatalogSnapshot second = controller.CreateSnapshot();
        Assert.Equal("creator-01", second.SelectedEntry.Type);
        Assert.DoesNotContain(second.Rows, row => row.IsSelected);
        Assert.Equal(stateBefore, controller.GetSourceState("creator-01"));

        Assert.True(controller.PreviousPage());
        CreatorCatalogSnapshot first = controller.CreateSnapshot();
        Assert.Contains(
            first.Rows,
            row => row.IsSelected
                && string.Equals(row.Metadata.Type, "creator-01", StringComparison.Ordinal));
        Assert.Equal(CreatorCatalogSourceState.NotRequested, controller.GetSourceState("creator-01"));
    }

    [Fact]
    public void Selection_and_action_targets_use_the_exact_registry_key()
    {
        CreatorCatalogController controller = new(
            RuntimeCreatorInventory.FromRegistryEntries(
                new[]
                {
                    new RuntimeCreatorRegistryEntry("Uncurated", true, true),
                    new RuntimeCreatorRegistryEntry("uncurated", true, true)
                }));

        Assert.True(controller.TrySelect("Uncurated"));
        Assert.Equal("Uncurated", controller.SelectedType);
        Assert.True(controller.TrySetSourceState(
            "Uncurated",
            CreatorCatalogSourceState.Ready,
            null));

        Assert.True(controller.TrySelect("uncurated"));
        Assert.Equal("uncurated", controller.SelectedType);
        Assert.Equal(CreatorCatalogSourceState.NotRequested, controller.GetSourceState("uncurated"));
        Assert.Equal(CreatorCatalogSourceState.Ready, controller.GetSourceState("Uncurated"));

        Assert.False(controller.TrySelect("UNCURATED"));
        Assert.Equal("uncurated", controller.SelectedType);
    }

    [Fact]
    public void Action_availability_uses_source_and_capability_state()
    {
        RecordingEditorLocalization localization = new();
        CreatorCatalogController controller = new(
            RuntimeCreatorInventory.FromRegistryEntries(
                new[]
                {
                    new RuntimeCreatorRegistryEntry("preview-only", true, false),
                    new RuntimeCreatorRegistryEntry("no-loader", false, true),
                    new RuntimeCreatorRegistryEntry("placeable", true, true)
                }),
            localization: localization);

        CreatorCatalogSnapshot empty = controller.CreateSnapshot();
        Assert.False(empty.Preview.Available);
        Assert.False(empty.Place.Available);
        Assert.Contains(
            LocalizationKeys.CatalogReasonSelect,
            localization.RequestedKeys);

        Assert.True(controller.TrySelect("preview-only"));
        CreatorCatalogSnapshot pending = controller.CreateSnapshot();
        Assert.False(pending.Preview.Available);
        Assert.Contains(
            LocalizationKeys.CatalogReasonNotLoaded,
            localization.RequestedKeys);

        Assert.True(controller.TrySetSourceState(
            "preview-only",
            CreatorCatalogSourceState.Loading,
            CatalogReason.FromKey(LocalizationKeys.CatalogReasonLoading)));
        CreatorCatalogSnapshot loading = controller.CreateSnapshot();
        Assert.Equal(CreatorCatalogSourceState.Loading, loading.SelectedSourceState);
        Assert.False(loading.Preview.Available);
        Assert.Contains(
            LocalizationKeys.CatalogReasonLoading,
            localization.RequestedKeys);
        Assert.DoesNotContain(
            "Loading",
            loading.Preview.UnavailableReason,
            StringComparison.Ordinal);

        Assert.True(controller.TrySetSourceState(
            "preview-only",
            CreatorCatalogSourceState.Ready,
            null));
        CreatorCatalogSnapshot previewOnly = controller.CreateSnapshot();
        Assert.True(previewOnly.Preview.Available);
        Assert.False(previewOnly.Place.Available);
        Assert.Contains(
            LocalizationKeys.CatalogReasonModifier,
            localization.RequestedKeys);

        controller.SetPlacementReady(true);
        Assert.False(controller.PlaceAvailable);

        Assert.True(controller.TrySelect("placeable"));
        Assert.True(controller.TrySetSourceState(
            "placeable",
            CreatorCatalogSourceState.Ready,
            null));
        controller.SetPlacementReady(false, LocalizationKeys.CatalogPlacementOverlayNotReady);
        Assert.True(controller.PreviewAvailable);
        Assert.False(controller.PlaceAvailable);
        Assert.Contains(
            LocalizationKeys.CatalogPlacementOverlayNotReady,
            localization.RequestedKeys);

        controller.SetPlacementReady(true);
        Assert.True(controller.PlaceAvailable);
        Assert.Equal("placeable", controller.SelectedType);

        Assert.True(controller.TrySelect("no-loader"));
        Assert.False(controller.PreviewAvailable);
        Assert.False(controller.PlaceAvailable);
        Assert.Contains(
            LocalizationKeys.CatalogReasonLoader,
            localization.RequestedKeys);
    }

    [Fact]
    public void Empty_and_unavailable_registries_have_distinct_states()
    {
        RecordingEditorLocalization localization = new();
        CreatorCatalogController empty = new(
            RuntimeCreatorInventory.FromRegistryEntries(
                Array.Empty<RuntimeCreatorRegistryEntry>()),
            localization: localization);
        CreatorCatalogSnapshot emptySnapshot = empty.CreateSnapshot();
        Assert.Equal(RuntimeCreatorInventoryState.Empty, emptySnapshot.RegistryState);
        Assert.Empty(emptySnapshot.Rows);
        Assert.Equal(0, emptySnapshot.PageCount);
        Assert.Contains(LocalizationKeys.CatalogRegistryEmpty, localization.RequestedKeys);
        Assert.DoesNotContain("No creators registered", emptySnapshot.DetailsText);

        CreatorCatalogController unavailable = new(
            RuntimeCreatorInventoryReader.Read(
                () => throw new InvalidOperationException("registry denied")),
            localization: localization);
        CreatorCatalogSnapshot unavailableSnapshot = unavailable.CreateSnapshot();
        Assert.Equal(RuntimeCreatorInventoryState.Unavailable, unavailableSnapshot.RegistryState);
        Assert.Empty(unavailableSnapshot.Rows);
        Assert.Contains(
            LocalizationKeys.CatalogRegistryUnavailable,
            localization.RequestedKeys);
        Assert.Contains("registry denied", unavailableSnapshot.DetailsText);
        Assert.NotEqual(emptySnapshot.DetailsText, unavailableSnapshot.DetailsText);
    }

    [Fact]
    public void Empty_inventory_with_only_invalid_entries_keeps_diagnostics_visible()
    {
        RecordingEditorLocalization localization = new();
        CreatorCatalogController controller = new(
            RuntimeCreatorInventory.FromRegistryEntries(
                new[]
                {
                    null,
                    new RuntimeCreatorRegistryEntry(" ", true, true)
                }),
            localization: localization);

        CreatorCatalogSnapshot snapshot = controller.CreateSnapshot();

        Assert.Equal(RuntimeCreatorInventoryState.Empty, snapshot.RegistryState);
        Assert.Equal(2, snapshot.Diagnostics.Count);
        Assert.Contains(LocalizationKeys.CatalogRegistryEmpty, localization.RequestedKeys);
        Assert.Contains(LocalizationKeys.CatalogDiagnostics, localization.RequestedKeys);
    }

    [Fact]
    public void Diagnostics_and_creator_failures_remain_visible()
    {
        RecordingEditorLocalization localization = new();
        CreatorCatalogController controller = new(
            RuntimeCreatorInventory.FromRegistryEntries(
                new[]
                {
                    null,
                    new RuntimeCreatorRegistryEntry("", true, true),
                    new RuntimeCreatorRegistryEntry("valid", true, true)
                }),
            localization: localization);

        CreatorCatalogSnapshot unselected = controller.CreateSnapshot();
        Assert.Equal(2, unselected.Diagnostics.Count);
        Assert.Contains(LocalizationKeys.CatalogDiagnostics, localization.RequestedKeys);

        Assert.True(controller.TrySelect("valid"));
        CreatorCatalogSnapshot selected = controller.CreateSnapshot();
        Assert.Contains("Not declared", selected.DetailsText);
        Assert.Contains(LocalizationKeys.CatalogDetails, localization.RequestedKeys);
        Assert.True(controller.TrySetSourceState(
            "valid",
            CreatorCatalogSourceState.Failed,
            "Scene unavailable."));
        CreatorCatalogSnapshot failed = controller.CreateSnapshot();
        Assert.Equal(CreatorCatalogSourceState.Failed, failed.SelectedSourceState);
        Assert.Contains("Scene unavailable", failed.DetailsText);
        Assert.Contains(LocalizationKeys.CatalogDetailsRetry, localization.RequestedKeys);
        Assert.False(failed.Preview.Available);
        Assert.False(failed.Place.Available);
    }

    [Fact]
    public void Source_state_updates_reject_unknown_or_case_mismatched_keys()
    {
        CreatorCatalogController controller = new(
            RuntimeCreatorInventory.FromRegistryEntries(
                new[]
                {
                    new RuntimeCreatorRegistryEntry("Creator", true, true)
                }));

        Assert.False(controller.TrySetSourceState(
            "creator",
            CreatorCatalogSourceState.Ready,
            null));
        Assert.True(controller.TrySetSourceState(
            "Creator",
            CreatorCatalogSourceState.Ready,
            null));
        Assert.Equal(CreatorCatalogSourceState.Ready, controller.GetSourceState("Creator"));
        Assert.Equal(CreatorCatalogSourceState.Unavailable, controller.GetSourceState("creator"));
    }

    [Fact]
    public void Failed_source_reason_is_returned_only_for_failed_creators()
    {
        CreatorCatalogController controller = CreateController(1);

        Assert.Null(controller.GetFailedSourceReason("creator-00"));
        Assert.True(controller.TrySetSourceState(
            "creator-00",
            CreatorCatalogSourceState.Failed,
            "Loader failed."));
        Assert.Equal("Loader failed.", controller.GetFailedSourceReason("creator-00"));

        Assert.True(controller.TrySetSourceState(
            "creator-00",
            CreatorCatalogSourceState.Ready,
            null));
        Assert.Null(controller.GetFailedSourceReason("creator-00"));
        Assert.Null(controller.GetFailedSourceReason("unknown"));
    }

    [Fact]
    public void SelectingACreatorStartsAtMostOneSourceLoad()
    {
        CreatorCatalogController controller = CreateController(3);

        Assert.True(controller.TrySelect("creator-01"));
        Assert.True(controller.TryBeginNextSourceLoad(out string type, out int generation));
        Assert.Equal("creator-01", type);
        Assert.Equal(CreatorCatalogSourceState.Loading, controller.GetSourceState("creator-01"));

        Assert.False(controller.TryBeginNextSourceLoad(out _, out _));
        Assert.Equal(CreatorCatalogSourceState.NotRequested, controller.GetSourceState("creator-00"));
        Assert.Equal(CreatorCatalogSourceState.NotRequested, controller.GetSourceState("creator-02"));

        Assert.True(controller.CompleteSourceLoad("creator-01", generation, true, null));
        Assert.Equal(CreatorCatalogSourceState.Ready, controller.GetSourceState("creator-01"));
        Assert.False(controller.TryBeginNextSourceLoad(out _, out _));
    }

    [Fact]
    public void LatestSelectionWinsAndSupersededSelectionsAreSkipped()
    {
        CreatorCatalogController controller = CreateController(4);

        Assert.True(controller.TrySelect("creator-01"));
        Assert.True(controller.TryBeginNextSourceLoad(out string first, out int generation));
        Assert.Equal("creator-01", first);

        Assert.True(controller.TrySelect("creator-02"));
        Assert.True(controller.TrySelect("creator-03"));
        Assert.Equal("creator-03", controller.SelectedType);

        Assert.True(controller.CompleteSourceLoad(first, generation, true, null));
        Assert.True(controller.TryBeginNextSourceLoad(out string next, out generation));
        Assert.Equal("creator-03", next);
        Assert.True(controller.CompleteSourceLoad(next, generation, true, null));

        Assert.False(controller.TryBeginNextSourceLoad(out _, out _));
        Assert.Equal(CreatorCatalogSourceState.NotRequested, controller.GetSourceState("creator-02"));
        Assert.Equal(CreatorCatalogSourceState.Ready, controller.GetSourceState("creator-03"));
        Assert.Equal("creator-03", controller.SelectedType);
    }

    [Fact]
    public void ReselectingAFailedCreatorRetriesButPagesAndRefreshesDoNot()
    {
        RecordingEditorLocalization localization = new();
        CreatorCatalogController controller = CreateController(6, localization);

        Assert.True(controller.TrySelect("creator-01"));
        Assert.True(controller.TryBeginNextSourceLoad(out string type, out int generation));
        Assert.True(controller.CompleteSourceLoad(
            type,
            generation,
            false,
            "Scene source was unavailable."));
        Assert.Equal(CreatorCatalogSourceState.Failed, controller.GetSourceState("creator-01"));

        Assert.True(controller.NextPage());
        Assert.True(controller.PreviousPage());
        CreatorCatalogSnapshot failed = controller.CreateSnapshot();
        Assert.Contains("Scene source was unavailable", failed.DetailsText);
        Assert.Contains(LocalizationKeys.CatalogDetailsRetry, localization.RequestedKeys);
        Assert.Contains(LocalizationKeys.CatalogDetails, localization.RequestedKeys);
        Assert.False(controller.TryBeginNextSourceLoad(out _, out _));

        Assert.True(controller.TrySelect("creator-01"));
        Assert.True(controller.TryBeginNextSourceLoad(out type, out generation));
        Assert.Equal("creator-01", type);
        Assert.True(controller.CompleteSourceLoad(type, generation, true, null));
        Assert.Equal(CreatorCatalogSourceState.Ready, controller.GetSourceState("creator-01"));
    }

    [Fact]
    public void Source_load_scheduling_failure_marks_creator_failed_and_reselect_retries()
    {
        RecordingEditorLocalization localization = new();
        CreatorCatalogController controller = CreateController(2, localization);
        const string reason = "Creator source load could not start: host unavailable.";

        Assert.True(controller.TrySelect("creator-01"));
        Assert.True(controller.TryFailNextSourceLoad(reason, out string type));
        Assert.Equal("creator-01", type);
        Assert.Equal(CreatorCatalogSourceState.Failed, controller.GetSourceState(type));

        CreatorCatalogSnapshot failed = controller.CreateSnapshot();
        Assert.Contains(reason, failed.DetailsText);
        Assert.Contains(LocalizationKeys.CatalogDetailsRetry, localization.RequestedKeys);
        Assert.False(failed.Preview.Available);
        Assert.False(failed.Place.Available);
        Assert.False(controller.TryBeginNextSourceLoad(out _, out _));

        Assert.True(controller.TrySelect(type));
        Assert.True(controller.TryBeginNextSourceLoad(out string retryType, out int generation));
        Assert.Equal(type, retryType);
        Assert.True(controller.CompleteSourceLoad(retryType, generation, true, null));
        Assert.Equal(CreatorCatalogSourceState.Ready, controller.GetSourceState(type));
    }

    [Fact]
    public void LatestSelectionLoadsAfterAFailureAndCachesSurviveOtherFailures()
    {
        CreatorCatalogController controller = CreateController(4);

        Assert.True(controller.TrySelect("creator-00"));
        Assert.True(controller.TryBeginNextSourceLoad(out string type, out int generation));
        Assert.True(controller.CompleteSourceLoad(type, generation, true, null));

        Assert.True(controller.TrySelect("creator-01"));
        Assert.True(controller.TryBeginNextSourceLoad(out type, out generation));
        Assert.True(controller.CompleteSourceLoad(type, generation, false, "Loader failed."));

        Assert.True(controller.TrySelect("creator-02"));
        Assert.True(controller.TryBeginNextSourceLoad(out type, out generation));
        Assert.Equal("creator-02", type);
        Assert.True(controller.CompleteSourceLoad(type, generation, true, null));

        Assert.Equal(CreatorCatalogSourceState.Ready, controller.GetSourceState("creator-00"));
        Assert.Equal(CreatorCatalogSourceState.Failed, controller.GetSourceState("creator-01"));
        Assert.Equal(CreatorCatalogSourceState.Ready, controller.GetSourceState("creator-02"));
        Assert.Equal("creator-02", controller.SelectedType);
    }

    [Fact]
    public void ExistingLoadedSourceEntersReadyWithoutStartingALoad()
    {
        CreatorCatalogController controller = new(
            RuntimeCreatorInventory.FromRegistryEntries(
                new[]
                {
                    new RuntimeCreatorRegistryEntry("loaded", true, true),
                    new RuntimeCreatorRegistryEntry("pending", true, true)
                }),
            type => Probe(string.Equals(type, "loaded", StringComparison.Ordinal)));

        Assert.Equal(CreatorCatalogSourceState.Ready, controller.GetSourceState("loaded"));
        Assert.Equal(CreatorCatalogSourceState.NotRequested, controller.GetSourceState("pending"));

        Assert.True(controller.TrySelect("loaded"));

        Assert.False(controller.TryBeginNextSourceLoad(out _, out _));
        Assert.Equal(CreatorCatalogSourceState.Ready, controller.GetSourceState("loaded"));

        Assert.True(controller.TrySelect("pending"));
        Assert.True(controller.TryBeginNextSourceLoad(out string type, out _));
        Assert.Equal("pending", type);
    }

    [Fact]
    public void ExistingSourceProbeExceptionIsIsolatedAndVisible()
    {
        CreatorCatalogController controller = new(
            RuntimeCreatorInventory.FromRegistryEntries(
                new[]
                {
                    new RuntimeCreatorRegistryEntry("broken", true, true)
                }),
            _ => throw new InvalidOperationException("Result getter failed"),
            localization: LocalizationFileFixture.Seam(LocalizationFileFixture.EnglishLanguage));

        Assert.True(controller.TrySelect("broken"));
        CreatorCatalogSnapshot snapshot = controller.CreateSnapshot();

        Assert.Equal(CreatorCatalogSourceState.Failed, snapshot.SelectedSourceState);
        Assert.Contains("Result getter failed", controller.GetSourceReason("broken"));
        Assert.Contains("Result getter failed", snapshot.DetailsText);
        Assert.False(snapshot.Preview.Available);
        Assert.False(snapshot.Place.Available);

        CreatorSourceProbeFailure[] failures = controller.DrainProbeFailures();
        CreatorSourceProbeFailure failure = Assert.Single(failures);
        Assert.Equal("broken", failure.Type);
        Assert.Contains("Result getter failed", failure.Reason);
    }

    [Fact]
    public void PostLoadResultExceptionIsIsolatedAndVisible()
    {
        CreatorCatalogController controller = new(
            RuntimeCreatorInventory.FromRegistryEntries(
                new[] { new RuntimeCreatorRegistryEntry("creator-00", true, true) }),
            localization: LocalizationFileFixture.Seam(LocalizationFileFixture.EnglishLanguage));
        Assert.True(controller.TrySelect("creator-00"));
        Assert.True(controller.TryBeginNextSourceLoad(out string type, out int generation));

        bool succeeded = CreatorSourceProbe.TryConfirmLoadedSource(
            () => throw new InvalidOperationException("Result getter failed"),
            out CreatorFailure failure);

        Assert.False(succeeded);
        Assert.Contains("Result getter failed", failure.Message);
        Assert.Equal(LocalizationKeys.CatalogReasonReadFailure, failure.Key);
        Assert.True(controller.CompleteSourceLoad(
            type,
            generation,
            false,
            failure));

        CreatorCatalogSnapshot snapshot = controller.CreateSnapshot();
        Assert.Equal(CreatorCatalogSourceState.Failed, snapshot.SelectedSourceState);
        Assert.Contains("Result getter failed", snapshot.DetailsText);
        Assert.False(snapshot.Preview.Available);
        Assert.False(snapshot.Place.Available);
    }

    [Fact]
    public void SelectionTimeProbeExceptionIsRecordedForReporting()
    {
        int probes = 0;
        CreatorCatalogController controller = new(
            RuntimeCreatorInventory.FromRegistryEntries(
                new[] { new RuntimeCreatorRegistryEntry("creator", true, true) }),
            _ =>
            {
                probes++;
                return probes == 1
                    ? CreatorSourceProbeResult.NotLoaded()
                    : throw new InvalidOperationException("late Result getter failed");
            });

        Assert.Equal(
            CreatorCatalogSourceState.NotRequested,
            controller.GetSourceState("creator"));
        Assert.True(controller.TrySelect("creator"));
        Assert.False(controller.TryBeginNextSourceLoad(out _, out _));
        Assert.Equal(CreatorCatalogSourceState.Failed, controller.GetSourceState("creator"));

        CreatorSourceProbeFailure failure = Assert.Single(controller.DrainProbeFailures());
        Assert.Equal("creator", failure.Type);
        Assert.Contains("late Result getter failed", failure.Reason);
    }

    [Fact]
    public void RegistryProbeFailureKeepsItsClassification()
    {
        CreatorCatalogController controller = new(
            RuntimeCreatorInventory.FromRegistryEntries(
                new[] { new RuntimeCreatorRegistryEntry("missing", true, true) }),
            _ => CreatorSourceProbeResult.Failed("Registry lookup failed.", true));

        CreatorSourceProbeFailure failure = Assert.Single(controller.DrainProbeFailures());
        Assert.Equal("missing", failure.Type);
        Assert.Equal("Registry lookup failed.", failure.Reason);
        Assert.True(failure.RegistryFailure);
        Assert.Equal(CreatorCatalogSourceState.Failed, controller.GetSourceState("missing"));
    }

    [Fact]
    public void CreatorWithoutALoaderStaysUnavailableAndNeverLoads()
    {
        CreatorCatalogController controller = new(
            RuntimeCreatorInventory.FromRegistryEntries(
                new[]
                {
                    new RuntimeCreatorRegistryEntry("no-loader", false, true)
                }));

        Assert.True(controller.TrySelect("no-loader"));

        Assert.False(controller.TryBeginNextSourceLoad(out _, out _));
        Assert.Equal(CreatorCatalogSourceState.Unavailable, controller.GetSourceState("no-loader"));
        Assert.False(controller.PreviewAvailable);
        Assert.False(controller.PlaceAvailable);
    }

    [Fact]
    public void LoadingStateIsVisibleAndKeepsActionsDisabled()
    {
        RecordingEditorLocalization localization = new();
        CreatorCatalogController controller = CreateController(2, localization);

        Assert.True(controller.TrySelect("creator-00"));
        Assert.True(controller.TryBeginNextSourceLoad(out _, out _));
        CreatorCatalogSnapshot snapshot = controller.CreateSnapshot();

        Assert.Equal(CreatorCatalogSourceState.Loading, snapshot.SelectedSourceState);
        Assert.Contains(
            snapshot.Rows,
            row => row.IsSelected && row.Status == localization.ResolvedText(LocalizationKeys.CatalogStatusLoading));
        Assert.DoesNotContain(
            snapshot.Rows,
            row => row.IsSelected && row.Status == CreatorCatalogSourceState.Loading.ToString());
        Assert.Contains(LocalizationKeys.CatalogReasonLoading, localization.RequestedKeys);
        Assert.False(snapshot.Preview.Available);
        Assert.False(snapshot.Place.Available);
        Assert.DoesNotContain(
            "Loading",
            snapshot.Preview.UnavailableReason,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Catalog_status_never_renders_an_enum_name()
    {
        RecordingEditorLocalization localization = new();
        CreatorCatalogController controller = CreateController(5, localization);
        CreatorCatalogSourceState[] states =
            [.. Enum.GetValues(typeof(CreatorCatalogSourceState)).Cast<CreatorCatalogSourceState>()];
        for (int index = 0; index < states.Length; index++)
        {
            Assert.True(controller.TrySetSourceState(
                "creator-" + index.ToString("00"),
                states[index],
                null));
        }

        CreatorCatalogSnapshot snapshot = controller.CreateSnapshot();
        foreach (CreatorCatalogSourceState state in Enum.GetValues(typeof(CreatorCatalogSourceState)))
        {
            CreatorCatalogRowSnapshot row = snapshot.Rows
                .Single(candidate => candidate.SourceState == state);
            Assert.NotEqual(state.ToString(), row.Status);
            Assert.Equal(localization.ResolvedText(StatusKeyOf(state)), row.Status);
        }

        foreach (string statusKey in new[]
        {
            LocalizationKeys.CatalogStatusUnavailable,
            LocalizationKeys.CatalogStatusNotRequested,
            LocalizationKeys.CatalogStatusLoading,
            LocalizationKeys.CatalogStatusReady,
            LocalizationKeys.CatalogStatusFailed
        })
        {
            Assert.Contains(statusKey, localization.RequestedKeys);
        }
    }

    private static string StatusKeyOf(CreatorCatalogSourceState state)
    {
        switch (state)
        {
            case CreatorCatalogSourceState.Unavailable:
                return LocalizationKeys.CatalogStatusUnavailable;
            case CreatorCatalogSourceState.NotRequested:
                return LocalizationKeys.CatalogStatusNotRequested;
            case CreatorCatalogSourceState.Loading:
                return LocalizationKeys.CatalogStatusLoading;
            case CreatorCatalogSourceState.Ready:
                return LocalizationKeys.CatalogStatusReady;
            default:
                return LocalizationKeys.CatalogStatusFailed;
        }
    }

    [Fact]
    public void InvalidationDiscardsStaleCompletionWithoutChangingSelectionOrPage()
    {
        CreatorCatalogController controller = CreateController(12);
        Assert.True(controller.NextPage());
        Assert.True(controller.TrySelect("creator-06"));
        Assert.True(controller.TryBeginNextSourceLoad(out string type, out int generation));

        controller.InvalidateActiveSourceLoad();

        Assert.Equal("creator-06", controller.SelectedType);
        Assert.Equal(1, controller.PageIndex);
        Assert.Equal(CreatorCatalogSourceState.NotRequested, controller.GetSourceState(type));
        Assert.False(controller.TryBeginNextSourceLoad(out _, out _));
        Assert.False(controller.CompleteSourceLoad(type, generation, true, null));
        Assert.Equal(CreatorCatalogSourceState.NotRequested, controller.GetSourceState(type));
        Assert.False(controller.PreviewAvailable);
        Assert.False(controller.PlaceAvailable);
        Assert.True(controller.TrySelect("creator-07"));
        Assert.True(controller.TryBeginNextSourceLoad(out string next, out int nextGeneration));
        Assert.Equal("creator-07", next);
        Assert.True(controller.CompleteSourceLoad(next, nextGeneration, true, null));
        Assert.False(controller.PlaceAvailable);
    }

    [Fact]
    public void InvalidatedSourceLoadRequiresAFreshLoadEvenWhenAResultAppears()
    {
        bool resultAvailable = false;
        CreatorCatalogController controller = new(
            RuntimeCreatorInventory.FromRegistryEntries(
                new[] { new RuntimeCreatorRegistryEntry("creator", true, true) }),
            type => Probe(resultAvailable));

        Assert.True(controller.TrySelect("creator"));
        Assert.True(controller.TryBeginNextSourceLoad(out string type, out int generation));
        resultAvailable = true;

        controller.InvalidateActiveSourceLoad();
        Assert.False(controller.CompleteSourceLoad(type, generation, true, null));
        Assert.Equal(CreatorCatalogSourceState.NotRequested, controller.GetSourceState("creator"));

        Assert.True(controller.TrySelect("creator"));
        Assert.True(controller.TryBeginNextSourceLoad(out type, out generation));
        Assert.Equal("creator", type);
        Assert.Equal(CreatorCatalogSourceState.Loading, controller.GetSourceState("creator"));
        Assert.True(controller.CompleteSourceLoad(type, generation, true, null));
        Assert.Equal(CreatorCatalogSourceState.Ready, controller.GetSourceState("creator"));
    }

    [Fact]
    public void InvalidationDiscardsAnActiveRequiredLoadBeforeItCanSeedSelection()
    {
        bool resultAvailable = false;
        CreatorCatalogController controller = new(
            RuntimeCreatorInventory.FromRegistryEntries(
                new[] { new RuntimeCreatorRegistryEntry("creator", true, true) }),
            type => Probe(resultAvailable));

        controller.RequireSourceLoad("creator");
        Assert.True(controller.TrySelect("creator"));
        Assert.True(controller.TryBeginNextSourceLoad(out string type, out int generation));
        resultAvailable = true;

        controller.InvalidateActiveSourceLoad();

        Assert.Equal(CreatorCatalogSourceState.NotRequested, controller.GetSourceState(type));
        Assert.False(controller.CompleteSourceLoad(type, generation, true, null));
        Assert.Equal(CreatorCatalogSourceState.NotRequested, controller.GetSourceState(type));

        Assert.True(controller.TrySelect("creator"));
        Assert.True(controller.TryBeginNextSourceLoad(out type, out generation));
        Assert.Equal("creator", type);
        Assert.Equal(CreatorCatalogSourceState.Loading, controller.GetSourceState(type));
    }

    [Fact]
    public void ReinitializedControllerDoesNotTrustAnInvalidatedRuntimeResult()
    {
        bool resultAvailable = false;
        RuntimeCreatorInventory inventory = RuntimeCreatorInventory.FromRegistryEntries(
            new[] { new RuntimeCreatorRegistryEntry("creator", true, true) });
        CreatorCatalogController original = new(inventory, type => Probe(resultAvailable));

        Assert.True(original.TrySelect("creator"));
        Assert.True(original.TryBeginNextSourceLoad(out string type, out int generation));
        resultAvailable = true;
        original.InvalidateActiveSourceLoad();
        Assert.False(original.CompleteSourceLoad(type, generation, true, null));

        CreatorCatalogController reinitialized = new(
            inventory,
            reinitializedType => Probe(resultAvailable),
            original.GetInvalidatedLoadedSourceTypes());

        Assert.Equal(
            CreatorCatalogSourceState.NotRequested,
            reinitialized.GetSourceState("creator"));
        Assert.True(reinitialized.TrySelect("creator"));
        Assert.True(reinitialized.TryBeginNextSourceLoad(out type, out generation));
        Assert.Equal(CreatorCatalogSourceState.Loading, reinitialized.GetSourceState(type));
    }

    [Fact]
    public void ResetInvalidatesActiveLoadsAndClearsCachedStates()
    {
        CreatorCatalogController controller = CreateController(3);
        Assert.True(controller.TrySelect("creator-00"));
        Assert.True(controller.TryBeginNextSourceLoad(out string type, out int generation));
        Assert.True(controller.CompleteSourceLoad(type, generation, true, null));
        Assert.True(controller.TrySelect("creator-01"));
        Assert.True(controller.TryBeginNextSourceLoad(out type, out generation));
        Assert.True(controller.CompleteSourceLoad(type, generation, false, "Loader failed."));
        Assert.True(controller.TrySelect("creator-02"));
        Assert.True(controller.TryBeginNextSourceLoad(out type, out generation));

        controller.ResetSourceStates();

        Assert.Equal(CreatorCatalogSourceState.NotRequested, controller.GetSourceState("creator-00"));
        Assert.Equal(CreatorCatalogSourceState.NotRequested, controller.GetSourceState("creator-01"));
        Assert.Equal(CreatorCatalogSourceState.NotRequested, controller.GetSourceState("creator-02"));
        Assert.False(controller.TryBeginNextSourceLoad(out _, out _));
        Assert.False(controller.CompleteSourceLoad(type, generation, true, null));
        Assert.True(controller.TrySelect("creator-00"));
        Assert.True(controller.TryBeginNextSourceLoad(out string next, out int nextGeneration));
        Assert.Equal("creator-00", next);
        Assert.True(controller.CompleteSourceLoad(next, nextGeneration, true, null));
    }

    [Fact]
    public void ResetInvalidatesSourcesThatWereReadyBeforeTheRoomBoundary()
    {
        CreatorCatalogController controller = new(
            RuntimeCreatorInventory.FromRegistryEntries(
                new[]
                {
                    new RuntimeCreatorRegistryEntry("loaded", true, true),
                    new RuntimeCreatorRegistryEntry("pending", true, true)
                }),
            type => Probe(string.Equals(type, "loaded", StringComparison.Ordinal)));

        Assert.Equal(CreatorCatalogSourceState.Ready, controller.GetSourceState("loaded"));

        Assert.True(controller.TrySelect("pending"));
        Assert.True(controller.TryBeginNextSourceLoad(out string type, out int generation));
        Assert.True(controller.CompleteSourceLoad(type, generation, false, "Loader failed."));

        controller.ResetSourceStates();

        Assert.Equal(CreatorCatalogSourceState.NotRequested, controller.GetSourceState("loaded"));
        Assert.Equal(CreatorCatalogSourceState.NotRequested, controller.GetSourceState("pending"));
        Assert.False(controller.PreviewAvailable);
        Assert.False(controller.PlaceAvailable);
        Assert.True(controller.TrySelect("loaded"));
        Assert.True(controller.TryBeginNextSourceLoad(out type, out generation));
        Assert.Equal("loaded", type);
        Assert.Equal(CreatorCatalogSourceState.Loading, controller.GetSourceState("loaded"));
        Assert.False(controller.PreviewAvailable);
        Assert.False(controller.PlaceAvailable);
    }

    [Fact]
    public void RequiredRoomSourcesLoadSeriallyBeforeTheLatestSelection()
    {
        CreatorCatalogController controller = CreateController(4);
        controller.RequireSourceLoad("creator-01");
        controller.RequireSourceLoad("creator-02");
        controller.RequireSourceLoad("creator-01");
        Assert.True(controller.TrySelect("creator-00"));

        Assert.True(controller.TryBeginNextSourceLoad(out string type, out int generation));
        Assert.Equal("creator-01", type);
        Assert.True(controller.CompleteSourceLoad(type, generation, true, null));

        Assert.True(controller.TryBeginNextSourceLoad(out type, out generation));
        Assert.Equal("creator-02", type);
        Assert.True(controller.CompleteSourceLoad(type, generation, true, null));

        Assert.True(controller.TryBeginNextSourceLoad(out type, out generation));
        Assert.Equal("creator-00", type);
        Assert.True(controller.CompleteSourceLoad(type, generation, true, null));

        Assert.False(controller.TryBeginNextSourceLoad(out _, out _));
    }

    [Fact]
    public void FailedRequiredLoadForTheSelectionDoesNotRetryUntilReselected()
    {
        CreatorCatalogController controller = CreateController(2);
        controller.RequireSourceLoad("creator-00");
        Assert.True(controller.TrySelect("creator-00"));

        Assert.True(controller.TryBeginNextSourceLoad(out string type, out int generation));
        Assert.Equal("creator-00", type);
        Assert.True(controller.CompleteSourceLoad(type, generation, false, "Loader failed."));

        Assert.False(controller.TryBeginNextSourceLoad(out _, out _));
        Assert.True(controller.TrySelect("creator-00"));
        Assert.True(controller.TryBeginNextSourceLoad(out type, out generation));
        Assert.Equal("creator-00", type);
    }

    [Fact]
    public void Every_availability_reason_and_the_details_block_come_from_keys()
    {
        RecordingEditorLocalization localization = new();
        CreatorCatalogController controller = new(
            RuntimeCreatorInventory.FromRegistryEntries(
                new[]
                {
                    new RuntimeCreatorRegistryEntry("preview-only", true, false),
                    new RuntimeCreatorRegistryEntry("placeable", true, true)
                }),
            localization: localization);

        controller.CreateSnapshot();
        Assert.Contains(LocalizationKeys.CatalogReasonSelect, localization.RequestedKeys);
        Assert.Contains(LocalizationKeys.CatalogDetailsEmpty, localization.RequestedKeys);

        Assert.True(controller.TrySelect("preview-only"));
        controller.CreateSnapshot();
        Assert.Contains(LocalizationKeys.CatalogReasonNotLoaded, localization.RequestedKeys);

        Assert.True(controller.TrySetSourceState(
            "preview-only",
            CreatorCatalogSourceState.Ready,
            null));
        controller.CreateSnapshot();
        Assert.Contains(LocalizationKeys.CatalogDetails, localization.RequestedKeys);
        Assert.Contains(LocalizationKeys.CatalogActionAvailable, localization.RequestedKeys);
        Assert.Contains(LocalizationKeys.CatalogReasonModifier, localization.RequestedKeys);
        Assert.Contains(LocalizationKeys.CatalogActionDisabled, localization.RequestedKeys);
    }

    [Fact]
    public void A_missing_localization_seam_still_produces_text_and_never_throws()
    {
        CreatorCatalogController controller = new(
            RuntimeCreatorInventory.FromRegistryEntries(
                new[] { new RuntimeCreatorRegistryEntry("creator", true, true) }));

        CreatorCatalogSnapshot snapshot = controller.CreateSnapshot();

        Assert.Contains(
            EditorLocalizationFallback.MissingText,
            snapshot.DetailsText);
        Assert.Contains(
            EditorLocalizationFallback.MissingText,
            controller.PreviewUnavailableReason);
        Assert.Contains(
            EditorLocalizationFallback.MissingText,
            snapshot.Rows.Single().Status);
        Assert.False(snapshot.Preview.Available);
        Assert.False(snapshot.Place.Available);
    }

    [Fact]
    public void A_throwing_localization_seam_degrades_to_the_placeholder()
    {
        CreatorCatalogController controller = new(
            RuntimeCreatorInventory.FromRegistryEntries(
                new[] { new RuntimeCreatorRegistryEntry("creator", true, true) }),
            localization: new ThrowingEditorLocalization());

        CreatorCatalogSnapshot snapshot = controller.CreateSnapshot();

        Assert.Contains(EditorLocalizationFallback.MissingText, snapshot.DetailsText);
        Assert.False(snapshot.Preview.Available);
        Assert.False(snapshot.Place.Available);
    }

    [Fact]
    public void An_answer_that_repeats_the_key_is_never_drawn()
    {
        CreatorCatalogController controller = new(
            RuntimeCreatorInventory.FromRegistryEntries(
                new[] { new RuntimeCreatorRegistryEntry("creator", true, true) }),
            localization: new EchoingEditorLocalization());

        CreatorCatalogSnapshot snapshot = controller.CreateSnapshot();

        Assert.DoesNotContain(LocalizationKeys.CatalogDetailsEmpty, snapshot.DetailsText);
        Assert.Contains(EditorLocalizationFallback.MissingText, snapshot.DetailsText);
    }

    [Fact]
    public void Creator_content_metadata_is_never_translated()
    {
        RecordingEditorLocalization localization = new();
        RuntimeCreatorInventory inventory = RuntimeCreatorInventory.FromRegistryEntries(
            new[] { new RuntimeCreatorRegistryEntry("bell-iron", true, false) });
        CreatorMetadata metadata = inventory.Entries.Single();
        CreatorCatalogController controller = new(inventory, localization: localization);
        Assert.True(controller.TrySelect(metadata.Type));
        Assert.True(controller.TrySetSourceState(
            metadata.Type,
            CreatorCatalogSourceState.Ready,
            null));

        CreatorCatalogSnapshot snapshot = controller.CreateSnapshot();

        Assert.Contains(metadata.DisplayName, snapshot.DetailsText);
        Assert.Contains(metadata.Type, snapshot.DetailsText);
        Assert.Contains(metadata.Category, snapshot.DetailsText);
        Assert.Contains(metadata.Source, snapshot.DetailsText);
        Assert.Contains(metadata.SourceScene, snapshot.DetailsText);
        Assert.Contains(metadata.SourcePath, snapshot.DetailsText);
        Assert.Contains(metadata.TransformCapabilities.ToString(), snapshot.DetailsText);
        Assert.Equal(metadata.DisplayName, snapshot.Rows.Single().Metadata.DisplayName);
        foreach (string requestedKey in localization.RequestedKeys)
        {
            Assert.DoesNotContain(metadata.DisplayName, requestedKey);
            Assert.DoesNotContain(metadata.Category, requestedKey);
            Assert.DoesNotContain(metadata.SourceScene, requestedKey);
            Assert.DoesNotContain(metadata.SourcePath, requestedKey);
        }
    }

    [Fact]
    public void A_data_reason_is_passed_through_untouched()
    {
        RecordingEditorLocalization localization = new();
        CreatorCatalogController controller = new(
            RuntimeCreatorInventory.FromRegistryEntries(
                new[] { new RuntimeCreatorRegistryEntry("creator", true, true) }),
            localization: localization);
        const string frameworkMessage = "Framework diagnostic text stays as authored.";

        Assert.True(controller.TrySelect("creator"));
        Assert.True(controller.TrySetSourceState(
            "creator",
            CreatorCatalogSourceState.Failed,
            frameworkMessage));

        Assert.Equal(frameworkMessage, controller.GetSourceReason("creator"));
        CreatorCatalogSnapshot snapshot = controller.CreateSnapshot();
        Assert.Contains(frameworkMessage, snapshot.DetailsText);
        Assert.DoesNotContain(frameworkMessage, localization.RequestedKeys);
    }

    [Fact]
    public void A_keyed_placement_reason_resolves_when_the_panel_composes()
    {
        SwitchingEditorLocalization localization = new("first");
        CreatorCatalogController controller = new(
            RuntimeCreatorInventory.FromRegistryEntries(
                new[] { new RuntimeCreatorRegistryEntry("creator", true, true) }),
            localization: localization);
        Assert.True(controller.TrySelect("creator"));
        Assert.True(controller.TrySetSourceState(
            "creator",
            CreatorCatalogSourceState.Ready,
            null));
        controller.SetPlacementReady(false, LocalizationKeys.CatalogPlacementRoomUnloaded);

        CreatorCatalogSnapshot first = controller.CreateSnapshot();
        Assert.Contains(
            "first:" + LocalizationKeys.CatalogPlacementRoomUnloaded,
            first.Place.UnavailableReason);

        localization.Answer = "second";

        CreatorCatalogSnapshot second = controller.CreateSnapshot();
        Assert.Contains(
            "second:" + LocalizationKeys.CatalogPlacementRoomUnloaded,
            second.Place.UnavailableReason);
        Assert.Contains(
            "second:" + LocalizationKeys.CatalogPlacementRoomUnloaded,
            second.DetailsText);
    }

    [Fact]
    public void Placement_ready_without_a_reason_uses_the_controller_key()
    {
        RecordingEditorLocalization localization = new();
        CreatorCatalogController controller = new(
            RuntimeCreatorInventory.FromRegistryEntries(
                new[] { new RuntimeCreatorRegistryEntry("creator", true, true) }),
            localization: localization);
        Assert.True(controller.TrySelect("creator"));
        Assert.True(controller.TrySetSourceState(
            "creator",
            CreatorCatalogSourceState.Ready,
            null));
        controller.SetPlacementReady(false);

        Assert.False(controller.PlaceAvailable);
        Assert.Contains(
            LocalizationKeys.CatalogReasonPlacement,
            localization.RequestedKeys);
        Assert.Contains(
            localization.ResolvedText(LocalizationKeys.CatalogReasonPlacement),
            controller.PlaceUnavailableReason);
    }

    /// <summary>
    /// Answers every key mechanically so an assertion can only prove that a key was used.
    /// </summary>
    /// <remarks>
    /// The answer is the key in angle brackets followed by every placeholder the catalog composes,
    /// so a formatted lookup shows the key and then exactly the data the controller supplied;
    /// nothing here maps a key to fixed English. A test that wanted to pin prose would have to read
    /// the shipped file, which the file tests do.
    /// </remarks>
    internal sealed class RecordingEditorLocalization : IEditorLocalization
    {
        private readonly List<string> _requestedKeys = new();

        internal IReadOnlyList<string> RequestedKeys { get { return _requestedKeys; } }

        /// <summary>The mechanical answer for one key, without recording a lookup.</summary>
        internal string ResolvedText(string key)
        {
            return "<" + key + ">{0}{1}{2}{3}{4}{5}{6}{7}{8}{9}{10}";
        }

        public string Localize(string key)
        {
            _requestedKeys.Add(key);
            return ResolvedText(key);
        }
    }

    private sealed class SwitchingEditorLocalization : IEditorLocalization
    {
        internal SwitchingEditorLocalization(string answer)
        {
            Answer = answer;
        }

        internal string Answer { get; set; }

        public string Localize(string key)
        {
            return Answer + ":" + key;
        }
    }

    private sealed class ThrowingEditorLocalization : IEditorLocalization
    {
        public string Localize(string key)
        {
            throw new InvalidOperationException("the seam failed");
        }
    }

    private sealed class EchoingEditorLocalization : IEditorLocalization
    {
        public string Localize(string key)
        {
            return key;
        }
    }

    private static CreatorCatalogController CreateController(
        int count,
        IEditorLocalization localization = null)
    {
        RuntimeCreatorRegistryEntry[] entries = Enumerable.Range(0, count)
            .Select(index => new RuntimeCreatorRegistryEntry(
                "creator-" + index.ToString("00"),
                true,
                true))
            .ToArray();
        return new CreatorCatalogController(
            RuntimeCreatorInventory.FromRegistryEntries(entries),
            localization: localization);
    }

    private static CreatorSourceProbeResult Probe(bool loaded)
    {
        return loaded
            ? CreatorSourceProbe.Inspect(() => new object())
            : CreatorSourceProbeResult.NotLoaded();
    }
}