using Blasphemous.EditorMode.Diagnostics;
using Blasphemous.EditorMode.Editing;
using Blasphemous.EditorMode.Localization;
using System;
using Xunit;

namespace Blasphemous.EditorMode.Tests;

/// <summary>
/// Coverage of the plain composer that owns the Original Objects status paragraph, which the
/// widget only calls.
/// </summary>
/// <remarks>
/// The fakes here echo the key a lookup asked for instead of answering with shipped wording, so a
/// test observes the mapping and the shipped-localization file stays the only place that stores
/// English or Chinese text.
/// </remarks>
public sealed class OriginalObjectStatusComposerTests
{
    [Fact]
    public void AFullParagraphIsComposedFromTheTemplateAndTheMappedValues()
    {
        string paragraph = OriginalObjectStatusComposer.Compose(
            new SlotEchoLocalization(),
            Values());

        Assert.Equal(
            "<" + LocalizationKeys.StatusOriginalParagraph + ">"
            + "D01Z02S01|"
            + "<" + LocalizationKeys.StatusSessionStateClean + ">|"
            + "3|7|2|"
            + "D01Z02S01:Bell/Interactive Bell",
            paragraph);
    }

    [Fact]
    public void EveryKnownSessionStateMapsToItsOwnKey()
    {
        AssertSessionStateMapsTo(LevelEditSessionState.Clean, LocalizationKeys.StatusSessionStateClean);
        AssertSessionStateMapsTo(LevelEditSessionState.Partial, LocalizationKeys.StatusSessionStatePartial);
        AssertSessionStateMapsTo(LevelEditSessionState.Dirty, LocalizationKeys.StatusSessionStateDirty);
        AssertSessionStateMapsTo(LevelEditSessionState.Failed, LocalizationKeys.StatusSessionStateFailed);
    }

    [Fact]
    public void AMissingSessionMapsToTheNotReadyKey()
    {
        OriginalObjectStatusValues values = Values();
        values.SessionState = null;

        string paragraph = OriginalObjectStatusComposer.Compose(
            new SlotEchoLocalization(),
            values);

        Assert.Contains(Sentinel(LocalizationKeys.StatusSessionStateNotReady), paragraph);
    }

    [Fact]
    public void AnUnknownSessionStateMapsToTheNotReadyKeyInsteadOfAnEnumName()
    {
        OriginalObjectStatusValues values = Values();
        values.SessionState = (LevelEditSessionState)999;

        string paragraph = OriginalObjectStatusComposer.Compose(
            new SlotEchoLocalization(),
            values);

        Assert.Contains(Sentinel(LocalizationKeys.StatusSessionStateNotReady), paragraph);
        Assert.DoesNotContain("999", paragraph);
    }

    [Fact]
    public void AMissingRoomAndSelectionMapToTheNoneKey()
    {
        OriginalObjectStatusValues values = Values();
        values.Room = null;
        values.SelectedDisplayText = null;

        string paragraph = OriginalObjectStatusComposer.Compose(
            new SlotEchoLocalization(),
            values);

        Assert.Contains(
            Sentinel(LocalizationKeys.StatusNone) + "|"
            + Sentinel(LocalizationKeys.StatusSessionStateClean) + "|"
            + "3|7|2|"
            + Sentinel(LocalizationKeys.StatusNone),
            paragraph);
        Assert.DoesNotContain("<none>", paragraph);
    }

    [Fact]
    public void TheCountsAndSelectedDisplayTextAreDrawnAsData()
    {
        OriginalObjectStatusValues values = Values();
        values.CatalogCount = 12;
        values.VisibleCount = 4;
        values.CandidateCount = 6;
        values.SelectedDisplayText = "D01Z02S01:Bell/Overlap";

        string paragraph = OriginalObjectStatusComposer.Compose(
            new SlotEchoLocalization(),
            values);

        Assert.Contains("12|4|6|D01Z02S01:Bell/Overlap", paragraph);
    }

    [Fact]
    public void TheLastReportIsAppendedThroughItsOwnLocalizedTail()
    {
        OriginalObjectStatusValues values = Values();
        values.LastReportText = "[PROPERTY_INVALID] bad {property} value at placement-1";

        string paragraph = OriginalObjectStatusComposer.Compose(
            new SlotEchoLocalization(),
            values);

        Assert.EndsWith(
            "\n<" + LocalizationKeys.StatusOriginalLast + ">"
            + "[PROPERTY_INVALID] bad {property} value at placement-1",
            paragraph);
    }

    [Fact]
    public void AMissingLastReportDrawsNoTail()
    {
        string paragraph = OriginalObjectStatusComposer.Compose(
            new SlotEchoLocalization(),
            Values());

        Assert.DoesNotContain(LocalizationKeys.StatusOriginalLast, paragraph);
        Assert.DoesNotContain("\n", paragraph);
    }

    [Fact]
    public void AMissingLocalizationSeamDrawsTheFailureLiteralAndNeverThrows()
    {
        OriginalObjectStatusValues values = Values();
        values.LastReportText = "[PROPERTY_INVALID] bad property";

        string paragraph = OriginalObjectStatusComposer.Compose(null, values);

        Assert.Contains(EditorLocalizationFallback.MissingText, paragraph);
        Assert.DoesNotContain(LocalizationKeys.StatusOriginalParagraph, paragraph);
        Assert.DoesNotContain(LocalizationKeys.StatusSessionStateClean, paragraph);
    }

    [Fact]
    public void AThrowingLookupDrawsTheFailureLiteralAndNeverThrows()
    {
        string paragraph = OriginalObjectStatusComposer.Compose(
            new ThrowingLocalization(),
            Values());

        Assert.Equal(EditorLocalizationFallback.MissingText, paragraph);
    }

    [Fact]
    public void ATemplateWithMoreSlotsThanValuesDrawsTheFailureLiteral()
    {
        string paragraph = OriginalObjectStatusComposer.Compose(
            new BrokenTemplateLocalization(),
            Values());

        Assert.Equal(EditorLocalizationFallback.MissingText, paragraph);
    }

    private static string Sentinel(string key)
    {
        return "<" + key + ">";
    }

    private static void AssertSessionStateMapsTo(LevelEditSessionState state, string expectedKey)
    {
        OriginalObjectStatusValues values = Values();
        values.SessionState = state;

        string paragraph = OriginalObjectStatusComposer.Compose(
            new SlotEchoLocalization(),
            values);

        Assert.Contains(Sentinel(expectedKey), paragraph);
        Assert.DoesNotContain(state.ToString(), paragraph);
    }

    private static OriginalObjectStatusValues Values()
    {
        return new OriginalObjectStatusValues
        {
            Room = "D01Z02S01",
            SessionState = LevelEditSessionState.Clean,
            CatalogCount = 3,
            VisibleCount = 7,
            CandidateCount = 2,
            SelectedDisplayText = "D01Z02S01:Bell/Interactive Bell",
            LastReportText = null,
        };
    }

    /// <summary>
    /// Seam whose paragraph answer keeps one visible slot per value and whose last-report answer
    /// keeps the report text, while every other answer echoes the key that was requested.
    /// </summary>
    private sealed class SlotEchoLocalization : IEditorLocalization
    {
        private static readonly string Template =
            "<" + LocalizationKeys.StatusOriginalParagraph + ">{0}|{1}|{2}|{3}|{4}|{5}";

        public string Localize(string key)
        {
            if (string.Equals(key, LocalizationKeys.StatusOriginalParagraph, StringComparison.Ordinal))
                return Template;

            if (string.Equals(key, LocalizationKeys.StatusOriginalLast, StringComparison.Ordinal))
                return "<" + key + ">{0}";

            return "<" + key + ">";
        }
    }

    private sealed class ThrowingLocalization : IEditorLocalization
    {
        public string Localize(string key)
        {
            throw new InvalidOperationException("the seam failed");
        }
    }

    private sealed class BrokenTemplateLocalization : IEditorLocalization
    {
        public string Localize(string key)
        {
            return "{0}{1}{2}{3}{4}{5}{6}";
        }
    }
}