using Blasphemous.EditorMode.Localization;
using System;
using System.IO;

namespace Blasphemous.EditorMode.Tests;

/// <summary>
/// Loads the localization file the repository actually ships and exposes it through both the test
/// parser and the production seam. Tests use this instead of a key-to-English table, so the
/// shipped file remains the only place that stores English or Chinese wording.
/// </summary>
internal static class LocalizationFileFixture
{
    internal const string EnglishLanguage = "en";
    internal const string ChineseLanguage = "zh";

    internal static LocalizationDocument ParseShipped()
    {
        return LocalizationFileParser.Parse(File.ReadAllLines(ShippedPath()));
    }

    internal static IEditorLocalization Seam(string language)
    {
        return new DocumentSeam(ParseShipped(), language);
    }

    internal static string ShippedPath()
    {
        return Path.Combine(
            RepositoryRoot(),
            "resources",
            "localization",
            "Editor Mode.txt");
    }

    internal static string RepositoryRoot()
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

    private sealed class DocumentSeam : IEditorLocalization
    {
        private readonly LocalizationDocument _document;
        private readonly string _language;

        internal DocumentSeam(LocalizationDocument document, string language)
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
}