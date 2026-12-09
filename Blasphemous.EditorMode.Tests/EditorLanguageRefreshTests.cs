using Blasphemous.EditorMode.Components;
using Blasphemous.EditorMode.Diagnostics;
using Blasphemous.EditorMode.Editing;
using Blasphemous.EditorMode.Localization;
using System;
using Xunit;

namespace Blasphemous.EditorMode.Tests;

/// <summary>
/// Coverage of the decision that turns an observed game language into the widget's one composition
/// refresh, and of the status paragraph that refresh redraws.
/// </summary>
/// <remarks>
/// The fake seam answers with the language code and the key a lookup asked for instead of shipped
/// wording, so these tests observe identities rather than translations and the localization file
/// stays the only place that stores English or Chinese text. The pass model mirrors the widget's
/// <c>LateUpdate</c> order without referencing Unity: decide, compose, then record what was drawn.
/// </remarks>
public sealed class EditorLanguageRefreshTests
{
    [Fact]
    public void AnObservedLanguageDifferentFromTheAppliedLanguageRequiresARefresh()
    {
        EditorLanguageRefreshState state = new();

        Assert.True(state.RequiresRefresh("en"));

        state.MarkApplied("en");
        Assert.True(state.RequiresRefresh("zh"));
    }

    [Fact]
    public void TheSameLanguageDoesNotRequireARefresh()
    {
        EditorLanguageRefreshState state = new();
        state.MarkApplied("zh");

        Assert.False(state.RequiresRefresh("zh"));
    }

    [Fact]
    public void TheLanguageComparisonIsOrdinal()
    {
        EditorLanguageRefreshState state = new();
        state.MarkApplied("zh");

        Assert.True(state.RequiresRefresh("ZH"));
        Assert.False(state.RequiresRefresh("zh"));
    }

    [Fact]
    public void TheSecondObservationOfAnAppliedLanguageIsANoOp()
    {
        EditorLanguageRefreshState state = new();
        state.MarkApplied("en");
        state.MarkApplied("zh");

        Assert.False(state.RequiresRefresh("zh"));
        Assert.False(state.RequiresRefresh("zh"));
        Assert.Equal("zh", state.AppliedLanguageCode);
    }

    [Fact]
    public void AMissingLanguageIsStableOnlyWhileItStaysMissing()
    {
        EditorLanguageRefreshState state = new();

        Assert.False(state.RequiresRefresh(null));
        Assert.True(state.RequiresRefresh("en"));
    }

    [Fact]
    public void OneRefreshPerLanguageChangeRedrawsTheParagraphOnce()
    {
        ReloadingLocalization localization = new("en");
        EditorLanguageRefreshState state = new();
        StatusParagraphValues values = Values();
        int passes = 0;
        string rendered = null;

        void Observe(string languageCode)
        {
            if (!state.RequiresRefresh(languageCode))
            {
                return;
            }

            passes++;
            rendered = StatusParagraphComposer.Compose(localization, values);
            state.MarkApplied(languageCode);
        }

        Observe("en");
        Observe("en");
        Assert.Equal(1, passes);

        localization.Language = "zh";
        Observe("zh");
        Observe("zh");

        Assert.Equal(2, passes);
        Assert.Contains("<zh:" + LocalizationKeys.StatusParagraph + ">", rendered);
        Assert.Contains("<zh:" + LocalizationKeys.StatusSessionStateClean + ">", rendered);
        Assert.DoesNotContain("<en:", rendered);
    }

    [Fact]
    public void AComposedParagraphChangesWithTheLanguageAndIsStableOnRepeat()
    {
        ReloadingLocalization localization = new("en");
        StatusParagraphValues values = Values();

        string english = StatusParagraphComposer.Compose(localization, values);

        localization.Language = "zh";
        string chinese = StatusParagraphComposer.Compose(localization, values);
        string repeated = StatusParagraphComposer.Compose(localization, values);

        Assert.NotEqual(english, chinese);
        Assert.Equal(chinese, repeated);
        Assert.Contains("<en:" + LocalizationKeys.StatusParagraph + ">", english);
        Assert.Contains("<zh:" + LocalizationKeys.StatusParagraph + ">", chinese);
        Assert.Contains("<zh:" + LocalizationKeys.StatusDependencyBlocked + ">", chinese);
        Assert.DoesNotContain("<en:", chinese);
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
            PreviewStatus = null,
            ClipboardStatus = null,
            LastReportText = null,
        };
    }

    /// <summary>
    /// Seam whose answer carries the language it is currently rendering for, so a test can observe
    /// that a composed surface was resolved again after the language changed without storing any
    /// shipped wording here.
    /// </summary>
    private sealed class ReloadingLocalization : IEditorLocalization
    {
        internal ReloadingLocalization(string language)
        {
            Language = language;
        }

        internal string Language { get; set; }

        public string Localize(string key)
        {
            if (string.Equals(key, LocalizationKeys.StatusParagraph, StringComparison.Ordinal))
            {
                return "<" + Language + ":" + key + ">{0}|{1}|{2}|{3}|{4}|{5}|{6}|{7}";
            }

            return "<" + Language + ":" + key + ">";
        }
    }
}