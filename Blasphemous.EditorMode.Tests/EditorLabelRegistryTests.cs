using Blasphemous.EditorMode.Components;
using Blasphemous.EditorMode.Localization;
using System;
using System.Collections.Generic;
using Xunit;

namespace Blasphemous.EditorMode.Tests;

/// <summary>
/// The label registry is the piece that keeps widget text a key instead of captured text, so these
/// tests prove resolution, replacement, ordering, and that an empty or unregistered target is left
/// alone.
/// </summary>
public sealed class EditorLabelRegistryTests
{
    [Fact]
    public void ResolvingWritesLocalizedTextToEveryRegisteredTarget()
    {
        EditorLabelRegistry registry = new();
        RecordingLabelTarget pageLabel = new();
        RecordingLabelTarget reportLabel = new();
        registry.Register(pageLabel, LocalizationKeys.UiPageAdditions);
        registry.Register(reportLabel, LocalizationKeys.ReportRecoveryTitle);

        registry.ResolveAll(new FakeEditorLocalization());

        Assert.Equal(FakeEditorLocalization.TextFor(LocalizationKeys.UiPageAdditions), pageLabel.Text);
        Assert.Equal(FakeEditorLocalization.TextFor(LocalizationKeys.ReportRecoveryTitle), reportLabel.Text);
    }

    [Fact]
    public void RegisteringTheSameTargetAgainReplacesItsKeyInsteadOfAddingASecondLabel()
    {
        EditorLabelRegistry registry = new();
        RecordingLabelTarget target = new();
        FakeEditorLocalization localization = new();
        registry.Register(target, LocalizationKeys.UiPageAdditions);
        registry.Register(target, LocalizationKeys.UiPageOriginal);

        registry.ResolveAll(localization);

        Assert.Equal(new[] { LocalizationKeys.UiPageOriginal }, localization.RequestedKeys);
        Assert.Single(target.WrittenTexts);
        Assert.Equal(FakeEditorLocalization.TextFor(LocalizationKeys.UiPageOriginal), target.Text);
    }

    [Fact]
    public void ReplacingAKeyKeepsTheRegistrationOrderStable()
    {
        EditorLabelRegistry registry = new();
        FakeEditorLocalization localization = new();
        RecordingLabelTarget first = new();
        RecordingLabelTarget second = new();
        RecordingLabelTarget third = new();
        registry.Register(first, LocalizationKeys.UiPageAdditions);
        registry.Register(second, LocalizationKeys.ReportRecoveryTitle);
        registry.Register(third, LocalizationKeys.ReportRecoveryEmpty);

        registry.Register(second, LocalizationKeys.HistoryUndo);
        registry.ResolveAll(localization);

        Assert.Equal(
            new[]
            {
                LocalizationKeys.UiPageAdditions,
                LocalizationKeys.HistoryUndo,
                LocalizationKeys.ReportRecoveryEmpty,
            },
            localization.RequestedKeys);
    }

    [Fact]
    public void AnEmptyRegistryResolvesNothing()
    {
        EditorLabelRegistry registry = new();
        FakeEditorLocalization localization = new();

        registry.ResolveAll(localization);

        Assert.Empty(localization.RequestedKeys);
    }

    [Fact]
    public void AnUnregisteredTargetKeepsTheTextItAlreadyShows()
    {
        EditorLabelRegistry registry = new();
        FakeEditorLocalization localization = new();
        RecordingLabelTarget target = new();
        registry.Register(target, LocalizationKeys.ReportRecoveryEmpty);
        registry.ResolveAll(localization);

        registry.Unregister(target);
        target.SetLabelText("report text the editor composed itself");
        registry.ResolveAll(localization);

        Assert.Equal("report text the editor composed itself", target.Text);
        Assert.Equal(2, target.WrittenTexts.Count);
    }

    [Fact]
    public void RegisteringNothingIsIgnored()
    {
        EditorLabelRegistry registry = new();
        FakeEditorLocalization localization = new();

        registry.Register(null, LocalizationKeys.UiPageAdditions);
        registry.Register(new RecordingLabelTarget(), null);
        registry.Register(new RecordingLabelTarget(), string.Empty);
        registry.ResolveAll(localization);

        Assert.Empty(localization.RequestedKeys);
    }

    private sealed class RecordingLabelTarget : ITextLabelTarget
    {
        internal List<string> WrittenTexts { get; } = [];

        internal string Text
        {
            get { return WrittenTexts.Count == 0 ? null : WrittenTexts[WrittenTexts.Count - 1]; }
        }

        public void SetLabelText(string text)
        {
            WrittenTexts.Add(text);
        }
    }

    /// <summary>
    /// Fake seam that derives its answer from the key mechanically. It deliberately holds no
    /// key-to-English table, so a test can never pass because the fake agrees with a copy of the
    /// shipped wording.
    /// </summary>
    private sealed class FakeEditorLocalization : IEditorLocalization
    {
        private readonly Func<string, string> _resolve;

        internal FakeEditorLocalization()
            : this(static key => TextFor(key))
        {
        }

        internal FakeEditorLocalization(Func<string, string> resolve)
        {
            _resolve = resolve;
        }

        internal List<string> RequestedKeys { get; } = [];

        public string Localize(string key)
        {
            RequestedKeys.Add(key);
            return _resolve(key);
        }

        internal static string TextFor(string key)
        {
            return "text:" + key;
        }
    }
}