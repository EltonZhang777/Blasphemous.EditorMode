using Blasphemous.EditorMode.Diagnostics;
using Blasphemous.EditorMode.Editing;
using Blasphemous.EditorMode.Localization;
using System;
using Xunit;

namespace Blasphemous.EditorMode.Tests;

/// <summary>
/// Coverage of the plain composer that owns the status paragraph, which the widget only calls.
/// </summary>
/// <remarks>
/// The fakes here echo the key a lookup asked for instead of answering with shipped wording, so a
/// test observes the mapping and the shipped-localization file stays the only place that stores
/// English or Chinese text.
/// </remarks>
public sealed class StatusParagraphComposerTests
{
    [Fact]
    public void AFullParagraphIsComposedFromTheTemplateAndTheMappedSentinels()
    {
        StatusParagraphValues values = Values();

        string paragraph = StatusParagraphComposer.Compose(new SlotEchoLocalization(), values);

        Assert.Equal(
            "<" + LocalizationKeys.StatusParagraph + ">"
            + "D01Z02S01|"
            + "<" + LocalizationKeys.StatusSessionStateClean + ">|"
            + "placement-1|"
            + "<" + LocalizationKeys.StatusLockedYes + ">|"
            + "<" + LocalizationKeys.StatusDependencyBlocked + ">|"
            + "<" + LocalizationKeys.StatusPreviewNone + ">|"
            + "<" + LocalizationKeys.StatusClipboardEmpty + ">|"
            + "<" + LocalizationKeys.StatusLastNone + ">",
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
        StatusParagraphValues values = Values();
        values.SessionState = null;

        string paragraph = StatusParagraphComposer.Compose(new SlotEchoLocalization(), values);

        Assert.Contains(Sentinel(LocalizationKeys.StatusSessionStateNotReady), paragraph);
    }

    [Fact]
    public void AMissingDependencyStatusMapsToTheUnknownKey()
    {
        StatusParagraphValues values = Values();
        values.DependenciesCompatible = null;

        string paragraph = StatusParagraphComposer.Compose(new SlotEchoLocalization(), values);

        Assert.Contains(Sentinel(LocalizationKeys.StatusDependencyUnknown), paragraph);
    }

    [Fact]
    public void CompatibleDependenciesMapToTheCompatibleKey()
    {
        StatusParagraphValues values = Values();
        values.DependenciesCompatible = true;

        string paragraph = StatusParagraphComposer.Compose(new SlotEchoLocalization(), values);

        Assert.Contains(Sentinel(LocalizationKeys.StatusDependencyCompatible), paragraph);
    }

    [Fact]
    public void AnUnlockedOrMissingSelectionMapsToItsOwnKey()
    {
        StatusParagraphValues values = Values();
        values.IsLocked = false;

        string unlocked = StatusParagraphComposer.Compose(new SlotEchoLocalization(), values);

        values.IsLocked = null;
        string nothingSelected = StatusParagraphComposer.Compose(new SlotEchoLocalization(), values);

        Assert.Contains(Sentinel(LocalizationKeys.StatusLockedNo), unlocked);
        Assert.Contains(Sentinel(LocalizationKeys.StatusLockedNone), nothingSelected);
    }

    [Fact]
    public void AMissingRoomAndSelectionMapToTheNoneKey()
    {
        StatusParagraphValues values = Values();
        values.Room = null;
        values.SelectedPlacementId = null;

        string paragraph = StatusParagraphComposer.Compose(new SlotEchoLocalization(), values);

        Assert.Contains(
            Sentinel(LocalizationKeys.StatusNone) + "|"
            + Sentinel(LocalizationKeys.StatusSessionStateClean) + "|"
            + Sentinel(LocalizationKeys.StatusNone),
            paragraph);
    }

    [Fact]
    public void ValuesThatAreNotKnownSentinelsPassThroughAsData()
    {
        StatusParagraphValues values = Values();
        values.Room = "D01Z02S01";
        values.SelectedPlacementId = "bell-iron-3";
        values.PreviewStatus = "bell-iron (follows cursor)";
        values.ClipboardStatus = "placement-7";

        string paragraph = StatusParagraphComposer.Compose(new SlotEchoLocalization(), values);

        Assert.Contains("D01Z02S01", paragraph);
        Assert.Contains("bell-iron-3", paragraph);
        Assert.Contains("bell-iron (follows cursor)", paragraph);
        Assert.Contains("placement-7", paragraph);
        Assert.DoesNotContain(LocalizationKeys.StatusPreviewNone, paragraph);
        Assert.DoesNotContain(LocalizationKeys.StatusClipboardEmpty, paragraph);
    }

    [Fact]
    public void TheLastReportTextIsDrawnAsDataAndNeverReformatted()
    {
        StatusParagraphValues values = Values();
        values.LastReportText = "[PROPERTY_INVALID] bad {property} value at placement-1";

        string paragraph = StatusParagraphComposer.Compose(new SlotEchoLocalization(), values);

        Assert.Contains("[PROPERTY_INVALID] bad {property} value at placement-1", paragraph);
        Assert.DoesNotContain(LocalizationKeys.StatusLastNone, paragraph);
    }

    [Fact]
    public void AMissingLocalizationSeamDrawsTheFailureLiteralAndNeverThrows()
    {
        StatusParagraphValues values = Values();
        values.LastReportText = "[PROPERTY_INVALID] bad property";

        string paragraph = StatusParagraphComposer.Compose(null, values);

        Assert.Contains(EditorLocalizationFallback.MissingText, paragraph);
        Assert.DoesNotContain(LocalizationKeys.StatusParagraph, paragraph);
        Assert.DoesNotContain(LocalizationKeys.StatusSessionStateClean, paragraph);
    }

    [Fact]
    public void AThrowingLookupDrawsTheFailureLiteralAndNeverThrows()
    {
        string paragraph = StatusParagraphComposer.Compose(
            new ThrowingLocalization(),
            Values());

        Assert.Equal(EditorLocalizationFallback.MissingText, paragraph);
    }

    [Fact]
    public void ATemplateWithMoreSlotsThanValuesDrawsTheFailureLiteral()
    {
        string paragraph = StatusParagraphComposer.Compose(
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
        StatusParagraphValues values = Values();
        values.SessionState = state;

        string paragraph = StatusParagraphComposer.Compose(new SlotEchoLocalization(), values);

        Assert.Contains(Sentinel(expectedKey), paragraph);
        Assert.DoesNotContain(state.ToString(), paragraph);
    }

    private static StatusParagraphValues Values()
    {
        return new StatusParagraphValues
        {
            Room = "D01Z02S01",
            SessionState = LevelEditSessionState.Clean,
            SelectedPlacementId = "placement-1",
            IsLocked = true,
            DependenciesCompatible = false,
            PreviewStatus = "none",
            ClipboardStatus = "empty",
            LastReportText = null,
        };
    }

    /// <summary>
    /// Seam whose paragraph answer keeps one visible slot per value, and whose other answers echo
    /// the key that was requested.
    /// </summary>
    private sealed class SlotEchoLocalization : IEditorLocalization
    {
        private static readonly string Template =
            "<" + LocalizationKeys.StatusParagraph + ">{0}|{1}|{2}|{3}|{4}|{5}|{6}|{7}";

        public string Localize(string key)
        {
            return string.Equals(key, LocalizationKeys.StatusParagraph, StringComparison.Ordinal)
                ? Template
                : "<" + key + ">";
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
            return "{0}{1}{2}{3}{4}{5}{6}{7}{8}";
        }
    }
}