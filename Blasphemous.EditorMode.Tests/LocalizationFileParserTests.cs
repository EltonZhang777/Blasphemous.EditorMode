using Xunit;

namespace Blasphemous.EditorMode.Tests;

/// <summary>
/// Rule-level coverage of the loader rules the shipped localization file must satisfy.
/// </summary>
/// <remarks>
/// These tests use synthetic sample lines so they describe the format only; the keys and terms of
/// the shipped file are covered by <see cref="LocalizationFileTests"/>, which never fixes English
/// text to a key.
/// </remarks>
public sealed class LocalizationFileParserTests
{
    [Fact]
    public void LanguageHeaderOpensASection()
    {
        LocalizationDocument document = LocalizationFileParser.Parse(new[]
        {
            "lang: en",
            "sample.one: Alpha"
        });

        Assert.Equal(new[] { "en" }, document.Languages);
        Assert.Equal(new[] { "sample.one" }, document.Keys("en"));
        Assert.Equal("Alpha", document.Text("en", "sample.one"));
    }

    [Fact]
    public void LinesBeforeTheFirstLanguageHeaderAreIgnored()
    {
        LocalizationDocument document = LocalizationFileParser.Parse(new[]
        {
            "sample.one: Ignored",
            "lang: en",
            "sample.one: Alpha"
        });

        Assert.Equal(new[] { "en" }, document.Languages);
        Assert.Equal(new[] { "sample.one" }, document.Keys("en"));
        Assert.Equal("Alpha", document.Text("en", "sample.one"));
    }

    [Fact]
    public void KeyAndTermAreSplitAtTheFirstColonWithBothSidesTrimmed()
    {
        LocalizationDocument document = LocalizationFileParser.Parse(new[]
        {
            "lang: en",
            "  sample.two  :   First: Second  "
        });

        Assert.Equal(new[] { "sample.two" }, document.Keys("en"));
        Assert.Equal("First: Second", document.Text("en", "sample.two"));
    }

    [Fact]
    public void EscapedNewlinesBecomeRealNewlines()
    {
        LocalizationDocument document = LocalizationFileParser.Parse(new[]
        {
            "lang: en",
            "sample.three: first\\nsecond"
        });

        Assert.Equal("first\nsecond", document.Text("en", "sample.three"));
    }

    [Fact]
    public void LinesWithoutAColonAreIgnored()
    {
        LocalizationDocument document = LocalizationFileParser.Parse(new[]
        {
            string.Empty,
            "a line without any separator",
            "lang: en",
            "sample.four: Alpha",
            string.Empty
        });

        Assert.Equal(new[] { "sample.four" }, document.Keys("en"));
        Assert.Equal("Alpha", document.Text("en", "sample.four"));
    }

    [Fact]
    public void DuplicateLanguageHeaderIsRejected()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => LocalizationFileParser.Parse(new[]
            {
                "lang: en",
                "sample.one: Alpha",
                "lang: en",
                "sample.one: Beta"
            }));

        Assert.Contains("Duplicate language section header", error.Message);
    }

    [Fact]
    public void DuplicateKeyWithinOneLanguageIsRejected()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(
            () => LocalizationFileParser.Parse(new[]
            {
                "lang: en",
                "sample.one: Alpha",
                "sample.one: Beta"
            }));

        Assert.Contains("Duplicate key 'sample.one'", error.Message);
    }

    [Fact]
    public void TheSameKeyIsAcceptedInDifferentLanguages()
    {
        LocalizationDocument document = LocalizationFileParser.Parse(new[]
        {
            "lang: en",
            "sample.one: Alpha",
            "lang: other",
            "sample.one: Beta"
        });

        Assert.Equal(new[] { "en", "other" }, document.Languages);
        Assert.Equal("Alpha", document.Text("en", "sample.one"));
        Assert.Equal("Beta", document.Text("other", "sample.one"));
    }
}