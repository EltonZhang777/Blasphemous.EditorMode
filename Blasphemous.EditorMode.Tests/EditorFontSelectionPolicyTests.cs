using Blasphemous.EditorMode.Components;
using System;
using System.Collections.Generic;
using Xunit;

namespace Blasphemous.EditorMode.Tests;

/// <summary>
/// The Chinese font order is framework Arial, then an operating-system dynamic font, then the game's
/// own font as a recorded last resort, and non-Chinese languages keep the pixel font. Each branch is
/// driven through a faked coverage probe, so no engine font is needed.
/// </summary>
public sealed class EditorFontSelectionPolicyTests
{
    private static readonly EditorFontCandidate PixelFont =
        new(EditorFontSourceKind.PixelFont, "Blasphemous");

    private static readonly EditorFontCandidate ArialFont =
        new(EditorFontSourceKind.FrameworkArialFont, "Arial");

    private static readonly EditorFontCandidate DynamicFont =
        new(EditorFontSourceKind.DynamicOperatingSystemFont, "Microsoft YaHei");

    private static readonly EditorFontCandidate GameChineseFont =
        new(EditorFontSourceKind.GameChineseFont, "MSJhengHei");

    /// <summary>Characters the game's own subset font is known to lack.</summary>
    private static readonly char[] CharactersOutsideTheGameSubset =
    [
        '撤', '销', '检', '查', '诊', '断', '详', '情', '重', '叠', '兼',
        '容', '剪', '贴', '板', '鼠', '标', '筛', '选', '注', '册',
    ];

    [Fact]
    public void ChineseSelectionPrefersTheFrameworkArialFont()
    {
        FakeCoverageProbe probe = new(ArialFont.FamilyName);

        EditorFontSelection selection = EditorFontSelectionPolicy.Select(
            "zh",
            ChineseCandidates(),
            probe);

        Assert.Same(ArialFont, selection.Candidate);
        Assert.False(selection.IsFallback);
        Assert.Empty(selection.Diagnostics);
        Assert.Equal(new[] { ArialFont.FamilyName }, probe.ProbedFamilies);
    }

    [Fact]
    public void ChineseSelectionUsesTheDynamicFontWhenArialLacksCoverage()
    {
        FakeCoverageProbe probe = new(DynamicFont.FamilyName);

        EditorFontSelection selection = EditorFontSelectionPolicy.Select(
            "zh",
            ChineseCandidates(),
            probe);

        Assert.Same(DynamicFont, selection.Candidate);
        Assert.False(selection.IsFallback);
        Assert.Equal(
            new[] { ArialFont.FamilyName, DynamicFont.FamilyName },
            probe.ProbedFamilies);
        Assert.Single(selection.Diagnostics);
        Assert.Contains(ArialFont.FamilyName, selection.Diagnostics[0]);
    }

    [Fact]
    public void ChineseSelectionReportsTheGameFontFallbackAsAnErrorWhenNothingCovers()
    {
        FakeCoverageProbe probe = new();

        EditorFontSelection selection = EditorFontSelectionPolicy.Select(
            "zh",
            ChineseCandidates(),
            probe);

        Assert.Same(GameChineseFont, selection.Candidate);
        Assert.True(selection.IsFallback);
        Assert.Contains(GameChineseFont.FamilyName, selection.Diagnostics[selection.Diagnostics.Count - 1]);
    }

    [Fact]
    public void NonChineseSelectionKeepsThePixelFontWithoutProbingCoverage()
    {
        FakeCoverageProbe probe = new();

        EditorFontSelection selection = EditorFontSelectionPolicy.Select(
            "en",
            [PixelFont, ArialFont, DynamicFont, GameChineseFont],
            probe);

        Assert.Same(PixelFont, selection.Candidate);
        Assert.False(selection.IsFallback);
        Assert.Empty(selection.Diagnostics);
        Assert.Empty(probe.ProbedFamilies);
    }

    [Fact]
    public void AProbeFailureIsReportedAndTheNextCandidateIsUsed()
    {
        FakeCoverageProbe probe = new(DynamicFont.FamilyName);
        probe.FailingFamilies.Add(ArialFont.FamilyName);

        EditorFontSelection selection = EditorFontSelectionPolicy.Select(
            "zh",
            ChineseCandidates(),
            probe);

        Assert.Same(DynamicFont, selection.Candidate);
        Assert.Contains(selection.Diagnostics, static message => message.Contains("probe failed"));
    }

    [Fact]
    public void ChineseSelectionWithoutAnyChineseCandidateResolvesToNothing()
    {
        FakeCoverageProbe probe = new();

        EditorFontSelection selection = EditorFontSelectionPolicy.Select(
            "zh",
            [PixelFont],
            probe);

        Assert.Null(selection);
    }

    [Theory]
    [InlineData("zh")]
    [InlineData("ZH")]
    [InlineData("zh-Hant")]
    public void ChineseIsRecognisedFromTheZhLanguageCode(string languageCode)
    {
        Assert.True(EditorFontSelectionPolicy.IsChineseLanguage(languageCode));
    }

    [Theory]
    [InlineData("en")]
    [InlineData("ja")]
    [InlineData(null)]
    [InlineData("")]
    public void OtherLanguagesAreNotChinese(string languageCode)
    {
        Assert.False(EditorFontSelectionPolicy.IsChineseLanguage(languageCode));
    }

    [Fact]
    public void TheCoverageSampleContainsCharactersTheGameSubsetLacks()
    {
        foreach (char character in CharactersOutsideTheGameSubset)
        {
            Assert.True(
                EditorFontSelectionPolicy.CoverageSample.IndexOf(character) >= 0,
                "The coverage sample does not contain '" + character
                + "', which the game's subset font cannot draw, so a subset font could be accepted "
                + "as covering the editor wording.");
        }
    }

    private static List<EditorFontCandidate> ChineseCandidates()
    {
        return [ArialFont, DynamicFont, GameChineseFont];
    }

    private sealed class FakeCoverageProbe : IFontCoverageProbe
    {
        private readonly HashSet<string> _coveredFamilies;

        internal FakeCoverageProbe(params string[] coveredFamilies)
        {
            _coveredFamilies = new HashSet<string>(coveredFamilies, StringComparer.Ordinal);
        }

        internal List<string> ProbedFamilies { get; } = [];

        internal HashSet<string> FailingFamilies { get; } =
            new(StringComparer.Ordinal);

        public bool Covers(string familyName, string characters)
        {
            ProbedFamilies.Add(familyName);
            if (FailingFamilies.Contains(familyName))
            {
                throw new InvalidOperationException(
                    "The coverage probe cannot read '" + familyName + "'.");
            }

            return _coveredFamilies.Contains(familyName);
        }
    }
}