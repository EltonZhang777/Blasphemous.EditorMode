using Blasphemous.EditorMode.Framework;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.IO;
using System.IO.IsolatedStorage;
using System.Runtime.InteropServices;
using Xunit;

namespace Blasphemous.EditorMode.Tests;

public sealed class LevelFrameworkAdapterTests
{
    [Fact]
    public void ParseAndSerializeRoundTripAllFrameworkArrays()
    {
        const string json = "{\"additions\":[{\"type\":\"bell-iron\",\"id\":\"bell-1\",\"position\":{\"x\":1,\"y\":2},\"rotation\":{\"z\":3},\"scale\":{\"x\":1,\"y\":1,\"z\":1},\"condition\":\"flag:opened\",\"properties\":[\"safe\"]}],\"modifications\":[{\"scene\":\"logic\",\"path\":\"TRAPS/Bell\",\"type\":\"bell-iron\",\"id\":\"bell-2\"}],\"deletions\":[{\"scene\":\"decoration\",\"path\":\"Props/Old\"}]}";

        FrameworkCodecResult parsed = LevelFrameworkAdapter.Parse(json);
        Assert.True(parsed.IsValid, Messages(parsed));
        Assert.Single(parsed.Document.Additions);
        Assert.Single(parsed.Document.Modifications);
        Assert.Single(parsed.Document.Deletions);
        Assert.Equal(2f, parsed.Document.Additions[0].Position.Y);
        Assert.Equal(0f, parsed.Document.Additions[0].Position.Z);
        Assert.Equal("flag:opened", parsed.Document.Additions[0].Condition);
        Assert.Equal("safe", parsed.Document.Additions[0].Properties[0]);

        FrameworkCodecResult serialized = LevelFrameworkAdapter.Serialize(parsed.Document);
        Assert.True(serialized.IsValid, Messages(serialized));
        FrameworkCodecResult reparsed = LevelFrameworkAdapter.Parse(serialized.CanonicalJson);
        Assert.True(reparsed.IsValid, Messages(reparsed));
        Assert.Equal("bell-1", reparsed.Document.Additions[0].Id);
        Assert.Equal("TRAPS/Bell", reparsed.Document.Modifications[0].Path);
        Assert.Equal("Props/Old", reparsed.Document.Deletions[0].Path);
    }

    [Fact]
    public void Property_strings_are_trimmed_and_blank_items_are_removed_in_order()
    {
        const string json = "{\"additions\":[{\"type\":\"bell-iron\",\"id\":\"bell-1\",\"properties\":[\"  first=1  \",\"\\t\",\"\",\" second = value \",\"first=1\",\"  keep inner  spaces  \"]},{\"type\":\"bell-iron\",\"id\":\"bell-blank\",\"properties\":[\"\",\"   \",\"\\t\"]}],\"modifications\":[{\"scene\":\"logic\",\"path\":\"TRAPS/Bell\",\"type\":\"bell-iron\",\"id\":\"bell-2\",\"properties\":[\"  modified=1  \",\"   \"]}],\"deletions\":[]}";

        FrameworkCodecResult parsed = LevelFrameworkAdapter.Parse(json);

        Assert.True(parsed.IsValid, Messages(parsed));
        Assert.Equal(
            new[] { "first=1", "second = value", "first=1", "keep inner  spaces" },
            parsed.Document.Additions[0].Properties);
        Assert.Empty(parsed.Document.Additions[1].Properties);
        Assert.Equal(new[] { "modified=1" }, parsed.Document.Modifications[0].Properties);

        FrameworkCodecResult serialized = LevelFrameworkAdapter.Serialize(parsed.Document);
        Assert.True(serialized.IsValid, Messages(serialized));
        JObject root = JObject.Parse(serialized.CanonicalJson);
        Assert.Equal(
            new[] { "first=1", "second = value", "first=1", "keep inner  spaces" },
            root["additions"][0]["properties"].Values<string>());
        Assert.Empty(root["additions"][1]["properties"]);
        Assert.Equal(
            new[] { "modified=1" },
            root["modifications"][0]["properties"].Values<string>());
    }

    [Fact]
    public void Preserved_additions_normalize_valid_property_arrays_but_keep_invalid_arrays()
    {
        const string preservedJson = "{\"additions\":[{\"type\":\"bell-iron\",\"id\":\"condition\",\"condition\":\"future:value\",\"properties\":[\"  keep=1  \",\"  \",\"keep=1\"]}],\"modifications\":[],\"deletions\":[]}";

        FrameworkCodecResult preserved = LevelFrameworkAdapter.Parse(preservedJson);

        Assert.True(preserved.Document.Additions[0].PreserveOriginalAddition);
        Assert.Equal(
            new[] { "keep=1", "keep=1" },
            preserved.Document.Additions[0].OriginalAddition["properties"].Values<string>());
        FrameworkCodecResult preservedExport = LevelFrameworkAdapter.Serialize(preserved.Document);
        JObject preservedRoot = JObject.Parse(preservedExport.CanonicalJson);
        Assert.Equal(
            new[] { "keep=1", "keep=1" },
            preservedRoot["additions"][0]["properties"].Values<string>());

        const string invalidJson = "{\"additions\":[{\"type\":\"bell-iron\",\"id\":\"invalid\",\"condition\":\"future:value\",\"properties\":[\"  keep=1  \",1]}],\"modifications\":[],\"deletions\":[]}";
        FrameworkCodecResult invalid = LevelFrameworkAdapter.Parse(invalidJson);

        Assert.False(invalid.IsValid);
        Assert.True(invalid.Document.Additions[0].PreserveOriginalAddition);
        Assert.Equal(JTokenType.Integer, invalid.Document.Additions[0].OriginalAddition["properties"][1].Type);
        Assert.Contains(
            invalid.Diagnostics,
            diagnostic => diagnostic.Location == "additions[0].properties[1]"
                && diagnostic.Message.Contains("must be a string"));
        Assert.True(
            JToken.DeepEquals(
                new JArray("  keep=1  ", 1),
                invalid.Document.Additions[0].OriginalAddition["properties"]));
        FrameworkCodecResult invalidExport = LevelFrameworkAdapter.Serialize(invalid.Document);
        Assert.False(invalidExport.IsValid);
    }

    [Fact]
    public void InvalidAdditionsAreRetainedIndividuallyAndReported()
    {
        const string json = "{\"additions\":[{\"type\":\"bell-iron\",\"id\":\"same\"},{\"type\":\"bell-iron\",\"id\":\"same\"},{\"type\":\"bell-iron\",\"id\":\"bad-condition\",\"condition\":\"unknown:value\"},{\"type\":\"bell-iron\",\"id\":\"bad-transform\",\"position\":{\"x\":\"not-number\"}},{\"type\":\"bell-iron\",\"id\":\"valid\"}],\"modifications\":[],\"deletions\":[]}";

        FrameworkCodecResult result = LevelFrameworkAdapter.Parse(json);

        Assert.False(result.IsValid);
        Assert.Equal(5, result.Document.Additions.Count);
        Assert.True(result.Document.Additions[1].PreserveOriginalAddition);
        Assert.True(result.Document.Additions[2].PreserveOriginalAddition);
        Assert.True(result.Document.Additions[3].PreserveOriginalAddition);
        Assert.Contains(result.Diagnostics, x => x.Message.Contains("Duplicate object id"));
        Assert.Contains(result.Diagnostics, x => x.Message.Contains("Unsupported condition kind"));
        Assert.Contains(result.Diagnostics, x => x.Message.Contains("must be numeric"));
        Assert.False(LevelFrameworkAdapter.Serialize(result.Document).IsValid);
    }

    [Fact]
    public void UnparseableAdditionIdsStillParticipateInDuplicateDetection()
    {
        const string json = "{\"additions\":[{\"type\":\"bell-iron\",\"id\":\"same\",\"condition\":\"future:value\"},{\"type\":\"bell-iron\",\"id\":\"same\"}],\"modifications\":[],\"deletions\":[]}";

        FrameworkCodecResult parsed = LevelFrameworkAdapter.Parse(json);

        Assert.False(parsed.IsValid);
        Assert.Equal(2, parsed.Document.Additions.Count);
        Assert.True(parsed.Document.Additions[0].PreserveOriginalAddition);
        Assert.True(parsed.Document.Additions[1].PreserveOriginalAddition);
        Assert.Contains(parsed.Diagnostics, x => x.Message.Contains("Duplicate object id"));
    }

    [Fact]
    public void ExportRejectsDuplicateAdditionIdsWithoutReplacingSource()
    {
        string directory = Path.Combine(Path.GetTempPath(), "editor-mode-export-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(directory, "D03Z02S06.json");
        const string source = "{\"additions\":[{\"type\":\"bell-iron\",\"id\":\"same\"},{\"type\":\"bell-iron\",\"id\":\"same\"}],\"modifications\":[],\"deletions\":[]}";

        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(path, source);

            FrameworkCodecResult parsed = LevelFrameworkAdapter.Parse(source);
            FrameworkExportResult exported = LevelFrameworkAdapter.ExportFile(
                path,
                "D03Z02S06",
                parsed.Document);

            Assert.False(exported.Succeeded);
            Assert.Contains(exported.Diagnostics, x => x.Message.Contains("Duplicate object id"));
            Assert.Equal(source, File.ReadAllText(path));
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }
        }
    }

    [Fact]
    public void UnknownAdditionFieldsAreRetainedButUnknownTopLevelFieldsAreOmitted()
    {
        const string json = "{\"additions\":[{\"type\":\"bell-iron\",\"id\":\"bell-1\",\"editorOnly\":true}],\"modifications\":[],\"deletions\":[],\"metadata\":{\"dirty\":true}}";

        FrameworkCodecResult parsed = LevelFrameworkAdapter.Parse(json);
        Assert.True(parsed.IsValid, Messages(parsed));
        Assert.Equal(2, parsed.Diagnostics.Count);

        FrameworkCodecResult serialized = LevelFrameworkAdapter.Serialize(parsed.Document);
        Assert.True(serialized.IsValid, Messages(serialized));
        Assert.Contains("editorOnly", serialized.CanonicalJson);
        Assert.DoesNotContain("metadata", serialized.CanonicalJson);
    }

    [Fact]
    public void MissingArraysAndInvalidConditionsFailClosed()
    {
        FrameworkCodecResult missing = LevelFrameworkAdapter.Parse("{\"additions\":[]}");
        Assert.False(missing.IsValid);
        Assert.Contains(missing.Diagnostics, x => x.Message.Contains("Required top-level array"));

        FrameworkCodecResult condition = LevelFrameworkAdapter.Parse(
            "{\"additions\":[{\"type\":\"bell-iron\",\"id\":\"bell\",\"condition\":\"flag:\"}],\"modifications\":[],\"deletions\":[]}");
        Assert.False(condition.IsValid);
        Assert.True(condition.Document.Additions[0].PreserveOriginalAddition);
        Assert.Contains(condition.Diagnostics, x => x.Message.Contains("Condition value cannot be blank"));
        FrameworkCodecResult serialized = LevelFrameworkAdapter.Serialize(condition.Document);
        Assert.False(serialized.IsValid);
        Assert.Contains("flag:", serialized.CanonicalJson);
    }

    [Fact]
    public void ImportIsRoomScopedAndPreservesSourceText()
    {
        string directory = Path.Combine(Path.GetTempPath(), "editor-mode-codec-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(directory, "D03Z02S06.json");
        const string source = "{\"additions\":[],\"modifications\":[],\"deletions\":[]}";

        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(path, source);

            FrameworkFileResult imported = LevelFrameworkAdapter.ImportFile(path, "D03Z02S06");
            Assert.True(imported.IsValid, Messages(imported.Diagnostics));
            Assert.Equal(source, imported.OriginalText);
            Assert.Equal(source, File.ReadAllText(path));

            FrameworkFileResult rejected = LevelFrameworkAdapter.ImportFile(path, "D04Z01S01");
            Assert.False(rejected.IsValid);
            Assert.Contains(rejected.Diagnostics, x => x.Message.Contains("does not match Room Identity"));
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }
        }
    }

    [Fact]
    public void ImportMissingRoomFileReturnsEmptyDocument()
    {
        string path = Path.Combine(
            Path.GetTempPath(),
            "editor-mode-missing-" + Guid.NewGuid().ToString("N"),
            "D03Z02S06.json");

        FrameworkFileResult imported = LevelFrameworkAdapter.ImportFile(path, "D03Z02S06");

        Assert.True(imported.IsValid, Messages(imported.Diagnostics));
        Assert.Null(imported.OriginalText);
        Assert.Empty(imported.Document.Additions);
        Assert.Empty(imported.Document.Modifications);
        Assert.Empty(imported.Document.Deletions);
    }

    [Fact]
    public void MissingFileHresultCodesAreDistinguishedFromAccessDenied()
    {
        Assert.True(LevelFrameworkAdapter.IsMissingFileHResult(unchecked((int)0x80070002)));
        Assert.True(LevelFrameworkAdapter.IsMissingFileHResult(unchecked((int)0x80070003)));
        Assert.False(LevelFrameworkAdapter.IsMissingFileHResult(unchecked((int)0x80070005)));
    }

    [Fact]
    public void MonoIsolatedStorageMissingFileIsTreatedAsEmptyButAccessErrorIsNot()
    {
        const string path = @"C:\Modding\levels\Editor Mode\D01Z02S01.json";
        const int monoExceptionHresult = unchecked((int)0x80131500);
        IsolatedStorageException missing = new IsolatedStorageException("Could not find file \"" + path + "\".");
        IsolatedStorageException accessDenied = new IsolatedStorageException("Access to the path is denied.");

        Assert.True(LevelFrameworkAdapter.IsMissingFileException(missing, path, monoExceptionHresult));
        Assert.False(LevelFrameworkAdapter.IsMissingFileException(accessDenied, path, monoExceptionHresult));
    }

    [Fact]
    public void ExportValidatesBeforeReplaceAndKeepsPreviousVersionBackup()
    {
        string directory = Path.Combine(Path.GetTempPath(), "editor-mode-export-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(directory, "D03Z02S06.json");
        string backup = path + ".prev";
        const string oldSource = "{\"additions\":[],\"modifications\":[],\"deletions\":[],\"futureData\":{\"retained\":true}}";
        FrameworkLevelEdit document = new FrameworkLevelEdit(
            new[]
            {
                new FrameworkObjectData(
                    null,
                    null,
                    "bell-iron",
                    "bell-1",
                    new FrameworkVector(1f, 2f, 0f),
                    FrameworkVector.Zero,
                    FrameworkVector.One,
                    string.Empty,
                    new string[0])
            },
            new FrameworkObjectData[0],
            new FrameworkObjectData[0]);

        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(path, oldSource);

            FrameworkExportResult exported = LevelFrameworkAdapter.ExportFile(path, "D03Z02S06", document);
            Assert.True(exported.Succeeded, Messages(exported.Diagnostics));
            Assert.Equal(backup, exported.BackupPath);
            Assert.Equal(JToken.Parse(oldSource).ToString(Formatting.Indented), File.ReadAllText(backup));
            Assert.Contains("bell-1", File.ReadAllText(path));
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }
        }
    }

    [Fact]
    public void BackupFormatFailurePreservesExistingBackupAndOriginalLevel()
    {
        string directory = Path.Combine(Path.GetTempPath(), "editor-mode-export-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(directory, "D03Z02S06.json");
        string backup = path + ".prev";
        const string oldSource = "not-json";
        const string previousBackup = "{\"older\":true}";
        FrameworkLevelEdit document = new FrameworkLevelEdit(
            new FrameworkObjectData[0],
            new FrameworkObjectData[0],
            new FrameworkObjectData[0]);

        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(path, oldSource);
            File.WriteAllText(backup, previousBackup);

            FrameworkExportResult exported = LevelFrameworkAdapter.ExportFile(path, "D03Z02S06", document);

            Assert.True(exported.Succeeded, Messages(exported.Diagnostics));
            Assert.NotEqual(backup, exported.BackupPath);
            Assert.Equal(previousBackup, File.ReadAllText(backup));
            Assert.Equal(oldSource, File.ReadAllText(exported.BackupPath));
            Assert.True(LevelFrameworkAdapter.Parse(File.ReadAllText(path)).IsValid);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }
        }
    }

    [Fact]
    public void FailedMainReplacePreservesExistingLevelAndPreviousBackup()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return;
        }

        string directory = Path.Combine(Path.GetTempPath(), "editor-mode-export-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(directory, "D03Z02S06.json");
        string backup = path + ".prev";
        const string oldSource = "{\"additions\":[],\"modifications\":[],\"deletions\":[]}";
        const string previousBackup = "{\"older\":true}";
        FrameworkLevelEdit document = new FrameworkLevelEdit(
            new FrameworkObjectData[0],
            new FrameworkObjectData[0],
            new FrameworkObjectData[0]);

        try
        {
            Directory.CreateDirectory(directory);
            File.WriteAllText(path, oldSource);
            File.WriteAllText(backup, previousBackup);

            FrameworkExportResult exported;
            using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                exported = LevelFrameworkAdapter.ExportFile(path, "D03Z02S06", document);

            Assert.False(exported.Succeeded);
            Assert.Null(exported.BackupPath);
            Assert.Equal(oldSource, File.ReadAllText(path));
            Assert.Equal(previousBackup, File.ReadAllText(backup));
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }
        }
    }

    private static string Messages(FrameworkCodecResult result)
    {
        return Messages(result.Diagnostics);
    }

    private static string Messages(System.Collections.Generic.IEnumerable<FrameworkDiagnostic> diagnostics)
    {
        List<string> messages = new System.Collections.Generic.List<string>();
        foreach (FrameworkDiagnostic diagnostic in diagnostics)
            messages.Add(diagnostic.Message);
        return string.Join("; ", messages.ToArray());
    }
}
