using Blasphemous.EditorMode.Components;
using Blasphemous.EditorMode.Diagnostics;
using Blasphemous.EditorMode.Localization;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Blasphemous.EditorMode.Tests;

/// <summary>
/// Display rules for the History panel: stable step kinds, positional numbering, row labels,
/// truncation, and the independent cursor marker.
/// </summary>
/// <remarks>
/// Label text comes from the shipped localization file through <see cref="LocalizationFileParser"/>,
/// never from a test-side key-to-English table. A renamed, missing, duplicated, or placeholder-drifted
/// history key therefore fails this suite. Where the wording itself is the subject, a test asserts
/// the localization key the presenter requested instead of a fixed sentence.
/// </remarks>
public sealed class HistoryPanelPresenterTests
{
    private const string EnglishLanguage = "en";
    private const string ChineseLanguage = "zh";

    private static readonly Regex PlaceholderPattern = new Regex(
        "\\{[0-9]+\\}",
        RegexOptions.CultureInvariant);

    [Theory]
    [InlineData("place", "Place")]
    [InlineData("paste", "Paste")]
    [InlineData("copy", "Copy")]
    [InlineData("pick", "Pick")]
    [InlineData("lock", "Lock")]
    [InlineData("transform", "Transform")]
    [InlineData("property", "Property")]
    [InlineData("properties", "Properties")]
    [InlineData("delete", "Delete")]
    public void Additions_command_names_map_to_stable_step_kinds(
        string commandName,
        string expectedKind)
    {
        Assert.Equal(
            (HistoryStepKind)Enum.Parse(typeof(HistoryStepKind), expectedKind),
            HistoryPanelPresenter.Classify(commandName));
    }

    [Theory]
    [InlineData("Modify Original Object", "ModifyOriginalObject")]
    [InlineData("Edit Original Object Properties", "EditOriginalObjectProperties")]
    [InlineData("Delete Original Object", "DeleteOriginalObject")]
    [InlineData("Resolve Original Object Conflict", "ResolveOriginalObjectConflict")]
    [InlineData("Remove Original Object Edit", "RemoveOriginalObjectEdit")]
    public void Original_object_command_names_map_to_stable_step_kinds(
        string commandName,
        string expectedKind)
    {
        Assert.Equal(
            (HistoryStepKind)Enum.Parse(typeof(HistoryStepKind), expectedKind),
            HistoryPanelPresenter.Classify(commandName));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("an-unknown-recorded-name")]
    [InlineData("PLACE")]
    public void Unknown_command_names_fall_back_to_the_generic_kind(string commandName)
    {
        Assert.Equal(HistoryStepKind.Other, HistoryPanelPresenter.Classify(commandName));
        Assert.Equal(LocalizationKeys.HistoryStepOther, HistoryPanelPresenter.StepKey(HistoryStepKind.Other));
    }

    [Fact]
    public void Every_step_kind_maps_to_its_own_localization_key()
    {
        Dictionary<HistoryStepKind, string> expected = new()
        {
            [HistoryStepKind.Place] = LocalizationKeys.HistoryStepPlace,
            [HistoryStepKind.Paste] = LocalizationKeys.HistoryStepPaste,
            [HistoryStepKind.Copy] = LocalizationKeys.HistoryStepCopy,
            [HistoryStepKind.Pick] = LocalizationKeys.HistoryStepPick,
            [HistoryStepKind.Lock] = LocalizationKeys.HistoryStepLock,
            [HistoryStepKind.Transform] = LocalizationKeys.HistoryStepTransform,
            [HistoryStepKind.Property] = LocalizationKeys.HistoryStepProperty,
            [HistoryStepKind.Properties] = LocalizationKeys.HistoryStepProperties,
            [HistoryStepKind.Delete] = LocalizationKeys.HistoryStepDelete,
            [HistoryStepKind.ModifyOriginalObject] = LocalizationKeys.HistoryStepModifyOriginal,
            [HistoryStepKind.EditOriginalObjectProperties] = LocalizationKeys.HistoryStepEditOriginalProperties,
            [HistoryStepKind.DeleteOriginalObject] = LocalizationKeys.HistoryStepDeleteOriginal,
            [HistoryStepKind.ResolveOriginalObjectConflict] = LocalizationKeys.HistoryStepResolveConflict,
            [HistoryStepKind.RemoveOriginalObjectEdit] = LocalizationKeys.HistoryStepRemoveOriginalEdit,
            [HistoryStepKind.Other] = LocalizationKeys.HistoryStepOther,
        };

        foreach (KeyValuePair<HistoryStepKind, string> pair in expected)
        {
            Assert.Equal(pair.Value, HistoryPanelPresenter.StepKey(pair.Key));
        }

        Assert.Equal(
            Enum.GetValues(typeof(HistoryStepKind)).Length,
            expected.Keys.Distinct().Count());
    }

    [Fact]
    public void Every_history_key_the_presenter_draws_is_shipped_in_every_language()
    {
        LocalizationDocument document = ShippedDocument();
        List<string> keys = Enum.GetValues(typeof(HistoryStepKind))
            .Cast<HistoryStepKind>()
            .Select(HistoryPanelPresenter.StepKey)
            .ToList();
        keys.Add(LocalizationKeys.HistoryStepRow);
        keys.Add(LocalizationKeys.HistoryMarkerEmpty);
        keys.Add(LocalizationKeys.HistoryMarkerBeforeFirst);
        keys.Add(LocalizationKeys.HistoryMarkerCurrent);

        foreach (string language in document.Languages)
        {
            IReadOnlyList<string> shipped = document.Keys(language);
            foreach (string key in keys)
            {
                Assert.True(
                    shipped.Contains(key, StringComparer.Ordinal),
                    "The '" + language + "' section is missing the history key '" + key + "'.");
            }
        }
    }

    [Fact]
    public void Every_known_command_name_draws_humanized_text_rather_than_its_identity()
    {
        string[] commandNames =
        [
            "place",
            "paste",
            "copy",
            "pick",
            "lock",
            "transform",
            "property",
            "properties",
            "delete",
            "Modify Original Object",
            "Edit Original Object Properties",
            "Delete Original Object",
            "Resolve Original Object Conflict",
            "Remove Original Object Edit",
        ];
        LocalizationDocument document = ShippedDocument();

        foreach (string commandName in commandNames)
        {
            HistoryPanelRow row = new(1, commandName, HistoryPanelPresenter.Classify(commandName), false);
            RecordingLocalization localization = new(new FileLocalization(document, EnglishLanguage));
            string label = HistoryPanelPresenter.ComposeRowLabel(localization, row);

            string stepKey = HistoryPanelPresenter.StepKey(row.Kind);
            Assert.Equal(
                StatusParagraphComposer.Format(
                    ShippedText(document, EnglishLanguage, LocalizationKeys.HistoryStepRow),
                    1,
                    ShippedText(document, EnglishLanguage, stepKey)),
                label);
            Assert.Equal(
                new[] { LocalizationKeys.HistoryStepRow, stepKey },
                localization.RequestedKeys);
            Assert.NotEqual("1. " + commandName, label);
        }
    }

    [Fact]
    public void Unknown_command_name_draws_the_generic_label_rather_than_echoing_it()
    {
        string[] commandNames = [null, string.Empty, "an-unknown-recorded-name"];
        LocalizationDocument document = ShippedDocument();

        foreach (string commandName in commandNames)
        {
            HistoryPanelRow row = new(1, commandName, HistoryPanelPresenter.Classify(commandName), false);
            RecordingLocalization localization = new(new FileLocalization(document, EnglishLanguage));
            string label = HistoryPanelPresenter.ComposeRowLabel(localization, row);

            Assert.Equal(
                StatusParagraphComposer.Format(
                    ShippedText(document, EnglishLanguage, LocalizationKeys.HistoryStepRow),
                    1,
                    ShippedText(document, EnglishLanguage, LocalizationKeys.HistoryStepOther)),
                label);
            Assert.Equal(
                new[] { LocalizationKeys.HistoryStepRow, LocalizationKeys.HistoryStepOther },
                localization.RequestedKeys);
            Assert.NotEqual("1. " + (commandName ?? string.Empty), label);
        }
    }

    [Theory]
    [InlineData(EnglishLanguage)]
    [InlineData(ChineseLanguage)]
    public void Row_label_draws_the_resolved_step_text_behind_the_positional_number(string language)
    {
        LocalizationDocument document = ShippedDocument();
        HistoryPanelRow row = new(3, "place", HistoryStepKind.Place, isCurrent: false);
        RecordingLocalization localization = new(new FileLocalization(document, language));

        string label = HistoryPanelPresenter.ComposeRowLabel(localization, row);

        Assert.Equal(
            StatusParagraphComposer.Format(
                ShippedText(document, language, LocalizationKeys.HistoryStepRow),
                3,
                ShippedText(document, language, LocalizationKeys.HistoryStepPlace)),
            label);
        Assert.Equal(
            new[] { LocalizationKeys.HistoryStepRow, LocalizationKeys.HistoryStepPlace },
            localization.RequestedKeys);
    }

    [Fact]
    public void Truncation_leaves_a_label_that_already_fits_unchanged()
    {
        LocalizationDocument document = ShippedDocument();
        HistoryPanelRow row = new(3, "place", HistoryStepKind.Place, isCurrent: false);
        string label = HistoryPanelPresenter.ComposeRowLabel(
            new FileLocalization(document, EnglishLanguage),
            row);

        string result = HistoryPanelPresenter.Truncate(label, _ => true);

        Assert.Equal(label, result);
    }

    [Fact]
    public void A_label_wider_than_the_row_is_shortened_with_an_ellipsis()
    {
        const string label = "12. Changed properties of the selected placement";

        string result = HistoryPanelPresenter.Truncate(label, candidate => candidate.Length <= 14);

        Assert.True(result.Length <= 14, result);
        Assert.True(result.EndsWith("…", StringComparison.Ordinal), result);
        Assert.True(result.StartsWith("12.", StringComparison.Ordinal), result);
        Assert.True(
            label.StartsWith(result.Substring(0, result.Length - 1), StringComparison.Ordinal),
            result);
    }

    [Fact]
    public void Truncation_operates_on_the_resolved_text_so_a_translated_label_uses_its_own_length()
    {
        LocalizationDocument document = ShippedDocument();
        HistoryPanelRow row = new(12, "properties", HistoryStepKind.Properties, isCurrent: false);
        string translated = HistoryPanelPresenter.ComposeRowLabel(
            new FileLocalization(document, ChineseLanguage),
            row);
        int width = translated.Length - 2;

        Assert.True(width > 2, "The shipped Chinese label must leave room for the positional prefix.");
        string result = HistoryPanelPresenter.Truncate(translated, candidate => candidate.Length <= width);

        Assert.True(result.Length <= width, result);
        Assert.True(result.EndsWith("…", StringComparison.Ordinal), result);
        Assert.True(result.StartsWith("12.", StringComparison.Ordinal), result);
    }

    [Fact]
    public void A_row_that_cannot_fit_even_one_character_still_draws_an_ellipsis()
    {
        Assert.Equal("…", HistoryPanelPresenter.Truncate("12. Placed object", _ => false));
        Assert.Equal(string.Empty, HistoryPanelPresenter.Truncate(null, _ => true));
    }

    [Theory]
    [InlineData(EnglishLanguage)]
    [InlineData(ChineseLanguage)]
    public void An_empty_history_marker_states_there_are_no_edits(string language)
    {
        LocalizationDocument document = ShippedDocument();
        HistoryMarker marker = HistoryPanelPresenter.Marker(0, 0);
        RecordingLocalization localization = new(new FileLocalization(document, language));

        string text = HistoryPanelPresenter.ComposeMarker(localization, 0, 0);

        Assert.Equal(HistoryMarkerKind.Empty, marker.Kind);
        Assert.Equal(LocalizationKeys.HistoryMarkerEmpty, HistoryPanelPresenter.MarkerKey(marker.Kind));
        Assert.Equal(
            ShippedText(document, language, LocalizationKeys.HistoryMarkerEmpty),
            text);
        Assert.Equal(new[] { LocalizationKeys.HistoryMarkerEmpty }, localization.RequestedKeys);
    }

    [Theory]
    [InlineData(EnglishLanguage)]
    [InlineData(ChineseLanguage)]
    public void A_cursor_before_the_first_step_has_its_own_marker(string language)
    {
        LocalizationDocument document = ShippedDocument();
        HistoryMarker marker = HistoryPanelPresenter.Marker(4, 0);
        RecordingLocalization localization = new(new FileLocalization(document, language));

        string text = HistoryPanelPresenter.ComposeMarker(localization, 4, 0);

        Assert.Equal(HistoryMarkerKind.BeforeFirst, marker.Kind);
        Assert.Equal(LocalizationKeys.HistoryMarkerBeforeFirst, HistoryPanelPresenter.MarkerKey(marker.Kind));
        Assert.Equal(
            ShippedText(document, language, LocalizationKeys.HistoryMarkerBeforeFirst),
            text);
        Assert.Equal(new[] { LocalizationKeys.HistoryMarkerBeforeFirst }, localization.RequestedKeys);
    }

    [Theory]
    [InlineData(EnglishLanguage)]
    [InlineData(ChineseLanguage)]
    public void A_mid_list_marker_states_the_current_step_ordinal(string language)
    {
        LocalizationDocument document = ShippedDocument();
        HistoryMarker marker = HistoryPanelPresenter.Marker(4, 2);
        RecordingLocalization localization = new(new FileLocalization(document, language));

        string text = HistoryPanelPresenter.ComposeMarker(localization, 4, 2);

        Assert.Equal(HistoryMarkerKind.Current, marker.Kind);
        Assert.Equal(2, marker.Ordinal);
        Assert.Equal(LocalizationKeys.HistoryMarkerCurrent, HistoryPanelPresenter.MarkerKey(marker.Kind));
        Assert.Equal(
            StatusParagraphComposer.Format(
                ShippedText(document, language, LocalizationKeys.HistoryMarkerCurrent),
                2),
            text);
        Assert.Equal(new[] { LocalizationKeys.HistoryMarkerCurrent }, localization.RequestedKeys);
    }

    [Fact]
    public void Shipped_history_templates_keep_their_placeholder_order_in_every_language()
    {
        LocalizationDocument document = ShippedDocument();

        foreach (string key in new[]
        {
            LocalizationKeys.HistoryStepRow,
            LocalizationKeys.HistoryMarkerCurrent,
        })
        {
            Assert.Equal(
                Placeholders(ShippedText(document, EnglishLanguage, key)),
                Placeholders(ShippedText(document, ChineseLanguage, key)));
        }

        Assert.Equal(
            new[] { "{0}", "{1}" },
            Placeholders(ShippedText(document, EnglishLanguage, LocalizationKeys.HistoryStepRow)));
        Assert.Equal(
            new[] { "{0}" },
            Placeholders(ShippedText(document, EnglishLanguage, LocalizationKeys.HistoryMarkerCurrent)));
        Assert.Empty(
            Placeholders(ShippedText(document, EnglishLanguage, LocalizationKeys.HistoryMarkerEmpty)));
        Assert.Empty(
            Placeholders(ShippedText(document, EnglishLanguage, LocalizationKeys.HistoryMarkerBeforeFirst)));
    }

    [Fact]
    public void Positions_are_positional_numbers_even_for_repeated_command_names()
    {
        IList<HistoryPanelRow> rows = HistoryPanelPresenter.BuildRows(
            new[] { "place", "place", "place" },
            2);

        Assert.Equal(new[] { 1, 2, 3 }, rows.Select(row => row.Position));
        Assert.Equal(1, rows[0].Position);
        Assert.NotEqual(rows[0].Position, rows[1].Position);
        Assert.All(rows, row => Assert.Equal(HistoryStepKind.Place, row.Kind));
        Assert.Equal(new[] { false, true, false }, rows.Select(row => row.IsCurrent));
    }

    [Fact]
    public void A_cursor_before_the_first_step_marks_no_row_current()
    {
        IList<HistoryPanelRow> rows = HistoryPanelPresenter.BuildRows(
            new[] { "place", "delete" },
            0);

        Assert.Equal(2, rows.Count);
        Assert.DoesNotContain(rows, row => row.IsCurrent);
    }

    [Fact]
    public void A_long_history_returns_every_row_and_marks_exactly_the_current_one()
    {
        string[] names = new string[40];
        for (int index = 0; index < names.Length; index++)
        {
            names[index] = index % 2 == 0 ? "Modify Original Object" : "place";
        }

        IList<HistoryPanelRow> rows = HistoryPanelPresenter.BuildRows(names, 25);

        Assert.Equal(40, rows.Count);
        Assert.Equal(Enumerable.Range(1, 40), rows.Select(row => row.Position));
        Assert.Single(rows, row => row.IsCurrent);
        Assert.True(rows[24].IsCurrent);
        Assert.Equal(25, rows[24].Position);
        Assert.Equal(HistoryStepKind.ModifyOriginalObject, rows[24].Kind);
    }

    [Fact]
    public void A_missing_history_builds_an_empty_row_model()
    {
        Assert.Empty(HistoryPanelPresenter.BuildRows(null, 0));
        Assert.Empty(HistoryPanelPresenter.BuildRows(Array.Empty<string>(), 0));
    }

    [Theory]
    [InlineData(1, 0, 0)]
    [InlineData(0, 5, 0)]
    [InlineData(1, 1, 1)]
    [InlineData(1, 5, 1)]
    [InlineData(5, 5, 5)]
    [InlineData(6, 5, 5)]
    [InlineData(int.MaxValue, 5, 5)]
    public void A_row_click_maps_its_one_based_position_to_the_same_cursor_index(
        int position,
        int stepCount,
        int expected)
    {
        Assert.Equal(expected, HistoryPanelPresenter.JumpIndex(position, stepCount));
    }

    [Fact]
    public void A_row_click_never_requests_an_index_past_the_recorded_step_count()
    {
        Assert.Equal(12, HistoryPanelPresenter.JumpIndex(40, 12));
        Assert.Equal(12, HistoryPanelPresenter.JumpIndex(12, 12));
        Assert.Equal(0, HistoryPanelPresenter.JumpIndex(40, 0));
        Assert.Equal(0, HistoryPanelPresenter.JumpIndex(40, -1));
    }

    private static string[] Placeholders(string text)
    {
        return PlaceholderPattern.Matches(text ?? string.Empty)
            .Cast<Match>()
            .Select(match => match.Value)
            .ToArray();
    }

    private static LocalizationDocument ShippedDocument()
    {
        string path = ShippedLocalizationPath();
        Assert.True(
            File.Exists(path),
            "The shipped localization file is missing at '" + path + "'.");

        return LocalizationFileParser.Parse(File.ReadAllLines(path));
    }

    private static string ShippedText(LocalizationDocument document, string language, string key)
    {
        Assert.Contains(key, document.Keys(language));
        return document.Text(language, key);
    }

    private static string ShippedLocalizationPath()
    {
        return Path.Combine(RepositoryRoot(), "resources", "localization", "Editor Mode.txt");
    }

    private static string RepositoryRoot()
    {
        DirectoryInfo directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Blasphemous.EditorMode.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException(
            "Could not find the repository root containing 'Blasphemous.EditorMode.sln' by walking "
            + "up from '" + AppContext.BaseDirectory + "'.");
    }

    /// <summary>Seam that answers from the parsed shipped file and nothing else.</summary>
    private sealed class FileLocalization : IEditorLocalization
    {
        private readonly LocalizationDocument _document;
        private readonly string _language;

        internal FileLocalization(LocalizationDocument document, string language)
        {
            _document = document;
            _language = language;
        }

        public string Localize(string key)
        {
            return _document.Keys(_language).Contains(key, StringComparer.Ordinal)
                ? _document.Text(_language, key)
                : EditorLocalizationFallback.MissingText;
        }
    }

    /// <summary>Seam that forwards answers while recording the key each label requested.</summary>
    private sealed class RecordingLocalization : IEditorLocalization
    {
        private readonly IEditorLocalization _inner;

        internal RecordingLocalization(IEditorLocalization inner)
        {
            _inner = inner;
        }

        internal List<string> RequestedKeys { get; } = new();

        public string Localize(string key)
        {
            RequestedKeys.Add(key);
            return _inner.Localize(key);
        }
    }
}