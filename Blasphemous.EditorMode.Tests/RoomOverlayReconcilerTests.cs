using Blasphemous.EditorMode.Content;
using Blasphemous.EditorMode.Diagnostics;
using Blasphemous.EditorMode.Editing;
using Blasphemous.EditorMode.Framework;
using Blasphemous.EditorMode.Lifecycle;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.IO;
using Xunit;


namespace Blasphemous.EditorMode.Tests;

public sealed class RoomOverlayReconcilerTests
{
    [Fact]
    public void Reconciler_exposes_stable_bounded_overlap_choice_on_additions_page()
    {
        string source = DocumentWithPlacements();
        FrameworkCodecResult parsed = LevelFrameworkAdapter.Parse(source);
        Assert.True(parsed.IsValid);
        FrameworkFileResult file = new(
            "D03Z02S06.json",
            source,
            parsed.Document,
            parsed.Diagnostics);
        FakeFactory factory = new FakeFactory();
        RoomOverlayReconciler reconciler = new(
            ContentCatalog.FromEntries(new[] { CreatorFixtures.BellIron }),
            factory);

        RoomOverlayReconcileResult result = reconciler.Apply(
            CreateRoom("D03Z02S06", "D03Z02S06_LOGIC"),
            file);

        Assert.True(result.Succeeded, result.StatusMessage);
        Assert.NotNull(result.Pages);
        Assert.Same(result.Manager, result.Pages.Additions);
        Assert.Equal(EditorPage.Additions, result.Pages.ActivePage);

        ApplyReport report = new();
        Assert.True(result.Pages.TryPresentAdditionCandidates(
            new[] { factory.Created[1], factory.Created[0], factory.Created[1] },
            report),
            report.ToSummary("overlap"));
        Assert.Null(result.Manager.Selected);
        Assert.Equal(2, result.Pages.AdditionCandidates.Count);
        Assert.Equal("first", result.Pages.AdditionCandidates[0].Id);
        Assert.Equal("second", result.Pages.AdditionCandidates[1].Id);

        Assert.True(result.Pages.TrySwitchPage(report));
        Assert.False(result.Pages.TryPresentAdditionCandidates(factory.Created, report));
        Assert.Equal(2, result.Pages.AdditionCandidates.Count);

        Assert.True(result.Pages.TrySwitchPage(report));
        Assert.True(result.Pages.TryChooseAdditionCandidate(
            "bell-iron/second",
            report,
            out PlacementRecord selected));
        Assert.Equal("second", selected.Id);
        Assert.Equal("second", result.Manager.Selected.Id);
    }

    [Fact]
    public void RepeatedRoomApplyReplacesOldProjectionsWithoutDuplicates()
    {
        string directory = MakeDirectory();
        string path = Path.Combine(directory, "D03Z02S06.json");
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(path, DocumentWithPlacement());
            FrameworkFileResult file = LevelFrameworkAdapter.ImportFile(path, "D03Z02S06");
            FakeFactory factory = new FakeFactory();
            RoomOverlayReconciler reconciler = new RoomOverlayReconciler(
                ContentCatalog.FromEntries(new[] { CreatorFixtures.BellIron }),
                factory);
            RoomIdentity room = CreateRoom("D03Z02S06", "D03Z02S06_LOGIC");

            RoomOverlayReconcileResult first = reconciler.Apply(room, file);
            RoomOverlayReconcileResult second = reconciler.Apply(room, file);

            Assert.True(first.Succeeded, first.StatusMessage);
            Assert.True(second.Succeeded, second.StatusMessage);
            Assert.Single(second.Manager.OwnedPlacementIds);
            Assert.Equal(2, factory.Created.Count);
            Assert.False(factory.Created[0].IsAlive);
            Assert.True(factory.Created[1].IsAlive);
            Assert.Equal(room, reconciler.CurrentRoom);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void MultiplePlacementsShareOneAdoptionLookupAndAdoptCompatibleMarkersOnce()
    {
        string source = DocumentWithPlacements();
        FrameworkCodecResult parsed = LevelFrameworkAdapter.Parse(source);
        Assert.True(parsed.IsValid);
        FrameworkFileResult file = new FrameworkFileResult(
            "D03Z02S06.json",
            source,
            parsed.Document,
            parsed.Diagnostics);
        FakeFrameworkMarker first = new FakeFrameworkMarker("room", "Framework", "first", "bell-iron");
        FakeFrameworkMarker second = new FakeFrameworkMarker("room", "Framework", "second", "bell-iron");
        FakeFrameworkMarker wrongRoom = new FakeFrameworkMarker("other-room", "Framework", "first", "bell-iron");
        FakeFrameworkMarker wrongSource = new FakeFrameworkMarker("room", "EditorMode", "second", "bell-iron");
        FakeFrameworkMarker wrongType = new FakeFrameworkMarker("room", "Framework", "first", "other");
        FakeAdoptingFactory factory = new FakeAdoptingFactory(
            new[] { first, second, wrongRoom, wrongSource, wrongType });
        RoomOverlayReconciler reconciler = new RoomOverlayReconciler(
            ContentCatalog.FromEntries(new[] { CreatorFixtures.BellIron }),
            factory);
        RoomOverlayReconcileResult result = reconciler.Apply(
            CreateRoom("D03Z02S06", "D03Z02S06_LOGIC"),
            file);

        Assert.True(result.Succeeded, result.StatusMessage);
        Assert.Equal(1, factory.LookupBuildCount);
        Assert.Equal(1, factory.AdoptionPassCount);
        Assert.Equal(1, factory.AdoptionPassEndCount);
        Assert.Equal(2, factory.Adopted.Count);
        Assert.Equal(1, first.AdoptionCount);
        Assert.Equal(1, second.AdoptionCount);
        Assert.Equal(0, wrongRoom.AdoptionCount);
        Assert.Equal(0, wrongSource.AdoptionCount);
        Assert.Equal(0, wrongType.AdoptionCount);
    }

    [Fact]
    public void FailedImportPreservesCurrentSessionAndProjection()
    {
        string path = "D03Z02S06.json";
        string source = DocumentWithPlacement();
        FrameworkCodecResult parsed = LevelFrameworkAdapter.Parse(source);
        Assert.True(parsed.IsValid);
        FrameworkFileResult file = new FrameworkFileResult(path, source, parsed.Document, parsed.Diagnostics);
        FakeFactory factory = new FakeFactory();
        RoomOverlayReconciler reconciler = new RoomOverlayReconciler(
            ContentCatalog.FromEntries(new[] { CreatorFixtures.BellIron }),
            factory);
        RoomIdentity room = CreateRoom("D03Z02S06", "D03Z02S06_LOGIC");

        RoomOverlayReconcileResult initial = reconciler.Apply(room, file);
        Assert.True(initial.Succeeded, initial.StatusMessage);
        FrameworkFileResult unreadable = new FrameworkFileResult(
            path,
            null,
            null,
            new[]
            {
                new FrameworkDiagnostic(
                    FrameworkDiagnosticSeverity.Error,
                    path,
                    "Level Export file could not be read.")
            });
        RoomOverlayReconcileResult failed = reconciler.Apply(room, unreadable);

        Assert.False(failed.Succeeded);
        Assert.Same(initial.Session, reconciler.CurrentSession);
        Assert.Same(initial.Manager, reconciler.Manager);
        Assert.Single(factory.Created);
        Assert.True(factory.Created[0].IsAlive);
    }

    [Fact]
    public void UnavailableRegistryPreservesAdditionsWithoutSyntheticEditableMembers()
    {
        string directory = MakeDirectory();
        string path = Path.Combine(directory, "D03Z02S06.json");
        try
        {
            Directory.CreateDirectory(directory);
            string source = DocumentWithRegistryDependentAdditions();
            File.WriteAllText(path, source);
            FrameworkFileResult file = LevelFrameworkAdapter.ImportFile(path, "D03Z02S06");
            ContentCatalog catalog = ContentCatalog.FromInventory(
                RuntimeCreatorInventory.RegistryUnavailable("registry denied"));
            FakeFactory factory = new FakeFactory();
            RoomOverlayReconciler reconciler = new RoomOverlayReconciler(catalog, factory);
            RoomIdentity room = CreateRoom("D03Z02S06", "D03Z02S06_LOGIC");

            RoomOverlayReconcileResult result = reconciler.Apply(room, file);

            Assert.True(result.Succeeded, result.StatusMessage);
            Assert.Equal(LevelEditSessionState.Partial, result.Session.State);
            Assert.Contains(
                result.Report.Entries,
                entry => entry.Code == ReportCodes.CreatorRegistryUnavailable);
            Assert.Contains(
                result.Report.Entries,
                entry => entry.Code == ReportCodes.CreatorUnsupported
                    && entry.Location == "additions[plain]");
            Assert.Contains(
                result.Report.Entries,
                entry => entry.Code == ReportCodes.CreatorUnsupported
                    && entry.Location == "additions[property]");
            Assert.Empty(result.Session.Placements);
            Assert.Empty(result.Manager.OwnedPlacementIds);
            Assert.Empty(factory.Created);
            Assert.False(catalog.TryCreatePreview("bell-iron", out PreviewInstance preview, out _));
            Assert.Null(preview);

            ApplyReport placeReport = new();
            PlacementRecord placed;
            Assert.False(result.Manager.TryPlace(
                "bell-iron",
                PlacementTransform.Default,
                null,
                placeReport,
                out placed));
            Assert.Null(placed);
            Assert.Contains(
                placeReport.Entries,
                entry => entry.Code == ReportCodes.CreatorUnsupported);

            LevelEditSessionExportResult exported = result.Session.Export(path);
            Assert.True(exported.Succeeded, exported.StatusMessage);
            Assert.All(
                exported.Document.Additions,
                addition => Assert.True(addition.PreserveOriginalAddition));
            JObject original = JObject.Parse(source);
            JObject roundTripped = JObject.Parse(File.ReadAllText(path));
            Assert.True(
                JToken.DeepEquals(original, roundTripped),
                "Preserved additions changed during export.");
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void NoLoaderAdditionIsPreservedWithoutCreatingARuntimeProjection()
    {
        string directory = MakeDirectory();
        string path = Path.Combine(directory, "D03Z02S06.json");
        const string source = "{\"additions\":[{\"type\":\"no-loader\",\"id\":\"preserved\",\"position\":{\"x\":1,\"y\":2,\"z\":3}}],\"modifications\":[],\"deletions\":[]}";
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(path, source);
            FrameworkFileResult file = LevelFrameworkAdapter.ImportFile(path, "D03Z02S06");
            RuntimeCreatorInventory inventory = RuntimeCreatorInventory.FromRegistryEntries(
                new[]
                {
                    new RuntimeCreatorRegistryEntry("no-loader", false, true),
                    new RuntimeCreatorRegistryEntry(CreatorFixtures.BellIronType, true, true)
                });
            ContentCatalog catalog = ContentCatalog.FromInventory(inventory);
            FakeFactory factory = new FakeFactory { ThrowOnType = "no-loader" };
            RoomOverlayReconciler reconciler = new RoomOverlayReconciler(catalog, factory);
            RoomIdentity room = CreateRoom("D03Z02S06", "D03Z02S06_LOGIC");

            RoomOverlayReconcileResult result = reconciler.Apply(room, file);

            Assert.True(result.Succeeded, result.StatusMessage);
            Assert.Equal(source, result.Session.OriginalSourceText);
            Assert.Equal(LevelEditSessionState.Partial, result.Session.State);
            Assert.Empty(result.Session.Placements);
            Assert.Empty(result.Manager.OwnedPlacementIds);
            Assert.Contains(
                result.Report.Entries,
                entry => entry.Code == ReportCodes.CreatorLoaderMissing
                    && entry.Location == "additions[preserved]");
            Assert.Empty(factory.Created);

            LevelEditSessionExportResult exported = result.Session.Export(path);
            Assert.True(exported.Succeeded, exported.StatusMessage);
            JObject original = JObject.Parse(source);
            JObject roundTripped = JObject.Parse(File.ReadAllText(path));
            Assert.True(
                JToken.DeepEquals(original["additions"][0], roundTripped["additions"][0]),
                "The no-loader addition changed during export.");
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void Failed_creator_source_is_preserved_without_blocking_the_room()
    {
        string directory = MakeDirectory();
        string path = Path.Combine(directory, "D03Z02S06.json");
        const string source = "{\"additions\":[{\"type\":\"failed-source\",\"id\":\"failed\",\"position\":{\"x\":1,\"y\":2,\"z\":3}},{\"type\":\"bell-iron\",\"id\":\"healthy\"}],\"modifications\":[],\"deletions\":[]}";
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(path, source);
            FrameworkFileResult file = LevelFrameworkAdapter.ImportFile(path, "D03Z02S06");
            CreatorMetadata failedCreator = new(
                "failed-source",
                "Failed Source",
                "Traps",
                CreatorOrigin.BaseFramework,
                "D03Z02S06_LOGIC",
                "TRAPS/FAILED_SOURCE",
                TransformCapabilities.Position,
                Array.Empty<string>());
            ContentCatalog catalog = ContentCatalog.FromEntries(
                new[] { failedCreator, CreatorFixtures.BellIron });
            FakeFactory factory = new FakeFactory { ThrowOnType = "failed-source" };
            RoomOverlayReconciler reconciler = new RoomOverlayReconciler(
                catalog,
                factory,
                new FakeOriginalObjectProjector(),
                type => type == "failed-source" ? "Source load failed." : null);
            RoomIdentity room = CreateRoom("D03Z02S06", "D03Z02S06_LOGIC");

            RoomOverlayReconcileResult result = reconciler.Apply(room, file);

            Assert.True(result.Succeeded, result.StatusMessage);
            Assert.Equal(LevelEditSessionState.Partial, result.Session.State);
            PlacementRecord placement = Assert.Single(result.Session.Placements);
            Assert.Equal("healthy", placement.Id);
            Assert.Single(result.Manager.OwnedPlacementIds);
            FakeHandle handle = Assert.Single(factory.Created);
            Assert.Equal("healthy", handle.PlacementId);
            Assert.Contains(
                result.Report.Entries,
                entry => entry.Code == ReportCodes.CreatorSourceFailed
                    && entry.Location == "additions[failed]"
                    && entry.Message.Contains("Source load failed."));

            LevelEditSessionExportResult exported = result.Session.Export(path);
            Assert.True(exported.Succeeded, exported.StatusMessage);
            JObject original = JObject.Parse(source);
            JObject roundTripped = JObject.Parse(File.ReadAllText(path));
            Assert.True(
                JToken.DeepEquals(original["additions"][0], roundTripped["additions"][0]),
                "The failed-source addition changed during export.");
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void Round_trip_comparer_covers_scope_identity_transform_properties_and_ownership()
    {
        string directory = MakeDirectory();
        string path = Path.Combine(directory, "D03Z02S06.json");
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(path, DocumentWithPlacement());
            FrameworkFileResult file = LevelFrameworkAdapter.ImportFile(path, "D03Z02S06");
            RoomIdentity room = CreateRoom("D03Z02S06", "D03Z02S06_LOGIC");
            LevelEditSessionImportResult expected = LevelEditSession.Import(
                room,
                file,
                new[] { CreatorFixtures.BellIron });
            LevelEditSessionImportResult actual = LevelEditSession.Import(
                room,
                file,
                new[] { CreatorFixtures.BellIron });
            ApplyReport report = new ApplyReport();

            Assert.True(RoomOverlayComparer.Matches(expected.Session, actual.Session, report), report.ToSummary("compare"));

            RoomIdentity otherRoom = CreateRoom("D04Z01S01", "D04Z01S01_LOGIC");
            string otherPath = Path.Combine(directory, "D04Z01S01.json");
            File.WriteAllText(otherPath, DocumentWithPlacement());
            FrameworkFileResult otherFile = LevelFrameworkAdapter.ImportFile(otherPath, "D04Z01S01");
            LevelEditSessionImportResult wrongScope = LevelEditSession.Import(
                otherRoom,
                otherFile,
                new[] { CreatorFixtures.BellIron });
            Assert.False(RoomOverlayComparer.Matches(expected.Session, wrongScope.Session, report));
            Assert.Contains(report.Entries, x => x.Code == "ROUND_TRIP_SCOPE");
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void ClearDestroysAllRuntimeProjectionsAndForgetsTheRoom()
    {
        string directory = MakeDirectory();
        string path = Path.Combine(directory, "D03Z02S06.json");
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(path, DocumentWithPlacement());
            FrameworkFileResult file = LevelFrameworkAdapter.ImportFile(path, "D03Z02S06");
            FakeFactory factory = new FakeFactory();
            RoomOverlayReconciler reconciler = new RoomOverlayReconciler(
                ContentCatalog.FromEntries(new[] { CreatorFixtures.BellIron }),
                factory);
            RoomOverlayReconcileResult result = reconciler.Apply(
                CreateRoom("D03Z02S06", "D03Z02S06_LOGIC"),
                file);
            ApplyReport report = new ApplyReport();

            Assert.True(reconciler.TryClear(report));
            Assert.Null(reconciler.Manager);
            Assert.Null(reconciler.CurrentRoom);
            Assert.Equal(1, factory.Created[0].DestroyCount);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void ResetRestoresImportedPlacementsAndTheirRuntimeProjections()
    {
        string directory = MakeDirectory();
        string path = Path.Combine(directory, "D03Z02S06.json");
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(path, DocumentWithPlacement());
            FrameworkFileResult file = LevelFrameworkAdapter.ImportFile(path, "D03Z02S06");
            FakeFactory factory = new FakeFactory();
            RoomOverlayReconciler reconciler = new RoomOverlayReconciler(
                ContentCatalog.FromEntries(new[] { CreatorFixtures.BellIron }),
                factory);
            RoomOverlayReconcileResult result = reconciler.Apply(
                CreateRoom("D03Z02S06", "D03Z02S06_LOGIC"),
                file);
            ApplyReport report = new ApplyReport();

            Assert.True(result.Succeeded, result.StatusMessage);
            PlacementRecord placement;
            Assert.True(result.Manager.TryPlace(
                CreatorFixtures.BellIronType,
                PlacementTransform.Default,
                null,
                report,
                out placement));
            Assert.True(result.Manager.TryReset(report));
            Assert.Single(result.Session.Placements);
            Assert.Single(result.Manager.OwnedPlacementIds);
            Assert.Equal(2, factory.Created.Count);
            Assert.False(factory.Created[1].IsAlive);
            Assert.True(factory.Created[0].IsAlive);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    private static string DocumentWithPlacement()
    {
        return "{\"additions\":[{\"type\":\"bell-iron\",\"id\":\"authored\",\"position\":{\"x\":1,\"y\":2,\"z\":3},\"condition\":\"flag:opened\"}],\"modifications\":[],\"deletions\":[]}";
    }

    private static string DocumentWithPlacements()
    {
        return "{\"additions\":[{\"type\":\"bell-iron\",\"id\":\"first\",\"position\":{\"x\":1,\"y\":2,\"z\":3}},{\"type\":\"bell-iron\",\"id\":\"second\",\"position\":{\"x\":4,\"y\":5,\"z\":6}}],\"modifications\":[],\"deletions\":[]}";
    }

    private static string DocumentWithRegistryDependentAdditions()
    {
        return "{\"additions\":[{\"type\":\"bell-iron\",\"id\":\"plain\",\"position\":{\"x\":1,\"y\":2,\"z\":3}},{\"type\":\"bell-iron\",\"id\":\"property\",\"position\":{\"x\":4,\"y\":5,\"z\":6},\"properties\":[\"length=3.0\"]}],\"modifications\":[],\"deletions\":[]}";
    }

    private static RoomIdentity CreateRoom(string levelKey, string scene)
    {
        RoomIdentity room;
        string error;
        Assert.True(RoomIdentity.TryCreate(levelKey, scene, out room, out error), error);
        return room;
    }

    private static string MakeDirectory()
    {
        return Path.Combine(Path.GetTempPath(), "editor-mode-reconcile-" + Guid.NewGuid().ToString("N"));
    }

    private static void DeleteDirectory(string directory)
    {
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, true);
        }
    }

    private sealed class FakeFactory : IRuntimePlacementFactory
    {
        internal readonly List<FakeHandle> Created = new List<FakeHandle>();
        internal string ThrowOnType;

        public IRuntimePlacementHandle Create(PlacementRecord placement)
        {
            if (string.Equals(placement.Type, ThrowOnType, StringComparison.Ordinal))
                throw new InvalidOperationException("No loader is available for " + placement.Type + ".");

            FakeHandle handle = new FakeHandle(placement.Id);
            Created.Add(handle);
            return handle;
        }
    }

    private sealed class FakeAdoptingFactory :
        IRuntimePlacementFactory,
        IRuntimePlacementAdopter,
        IRuntimePlacementAdoptionPass
    {
        private readonly List<FakeFrameworkMarker> _markers;
        private List<FakeFrameworkMarker> _lookup;

        internal FakeAdoptingFactory(IEnumerable<FakeFrameworkMarker> markers)
        {
            _markers = new List<FakeFrameworkMarker>(markers);
            Adopted = new List<FakeFrameworkMarker>();
        }

        internal int LookupBuildCount { get; private set; }
        internal int AdoptionPassCount { get; private set; }
        internal int AdoptionPassEndCount { get; private set; }
        internal List<FakeFrameworkMarker> Adopted { get; }

        public IRuntimePlacementHandle Create(PlacementRecord placement)
        {
            return new FakeHandle(placement.Id);
        }

        public void BeginAdoptionPass()
        {
            AdoptionPassCount++;
            LookupBuildCount++;
            _lookup = new List<FakeFrameworkMarker>();
            foreach (FakeFrameworkMarker marker in _markers)
            {
                if (string.Equals(marker.Holder, "room", StringComparison.OrdinalIgnoreCase)
                    && string.Equals(marker.Source, "Framework", StringComparison.OrdinalIgnoreCase))
                {
                    _lookup.Add(marker);
                }
            }
        }

        public void EndAdoptionPass()
        {
            AdoptionPassEndCount++;
            _lookup = null;
        }

        public bool TryAdopt(
            PlacementRecord placement,
            out IRuntimePlacementHandle handle,
            out string error)
        {
            handle = null;
            error = null;
            for (int index = 0; index < _lookup.Count; index++)
            {
                FakeFrameworkMarker marker = _lookup[index];
                if (!string.Equals(marker.PlacementId, placement.Id, StringComparison.OrdinalIgnoreCase)
                    || !string.Equals(marker.Type, placement.Type, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                _lookup.RemoveAt(index);
                marker.AdoptionCount++;
                Adopted.Add(marker);
                handle = new FakeHandle(placement.Id);
                return true;
            }

            return false;
        }
    }

    private sealed class FakeFrameworkMarker
    {
        internal FakeFrameworkMarker(string holder, string source, string placementId, string type)
        {
            Holder = holder;
            Source = source;
            PlacementId = placementId;
            Type = type;
        }

        internal string Holder { get; }
        internal string Source { get; }
        internal string PlacementId { get; }
        internal string Type { get; }
        internal int AdoptionCount { get; set; }
    }

    private sealed class FakeOriginalObjectProjector : IOriginalObjectLiveProjector
    {
        public bool IsModifierAvailable(string type)
        {
            return true;
        }

        public bool TryValidateTarget(
            string frameworkLevelKey,
            OriginalObjectTarget target,
            ApplyReport report)
        {
            return true;
        }

        public bool TryApplyModification(
            string frameworkLevelKey,
            OriginalObjectTarget target,
            FrameworkObjectData modification,
            ApplyReport report,
            out OriginalObjectLiveState appliedState)
        {
            appliedState = null;
            return true;
        }

        public bool TryApplyDeletion(
            string frameworkLevelKey,
            OriginalObjectTarget target,
            OriginalObjectLiveState authoredState,
            ApplyReport report,
            out OriginalObjectLiveState appliedState)
        {
            appliedState = authoredState;
            return true;
        }

        public bool TryRestore(
            string frameworkLevelKey,
            OriginalObjectTarget target,
            OriginalObjectLiveState state,
            ApplyReport report)
        {
            return true;
        }
    }

    private sealed class FakeHandle : IRuntimePlacementHandle
    {
        internal FakeHandle(string id)
        {
            PlacementId = id;
            IsAlive = true;
        }

        public string PlacementId { get; }
        public bool IsOriginal { get { return false; } }
        public bool IsAlive { get; private set; }
        internal int DestroyCount { get; private set; }

        public bool TryApply(PlacementRecord placement, out string error)
        {
            error = null;
            return IsAlive;
        }

        public bool TryDestroy(out string error)
        {
            error = null;
            DestroyCount++;
            IsAlive = false;
            return true;
        }
    }
}
