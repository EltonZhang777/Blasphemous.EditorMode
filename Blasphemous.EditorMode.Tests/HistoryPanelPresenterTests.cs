using Blasphemous.EditorMode.Components;
using Blasphemous.EditorMode.Localization;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Blasphemous.EditorMode.Tests;

/// <summary>
/// Display rules for the History panel: stable step kinds, positional numbering, row labels,
/// truncation, and the independent cursor marker.
/// </summary>
public sealed class HistoryPanelPresenterTests
{
    private static readonly Dictionary<string, string> EnglishText = new(StringComparer.Ordinal)
    {
        [LocalizationKeys.HistoryStepRow] = "{0}. {1}",
        [LocalizationKeys.HistoryStepPlace] = "Placed object",
        [LocalizationKeys.HistoryStepPaste] = "Pasted object",
        [LocalizationKeys.HistoryStepCopy] = "Copied object",
        [LocalizationKeys.HistoryStepPick] = "Picked object",
        [LocalizationKeys.HistoryStepLock] = "Toggled lock",
        [LocalizationKeys.HistoryStepTransform] = "Changed transform",
        [LocalizationKeys.HistoryStepProperty] = "Changed property",
        [LocalizationKeys.HistoryStepProperties] = "Changed properties",
        [LocalizationKeys.HistoryStepDelete] = "Deleted object",
        [LocalizationKeys.HistoryStepModifyOriginal] = "Modified original object",
        [LocalizationKeys.HistoryStepEditOriginalProperties] = "Edited original properties",
        [LocalizationKeys.HistoryStepDeleteOriginal] = "Deleted original object",
        [LocalizationKeys.HistoryStepResolveConflict] = "Resolved original conflict",
        [LocalizationKeys.HistoryStepRemoveOriginalEdit] = "Removed original edit",
        [LocalizationKeys.HistoryStepOther] = "Unknown edit",
        [LocalizationKeys.HistoryMarkerEmpty] = "No edits yet.",
        [LocalizationKeys.HistoryMarkerBeforeFirst] = "Before the first edit.",
        [LocalizationKeys.HistoryMarkerCurrent] = "Current step: {0}",
    };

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
        DictionaryLocalization localization = new(EnglishText);

        foreach (string commandName in commandNames)
        {
            HistoryPanelRow row = new(1, commandName, HistoryPanelPresenter.Classify(commandName), false);
            string label = HistoryPanelPresenter.ComposeRowLabel(localization, row);

            string expectedStep = EnglishText[HistoryPanelPresenter.StepKey(row.Kind)];
            Assert.Equal("1. " + expectedStep, label);
            Assert.NotEqual("1. " + commandName, label);
        }
    }

    [Fact]
    public void Unknown_command_name_draws_the_generic_label_rather_than_echoing_it()
    {
        string[] commandNames = [null, string.Empty, "an-unknown-recorded-name"];
        DictionaryLocalization localization = new(EnglishText);

        foreach (string commandName in commandNames)
        {
            HistoryPanelRow row = new(1, commandName, HistoryPanelPresenter.Classify(commandName), false);
            string label = HistoryPanelPresenter.ComposeRowLabel(localization, row);

            Assert.Equal("1. Unknown edit", label);
            Assert.NotEqual("1. " + (commandName ?? string.Empty), label);
        }
    }

    [Fact]
    public void Row_label_draws_the_resolved_step_text_behind_the_positional_number()
    {
        HistoryPanelRow row = new(3, "place", HistoryStepKind.Place, isCurrent: false);

        string label = HistoryPanelPresenter.ComposeRowLabel(
            new DictionaryLocalization(EnglishText),
            row);

        Assert.Equal("3. Placed object", label);
    }

    [Fact]
    public void Truncation_leaves_a_label_that_already_fits_unchanged()
    {
        string result = HistoryPanelPresenter.Truncate("3. Placed object", _ => true);

        Assert.Equal("3. Placed object", result);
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
        const string translated = "12. 修改多项属性";
        Assert.Equal(10, translated.Length);

        string result = HistoryPanelPresenter.Truncate(translated, candidate => candidate.Length <= 8);

        Assert.True(result.Length <= 8, result);
        Assert.True(result.EndsWith("…", StringComparison.Ordinal), result);
        Assert.True(result.StartsWith("12.", StringComparison.Ordinal), result);
    }

    [Fact]
    public void A_row_that_cannot_fit_even_one_character_still_draws_an_ellipsis()
    {
        Assert.Equal("…", HistoryPanelPresenter.Truncate("12. Placed object", _ => false));
        Assert.Equal(string.Empty, HistoryPanelPresenter.Truncate(null, _ => true));
    }

    [Fact]
    public void An_empty_history_marker_states_there_are_no_edits()
    {
        HistoryMarker marker = HistoryPanelPresenter.Marker(0, 0);

        Assert.Equal(HistoryMarkerKind.Empty, marker.Kind);
        Assert.Equal(LocalizationKeys.HistoryMarkerEmpty, HistoryPanelPresenter.MarkerKey(marker.Kind));
        Assert.Equal(
            "No edits yet.",
            HistoryPanelPresenter.ComposeMarker(new DictionaryLocalization(EnglishText), 0, 0));
    }

    [Fact]
    public void A_cursor_before_the_first_step_has_its_own_marker()
    {
        HistoryMarker marker = HistoryPanelPresenter.Marker(4, 0);

        Assert.Equal(HistoryMarkerKind.BeforeFirst, marker.Kind);
        Assert.Equal(LocalizationKeys.HistoryMarkerBeforeFirst, HistoryPanelPresenter.MarkerKey(marker.Kind));
        Assert.Equal(
            "Before the first edit.",
            HistoryPanelPresenter.ComposeMarker(new DictionaryLocalization(EnglishText), 4, 0));
    }

    [Fact]
    public void A_mid_list_marker_states_the_current_step_ordinal()
    {
        HistoryMarker marker = HistoryPanelPresenter.Marker(4, 2);

        Assert.Equal(HistoryMarkerKind.Current, marker.Kind);
        Assert.Equal(2, marker.Ordinal);
        Assert.Equal(LocalizationKeys.HistoryMarkerCurrent, HistoryPanelPresenter.MarkerKey(marker.Kind));
        Assert.Equal(
            "Current step: 2",
            HistoryPanelPresenter.ComposeMarker(new DictionaryLocalization(EnglishText), 4, 2));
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

    private sealed class DictionaryLocalization : IEditorLocalization
    {
        private readonly IReadOnlyDictionary<string, string> _text;

        internal DictionaryLocalization(IReadOnlyDictionary<string, string> text)
        {
            _text = text;
        }

        public string Localize(string key)
        {
            return _text.TryGetValue(key, out string text)
                ? text
                : EditorLocalizationFallback.MissingText;
        }
    }
}