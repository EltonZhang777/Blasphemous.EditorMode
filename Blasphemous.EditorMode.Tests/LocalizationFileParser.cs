namespace Blasphemous.EditorMode.Tests;

/// <summary>
/// Test-side reimplementation of the ModdingAPI localization loader rules.
/// </summary>
/// <remarks>
/// The real handler splits every line at its first colon, trims both sides, opens a language
/// section on a <c>lang</c> header, ignores lines without a colon and lines before the first
/// header, unescapes <c>\n</c> in the term, and rejects a duplicate language header or a duplicate
/// key within one language. Keeping that shape here makes a format mistake in the shipped file
/// fail the suite instead of producing a blank interface at runtime.
/// </remarks>
internal static class LocalizationFileParser
{
    internal static LocalizationDocument Parse(IEnumerable<string> lines)
    {
        List<string> languages = new List<string>();
        Dictionary<string, Dictionary<string, string>> textByLanguage =
            new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        string currentLanguage = null;

        foreach (string line in lines)
        {
            int colon = line.IndexOf(':');
            if (colon < 0)
            {
                continue;
            }

            string key = line.Substring(0, colon).Trim();
            string term = line.Substring(colon + 1).Trim();
            if (key == "lang")
            {
                if (textByLanguage.ContainsKey(term))
                {
                    throw new InvalidOperationException(
                        "Duplicate language section header '" + term + "'.");
                }

                textByLanguage.Add(term, new Dictionary<string, string>(StringComparer.Ordinal));
                languages.Add(term);
                currentLanguage = term;
                continue;
            }

            if (currentLanguage == null)
            {
                continue;
            }

            Dictionary<string, string> section = textByLanguage[currentLanguage];
            if (section.ContainsKey(key))
            {
                throw new InvalidOperationException(
                    "Duplicate key '" + key + "' in language section '" + currentLanguage + "'.");
            }

            section.Add(key, term.Replace("\\n", "\n"));
        }

        return new LocalizationDocument(languages, textByLanguage);
    }
}

/// <summary>Parsed localization sections, keyed by the language header value.</summary>
internal sealed class LocalizationDocument
{
    private readonly List<string> _languages;
    private readonly Dictionary<string, Dictionary<string, string>> _textByLanguage;

    internal LocalizationDocument(
        List<string> languages,
        Dictionary<string, Dictionary<string, string>> textByLanguage)
    {
        _languages = languages;
        _textByLanguage = textByLanguage;
    }

    internal IReadOnlyList<string> Languages
    {
        get { return _languages; }
    }

    internal IReadOnlyList<string> Keys(string language)
    {
        return Section(language).Keys.ToList();
    }

    internal string Text(string language, string key)
    {
        return Section(language)[key];
    }

    private Dictionary<string, string> Section(string language)
    {
        if (!_textByLanguage.TryGetValue(language, out Dictionary<string, string> section))
        {
            throw new InvalidOperationException("Language section '" + language + "' is missing.");
        }

        return section;
    }
}