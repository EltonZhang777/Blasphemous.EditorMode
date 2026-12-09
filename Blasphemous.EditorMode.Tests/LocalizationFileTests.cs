using Blasphemous.EditorMode.Diagnostics;
using Blasphemous.EditorMode.Editing;
using Blasphemous.EditorMode.Localization;
using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using Xunit;

namespace Blasphemous.EditorMode.Tests;

/// <summary>
/// Coverage of the localization file the repository actually ships, read from its resource path.
/// </summary>
public sealed class LocalizationFileTests
{
    private const string EnglishLanguage = "en";
    private const string ChineseLanguage = "zh";
    private const string ParagraphKeyPrefix = "editor.status.paragraph:";

    private static readonly string[] Surfaces = { "ui", "status", "report", "history" };

    /// <summary>
    /// Sentinels whose value is a word, so Chinese must differ from English.
    /// </summary>
    /// <remarks>
    /// The two dash sentinels are deliberately absent: a dash is drawn the same in both languages,
    /// so a differing value there would be a translation defect rather than a translation.
    /// </remarks>
    private static readonly string[] TranslatedStatusKeys =
    {
        LocalizationKeys.StatusNone,
        LocalizationKeys.StatusSessionStateClean,
        LocalizationKeys.StatusSessionStatePartial,
        LocalizationKeys.StatusSessionStateDirty,
        LocalizationKeys.StatusSessionStateFailed,
        LocalizationKeys.StatusSessionStateNotReady,
        LocalizationKeys.StatusPreviewNone,
        LocalizationKeys.StatusClipboardEmpty,
        LocalizationKeys.StatusDependencyUnknown,
        LocalizationKeys.StatusDependencyCompatible,
        LocalizationKeys.StatusDependencyBlocked,
        LocalizationKeys.StatusLockedYes,
        LocalizationKeys.StatusLockedNo,
        LocalizationKeys.ReportStatusPassed,
        LocalizationKeys.ReportStatusPartial,
        LocalizationKeys.ReportStatusFailed,
    };

    private static readonly Regex PlaceholderPattern = new Regex(
        "\\{(\\d+)\\}",
        RegexOptions.CultureInvariant);

    private static readonly Regex KeyPattern = new Regex(
        "^editor\\.(ui|status|report|history)\\.[a-z0-9]+(\\.[a-z0-9]+)*$",
        RegexOptions.CultureInvariant);

    [Fact]
    public void LocalizationFileExistsInTheResourceTree()
    {
        string path = ShippedLocalizationPath();

        Assert.True(
            File.Exists(path),
            "The shipped localization file is missing at '" + path + "'.");
    }

    [Fact]
    public void LocalizationFileStartsWithNoByteOrderMark()
    {
        string path = ShippedLocalizationPath();
        Assert.True(
            File.Exists(path),
            "The shipped localization file is missing at '" + path + "'.");

        byte[] bytes = File.ReadAllBytes(path);
        bool hasByteOrderMark = bytes.Length >= 3
            && bytes[0] == 0xEF
            && bytes[1] == 0xBB
            && bytes[2] == 0xBF;

        Assert.False(
            hasByteOrderMark,
            "The localization file at '" + path + "' starts with a UTF-8 byte-order mark. "
            + "A BOM makes the first line unmatchable as the 'lang' header, so every lookup falls "
            + "back to 'LOC_ERROR' while the file still looks correct.");
    }

    [Fact]
    public void LocalizationFileDeclaresEnglishAndSimplifiedChineseSections()
    {
        LocalizationDocument document = ParseShippedFile();

        Assert.Equal(new[] { EnglishLanguage, ChineseLanguage }, document.Languages);
    }

    [Fact]
    public void EnglishAndSimplifiedChineseSectionsDeclareTheSameKeys()
    {
        LocalizationDocument document = ParseShippedFile();

        Assert.Equal(
            OrderedKeys(document, EnglishLanguage),
            OrderedKeys(document, ChineseLanguage));
    }

    [Fact]
    public void EveryKeyIsUniqueWithinItsLanguage()
    {
        LocalizationDocument document = ParseShippedFile();

        foreach (string language in document.Languages)
        {
            string[] duplicates = document.Keys(language)
                .GroupBy(key => key, StringComparer.Ordinal)
                .Where(group => group.Count() > 1)
                .Select(group => group.Key)
                .OrderBy(key => key, StringComparer.Ordinal)
                .ToArray();

            Assert.True(
                duplicates.Length == 0,
                "Language '" + language + "' declares duplicate keys: " + string.Join(", ", duplicates));
        }
    }

    [Fact]
    public void EveryKeyFollowsTheSurfaceFirstDottedConvention()
    {
        LocalizationDocument document = ParseShippedFile();

        foreach (string language in document.Languages)
        {
            string[] invalid = document.Keys(language)
                .Where(key => !KeyPattern.IsMatch(key))
                .OrderBy(key => key, StringComparer.Ordinal)
                .ToArray();

            Assert.True(
                invalid.Length == 0,
                "Language '" + language + "' declares keys outside the surface-first dotted "
                + "lowercase convention: " + string.Join(", ", invalid));
        }
    }

    [Fact]
    public void EverySurfaceDeclaresAtLeastOneKey()
    {
        LocalizationDocument document = ParseShippedFile();

        foreach (string language in document.Languages)
        {
            IReadOnlyList<string> keys = document.Keys(language);
            foreach (string surface in Surfaces)
            {
                string prefix = "editor." + surface + ".";
                Assert.True(
                    keys.Any(key => key.StartsWith(prefix, StringComparison.Ordinal)),
                    "Language '" + language + "' declares no '" + prefix + "' key.");
            }
        }
    }

    [Fact]
    public void EveryLocalizationKeysConstantIsPresentInEveryLanguage()
    {
        LocalizationDocument document = ParseShippedFile();

        FieldInfo[] fields = typeof(LocalizationKeys)
            .GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .ToArray();
        Assert.NotEmpty(fields);

        foreach (string language in document.Languages)
        {
            HashSet<string> keys = new HashSet<string>(document.Keys(language), StringComparer.Ordinal);
            foreach (FieldInfo field in fields)
            {
                string key = (string)field.GetRawConstantValue();
                Assert.True(
                    keys.Contains(key),
                    "LocalizationKeys." + field.Name + " ('" + key + "') has no entry in the '"
                    + language + "' section.");
            }
        }
    }

    [Fact]
    public void EveryLanguageSpellsTheStatusParagraphAsOneEntryWithEscapedNewlines()
    {
        string[] paragraphLines = File.ReadAllLines(ShippedLocalizationPath())
            .Where(line => line.StartsWith(ParagraphKeyPrefix, StringComparison.Ordinal))
            .ToArray();

        Assert.Equal(2, paragraphLines.Length);
        foreach (string line in paragraphLines)
        {
            Assert.Equal(2, CountOccurrences(line, "\\n"));
        }
    }

    [Fact]
    public void EveryLanguageUsesTheSamePlaceholderNumberingInTheStatusParagraph()
    {
        LocalizationDocument document = ParseShippedFile();

        int[] english = PlaceholderIndexes(
            document.Text(EnglishLanguage, LocalizationKeys.StatusParagraph));
        int[] chinese = PlaceholderIndexes(
            document.Text(ChineseLanguage, LocalizationKeys.StatusParagraph));

        Assert.Equal(Enumerable.Range(0, StatusParagraphComposer.TemplateArgumentCount), english);
        Assert.Equal(english, chinese);
    }

    [Fact]
    public void EveryLanguageUsesTheSamePlaceholderNumberingInTheReportSummary()
    {
        LocalizationDocument document = ParseShippedFile();

        int[] english = PlaceholderIndexes(
            document.Text(EnglishLanguage, LocalizationKeys.ReportSummary));
        int[] chinese = PlaceholderIndexes(
            document.Text(ChineseLanguage, LocalizationKeys.ReportSummary));

        Assert.Equal(
            Enumerable.Range(0, ApplyReportUiTextComposer.TemplateArgumentCount),
            english);
        Assert.Equal(english, chinese);
    }

    [Fact]
    public void EveryReportMessageKeepsTheSamePlaceholderSequenceAndIsTranslated()
    {
        LocalizationDocument document = ParseShippedFile();
        string[] keys = typeof(LocalizationKeys)
            .GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .Where(field => field.Name.StartsWith("ReportMessage", StringComparison.Ordinal))
            .Select(field => (string)field.GetRawConstantValue())
            .OrderBy(key => key, StringComparer.Ordinal)
            .ToArray();

        Assert.NotEmpty(keys);
        foreach (string key in keys)
        {
            string english = document.Text(EnglishLanguage, key);
            string chinese = document.Text(ChineseLanguage, key);

            Assert.Equal(PlaceholderSequence(english), PlaceholderSequence(chinese));
            Assert.NotEqual(english, chinese);
        }
    }

    [Fact]
    public void EveryOperationDisplayNameIsTranslated()
    {
        LocalizationDocument document = ParseShippedFile();
        string[] keys = typeof(LocalizationKeys)
            .GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .Where(field => field.Name.StartsWith("ReportOperation", StringComparison.Ordinal))
            .Select(field => (string)field.GetRawConstantValue())
            .OrderBy(key => key, StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(31, keys.Length);
        foreach (string key in keys)
        {
            Assert.NotEqual(
                document.Text(EnglishLanguage, key),
                document.Text(ChineseLanguage, key));
        }
    }

    [Fact]
    public void EveryLanguageDrawsTheStatusParagraphOnThreeLines()
    {
        LocalizationDocument document = ParseShippedFile();

        foreach (string language in document.Languages)
        {
            string paragraph = document.Text(language, LocalizationKeys.StatusParagraph);
            Assert.Equal(3, paragraph.Split('\n').Length);
        }
    }

    [Fact]
    public void EveryWordSentinelIsTranslatedRatherThanRepeatedInEnglish()
    {
        LocalizationDocument document = ParseShippedFile();

        foreach (string key in TranslatedStatusKeys)
        {
            Assert.NotEqual(
                document.Text(EnglishLanguage, key),
                document.Text(ChineseLanguage, key));
        }
    }

    [Fact]
    public void AChineseGameLanguageDrawsTheStatusParagraphAndItsSentinelsInChinese()
    {
        LocalizationDocument document = ParseShippedFile();
        StatusParagraphValues values = new StatusParagraphValues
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

        string paragraph = StatusParagraphComposer.Compose(
            new DocumentLocalization(document, ChineseLanguage),
            values);

        string[] drawnSentinels =
        {
            LocalizationKeys.StatusSessionStateClean,
            LocalizationKeys.StatusLockedYes,
            LocalizationKeys.StatusDependencyBlocked,
            LocalizationKeys.StatusPreviewNone,
            LocalizationKeys.StatusClipboardEmpty,
            LocalizationKeys.StatusLastNone,
        };
        foreach (string key in drawnSentinels)
        {
            Assert.Contains(document.Text(ChineseLanguage, key), paragraph);
        }

        Assert.Contains("D01Z02S01", paragraph);
        Assert.Contains("placement-1", paragraph);
        Assert.DoesNotContain(document.Text(EnglishLanguage, LocalizationKeys.StatusSessionStateClean), paragraph);
        Assert.DoesNotContain(document.Text(EnglishLanguage, LocalizationKeys.StatusDependencyBlocked), paragraph);
    }

    [Fact]
    public void EveryLanguageDrawsTheOriginalStatusParagraphWithTheSamePlaceholdersOnThreeLines()
    {
        LocalizationDocument document = ParseShippedFile();

        string[] english = PlaceholderSequence(
            document.Text(EnglishLanguage, LocalizationKeys.StatusOriginalParagraph));
        string[] chinese = PlaceholderSequence(
            document.Text(ChineseLanguage, LocalizationKeys.StatusOriginalParagraph));

        Assert.Equal(
            new[] { "{0}", "{1}", "{2}", "{3}", "{4}", "{5}" },
            english);
        Assert.Equal(english, chinese);
        Assert.NotEqual(
            document.Text(EnglishLanguage, LocalizationKeys.StatusOriginalParagraph),
            document.Text(ChineseLanguage, LocalizationKeys.StatusOriginalParagraph));

        foreach (string language in document.Languages)
        {
            string paragraph = document.Text(language, LocalizationKeys.StatusOriginalParagraph);
            Assert.Equal(3, paragraph.Split('\n').Length);
        }
    }

    [Fact]
    public void AChineseGameLanguageDrawsTheOriginalStatusParagraphInChinese()
    {
        LocalizationDocument document = ParseShippedFile();
        OriginalObjectStatusValues values = new OriginalObjectStatusValues
        {
            Room = "D01Z02S01",
            SessionState = LevelEditSessionState.Dirty,
            CatalogCount = 3,
            VisibleCount = 7,
            CandidateCount = 2,
            SelectedDisplayText = "D01Z02S01:Bell/Interactive Bell",
            LastReportText = null,
        };

        string paragraph = OriginalObjectStatusComposer.Compose(
            new DocumentLocalization(document, ChineseLanguage),
            values);

        Assert.Contains(
            document.Text(ChineseLanguage, LocalizationKeys.StatusSessionStateDirty),
            paragraph);
        Assert.Contains("D01Z02S01", paragraph);
        Assert.Contains("D01Z02S01:Bell/Interactive Bell", paragraph);
        Assert.DoesNotContain(
            document.Text(EnglishLanguage, LocalizationKeys.StatusSessionStateDirty),
            paragraph);
    }

    [Fact]
    public void TheCatalogDetailsBlockKeepsTheSamePlaceholderSequenceInEveryLanguage()
    {
        LocalizationDocument document = ParseShippedFile();

        string[] english = PlaceholderSequence(
            document.Text(EnglishLanguage, LocalizationKeys.CatalogDetails));
        string[] chinese = PlaceholderSequence(
            document.Text(ChineseLanguage, LocalizationKeys.CatalogDetails));

        Assert.Equal(
            new[] { "{0}", "{1}", "{2}", "{3}", "{4}", "{5}", "{6}", "{7}", "{8}", "{9}", "{10}" },
            english);
        Assert.Equal(english, chinese);
    }

    [Fact]
    public void EveryHistoryKeyIsPresentInEveryLanguage()
    {
        LocalizationDocument document = ParseShippedFile();
        string[] keys = typeof(LocalizationKeys)
            .GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .Select(field => (string)field.GetRawConstantValue())
            .Where(key => key.StartsWith("editor.history.", StringComparison.Ordinal))
            .OrderBy(key => key, StringComparer.Ordinal)
            .ToArray();

        Assert.Contains(LocalizationKeys.HistoryTitle, keys);
        Assert.Contains(LocalizationKeys.HistoryOpen, keys);
        Assert.Contains(LocalizationKeys.HistoryClose, keys);
        Assert.Contains(LocalizationKeys.HistoryMarkerEmpty, keys);
        Assert.Contains(LocalizationKeys.HistoryMarkerBeforeFirst, keys);
        Assert.Contains(LocalizationKeys.HistoryMarkerCurrent, keys);
        Assert.Contains(LocalizationKeys.HistoryStepPlace, keys);
        Assert.Contains(LocalizationKeys.HistoryStepOther, keys);

        foreach (string language in document.Languages)
        {
            HashSet<string> present = new HashSet<string>(
                document.Keys(language),
                StringComparer.Ordinal);
            foreach (string key in keys)
            {
                Assert.True(
                    present.Contains(key),
                    "The '" + language + "' section is missing the history key '" + key + "'.");
            }
        }
    }

    [Fact]
    public void EveryHistoryTemplateKeepsTheSamePlaceholderNumberingInEveryLanguage()
    {
        LocalizationDocument document = ParseShippedFile();

        string[] englishRow = PlaceholderSequence(
            document.Text(EnglishLanguage, LocalizationKeys.HistoryStepRow));
        string[] chineseRow = PlaceholderSequence(
            document.Text(ChineseLanguage, LocalizationKeys.HistoryStepRow));
        Assert.Equal(new[] { "{0}", "{1}" }, englishRow);
        Assert.Equal(englishRow, chineseRow);

        string[] englishMarker = PlaceholderSequence(
            document.Text(EnglishLanguage, LocalizationKeys.HistoryMarkerCurrent));
        string[] chineseMarker = PlaceholderSequence(
            document.Text(ChineseLanguage, LocalizationKeys.HistoryMarkerCurrent));
        Assert.Equal(new[] { "{0}" }, englishMarker);
        Assert.Equal(englishMarker, chineseMarker);
    }

    private static string[] PlaceholderSequence(string text)
    {
        return Regex.Matches(text ?? string.Empty, "\\{[0-9]+\\}")
            .Cast<Match>()
            .Select(match => match.Value)
            .ToArray();
    }

    private static LocalizationDocument ParseShippedFile()
    {
        string path = ShippedLocalizationPath();
        Assert.True(
            File.Exists(path),
            "The shipped localization file is missing at '" + path + "'.");

        return LocalizationFileParser.Parse(File.ReadAllLines(path));
    }

    private static string OrderedKeys(LocalizationDocument document, string language)
    {
        return string.Join(
            "\n",
            document.Keys(language).OrderBy(key => key, StringComparer.Ordinal));
    }

    private static int[] PlaceholderIndexes(string template)
    {
        return PlaceholderPattern.Matches(template)
            .Cast<Match>()
            .Select(match => int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture))
            .ToArray();
    }

    private static int CountOccurrences(string text, string value)
    {
        int count = 0;
        int index = text.IndexOf(value, StringComparison.Ordinal);
        while (index >= 0)
        {
            count++;
            index = text.IndexOf(value, index + value.Length, StringComparison.Ordinal);
        }

        return count;
    }

    /// <summary>Seam that answers from the parsed shipped file and nothing else.</summary>
    private sealed class DocumentLocalization : IEditorLocalization
    {
        private readonly LocalizationDocument _document;
        private readonly string _language;

        internal DocumentLocalization(LocalizationDocument document, string language)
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
}