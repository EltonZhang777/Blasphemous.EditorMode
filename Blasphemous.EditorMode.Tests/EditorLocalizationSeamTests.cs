using Blasphemous.EditorMode.Components;
using Blasphemous.EditorMode.Localization;
using System;
using System.Collections.Generic;
using System.IO;
using Xunit;

namespace Blasphemous.EditorMode.Tests;

/// <summary>
/// ADR-0009 makes the handler's own <c>LOC_ERROR</c> literal the drawn placeholder: a missing key
/// degrades through the handler chain, the handler logs the failure, and the seam never throws.
/// These tests drive every failure shape through the registry, which is the only writer of widget
/// label text, and prove the screen shows that literal rather than a raw key.
/// </summary>
public sealed class EditorLocalizationSeamTests
{
    private const string HandlerFailureLiteral = "LOC_ERROR";

    [Fact]
    public void ThePlaceholderIsTheHandlersOwnFailureLiteral()
    {
        Assert.Equal(HandlerFailureLiteral, EditorLocalizationFallback.MissingText);
    }

    [Fact]
    public void AHandlerFailureAnswerLeavesTheLabelShowingLocError()
    {
        RecordingLabelTarget target = new();
        EditorLabelRegistry registry = new();
        registry.Register(target, LocalizationKeys.UiPageAdditions);

        registry.ResolveAll(new FakeEditorLocalization(static key => HandlerFailureLiteral));

        Assert.Equal(HandlerFailureLiteral, target.Text);
        Assert.NotEqual(LocalizationKeys.UiPageAdditions, target.Text);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void AnEmptyAnswerFallsBackToThePlaceholder(string answer)
    {
        RecordingLabelTarget target = new();
        EditorLabelRegistry registry = new();
        registry.Register(target, LocalizationKeys.ReportRecoveryTitle);

        registry.ResolveAll(new FakeEditorLocalization(key => answer));

        Assert.Equal(HandlerFailureLiteral, target.Text);
        Assert.NotEqual(LocalizationKeys.ReportRecoveryTitle, target.Text);
    }

    [Fact]
    public void AnAnswerThatRepeatsTheKeyIsNeverDrawnAsText()
    {
        RecordingLabelTarget target = new();
        EditorLabelRegistry registry = new();
        registry.Register(target, LocalizationKeys.ReportRecoveryEmpty);

        registry.ResolveAll(new FakeEditorLocalization(static key => key));

        Assert.Equal(HandlerFailureLiteral, target.Text);
        Assert.DoesNotContain(LocalizationKeys.ReportRecoveryEmpty, target.Text);
    }

    [Fact]
    public void AThrowingLookupStillWritesThePlaceholderAndNeverThrows()
    {
        RecordingLabelTarget target = new();
        EditorLabelRegistry registry = new();
        registry.Register(target, LocalizationKeys.UiPageOriginal);

        registry.ResolveAll(new FakeEditorLocalization(
            static key => throw new InvalidOperationException("the seam failed")));

        Assert.Equal(HandlerFailureLiteral, target.Text);
        Assert.NotEqual(LocalizationKeys.UiPageOriginal, target.Text);
    }

    [Fact]
    public void AMissingSeamStillWritesThePlaceholderToEveryLabel()
    {
        RecordingLabelTarget first = new();
        RecordingLabelTarget second = new();
        EditorLabelRegistry registry = new();
        registry.Register(first, LocalizationKeys.UiPageAdditions);
        registry.Register(second, LocalizationKeys.ReportRecoveryEmpty);

        registry.ResolveAll(null);

        Assert.Equal(HandlerFailureLiteral, first.Text);
        Assert.Equal(HandlerFailureLiteral, second.Text);
    }

    [Fact]
    public void ModLocalizationWithoutAHandlerAnswersWithThePlaceholder()
    {
        IEditorLocalization localization = new ModLocalization(null);

        Assert.Equal(
            HandlerFailureLiteral,
            localization.Localize(LocalizationKeys.UiPageAdditions));
    }

    [Fact]
    public void ModLocalizationPassesTheHandlersFailureLiteralThroughUnchanged()
    {
        IEditorLocalization localization = new ModLocalization(
            static key => HandlerFailureLiteral);

        Assert.Equal(
            HandlerFailureLiteral,
            localization.Localize(LocalizationKeys.ReportRecoveryTitle));
    }

    [Fact]
    public void ModLocalizationReturnsTheHandlerTermForAKeyItKnows()
    {
        IEditorLocalization localization = new ModLocalization(static key => "text:" + key);

        Assert.Equal(
            "text:" + LocalizationKeys.UiPageOriginal,
            localization.Localize(LocalizationKeys.UiPageOriginal));
    }

    [Fact]
    public void ModLocalizationAnswersWithThePlaceholderWhenAKeyIsEmpty()
    {
        IEditorLocalization localization = new ModLocalization(static key => "text:" + key);

        Assert.Equal(HandlerFailureLiteral, localization.Localize(null));
        Assert.Equal(HandlerFailureLiteral, localization.Localize(string.Empty));
    }

    [Fact]
    public void TheRegisteredDefaultLanguageIsTheFirstShippedSection()
    {
        string path = ShippedLocalizationPath();
        Assert.True(File.Exists(path), "The shipped localization file is missing at '" + path + "'.");

        List<string> languages = [.. LocalizationFileParser
            .Parse(File.ReadAllLines(path))
            .Languages];

        Assert.NotEmpty(languages);
        Assert.Equal(ModLocalization.DefaultLanguage, languages[0]);
    }

    private static string ShippedLocalizationPath()
    {
        return Path.Combine(
            RepositoryRoot(),
            "resources",
            "localization",
            "Editor Mode.txt");
    }

    private static string RepositoryRoot()
    {
        DirectoryInfo directory = new(AppContext.BaseDirectory);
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

    private sealed class RecordingLabelTarget : ITextLabelTarget
    {
        internal string Text { get; private set; }

        public void SetLabelText(string text)
        {
            Text = text;
        }
    }

    private sealed class FakeEditorLocalization : IEditorLocalization
    {
        private readonly Func<string, string> _resolve;

        internal FakeEditorLocalization(Func<string, string> resolve)
        {
            _resolve = resolve;
        }

        public string Localize(string key)
        {
            return _resolve(key);
        }
    }
}