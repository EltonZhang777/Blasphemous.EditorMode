using Blasphemous.EditorMode.Content;
using Blasphemous.EditorMode.Diagnostics;
using Blasphemous.EditorMode.Editing;
using Blasphemous.EditorMode.Framework;
using Blasphemous.EditorMode.Lifecycle;
using Newtonsoft.Json.Linq;
using System;
using System.IO;
using Xunit;

namespace Blasphemous.EditorMode.Tests;

public sealed class LevelEditSessionTests
{
    [Fact]
    public void Import_rejects_a_mismatched_room_before_creating_session()
    {
        string directory = MakeDirectory();
        string path = Path.Combine(directory, "D03Z02S06.json");
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(path, EmptyDocument());
            FrameworkFileResult file = LevelFrameworkAdapter.ImportFile(path, "D03Z02S06");
            RoomIdentity room = CreateRoom("D04Z01S01", "D04Z01S01_LOGIC");

            LevelEditSessionImportResult result = LevelEditSession.Import(
                room,
                file,
                new[] { CreatorFixtures.BellIron });

            Assert.False(result.Succeeded);
            Assert.Null(result.Session);
            Assert.Contains(result.Report.Entries, x => x.Code == "ROOM_SCOPE");
            ApplyReportAssert.MatchesCodes(result.Report, "ROOM_SCOPE");
            Assert.Equal(EmptyDocument(), File.ReadAllText(path));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void Import_keeps_valid_owned_entries_and_reports_unsupported_entries()
    {
        string directory = MakeDirectory();
        string path = Path.Combine(directory, "D03Z02S06.json");
        const string source = "{\"additions\":[{\"type\":\"bell-iron\",\"id\":\"valid\"},{\"type\":\"unknown\",\"id\":\"missing\"},{\"type\":\"bell-iron\",\"id\":\"property\",\"properties\":[\"unsupported\"]}],\"modifications\":[],\"deletions\":[]}";
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(path, source);
            FrameworkFileResult file = LevelFrameworkAdapter.ImportFile(path, "D03Z02S06");

            LevelEditSessionImportResult result = LevelEditSession.Import(
                CreateRoom("D03Z02S06", "D03Z02S06_LOGIC"),
                file,
                new[] { CreatorFixtures.BellIron });

            Assert.True(result.Succeeded, result.StatusMessage);
            Assert.Equal(LevelEditSessionState.Partial, result.State);
            Assert.Single(result.Session.Placements);
            Assert.Equal("valid", result.Session.Placements[0].Id);
            Assert.Contains(result.Report.Entries, x => x.Code == "CREATOR_UNSUPPORTED");
            Assert.Contains(result.Report.Entries, x => x.Code == "PROPERTY_UNSUPPORTED");
            Assert.Equal(source, File.ReadAllText(path));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void Import_accepts_case_variant_creators_from_the_complete_inventory()
    {
        string directory = MakeDirectory();
        string path = Path.Combine(directory, "D03Z02S06.json");
        const string source = "{\"additions\":[{\"type\":\"Uncurated\",\"id\":\"upper\"},{\"type\":\"uncurated\",\"id\":\"lower\"}],\"modifications\":[],\"deletions\":[]}";
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(path, source);
            FrameworkFileResult file = LevelFrameworkAdapter.ImportFile(path, "D03Z02S06");
            RuntimeCreatorInventory inventory = RuntimeCreatorInventory.FromRegistryEntries(
                new[]
                {
                    new RuntimeCreatorRegistryEntry("Uncurated", true, true),
                    new RuntimeCreatorRegistryEntry("uncurated", true, true)
                });

            LevelEditSessionImportResult result = LevelEditSession.Import(
                CreateRoom("D03Z02S06", "D03Z02S06_LOGIC"),
                file,
                inventory.Entries);

            Assert.True(result.Succeeded, result.StatusMessage);
            Assert.Equal(2, result.Session.Placements.Count);
            Assert.Equal("Uncurated", result.Session.Placements[0].Type);
            Assert.Equal("uncurated", result.Session.Placements[1].Type);
            Assert.DoesNotContain(
                result.Report.Entries,
                entry => entry.Code == ReportCodes.CreatorUnsupported);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void Import_preserves_a_registered_addition_without_a_loader()
    {
        string directory = MakeDirectory();
        string path = Path.Combine(directory, "D03Z02S06.json");
        const string source = "{\"additions\":[{\"type\":\"no-loader\",\"id\":\"preserved\",\"position\":{\"x\":1,\"y\":2,\"z\":3}},{\"type\":\"bell-iron\",\"id\":\"compatible\"}],\"modifications\":[],\"deletions\":[]}";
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

            LevelEditSessionImportResult result = LevelEditSession.Import(
                CreateRoom("D03Z02S06", "D03Z02S06_LOGIC"),
                file,
                inventory.Entries);

            Assert.True(result.Succeeded, result.StatusMessage);
            Assert.Equal(source, result.SourceText);
            Assert.Equal(LevelEditSessionState.Partial, result.State);
            PlacementRecord compatible = Assert.Single(result.Session.Placements);
            Assert.Equal("compatible", compatible.Id);
            Assert.Contains(
                result.Report.Entries,
                entry => entry.Code == ReportCodes.CreatorLoaderMissing
                    && entry.Location == "additions[preserved]");
            Assert.DoesNotContain(
                result.Report.Entries,
                entry => entry.Code == ReportCodes.CreatorUnsupported);

            LevelEditSessionExportResult exported = result.Session.Export(path);

            Assert.True(exported.Succeeded, exported.StatusMessage);
            JObject original = JObject.Parse(source);
            JObject roundTripped = JObject.Parse(File.ReadAllText(path));
            Assert.True(
                JToken.DeepEquals(original["additions"][0], roundTripped["additions"][0]),
                "The no-loader addition changed during export.");
            Assert.Contains(
                roundTripped["additions"].Children<JObject>(),
                addition => (string)addition["id"] == "compatible");
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void Import_preserves_a_registered_addition_whose_source_failed()
    {
        string directory = MakeDirectory();
        string path = Path.Combine(directory, "D03Z02S06.json");
        const string source = "{\"additions\":[{\"type\":\"failed-source\",\"id\":\"failed\",\"position\":{\"x\":1,\"y\":2,\"z\":3}},{\"type\":\"bell-iron\",\"id\":\"compatible\"}],\"modifications\":[],\"deletions\":[]}";
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(path, source);
            FrameworkFileResult file = LevelFrameworkAdapter.ImportFile(path, "D03Z02S06");
            RuntimeCreatorInventory inventory = RuntimeCreatorInventory.FromRegistryEntries(
                new[]
                {
                    new RuntimeCreatorRegistryEntry("failed-source", true, true),
                    new RuntimeCreatorRegistryEntry(CreatorFixtures.BellIronType, true, true)
                });

            LevelEditSessionImportResult result = LevelEditSession.Import(
                CreateRoom("D03Z02S06", "D03Z02S06_LOGIC"),
                file,
                inventory.Entries,
                sourceFailure: type => type == "failed-source"
                    ? "Scene source was unavailable."
                    : null);

            Assert.True(result.Succeeded, result.StatusMessage);
            Assert.Equal(LevelEditSessionState.Partial, result.State);
            PlacementRecord compatible = Assert.Single(result.Session.Placements);
            Assert.Equal("compatible", compatible.Id);
            Assert.Contains(
                result.Report.Entries,
                entry => entry.Code == ReportCodes.CreatorSourceFailed
                    && entry.Location == "additions[failed]"
                    && entry.Message.Contains("Scene source was unavailable."));
            Assert.DoesNotContain(
                result.Report.Entries,
                entry => entry.Code == ReportCodes.CreatorLoaderMissing);

            LevelEditSessionExportResult exported = result.Session.Export(path);

            Assert.True(exported.Succeeded, exported.StatusMessage);
            JObject original = JObject.Parse(source);
            JObject roundTripped = JObject.Parse(File.ReadAllText(path));
            Assert.True(
                JToken.DeepEquals(original["additions"][0], roundTripped["additions"][0]),
                "The failed-source addition changed during export.");
            Assert.Contains(
                roundTripped["additions"].Children<JObject>(),
                addition => (string)addition["id"] == "compatible");
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void Import_preserves_case_variant_duplicate_ids_instead_of_replacing_the_source()
    {
        string directory = MakeDirectory();
        string path = Path.Combine(directory, "D03Z02S06.json");
        const string source = "{\"additions\":[{\"type\":\"no-loader\",\"id\":\"X\"},{\"type\":\"bell-iron\",\"id\":\"x\"}],\"modifications\":[],\"deletions\":[]}";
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

            LevelEditSessionImportResult result = LevelEditSession.Import(
                CreateRoom("D03Z02S06", "D03Z02S06_LOGIC"),
                file,
                inventory.Entries);

            Assert.True(result.Succeeded, result.StatusMessage);
            Assert.Equal(source, result.SourceText);
            PlacementRecord compatible = Assert.Single(result.Session.Placements);
            Assert.Equal("x", compatible.Id);
            Assert.Contains(
                result.Report.Entries,
                entry => entry.Code == ReportCodes.CreatorLoaderMissing
                    && entry.Location == "additions[X]");

            LevelEditSessionExportResult exported = result.Session.Export(path);

            Assert.True(exported.Succeeded, exported.StatusMessage);
            JArray additions = (JArray)JObject.Parse(File.ReadAllText(path))["additions"];
            Assert.Equal(2, additions.Count);
            Assert.Equal("no-loader", (string)additions[0]["type"]);
            Assert.Equal("bell-iron", (string)additions[1]["type"]);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void Import_retains_original_object_operations_as_read_only_round_trip_data()
    {
        string directory = MakeDirectory();
        string path = Path.Combine(directory, "D03Z02S06.json");
        const string source = "{\"additions\":[],\"modifications\":[{\"scene\":\"logic\",\"path\":\"Old\",\"type\":\"bell-iron\",\"id\":\"old\"}],\"deletions\":[{\"scene\":\"deco\",\"path\":\"Gone\"}]}";
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(path, source);
            FrameworkFileResult file = LevelFrameworkAdapter.ImportFile(path, "D03Z02S06");

            LevelEditSessionImportResult result = LevelEditSession.Import(
                CreateRoom("D03Z02S06", "D03Z02S06_LOGIC"),
                file,
                new[] { CreatorFixtures.BellIron });

            Assert.True(result.Succeeded, result.StatusMessage);
            Assert.Single(result.Session.ImportedDocument.Modifications);
            Assert.Single(result.Session.ImportedDocument.Deletions);
            Assert.Contains(result.Report.Entries, x => x.Code == "ORIGINAL_OBJECT_READ_ONLY");
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void ImportRejectsAnUneditableModificationWithoutCreatingAnExportableSession()
    {
        string directory = MakeDirectory();
        string path = Path.Combine(directory, "D03Z02S06.json");
        const string source = "{\"additions\":[{\"type\":\"bell-iron\",\"id\":\"valid\"}],\"modifications\":[{\"scene\":\"logic\",\"path\":\"Old\",\"type\":\"bell-iron\",\"id\":\"old\",\"condition\":\"future:value\"}],\"deletions\":[]}";
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(path, source);
            FrameworkFileResult file = LevelFrameworkAdapter.ImportFile(path, "D03Z02S06");

            LevelEditSessionImportResult result = LevelEditSession.Import(
                CreateRoom("D03Z02S06", "D03Z02S06_LOGIC"),
                file,
                new[] { CreatorFixtures.BellIron });

            Assert.False(result.Succeeded);
            Assert.Null(result.Session);
            Assert.Contains(result.Report.Entries, x => x.Code == "IMPORT_INVALID");
            Assert.Equal(source, File.ReadAllText(path));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void Export_emits_active_owned_additions_and_preserves_condition_data()
    {
        string directory = MakeDirectory();
        string path = Path.Combine(directory, "D03Z02S06.json");
        const string source = "{\"additions\":[{\"type\":\"bell-iron\",\"id\":\"authored\",\"condition\":\"flag:opened\"}],\"modifications\":[],\"deletions\":[]}";
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(path, source);
            FrameworkFileResult file = LevelFrameworkAdapter.ImportFile(path, "D03Z02S06");
            LevelEditSessionImportResult imported = LevelEditSession.Import(
                CreateRoom("D03Z02S06", "D03Z02S06_LOGIC"),
                file,
                new[] { CreatorFixtures.BellIron });

            LevelEditSessionExportResult exported = imported.Session.Export(path);

            Assert.True(exported.Succeeded, exported.StatusMessage);
            Assert.Contains("authored", File.ReadAllText(path));
            Assert.Contains("flag:opened", File.ReadAllText(path));
            Assert.Equal(LevelEditSessionState.Clean, imported.Session.State);
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void Export_preserves_uneditable_additions_and_round_trips_supported_edits()
    {
        string directory = MakeDirectory();
        string path = Path.Combine(directory, "D03Z02S06.json");
        const string source = "{\"additions\":[{\"type\":\"unknown\",\"id\":\"missing\",\"payload\":{\"keep\":true}},{\"type\":\"bell-iron\",\"id\":\"unsupported\",\"properties\":[\"unsupported\"]},{\"type\":\"bell-iron\",\"id\":\"unsupported-condition\",\"condition\":\"future:value\"},{\"type\":\"bell-iron\",\"id\":\"supported\",\"position\":{\"x\":1,\"y\":2,\"z\":3}}],\"modifications\":[],\"deletions\":[]}";
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(path, source);
            FrameworkFileResult file = LevelFrameworkAdapter.ImportFile(path, "D03Z02S06");
            LevelEditSessionImportResult imported = LevelEditSession.Import(
                CreateRoom("D03Z02S06", "D03Z02S06_LOGIC"),
                file,
                new[] { CreatorFixtures.BellIron });

            Assert.True(imported.Succeeded, imported.StatusMessage);
            Assert.Equal(LevelEditSessionState.Partial, imported.State);
            Assert.Contains(imported.Report.Entries, entry => entry.Code == "CREATOR_UNSUPPORTED");
            Assert.Contains(imported.Report.Entries, entry => entry.Code == "PROPERTY_UNSUPPORTED");
            Assert.Contains(imported.Report.Entries, entry => entry.Code == "ADDITION_UNEDITABLE_PRESERVED");
            Assert.Single(imported.Session.Placements);

            RuntimePlacementManager manager = new RuntimePlacementManager(
                imported.Session,
                ContentCatalog.FromEntries(new[] { CreatorFixtures.BellIron }),
                new TestFactory());
            ApplyReport report = new ApplyReport();
            PlacementRecord supported = imported.Session.Placements[0];
            Assert.True(manager.TryProjectExisting(supported, report), report.ToSummary("project"));
            Assert.True(manager.TryMove(
                supported.Id,
                new PlacementTransform(8f, 2f, 3f, 0f, 0f, 0f, 1f, 1f, 1f),
                report), report.ToSummary("move"));

            LevelEditSessionExportResult exported = imported.Session.Export(path);

            Assert.True(exported.Succeeded, exported.StatusMessage);
            Assert.Equal(LevelEditSessionState.Partial, imported.Session.State);
            Assert.Contains(exported.Report.Entries, entry => entry.Code == "UNEDITABLE_ADDITION_PRESERVED");
            JObject originalJson = JObject.Parse(source);
            JObject exportedJson = JObject.Parse(File.ReadAllText(path));
            Assert.True(JToken.DeepEquals(originalJson["additions"][0], exportedJson["additions"][0]));
            Assert.True(JToken.DeepEquals(originalJson["additions"][1], exportedJson["additions"][1]));
            Assert.True(JToken.DeepEquals(originalJson["additions"][2], exportedJson["additions"][2]));

            FrameworkFileResult reimportedFile = LevelFrameworkAdapter.ImportFile(path, "D03Z02S06");
            LevelEditSessionImportResult reimported = LevelEditSession.Import(
                CreateRoom("D03Z02S06", "D03Z02S06_LOGIC"),
                reimportedFile,
                new[] { CreatorFixtures.BellIron });

            Assert.Equal(4, reimportedFile.Document.Additions.Count);
            Assert.Equal(8f, reimported.Session.Placements[0].Transform.PositionX);
            Assert.Contains(reimported.Report.Entries, entry => entry.Code == "CREATOR_UNSUPPORTED");
            Assert.Contains(reimported.Report.Entries, entry => entry.Code == "PROPERTY_UNSUPPORTED");
            Assert.Contains(reimported.Report.Entries, entry => entry.Code == "ADDITION_UNEDITABLE_PRESERVED");
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void Export_does_not_reemit_a_deleted_owned_placement()
    {
        string directory = MakeDirectory();
        string path = Path.Combine(directory, "D03Z02S06.json");
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(path, EmptyDocument());
            FrameworkFileResult file = LevelFrameworkAdapter.ImportFile(path, "D03Z02S06");
            LevelEditSessionImportResult imported = LevelEditSession.Import(
                CreateRoom("D03Z02S06", "D03Z02S06_LOGIC"),
                file,
                new[] { CreatorFixtures.BellIron });
            TestFactory factory = new TestFactory();
            RuntimePlacementManager manager = new RuntimePlacementManager(
                imported.Session,
                ContentCatalog.FromEntries(new[] { CreatorFixtures.BellIron }),
                factory);
            ApplyReport report = new ApplyReport();
            PlacementRecord placement;
            Assert.True(manager.TryPlace(CreatorFixtures.BellIronType, PlacementTransform.Default, null, report, out placement));
            Assert.True(manager.TryDelete(placement.Id, report));

            LevelEditSessionExportResult exported = imported.Session.Export(path);

            Assert.True(exported.Succeeded, exported.StatusMessage);
            Assert.DoesNotContain(placement.Id, File.ReadAllText(path));
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void Export_scope_failure_preserves_the_existing_file()
    {
        string directory = MakeDirectory();
        string sourcePath = Path.Combine(directory, "D03Z02S06.json");
        string wrongPath = Path.Combine(directory, "D04Z01S01.json");
        const string oldSource = "keep-this-file";
        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(sourcePath, EmptyDocument());
            File.WriteAllText(wrongPath, oldSource);
            FrameworkFileResult file = LevelFrameworkAdapter.ImportFile(sourcePath, "D03Z02S06");
            LevelEditSessionImportResult imported = LevelEditSession.Import(
                CreateRoom("D03Z02S06", "D03Z02S06_LOGIC"),
                file,
                new[] { CreatorFixtures.BellIron });

            LevelEditSessionExportResult exported = imported.Session.Export(wrongPath);

            Assert.False(exported.Succeeded);
            Assert.Equal(oldSource, File.ReadAllText(wrongPath));
            Assert.Contains(exported.Report.Entries, x => x.Code == "ROOM_SCOPE");
        }
        finally
        {
            DeleteDirectory(directory);
        }
    }

    [Fact]
    public void ReferencedCreatorTypesIncludeOnlyProjectedSupportedAdditions()
    {
        FrameworkObjectData supported = new(
            "logic",
            "TRAPS/BELL",
            CreatorFixtures.BellIronType,
            "supported",
            FrameworkVector.Zero,
            FrameworkVector.Zero,
            FrameworkVector.One,
            string.Empty,
            Array.Empty<string>());
        FrameworkObjectData duplicate = new(
            "logic",
            "TRAPS/BELL",
            CreatorFixtures.BellIronType,
            "duplicate",
            FrameworkVector.Zero,
            FrameworkVector.Zero,
            FrameworkVector.One,
            string.Empty,
            Array.Empty<string>());
        FrameworkObjectData preserved = new FrameworkObjectData(
            "logic",
            "TRAPS/UNKNOWN",
            "unknown-creator",
            "preserved",
            FrameworkVector.Zero,
            FrameworkVector.Zero,
            FrameworkVector.One,
            string.Empty,
            Array.Empty<string>())
            .WithPreservedOriginalAddition();
        FrameworkObjectData unsupported = new(
            "logic",
            "TRAPS/UNKNOWN",
            "unknown-creator",
            "unsupported",
            FrameworkVector.Zero,
            FrameworkVector.Zero,
            FrameworkVector.One,
            string.Empty,
            Array.Empty<string>());
        FrameworkObjectData noLoader = new(
            "logic",
            "TRAPS/UNKNOWN",
            CreatorFixtures.NoLoaderType,
            "no-loader",
            FrameworkVector.Zero,
            FrameworkVector.Zero,
            FrameworkVector.One,
            string.Empty,
            Array.Empty<string>());
        FrameworkFileResult file = new(
            "D03Z02S06.json",
            string.Empty,
            new FrameworkLevelEdit(
                new[] { supported, duplicate, preserved, unsupported, noLoader },
                Array.Empty<FrameworkObjectData>(),
                Array.Empty<FrameworkObjectData>()),
            Array.Empty<FrameworkDiagnostic>());

        string[] types = [.. LevelEditSession.GetReferencedCreatorTypes(
            file,
            new[] { CreatorFixtures.BellIron, CreatorFixtures.NoLoader })];

        Assert.Equal(new[] { CreatorFixtures.BellIronType }, types);
    }

    private sealed class TestFactory : IRuntimePlacementFactory
    {
        public IRuntimePlacementHandle Create(PlacementRecord placement)
        {
            return new TestHandle(placement.Id);
        }
    }

    private sealed class TestHandle : IRuntimePlacementHandle
    {
        internal TestHandle(string id)
        {
            PlacementId = id;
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
            error = null;
            IsAlive = false;
            return true;
        }
    }

    private static RoomIdentity CreateRoom(string levelKey, string scene)
    {
        RoomIdentity room;
        string error;
        Assert.True(RoomIdentity.TryCreate(levelKey, scene, out room, out error), error);
        return room;
    }

    private static string EmptyDocument()
    {
        return "{\"additions\":[],\"modifications\":[],\"deletions\":[]}";
    }

    private static string MakeDirectory()
    {
        return Path.Combine(Path.GetTempPath(), "editor-mode-session-" + Guid.NewGuid().ToString("N"));
    }

    private static void DeleteDirectory(string directory)
    {
        if (Directory.Exists(directory))
            Directory.Delete(directory, true);
    }
}