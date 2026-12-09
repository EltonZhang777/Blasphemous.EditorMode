using Blasphemous.EditorMode.Content;
using Blasphemous.EditorMode.Diagnostics;
using Blasphemous.EditorMode.Editing;
using Blasphemous.EditorMode.Framework;
using Blasphemous.EditorMode.Lifecycle;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Blasphemous.EditorMode.Tests;

public sealed class EditStepJumpRouterTests
{
    [Fact]
    public void Jump_backwards_produces_the_same_page_state_as_repeated_undo()
    {
        RuntimePlacementManager jumped = CreateManager(out _);
        PlacementRecord jumpedPlacement = RecordPlacementSteps(jumped, 3);
        RuntimePlacementManager undone = CreateManager(out _);
        PlacementRecord undonePlacement = RecordPlacementSteps(undone, 3);

        ApplyReport jumpReport = new();
        Assert.True(jumped.TryJumpTo(1, jumpReport), jumpReport.ToSummary("jump back"));
        ApplyReport undoReport = new();
        Assert.True(undone.TryUndo(undoReport), undoReport.ToSummary("undo"));
        Assert.True(undone.TryUndo(undoReport), undoReport.ToSummary("undo twice"));
        Assert.True(undone.TryUndo(undoReport), undoReport.ToSummary("undo three times"));

        Assert.Equal(4, jumped.History.StepCount);
        Assert.Equal(1, jumped.History.CurrentIndex);
        Assert.Equal(undone.History.CurrentIndex, jumped.History.CurrentIndex);
        Assert.Equal(undone.History.StepNames, jumped.History.StepNames);
        AssertPlacementsMatch(jumped, jumpedPlacement.Id, undone, undonePlacement.Id);
    }

    [Fact]
    public void Jump_forwards_produces_the_same_page_state_as_repeated_redo()
    {
        RuntimePlacementManager jumped = CreateManager(out _);
        PlacementRecord jumpedPlacement = RecordPlacementSteps(jumped, 3);
        RuntimePlacementManager redone = CreateManager(out _);
        PlacementRecord redonePlacement = RecordPlacementSteps(redone, 3);
        ApplyReport rewind = new();
        Assert.True(jumped.TryJumpTo(2, rewind), rewind.ToSummary("rewind"));
        ApplyReport undoReport = new();
        Assert.True(redone.TryUndo(undoReport), undoReport.ToSummary("undo"));
        Assert.True(redone.TryUndo(undoReport), undoReport.ToSummary("undo twice"));

        ApplyReport jumpReport = new();
        Assert.True(jumped.TryJumpTo(4, jumpReport), jumpReport.ToSummary("jump forward"));
        ApplyReport redoReport = new();
        Assert.True(redone.TryRedo(redoReport), redoReport.ToSummary("redo"));
        Assert.True(redone.TryRedo(redoReport), redoReport.ToSummary("redo twice"));

        Assert.Equal(4, jumped.History.StepCount);
        Assert.Equal(4, jumped.History.CurrentIndex);
        Assert.Equal(redone.History.CurrentIndex, jumped.History.CurrentIndex);
        AssertPlacementsMatch(jumped, jumpedPlacement.Id, redone, redonePlacement.Id);
    }

    [Fact]
    public void Jump_reaches_both_history_boundaries_and_rejects_an_index_outside_them()
    {
        RuntimePlacementManager manager = CreateManager(out _);
        RecordPlacementSteps(manager, 2);

        ApplyReport first = new();
        Assert.True(manager.TryJumpTo(0, first), first.ToSummary("jump to before first"));
        Assert.Equal(0, manager.History.CurrentIndex);
        Assert.Equal(3, manager.History.RedoCount);
        Assert.Empty(manager.Session.Placements);

        ApplyReport last = new();
        Assert.True(manager.TryJumpTo(3, last), last.ToSummary("jump to last"));
        Assert.Equal(3, manager.History.CurrentIndex);
        Assert.Single(manager.Session.Placements);

        Assert.Throws<ArgumentOutOfRangeException>(() => manager.TryJumpTo(-1, new ApplyReport()));
        Assert.Throws<ArgumentOutOfRangeException>(() => manager.TryJumpTo(4, new ApplyReport()));
        Assert.Throws<ArgumentNullException>(() => manager.TryJumpTo(1, null));
        Assert.Equal(3, manager.History.StepCount);
        Assert.Equal(3, manager.History.CurrentIndex);
    }

    [Fact]
    public void Recording_after_a_jump_back_discards_exactly_the_later_steps()
    {
        RuntimePlacementManager manager = CreateManager(out _);
        PlacementRecord placement = RecordPlacementSteps(manager, 3);
        ApplyReport jumpReport = new();
        Assert.True(manager.TryJumpTo(1, jumpReport), jumpReport.ToSummary("jump back"));

        ApplyReport recordReport = new();
        Assert.True(
            manager.TryMove(
                placement.Id,
                new PlacementTransform(20f, 0f, 0f, 0f, 0f, 0f, 1f, 1f, 1f),
                recordReport),
            recordReport.ToSummary("move after jump"));

        Assert.Equal(2, manager.History.StepCount);
        Assert.Equal(2, manager.History.CurrentIndex);
        Assert.Equal(0, manager.History.RedoCount);
        Assert.Equal(new[] { "place", "transform" }, manager.History.StepNames);
        Assert.Equal(20f, manager.Selected.Transform.PositionX);
    }

    [Fact]
    public void Failed_jump_stops_at_the_last_successful_step_and_leaves_the_list_intact()
    {
        RuntimePlacementManager manager = CreateManager(out FakeFactory factory);
        ApplyReport placeReport = new();
        PlacementRecord first;
        Assert.True(
            manager.TryPlace(
                CreatorFixtures.BellIronType,
                PlacementTransform.Default,
                [],
                placeReport,
                out first),
            placeReport.ToSummary("place first"));
        Assert.True(
            manager.TryPlace(
                CreatorFixtures.BellIronType,
                PlacementTransform.Default,
                [],
                placeReport,
                out _),
            placeReport.ToSummary("place second"));
        Assert.True(
            manager.TryPlace(
                CreatorFixtures.BellIronType,
                PlacementTransform.Default,
                [],
                placeReport,
                out _),
            placeReport.ToSummary("place third"));
        string[] recordedNames = [.. manager.History.StepNames];
        factory.FailDestroyIds.Add(first.Id);

        ApplyReport jumpReport = new();
        Assert.False(manager.TryJumpTo(0, jumpReport));

        Assert.True(jumpReport.HasErrors);
        Assert.Contains(jumpReport.Entries, entry => entry.Code == ReportCodes.HistoryRestoreFailed);
        Assert.Equal(3, manager.History.StepCount);
        Assert.Equal(recordedNames, [.. manager.History.StepNames]);
        Assert.Equal(1, manager.History.CurrentIndex);
        Assert.Equal(1, manager.History.UndoCount);
        Assert.Equal(2, manager.History.RedoCount);
        Assert.Equal(first.Id, Assert.Single(manager.Session.Placements).Id);
    }

    [Fact]
    public void Jump_to_the_current_index_changes_nothing()
    {
        RuntimePlacementManager manager = CreateManager(out _);
        RecordPlacementSteps(manager, 2);
        EditCommandHistory history = manager.History;

        ApplyReport jumpReport = new();
        Assert.True(manager.TryJumpTo(3, jumpReport));

        Assert.Empty(jumpReport.Entries);
        Assert.Equal(0, jumpReport.AppliedCount);
        Assert.Equal(3, history.StepCount);
        Assert.Equal(3, history.CurrentIndex);
        Assert.Equal(0, history.RedoCount);
    }

    [Fact]
    public void Routed_jump_publishes_one_report_for_a_twenty_step_jump()
    {
        RuntimePlacementManager manager = CreateManager(out _);
        RecordPlacementSteps(manager, 19);
        EditorPageController pages = new(manager);
        List<KeyValuePair<string, ApplyReport>> published = [];
        EditStepJumpRouter router = new(
            () => pages,
            (operation, report) => published.Add(new(operation, report)));

        Assert.True(router.TryJumpTo(0));

        KeyValuePair<string, ApplyReport> single = Assert.Single(published);
        Assert.Equal(EditStepJumpRouter.Operation, single.Key);
        Assert.Equal(20, single.Value.AppliedCount);
        Assert.Equal(20, manager.History.StepCount);
        Assert.Equal(0, manager.History.CurrentIndex);
        Assert.Empty(manager.Session.Placements);
    }

    [Fact]
    public void Routed_jump_reports_a_failure_once_and_keeps_the_steps()
    {
        RuntimePlacementManager manager = CreateManager(out FakeFactory factory);
        ApplyReport placeReport = new();
        PlacementRecord first;
        Assert.True(
            manager.TryPlace(
                CreatorFixtures.BellIronType,
                PlacementTransform.Default,
                [],
                placeReport,
                out first),
            placeReport.ToSummary("place first"));
        Assert.True(
            manager.TryPlace(
                CreatorFixtures.BellIronType,
                PlacementTransform.Default,
                [],
                placeReport,
                out _),
            placeReport.ToSummary("place second"));
        string[] recordedNames = [.. manager.History.StepNames];
        factory.FailDestroyIds.Add(first.Id);
        EditorPageController pages = new(manager);
        List<KeyValuePair<string, ApplyReport>> published = [];
        EditStepJumpRouter router = new(
            () => pages,
            (operation, report) => published.Add(new(operation, report)));

        Assert.False(router.TryJumpTo(0));

        KeyValuePair<string, ApplyReport> single = Assert.Single(published);
        Assert.Equal(EditStepJumpRouter.Operation, single.Key);
        Assert.True(single.Value.HasErrors);
        Assert.Contains(single.Value.Entries, entry => entry.Code == ReportCodes.HistoryRestoreFailed);
        Assert.Equal(2, manager.History.StepCount);
        Assert.Equal(recordedNames, [.. manager.History.StepNames]);
        Assert.Equal(1, manager.History.CurrentIndex);
    }

    [Fact]
    public void Routed_jump_without_a_page_routing_target_publishes_one_empty_report()
    {
        List<KeyValuePair<string, ApplyReport>> published = [];
        EditStepJumpRouter router = new(
            () => null,
            (operation, report) => published.Add(new(operation, report)));

        Assert.False(router.TryJumpTo(0));

        KeyValuePair<string, ApplyReport> single = Assert.Single(published);
        Assert.Equal(EditStepJumpRouter.Operation, single.Key);
        Assert.Empty(single.Value.Entries);
    }

    [Fact]
    public void Routed_jump_targets_only_the_active_page_history()
    {
        RuntimePlacementManager manager = CreateManager(out _);
        RecordPlacementSteps(manager, 2);
        EditorPageController pages = new(manager);
        List<KeyValuePair<string, ApplyReport>> published = [];
        EditStepJumpRouter router = new(
            () => pages,
            (operation, report) => published.Add(new(operation, report)));
        ApplyReport pageReport = new();
        Assert.True(pages.TrySwitchPage(pageReport));

        Assert.True(router.TryJumpTo(0));

        Assert.Equal(0, pages.OriginalObjects.History.CurrentIndex);
        Assert.Equal(0, pages.OriginalObjects.History.StepCount);
        Assert.Equal(3, manager.History.StepCount);
        Assert.Equal(3, manager.History.CurrentIndex);
        Assert.Single(published);
    }

    private static void AssertPlacementsMatch(
        RuntimePlacementManager left,
        string leftId,
        RuntimePlacementManager right,
        string rightId)
    {
        Assert.Equal(right.Session.Placements.Count, left.Session.Placements.Count);
        Assert.Equal(right.OwnedPlacementIds.Count, left.OwnedPlacementIds.Count);
        Assert.Equal(right.Session.State, left.Session.State);
        if (left.Session.Placements.Count == 0)
        {
            Assert.Empty(left.OwnedPlacementIds);
            return;
        }

        Assert.True(left.Session.TryGetPlacement(leftId, out PlacementRecord leftPlacement));
        Assert.True(right.Session.TryGetPlacement(rightId, out PlacementRecord rightPlacement));
        Assert.Equal(rightPlacement.Transform, leftPlacement.Transform);
        Assert.Equal(rightPlacement.Properties, leftPlacement.Properties);
        Assert.Equal(rightPlacement.IsLocked, leftPlacement.IsLocked);
        Assert.Equal(right.Selected?.Id, left.Selected?.Id);
    }

    private static PlacementRecord RecordPlacementSteps(
        RuntimePlacementManager manager,
        int moves)
    {
        ApplyReport report = new();
        PlacementRecord placement;
        Assert.True(
            manager.TryPlace(
                CreatorFixtures.BellIronType,
                PlacementTransform.Default,
                [],
                report,
                out placement),
            report.ToSummary("place"));
        for (int index = 1; index <= moves; index++)
        {
            Assert.True(
                manager.TryMove(
                    placement.Id,
                    new PlacementTransform(index, 0f, 0f, 0f, 0f, 0f, 1f, 1f, 1f),
                    report),
                report.ToSummary("move " + index));
        }

        return placement;
    }

    private static RuntimePlacementManager CreateManager(out FakeFactory factory)
    {
        factory = new FakeFactory();
        return new RuntimePlacementManager(
            CreateSession(),
            ContentCatalog.FromEntries(new[] { CreatorFixtures.BellIron }),
            factory);
    }

    private static LevelEditSession CreateSession()
    {
        const string source = "{\"additions\":[],\"modifications\":[],\"deletions\":[]}";
        FrameworkCodecResult parsed = LevelFrameworkAdapter.Parse(source);
        Assert.True(parsed.IsValid);
        FrameworkFileResult file = new(
            "D03Z02S06.json",
            source,
            parsed.Document,
            parsed.Diagnostics);
        RoomIdentity room;
        string error;
        Assert.True(
            RoomIdentity.TryCreate("D03Z02S06", "D03Z02S06_LOGIC", out room, out error),
            error);
        LevelEditSessionImportResult imported = LevelEditSession.Import(
            room,
            file,
            new[] { CreatorFixtures.BellIron });
        Assert.True(imported.Succeeded, imported.StatusMessage);
        return imported.Session;
    }

    private sealed class FakeFactory : IRuntimePlacementFactory
    {
        internal HashSet<string> FailDestroyIds { get; } = new(StringComparer.Ordinal);

        public IRuntimePlacementHandle Create(PlacementRecord placement)
        {
            return new FakeHandle(placement.Id, this);
        }
    }

    private sealed class FakeHandle : IRuntimePlacementHandle
    {
        private readonly FakeFactory _factory;

        internal FakeHandle(string placementId, FakeFactory factory)
        {
            PlacementId = placementId;
            _factory = factory;
            IsAlive = true;
        }

        public string PlacementId { get; }
        public bool IsOriginal { get { return false; } }
        public bool IsAlive { get; private set; }

        public bool TryApply(PlacementRecord placement, out string error)
        {
            error = null;
            return IsAlive;
        }

        public bool TryDestroy(out string error)
        {
            if (_factory.FailDestroyIds.Contains(PlacementId))
            {
                error = "injected destroy failure";
                return false;
            }

            error = null;
            IsAlive = false;
            return true;
        }
    }
}