using Blasphemous.EditorMode.Diagnostics;
using Blasphemous.EditorMode.Editing;
using Blasphemous.EditorMode.Localization;
using System;
using System.Collections.Generic;
using Xunit;

namespace Blasphemous.EditorMode.Tests;

/// <summary>
/// Coverage of the drawn provenance name inside the Original Object exclusion warning.
/// </summary>
/// <remarks>
/// The shipped localization file is the only place these tests read wording from. A fake seam that
/// echoes the requested key observes the mapping, and the shipped-file seam observes the
/// translation, so no test keeps a key-to-English table of its own.
/// </remarks>
public sealed class OriginalObjectProvenanceTextTests
{
    private const string EnglishLanguage = "en";
    private const string ChineseLanguage = "zh";

    [Fact]
    public void EveryProvenanceMemberDrawsADistinctTranslatedName()
    {
        LocalizationDocument document = LocalizationFileFixture.ParseShipped();
        HashSet<string> keys = new(StringComparer.Ordinal);
        foreach (OriginalObjectProvenance provenance in ProvenanceMembers())
        {
            string key = OriginalObjectProvenanceText.KeyOf(provenance);
            Assert.False(
                string.IsNullOrEmpty(key),
                "The provenance '" + provenance + "' has no drawn-name key.");
            Assert.True(
                keys.Add(key),
                "The drawn-name key '" + key + "' is shared by more than one provenance.");
            Assert.Contains(key, document.Keys(EnglishLanguage));
            Assert.Contains(key, document.Keys(ChineseLanguage));

            string englishName = document.Text(EnglishLanguage, key);
            string chineseName = document.Text(ChineseLanguage, key);
            Assert.NotEqual(englishName, chineseName);

            string englishSentence = DrawWarning(EnglishLanguage, provenance);
            Assert.Contains(englishName, englishSentence);
            Assert.DoesNotContain(provenance.ToString(), englishSentence);
            Assert.DoesNotContain(EditorLocalizationFallback.MissingText, englishSentence);
            Assert.DoesNotContain("{0}", englishSentence);

            string chineseSentence = DrawWarning(ChineseLanguage, provenance);
            Assert.Contains(chineseName, chineseSentence);
            Assert.DoesNotContain(provenance.ToString(), chineseSentence);
            Assert.DoesNotContain(EditorLocalizationFallback.MissingText, chineseSentence);
        }

        Assert.Equal(ProvenanceMembers().Length, keys.Count);
    }

    [Fact]
    public void TheCatalogWarningDrawsTheTranslatedNameForEveryRejectedProvenance()
    {
        LocalizationDocument document = LocalizationFileFixture.ParseShipped();
        List<OriginalObjectSnapshotEntry> entries = [];
        foreach (OriginalObjectProvenance provenance in ProvenanceMembers())
        {
            if (provenance == OriginalObjectProvenance.Baseline)
            {
                continue;
            }

            entries.Add(new OriginalObjectSnapshotEntry(
                provenance.ToString(),
                "decoration",
                "DECORATION/" + provenance.ToString(),
                true,
                provenance,
                true));
        }

        ApplyReport report = new();
        OriginalObjectCatalog catalog = OriginalObjectCatalog.Build(
            new OriginalObjectBaseline("D03Z02S06", entries, new ApplyReport()),
            [],
            null,
            report);

        Assert.Empty(catalog.Entries);
        Assert.Equal(
            entries.Count,
            report.Entries.Count(entry => entry.Code == ReportCodes.OriginalObjectProvenanceRejected));
        foreach (OriginalObjectProvenance provenance in ProvenanceMembers())
        {
            if (provenance == OriginalObjectProvenance.Baseline)
            {
                continue;
            }

            ApplyReportEntry entry = Assert.Single(
                report.Entries,
                candidate => candidate.Code == ReportCodes.OriginalObjectProvenanceRejected
                    && candidate.Location.EndsWith("#" + provenance, StringComparison.Ordinal));
            ReportTextArgument slot = Assert.IsType<ReportTextArgument>(Assert.Single(entry.MessageArguments));
            Assert.Equal(OriginalObjectProvenanceText.KeyOf(provenance), slot.Key);

            // Identity is unchanged: the log sentence still names the enum member.
            Assert.Contains(provenance.ToString(), entry.Message);

            string chineseBody = ApplyReportUiTextComposer.MessageBody(
                LocalizationFileFixture.Seam(ChineseLanguage),
                entry);
            string chineseName = document.Text(ChineseLanguage, slot.Key);
            Assert.Contains(chineseName, chineseBody);
            Assert.DoesNotContain(provenance.ToString(), chineseBody);
            Assert.DoesNotContain(EditorLocalizationFallback.MissingText, chineseBody);
        }
    }

    [Fact]
    public void ALanguageChangeRedrawsTheDrawnNameWithoutRepublishing()
    {
        ApplyReport report = new();
        report.WarningKey(
            ReportCodes.OriginalObjectProvenanceRejected,
            "decoration:DECORATION/FRAMEWORK#framework",
            "Excluded LevelFramework object from the Original Object catalog.",
            LocalizationKeys.ReportMessageOriginalProvenanceExcluded,
            OriginalObjectProvenanceText.DrawnName(OriginalObjectProvenance.LevelFramework));

        LocalizationDocument document = LocalizationFileFixture.ParseShipped();
        SwitchingLocalization localization = new(document, EnglishLanguage);
        ApplyReportSurface surface = new(localization);
        surface.Publish("Room import", report);

        string english = surface.ActionableMessage;
        localization.Language = ChineseLanguage;
        string chinese = surface.ActionableMessage;

        string englishName = document.Text(
            EnglishLanguage,
            OriginalObjectProvenanceText.KeyOf(OriginalObjectProvenance.LevelFramework));
        string chineseName = document.Text(
            ChineseLanguage,
            OriginalObjectProvenanceText.KeyOf(OriginalObjectProvenance.LevelFramework));
        Assert.Contains(englishName, english);
        Assert.DoesNotContain(chineseName, english);
        Assert.Contains(chineseName, chinese);
        Assert.DoesNotContain(englishName, chinese);
        Assert.StartsWith("[" + ReportCodes.OriginalObjectProvenanceRejected + "] ", chinese);
    }

    [Fact]
    public void AProvenanceWithoutADrawnNameDrawsThePlaceholderAndNeverItsEnumSpelling()
    {
        OriginalObjectProvenance unnamed = (OriginalObjectProvenance)99;
        Assert.Null(OriginalObjectProvenanceText.KeyOf(unnamed));
        Assert.Null(OriginalObjectProvenanceText.DrawnName(unnamed).Key);

        ApplyReport report = new();
        report.WarningKey(
            ReportCodes.OriginalObjectProvenanceRejected,
            "decoration:DECORATION/UNNAMED#unnamed",
            "Excluded " + unnamed + " object from the Original Object catalog.",
            LocalizationKeys.ReportMessageOriginalProvenanceExcluded,
            OriginalObjectProvenanceText.DrawnName(unnamed));

        string body = ApplyReportUiTextComposer.MessageBody(
            LocalizationFileFixture.Seam(ChineseLanguage),
            report.Entries[0]);

        Assert.Contains(EditorLocalizationFallback.MissingText, body);
        Assert.NotEqual(EditorLocalizationFallback.MissingText, body);
        Assert.DoesNotContain(unnamed.ToString(), body);
    }

    private static string DrawWarning(string language, OriginalObjectProvenance provenance)
    {
        ApplyReport report = new();
        report.WarningKey(
            ReportCodes.OriginalObjectProvenanceRejected,
            "decoration:DECORATION/PROVENANCE#" + provenance,
            "Excluded " + provenance + " object from the Original Object catalog.",
            LocalizationKeys.ReportMessageOriginalProvenanceExcluded,
            OriginalObjectProvenanceText.DrawnName(provenance));

        return ApplyReportUiTextComposer.MessageBody(
            LocalizationFileFixture.Seam(language),
            report.Entries[0]);
    }

    private static OriginalObjectProvenance[] ProvenanceMembers()
    {
        return (OriginalObjectProvenance[])Enum.GetValues(typeof(OriginalObjectProvenance));
    }

    /// <summary>Seam whose language can change between two draws of the same published report.</summary>
    private sealed class SwitchingLocalization : IEditorLocalization
    {
        private readonly LocalizationDocument _document;

        internal SwitchingLocalization(LocalizationDocument document, string language)
        {
            _document = document;
            Language = language;
        }

        internal string Language { get; set; }

        public string Localize(string key)
        {
            return _document.Keys(Language).Contains(key, StringComparer.Ordinal)
                ? _document.Text(Language, key)
                : EditorLocalizationFallback.MissingText;
        }
    }
}