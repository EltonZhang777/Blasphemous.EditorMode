using Blasphemous.EditorMode.Localization;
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

    private static readonly string[] Surfaces = { "ui", "status", "report", "history" };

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