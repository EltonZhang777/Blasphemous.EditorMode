using Xunit;

namespace Blasphemous.EditorMode.Tests;

/// <summary>
/// Coverage of the GUI English gate: literal scanning rules, allow-list parsing, and the
/// repo-level assertions that keep the checked-in tree honest.
/// </summary>
public sealed class GuiEnglishGateTests
{
    private const string WidgetPath = "Blasphemous.EditorMode/Components/Widget.cs";
    private const string OtherPath = "Blasphemous.EditorMode/Components/Other.cs";

    [Fact]
    public void RegularLiteralsAreScanned()
    {
        IReadOnlyList<ScannedLiteral> literals = GuiEnglishScanner.Scan(
            "string title = \"Content Catalog\";");

        Assert.Equal(new[] { "Content Catalog" }, Values(literals));
        Assert.Equal(1, literals[0].Line);
        Assert.False(literals[0].IsLocalizeArgument);
    }

    [Fact]
    public void EscapesInRegularLiteralsAreUnescaped()
    {
        IReadOnlyList<ScannedLiteral> literals = GuiEnglishScanner.Scan(
            "string text = \"quote \\\" slash \\\\ tab \\t newline \\n letter \\u4e2d\";");

        Assert.Equal(
            new[] { "quote \" slash \\ tab \t newline \n letter \u4e2d" },
            Values(literals));
    }

    [Fact]
    public void VerbatimLiteralsKeepBackslashesAndCollapseDoubledQuotes()
    {
        IReadOnlyList<ScannedLiteral> literals = GuiEnglishScanner.Scan(
            "string text = @\"C:\\path \"\"quoted\"\"\";");

        Assert.Equal(new[] { "C:\\path \"quoted\"" }, Values(literals));
    }

    [Fact]
    public void InterpolatedLiteralsKeepTheirHoleText()
    {
        IReadOnlyList<ScannedLiteral> literals = GuiEnglishScanner.Scan(
            "string text = $\"Row {0} of {1}\";");

        Assert.Equal(new[] { "Row {0} of {1}" }, Values(literals));
    }

    [Fact]
    public void InterpolatedVerbatimLiteralsCombineBothRules()
    {
        IReadOnlyList<ScannedLiteral> literals = GuiEnglishScanner.Scan(
            "string text = $@\"Path\\{name} \"\"{count}\"\"\";");

        Assert.Equal(new[] { "Path\\{name} \"{count}\"" }, Values(literals));
    }

    [Fact]
    public void LineCommentsAreNotScanned()
    {
        IReadOnlyList<ScannedLiteral> literals = GuiEnglishScanner.Scan(
            "// \"Comment only\"\nstring text = \"Visible\";");

        Assert.Equal(new[] { "Visible" }, Values(literals));
        Assert.Equal(2, literals[0].Line);
    }

    [Fact]
    public void BlockCommentsAreNotScanned()
    {
        IReadOnlyList<ScannedLiteral> literals = GuiEnglishScanner.Scan(
            "/* \"Comment only\"\n   still comment */\nstring text = \"Visible\";");

        Assert.Equal(new[] { "Visible" }, Values(literals));
        Assert.Equal(3, literals[0].Line);
    }

    [Fact]
    public void CharacterLiteralsAreNotScannedAsStrings()
    {
        IReadOnlyList<ScannedLiteral> literals = GuiEnglishScanner.Scan(
            "char quote = '\"'; char slash = '\\\\'; string text = \"Visible\";");

        Assert.Equal(new[] { "Visible" }, Values(literals));
    }

    [Fact]
    public void QuotesInsideCommentsAndCharacterLiteralsDoNotOpenALiteral()
    {
        IReadOnlyList<ScannedLiteral> literals = GuiEnglishScanner.Scan(
            "// '\"'\n/* '\"\"' */\nchar c = '\\'';\nstring text = \"Visible\";");

        Assert.Equal(new[] { "Visible" }, Values(literals));
    }

    [Fact]
    public void MultilineVerbatimLiteralsReportTheirOpeningLine()
    {
        IReadOnlyList<ScannedLiteral> literals = GuiEnglishScanner.Scan(
            "string before = \"one\";\nstring text = @\"line one\nline two\";\nstring after = \"three\";");

        Assert.Equal(new[] { "one", "line one\nline two", "three" }, Values(literals));
        Assert.Equal(new[] { 1, 2, 4 }, literals.Select(literal => literal.Line));
    }

    [Fact]
    public void EmptyLiteralsAreSkipped()
    {
        IReadOnlyList<ScannedLiteral> literals = GuiEnglishScanner.Scan(
            "string empty = \"\"; string verbatim = @\"\";");

        Assert.Empty(literals);
    }

    [Fact]
    public void DirectLocalizeArgumentsAreMarked()
    {
        IReadOnlyList<ScannedLiteral> literals = GuiEnglishScanner.Scan(
            "string text = localization.Localize(\"editor.ui.sample\");");

        Assert.Single(literals);
        Assert.True(literals[0].IsLocalizeArgument);
    }

    [Fact]
    public void AllowListGroupsLiteralsUnderTheirFile()
    {
        GuiEnglishAllowList allowList = ParseAllowList(
            "file: " + WidgetPath,
            "Content Catalog",
            "file: " + OtherPath,
            "Other");

        Assert.Equal(
            new[] { "Content Catalog" },
            allowList.EntriesByFile[WidgetPath].Select(entry => entry.Value));
        Assert.Equal(
            new[] { "Other" },
            allowList.EntriesByFile[OtherPath].Select(entry => entry.Value));
    }

    [Fact]
    public void AllowListCommentsAndBlankLinesAreIgnored()
    {
        GuiEnglishAllowList allowList = ParseAllowList(
            "# header",
            "",
            "file: " + WidgetPath,
            "# about this group",
            "Content Catalog");

        Assert.Empty(allowList.Violations);
        Assert.Equal(1, allowList.EntriesByFile[WidgetPath].Count);
    }

    [Fact]
    public void AllowListDecodesEscapedControlCharacters()
    {
        GuiEnglishAllowList allowList = ParseAllowList(
            "file: " + WidgetPath,
            "\\n",
            "\\t",
            "\\\\",
            "\\u0020");

        Assert.Equal(
            new[] { "\n", "\t", "\\", " " },
            allowList.EntriesByFile[WidgetPath].Select(entry => entry.Value));
    }

    [Fact]
    public void AllowListDoesNotTrimMeaningfulWhitespace()
    {
        GuiEnglishAllowList allowList = ParseAllowList(
            "file: " + WidgetPath,
            "\\u0020");

        Assert.Equal(" ", allowList.EntriesByFile[WidgetPath][0].Value);
    }

    [Fact]
    public void DuplicateFileGroupsAreViolations()
    {
        GuiEnglishAllowList allowList = ParseAllowList(
            "file: " + WidgetPath,
            "One",
            "file: " + WidgetPath,
            "Two");

        Assert.Contains(
            allowList.Violations,
            violation => violation.Kind == GuiEnglishViolationKind.DuplicateFileGroup
                && violation.File == WidgetPath);
    }

    [Fact]
    public void DuplicateEntriesAreViolations()
    {
        GuiEnglishAllowList allowList = ParseAllowList(
            "file: " + WidgetPath,
            "One",
            "One");

        Assert.Contains(
            allowList.Violations,
            violation => violation.Kind == GuiEnglishViolationKind.DuplicateEntry
                && violation.Literal == "One");
    }

    [Fact]
    public void AnEntryBeforeAnyFileGroupIsMalformed()
    {
        GuiEnglishAllowList allowList = ParseAllowList("Orphan");

        Assert.Contains(
            allowList.Violations,
            violation => violation.Kind == GuiEnglishViolationKind.MalformedAllowList);
    }

    [Fact]
    public void AnUnlistedLiteralIsAViolationNamingFileLineAndLiteral()
    {
        ScannedSource source = Source(WidgetPath, "string text = \"Untranslated Sample\";");
        GuiEnglishAllowList allowList = ParseAllowList("file: " + WidgetPath, "Something Else");

        IReadOnlyList<GuiEnglishViolation> violations = GuiEnglishScanner.Evaluate(
            [source],
            allowList,
            []);

        GuiEnglishViolation violation = Assert.Single(
            violations,
            item => item.Kind == GuiEnglishViolationKind.UnlistedLiteral);
        Assert.Equal(WidgetPath, violation.File);
        Assert.Equal(1, violation.Line);
        Assert.Equal("Untranslated Sample", violation.Literal);
        Assert.Contains("Untranslated Sample", violation.Message);
    }

    [Fact]
    public void AnAllowListedLiteralIsAccepted()
    {
        ScannedSource source = Source(WidgetPath, "string text = \"Content Catalog\";");
        GuiEnglishAllowList allowList = ParseAllowList("file: " + WidgetPath, "Content Catalog");

        Assert.Empty(GuiEnglishScanner.Evaluate([source], allowList, []));
    }

    [Fact]
    public void AStaleEntryIsAViolation()
    {
        ScannedSource source = Source(WidgetPath, "string text = \"Current\";");
        GuiEnglishAllowList allowList = ParseAllowList("file: " + WidgetPath, "Current", "Removed");

        IReadOnlyList<GuiEnglishViolation> violations = GuiEnglishScanner.Evaluate(
            [source],
            allowList,
            []);

        GuiEnglishViolation stale = Assert.Single(
            violations,
            item => item.Kind == GuiEnglishViolationKind.StaleEntry);
        Assert.Equal("Removed", stale.Literal);
        Assert.Equal(WidgetPath, stale.File);
    }

    [Fact]
    public void AFileGroupForAnUnscannedFileIsAViolation()
    {
        ScannedSource source = Source(WidgetPath, "string text = \"Current\";");
        GuiEnglishAllowList allowList = ParseAllowList(
            "file: " + WidgetPath,
            "Current",
            "file: " + OtherPath,
            "Anything");

        IReadOnlyList<GuiEnglishViolation> violations = GuiEnglishScanner.Evaluate(
            [source],
            allowList,
            []);

        Assert.Contains(
            violations,
            item => item.Kind == GuiEnglishViolationKind.UnknownFileGroup
                && item.File == OtherPath);
    }

    [Fact]
    public void AScannedFileWithLiteralsButNoGroupIsAViolation()
    {
        ScannedSource source = Source(WidgetPath, "string text = \"Current\";");

        IReadOnlyList<GuiEnglishViolation> violations = GuiEnglishScanner.Evaluate(
            [source],
            ParseAllowList([]),
            []);

        Assert.Contains(
            violations,
            item => item.Kind == GuiEnglishViolationKind.MissingFileGroup
                && item.File == WidgetPath);
        Assert.Contains(
            violations,
            item => item.Kind == GuiEnglishViolationKind.UnlistedLiteral
                && item.Literal == "Current");
    }

    [Fact]
    public void LocalizationKeyLiteralsDoNotNeedAllowListEntries()
    {
        ScannedSource source = Source(
            WidgetPath,
            "string text = localization.Localize(\"editor.ui.sample\");");

        IReadOnlyList<GuiEnglishViolation> violations = GuiEnglishScanner.Evaluate(
            [source],
            ParseAllowList([]),
            new[] { "editor.ui.sample" });

        Assert.Empty(violations);
    }

    [Fact]
    public void AnUnknownLocalizationKeyLiteralIsAViolation()
    {
        ScannedSource source = Source(
            WidgetPath,
            "string text = localization.Localize(\"editor.ui.missing\");");

        IReadOnlyList<GuiEnglishViolation> violations = GuiEnglishScanner.Evaluate(
            [source],
            ParseAllowList([]),
            new[] { "editor.ui.sample" });

        Assert.Contains(
            violations,
            item => item.Kind == GuiEnglishViolationKind.InvalidKeyLiteral
                && item.Literal == "editor.ui.missing");
    }

    [Fact]
    public void AMalformedKeyLiteralIsAViolation()
    {
        ScannedSource source = Source(
            WidgetPath,
            "string text = localization.Localize(\"editor.Unknown.Surface\");");

        IReadOnlyList<GuiEnglishViolation> violations = GuiEnglishScanner.Evaluate(
            [source],
            ParseAllowList([]),
            new[] { "editor.Unknown.Surface" });

        Assert.Contains(
            violations,
            item => item.Kind == GuiEnglishViolationKind.InvalidKeyLiteral);
    }

    [Fact]
    public void AReintroducedEnglishLiteralFailsTheGate()
    {
        string original =
            "internal sealed class Widget\n{\n"
            + "    private void Build()\n    {\n"
            + "        label.text = \"Content Catalog\";\n"
            + "    }\n}\n";
        GuiEnglishAllowList allowList = ParseAllowList(
            "file: " + WidgetPath,
            "Content Catalog");
        Assert.Empty(GuiEnglishScanner.Evaluate(
            [Source(WidgetPath, original)],
            allowList,
            []));

        string reintroduced = original.Replace(
            "label.text = \"Content Catalog\";",
            "label.text = \"Content Catalog\";\n        label.text = \"Untranslated Sample\";");
        IReadOnlyList<GuiEnglishViolation> violations = GuiEnglishScanner.Evaluate(
            [Source(WidgetPath, reintroduced)],
            allowList,
            []);

        GuiEnglishViolation violation = Assert.Single(
            violations,
            item => item.Kind == GuiEnglishViolationKind.UnlistedLiteral);
        Assert.Equal("Untranslated Sample", violation.Literal);
        Assert.Equal(WidgetPath, violation.File);
        Assert.Equal(6, violation.Line);
    }

    [Fact]
    public void AnAllowListGroupOnlyCoversLiteralsInItsOwnFile()
    {
        ScannedSource widget = Source(WidgetPath, "string text = \"Shared\";");
        ScannedSource other = Source(OtherPath, "string text = \"Shared\";");
        GuiEnglishAllowList allowList = ParseAllowList("file: " + WidgetPath, "Shared");

        IReadOnlyList<GuiEnglishViolation> violations = GuiEnglishScanner.Evaluate(
            [widget, other],
            allowList,
            []);

        GuiEnglishViolation violation = Assert.Single(
            violations,
            item => item.Kind == GuiEnglishViolationKind.UnlistedLiteral);
        Assert.Equal(OtherPath, violation.File);
        Assert.Equal("Shared", violation.Literal);
    }

    [Fact]
    public void TheDiscoveredComponentSetIsNotEmptyAndIncludesTheWidgetAndHistoryPanel()
    {
        IReadOnlyList<string> files = GuiEnglishScanner.DiscoverScannedFiles(RepositoryRoot());

        Assert.NotEmpty(files);
        Assert.Contains("Blasphemous.EditorMode/Components/EditorWidget.cs", files);
        Assert.Contains("Blasphemous.EditorMode/Components/HistoryPanelPresenter.cs", files);
    }

    [Fact]
    public void EveryDiscoveredSourceExistsOnDisk()
    {
        string root = RepositoryRoot();

        foreach (string file in GuiEnglishScanner.DiscoverScannedFiles(root))
        {
            Assert.True(
                File.Exists(Path.Combine(root, file.Replace('/', Path.DirectorySeparatorChar))),
                "The scanned source '" + file + "' does not exist.");
        }
    }

    [Fact]
    public void EveryAdditionalSourceIsInTheDiscoveredSet()
    {
        IReadOnlyList<string> files = GuiEnglishScanner.DiscoverScannedFiles(RepositoryRoot());

        foreach (string file in GuiEnglishScanner.AdditionalSources)
        {
            Assert.Contains(file, files);
        }
    }

    [Fact]
    public void TheCheckedInAllowListHasNoParseOrShapeViolations()
    {
        GuiEnglishAllowList allowList = ReadAllowList();

        Assert.True(
            allowList.Violations.Count == 0,
            FormatViolations(allowList.Violations));
    }

    [Fact]
    public void TheCheckedInAllowListRecordsItsExpiryRule()
    {
        string text = string.Join("\n", File.ReadAllLines(AllowListPath()));

        Assert.Contains("expiry rule", text, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("stale", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void EveryScannedFileWithLiteralsHasAnAllowListGroup()
    {
        string root = RepositoryRoot();
        GuiEnglishAllowList allowList = ReadAllowList();
        List<string> missing = [];
        foreach (string file in GuiEnglishScanner.DiscoverScannedFiles(root))
        {
            IReadOnlyList<ScannedLiteral> literals = GuiEnglishScanner.ScanFile(root, file);
            bool hasNonKey = literals.Any(literal => !GuiEnglishScanner.IsLocalizationKey(literal.Value));
            if (hasNonKey && !allowList.EntriesByFile.ContainsKey(file))
            {
                missing.Add(file);
            }
        }

        Assert.True(
            missing.Count == 0,
            "Scanned sources with literals but no allow-list group: " + string.Join(", ", missing));
    }

    [Fact]
    public void TheCurrentTreeHasNoGuiEnglishViolations()
    {
        string root = RepositoryRoot();
        List<ScannedSource> sources = [];
        foreach (string file in GuiEnglishScanner.DiscoverScannedFiles(root))
        {
            sources.Add(new ScannedSource(file, GuiEnglishScanner.ScanFile(root, file)));
        }

        IReadOnlyList<GuiEnglishViolation> violations = GuiEnglishScanner.Evaluate(
            sources,
            ReadAllowList(),
            ShippedLocalization().Keys("en"));

        Assert.True(violations.Count == 0, FormatViolations(violations));
    }

    [Fact]
    public void TheShippedLocalizationFileDeclaresEqualEnglishAndSimplifiedChineseKeySets()
    {
        LocalizationDocument document = ShippedLocalization();

        Assert.Equal(
            string.Join("\n", document.Keys("en").OrderBy(key => key, StringComparer.Ordinal)),
            string.Join("\n", document.Keys("zh").OrderBy(key => key, StringComparer.Ordinal)));
    }

    [Fact]
    public void EveryKeyReferencedFromAScannedSourceExistsInTheEnglishSection()
    {
        string root = RepositoryRoot();
        HashSet<string> english = new HashSet<string>(
            ShippedLocalization().Keys("en"),
            StringComparer.Ordinal);
        List<string> problems = [];
        foreach (string file in GuiEnglishScanner.DiscoverScannedFiles(root))
        {
            foreach (ScannedLiteral literal in GuiEnglishScanner.ScanFile(root, file))
            {
                if (!literal.IsLocalizeArgument && !GuiEnglishScanner.IsLocalizationKey(literal.Value))
                {
                    continue;
                }

                if (!GuiEnglishScanner.MatchesKeyPattern(literal.Value)
                    || !english.Contains(literal.Value))
                {
                    problems.Add(file + ":" + literal.Line + " '" + literal.Value + "'");
                }
            }
        }

        Assert.True(
            problems.Count == 0,
            "Key references that do not resolve in 'en': " + string.Join(", ", problems));
    }

    [Fact]
    public void EveryAllowListEntryGroupNamesAScannedFile()
    {
        HashSet<string> scanned = new HashSet<string>(
            GuiEnglishScanner.DiscoverScannedFiles(RepositoryRoot()),
            StringComparer.Ordinal);

        foreach (string file in ReadAllowList().EntriesByFile.Keys)
        {
            Assert.Contains(file, scanned);
        }
    }

    [Fact]
    public void TheKeyPatternRejectsNonSurfaceFirstAndAcceptsDottedLowercase()
    {
        Assert.True(GuiEnglishScanner.MatchesKeyPattern("editor.ui.catalog.details"));
        Assert.True(GuiEnglishScanner.MatchesKeyPattern("editor.history.step.row"));
        Assert.False(GuiEnglishScanner.MatchesKeyPattern("editor.Unknown.Surface"));
        Assert.False(GuiEnglishScanner.MatchesKeyPattern("Content Catalog"));
    }

    [Fact]
    public void TheProductionSetIncludesEditorModeAndTheReportComposers()
    {
        IReadOnlyList<string> files = GuiEnglishScanner.DiscoverProductionFiles(RepositoryRoot());

        Assert.Contains("Blasphemous.EditorMode/EditorMode.cs", files);
        Assert.Contains("Blasphemous.EditorMode/Diagnostics/ApplyReportSurface.cs", files);
        Assert.Contains("Blasphemous.EditorMode/Diagnostics/ApplyReportUiTextComposer.cs", files);
        Assert.Contains("Blasphemous.EditorMode/Diagnostics/StatusParagraphComposer.cs", files);
        Assert.DoesNotContain(
            files,
            file => file.IndexOf("/obj/", StringComparison.Ordinal) >= 0
                || file.IndexOf("/bin/", StringComparison.Ordinal) >= 0);
    }

    [Fact]
    public void AnOperationLiteralWithADisplayKeyIsAccepted()
    {
        string source =
            "internal sealed class Mode\n{\n"
            + "    private void Run(ApplyReport report)\n    {\n"
            + "        PublishReport(\"Place\", report);\n"
            + "    }\n}\n";
        GuiEnglishAllowList allowList = ParseAllowList(
            "file: " + GuiEnglishScanner.OperationDisplayKeySource,
            "Place");

        Assert.Empty(GuiEnglishScanner.EvaluateReportAuthoring(Sources(
            ("Blasphemous.EditorMode/EditorMode.cs", source)), allowList));
    }

    [Fact]
    public void AnUnkeyedOperationLiteralIsAViolationNamingFileLineAndLiteral()
    {
        string source =
            "internal sealed class Mode\n{\n"
            + "    private void Run(ApplyReport report)\n    {\n"
            + "        PublishReport(\"Place Object\", report);\n"
            + "    }\n}\n";
        GuiEnglishAllowList allowList = ParseAllowList(
            "file: " + GuiEnglishScanner.OperationDisplayKeySource,
            "Place");

        IReadOnlyList<GuiEnglishViolation> violations = GuiEnglishScanner.EvaluateReportAuthoring(
            Sources(("Blasphemous.EditorMode/EditorMode.cs", source)),
            allowList);

        GuiEnglishViolation violation = Assert.Single(
            violations,
            item => item.Kind == GuiEnglishViolationKind.UnkeyedOperationLiteral);
        Assert.Equal("Blasphemous.EditorMode/EditorMode.cs", violation.File);
        Assert.Equal(5, violation.Line);
        Assert.Equal("Place Object", violation.Literal);
        Assert.Contains("Place Object", violation.Message);
        Assert.Contains(":5", violation.Message);
    }

    [Fact]
    public void AReintroducedOperationDisplayNameFailsTheGate()
    {
        string source =
            "internal sealed class Mode\n{\n"
            + "    private void Run(ApplyReport report)\n    {\n"
            + "        PublishReport(\"Clear preview\", report);\n"
            + "    }\n}\n";
        GuiEnglishAllowList allowList = ParseAllowList(
            "file: " + GuiEnglishScanner.OperationDisplayKeySource,
            "Clear preview");

        Assert.Empty(GuiEnglishScanner.EvaluateReportAuthoring(
            Sources(("Blasphemous.EditorMode/EditorMode.cs", source)),
            allowList));

        string reintroduced = source.Replace(
            "\"Clear preview\"",
            "\"Clear the preview\"");
        IReadOnlyList<GuiEnglishViolation> violations = GuiEnglishScanner.EvaluateReportAuthoring(
            Sources(("Blasphemous.EditorMode/EditorMode.cs", reintroduced)),
            allowList);

        GuiEnglishViolation violation = Assert.Single(
            violations,
            item => item.Kind == GuiEnglishViolationKind.UnkeyedOperationLiteral);
        Assert.Equal("Clear the preview", violation.Literal);
        Assert.Equal(5, violation.Line);
    }

    [Fact]
    public void AnOperationLiteralInsideAConditionalIsChecked()
    {
        string source =
            "internal sealed class Mode\n{\n"
            + "    private void Run(bool pick, ApplyReport report)\n    {\n"
            + "        PublishReport(pick ? \"Pick candidate\" : \"Select candidate\", report);\n"
            + "    }\n}\n";
        GuiEnglishAllowList allowList = ParseAllowList(
            "file: " + GuiEnglishScanner.OperationDisplayKeySource,
            "Pick candidate");

        IReadOnlyList<GuiEnglishViolation> violations = GuiEnglishScanner.EvaluateReportAuthoring(
            Sources(("Blasphemous.EditorMode/EditorMode.cs", source)),
            allowList);

        GuiEnglishViolation violation = Assert.Single(
            violations,
            item => item.Kind == GuiEnglishViolationKind.UnkeyedOperationLiteral);
        Assert.Equal("Select candidate", violation.Literal);
    }

    [Fact]
    public void AnEnglishReportMessageBodyIsAViolationNamingFileLineAndLiteral()
    {
        string source =
            "internal sealed class Mode\n{\n"
            + "    private void Run(ApplyReport report)\n    {\n"
            + "        report.Error(ReportCodes.RoomRequired, \"cursor\", \"English body\");\n"
            + "    }\n}\n";

        IReadOnlyList<GuiEnglishViolation> violations = GuiEnglishScanner.EvaluateReportAuthoring(
            Sources(("Blasphemous.EditorMode/EditorMode.cs", source)),
            ParseAllowList([]));

        GuiEnglishViolation violation = Assert.Single(
            violations,
            item => item.Kind == GuiEnglishViolationKind.UnkeyedReportMessage);
        Assert.Equal("Blasphemous.EditorMode/EditorMode.cs", violation.File);
        Assert.Equal(5, violation.Line);
        Assert.Equal("English body", violation.Literal);
        Assert.Contains("Error", violation.Message);
    }

    [Fact]
    public void AKeyedReportMessageBodyIsAccepted()
    {
        string source =
            "internal sealed class Mode\n{\n"
            + "    private void Run(ApplyReport report)\n    {\n"
            + "        report.ErrorKey(ReportCodes.RoomRequired, \"cursor\", \"English log text\", "
            + "LocalizationKeys.ReportMessageNoEditableOverlay);\n"
            + "    }\n}\n";

        Assert.Empty(GuiEnglishScanner.EvaluateReportAuthoring(
            Sources(("Blasphemous.EditorMode/EditorMode.cs", source)),
            ParseAllowList([])));
    }

    [Fact]
    public void AVariableReportMessageBodyMustBeInventoried()
    {
        string source =
            "internal sealed class Mode\n{\n"
            + "    private void Run(ApplyReport report, string error)\n    {\n"
            + "        report.Error(ReportCodes.RuntimeCreateFailed, \"cursor\", error);\n"
            + "    }\n}\n";

        IReadOnlyList<GuiEnglishViolation> violations = GuiEnglishScanner.EvaluateReportAuthoring(
            Sources(("Blasphemous.EditorMode/EditorMode.cs", source)),
            ParseAllowList([]),
            ParseInventory([]));

        GuiEnglishViolation violation = Assert.Single(
            violations,
            item => item.Kind == GuiEnglishViolationKind.UninventoriedReportBody);
        Assert.Equal("Blasphemous.EditorMode/EditorMode.cs", violation.File);
        Assert.Equal(5, violation.Line);
        Assert.Equal("error", violation.Literal);
        Assert.Contains("Run", violation.Message);
        Assert.Contains("error", violation.Message);
        Assert.Contains("gui-english-unkeyed-report-bodies.txt", violation.Message);
    }

    [Fact]
    public void AnInventoriedVariableReportMessageBodyIsAccepted()
    {
        string source =
            "internal sealed class Mode\n{\n"
            + "    private void Run(ApplyReport report, string error)\n    {\n"
            + "        report.Error(ReportCodes.RuntimeCreateFailed, \"cursor\", error);\n"
            + "    }\n}\n";

        Assert.Empty(GuiEnglishScanner.EvaluateReportAuthoring(
            Sources(("Blasphemous.EditorMode/EditorMode.cs", source)),
            ParseAllowList([]),
            ParseInventory(
                "file: Blasphemous.EditorMode/EditorMode.cs",
                "member: Run",
                "body: error",
                "reason: pure-logic error: the variable carries a validation result.")));
    }

    [Fact]
    public void AStaleUnkeyedReportBodyEntryIsAViolation()
    {
        string source =
            "internal sealed class Mode\n{\n"
            + "    private void Run(ApplyReport report, string error)\n    {\n"
            + "        report.Error(ReportCodes.RuntimeCreateFailed, \"cursor\", error);\n"
            + "    }\n}\n";

        IReadOnlyList<GuiEnglishViolation> violations = GuiEnglishScanner.EvaluateReportAuthoring(
            Sources(("Blasphemous.EditorMode/EditorMode.cs", source)),
            ParseAllowList([]),
            ParseInventory(
                "file: Blasphemous.EditorMode/EditorMode.cs",
                "member: Run",
                "body: failure",
                "reason: pure-logic error: the variable carries a validation result."));

        GuiEnglishViolation stale = Assert.Single(
            violations,
            item => item.Kind == GuiEnglishViolationKind.StaleUnkeyedReportEntry);
        Assert.Equal("Blasphemous.EditorMode/EditorMode.cs", stale.File);
        Assert.Equal(2, stale.Line);
        Assert.Contains("failure", stale.Message);
        Assert.Contains("no longer matches", stale.Message);
        Assert.Single(
            violations,
            item => item.Kind == GuiEnglishViolationKind.UninventoriedReportBody);
    }

    [Fact]
    public void AChangedReportBodyMakesTheOldEntryStaleAndTheNewBodyUninventoried()
    {
        string source =
            "internal sealed class Mode\n{\n"
            + "    private void Run(ApplyReport report, string error)\n    {\n"
            + "        report.Error(ReportCodes.RuntimeCreateFailed, \"cursor\", error);\n"
            + "    }\n}\n";

        IReadOnlyList<GuiEnglishViolation> violations = GuiEnglishScanner.EvaluateReportAuthoring(
            Sources(("Blasphemous.EditorMode/EditorMode.cs", source)),
            ParseAllowList([]),
            ParseInventory(
                "file: Blasphemous.EditorMode/EditorMode.cs",
                "member: Run",
                "body: cause",
                "reason: runtime text: the variable carries a runtime diagnostic."));

        Assert.Contains(
            violations,
            item => item.Kind == GuiEnglishViolationKind.StaleUnkeyedReportEntry);
        GuiEnglishViolation unkeyed = Assert.Single(
            violations,
            item => item.Kind == GuiEnglishViolationKind.UninventoriedReportBody);
        Assert.Equal("error", unkeyed.Literal);
    }

    [Fact]
    public void ALineShiftAndReformattedMessageDoNotMakeAReportBodyEntryStale()
    {
        string source =
            "internal sealed class Mode\n{\n"
            + "    private void Run(ApplyReport report, string error)\n    {\n"
            + "        report.Error(ReportCodes.RuntimeCreateFailed, \"cursor\", error);\n"
            + "    }\n}\n";
        string shifted = source
            .Replace(
                "    private void Run",
                "    // This comment and the blank line shift every line number.\n\n"
                + "    private void Run")
            .Replace(
                "        report.Error(ReportCodes.RuntimeCreateFailed, \"cursor\", error);",
                "        report.Error(\n"
                + "            ReportCodes.RuntimeCreateFailed,\n"
                + "            \"cursor\",\n"
                + "            /* detail */ error);");

        Assert.Empty(GuiEnglishScanner.EvaluateReportAuthoring(
            Sources(("Blasphemous.EditorMode/EditorMode.cs", shifted)),
            ParseAllowList([]),
            ParseInventory(
                "file: Blasphemous.EditorMode/EditorMode.cs",
                "member: Run",
                "body: error",
                "reason: pure-logic error: the variable carries a validation result.")));
    }

    [Fact]
    public void AMemberNameIsPartOfTheReportBodyIdentity()
    {
        string source =
            "internal sealed class Mode\n{\n"
            + "    private void Run(ApplyReport report, string error)\n    {\n"
            + "        report.Error(ReportCodes.RuntimeCreateFailed, \"cursor\", error);\n"
            + "    }\n\n"
            + "    private void Reset(ApplyReport report, string error)\n    {\n"
            + "        report.Error(ReportCodes.RuntimeCreateFailed, \"cursor\", error);\n"
            + "    }\n}\n";

        IReadOnlyList<GuiEnglishViolation> violations = GuiEnglishScanner.EvaluateReportAuthoring(
            Sources(("Blasphemous.EditorMode/EditorMode.cs", source)),
            ParseAllowList([]),
            ParseInventory(
                "file: Blasphemous.EditorMode/EditorMode.cs",
                "member: Run",
                "body: error",
                "reason: pure-logic error: the variable carries a validation result."));

        GuiEnglishViolation unkeyed = Assert.Single(
            violations,
            item => item.Kind == GuiEnglishViolationKind.UninventoriedReportBody);
        Assert.Contains("Reset", unkeyed.Message);
        Assert.DoesNotContain(
            violations,
            item => item.Kind == GuiEnglishViolationKind.StaleUnkeyedReportEntry);
    }

    [Fact]
    public void ARepeatedBodyInOneMemberRequiresItsOwnOccurrenceEntry()
    {
        string source =
            "internal sealed class Mode\n{\n"
            + "    private void Run(ApplyReport report, string error)\n    {\n"
            + "        report.Error(ReportCodes.RuntimeCreateFailed, \"cursor\", error);\n"
            + "        report.Error(ReportCodes.RuntimeCreateFailed, \"other\", error);\n"
            + "    }\n}\n";

        IReadOnlyList<GuiEnglishViolation> firstOnly = GuiEnglishScanner.EvaluateReportAuthoring(
            Sources(("Blasphemous.EditorMode/EditorMode.cs", source)),
            ParseAllowList([]),
            ParseInventory(
                "file: Blasphemous.EditorMode/EditorMode.cs",
                "member: Run",
                "body: error",
                "reason: pure-logic error: the variable carries a validation result."));
        GuiEnglishViolation unkeyed = Assert.Single(
            firstOnly,
            item => item.Kind == GuiEnglishViolationKind.UninventoriedReportBody);
        Assert.Contains("occurrence 2", unkeyed.Message);

        Assert.Empty(GuiEnglishScanner.EvaluateReportAuthoring(
            Sources(("Blasphemous.EditorMode/EditorMode.cs", source)),
            ParseAllowList([]),
            ParseInventory(
                "file: Blasphemous.EditorMode/EditorMode.cs",
                "member: Run",
                "body: error",
                "occurrence: 1",
                "reason: pure-logic error: the first site carries a validation result.",
                "member: Run",
                "body: error",
                "occurrence: 2",
                "reason: pure-logic error: the second site carries the same validation result.")));
    }

    [Fact]
    public void AReportBodyInventoryEntryCannotCoverALiteralBody()
    {
        string source =
            "internal sealed class Mode\n{\n"
            + "    private void Run(ApplyReport report)\n    {\n"
            + "        report.Error(ReportCodes.RuntimeCreateFailed, \"cursor\", \"English body\");\n"
            + "    }\n}\n";

        IReadOnlyList<GuiEnglishViolation> violations = GuiEnglishScanner.EvaluateReportAuthoring(
            Sources(("Blasphemous.EditorMode/EditorMode.cs", source)),
            ParseAllowList([]),
            ParseInventory(
                "file: Blasphemous.EditorMode/EditorMode.cs",
                "member: Run",
                "body: \"English body\"",
                "reason: pure-logic error: this tries to justify editor prose."));

        Assert.Single(
            violations,
            item => item.Kind == GuiEnglishViolationKind.UnkeyedReportMessage);
        Assert.Single(
            violations,
            item => item.Kind == GuiEnglishViolationKind.StaleUnkeyedReportEntry);
    }

    [Fact]
    public void AnUnkeyedReportInventoryReasonMustNameItsCategory()
    {
        string source =
            "internal sealed class Mode\n{\n"
            + "    private void Run(ApplyReport report, string error)\n    {\n"
            + "        report.Error(ReportCodes.RuntimeCreateFailed, \"cursor\", error);\n"
            + "    }\n}\n";

        IReadOnlyList<GuiEnglishViolation> violations = GuiEnglishScanner.EvaluateReportAuthoring(
            Sources(("Blasphemous.EditorMode/EditorMode.cs", source)),
            ParseAllowList([]),
            ParseInventory(
                "file: Blasphemous.EditorMode/EditorMode.cs",
                "member: Run",
                "body: error",
                "reason: editor prose: this is not one of the three categories."));

        GuiEnglishViolation malformed = Assert.Single(
            violations,
            item => item.Kind == GuiEnglishViolationKind.MalformedUnkeyedReportInventory);
        Assert.Contains("framework diagnostic", malformed.Message);
        Assert.Contains("pure-logic error", malformed.Message);
        Assert.Contains("runtime text", malformed.Message);
    }

    [Fact]
    public void ANamedMessageArgumentUsesTheSameInventoryIdentity()
    {
        string source =
            "internal sealed class Mode\n{\n"
            + "    private void Run(ApplyReport report, string error)\n    {\n"
            + "        report.Error(ReportCodes.RuntimeCreateFailed, \"cursor\", message: error);\n"
            + "    }\n}\n";

        Assert.Empty(GuiEnglishScanner.EvaluateReportAuthoring(
            Sources(("Blasphemous.EditorMode/EditorMode.cs", source)),
            ParseAllowList([]),
            ParseInventory(
                "file: Blasphemous.EditorMode/EditorMode.cs",
                "member: Run",
                "body: error",
                "reason: pure-logic error: the variable carries a validation result.")));
    }

    [Fact]
    public void ARequireAdditionsPageLiteralWithoutADisplayKeyIsAViolation()
    {
        string source =
            "internal sealed class Mode\n{\n"
            + "    private void Run()\n    {\n"
            + "        if (!RequireAdditionsPage(\"Frobnicate\"))\n"
            + "            return;\n"
            + "    }\n}\n";
        GuiEnglishAllowList allowList = ParseAllowList(
            "file: " + GuiEnglishScanner.OperationDisplayKeySource,
            "Place");

        IReadOnlyList<GuiEnglishViolation> violations = GuiEnglishScanner.EvaluateReportAuthoring(
            Sources(("Blasphemous.EditorMode/EditorMode.cs", source)),
            allowList,
            ParseInventory([]));

        GuiEnglishViolation violation = Assert.Single(
            violations,
            item => item.Kind == GuiEnglishViolationKind.UnkeyedOperationLiteral);
        Assert.Equal("Blasphemous.EditorMode/EditorMode.cs", violation.File);
        Assert.Equal(5, violation.Line);
        Assert.Equal("Frobnicate", violation.Literal);
        Assert.Contains("RequireAdditionsPage", violation.Message);
    }

    [Fact]
    public void ARequireAdditionsPageLiteralWithADisplayKeyIsAccepted()
    {
        string source =
            "internal sealed class Mode\n{\n"
            + "    private void Run()\n    {\n"
            + "        if (!RequireAdditionsPage(\"Place\"))\n"
            + "            return;\n"
            + "    }\n}\n";
        GuiEnglishAllowList allowList = ParseAllowList(
            "file: " + GuiEnglishScanner.OperationDisplayKeySource,
            "Place");

        Assert.Empty(GuiEnglishScanner.EvaluateReportAuthoring(
            Sources(("Blasphemous.EditorMode/EditorMode.cs", source)),
            allowList,
            ParseInventory([])));
    }

    [Fact]
    public void ATryPickPlacementLiteralInAConditionIsAViolation()
    {
        string source =
            "internal sealed class Mode\n{\n"
            + "    private void Run(bool pick)\n    {\n"
            + "        if (!TryPickPlacement(pick, \"Frobnicate\"))\n"
            + "            return;\n"
            + "    }\n}\n";
        GuiEnglishAllowList allowList = ParseAllowList(
            "file: " + GuiEnglishScanner.OperationDisplayKeySource,
            "Pick");

        IReadOnlyList<GuiEnglishViolation> violations = GuiEnglishScanner.EvaluateReportAuthoring(
            Sources(("Blasphemous.EditorMode/EditorMode.cs", source)),
            allowList,
            ParseInventory([]));

        GuiEnglishViolation violation = Assert.Single(
            violations,
            item => item.Kind == GuiEnglishViolationKind.UnkeyedOperationLiteral);
        Assert.Equal("Blasphemous.EditorMode/EditorMode.cs", violation.File);
        Assert.Equal(5, violation.Line);
        Assert.Equal("Frobnicate", violation.Literal);
        Assert.Contains("TryPickPlacement", violation.Message);
    }

    [Fact]
    public void AnOperationLiteralNestedInAPublishReportArgumentIsCheckedOnce()
    {
        string source =
            "internal sealed class Mode\n{\n"
            + "    private void Run(bool ready, ApplyReport report)\n    {\n"
            + "        PublishReport(ready ? RequireAdditionsPage(\"Frobnicate\") ? \"Place\" : \"Pick\" : \"Copy\", report);\n"
            + "    }\n}\n";
        GuiEnglishAllowList allowList = ParseAllowList(
            "file: " + GuiEnglishScanner.OperationDisplayKeySource,
            "Place",
            "Pick",
            "Copy");

        IReadOnlyList<GuiEnglishViolation> violations = GuiEnglishScanner.EvaluateReportAuthoring(
            Sources(("Blasphemous.EditorMode/EditorMode.cs", source)),
            allowList,
            ParseInventory([]));

        GuiEnglishViolation violation = Assert.Single(violations);
        Assert.Equal(GuiEnglishViolationKind.UnkeyedOperationLiteral, violation.Kind);
        Assert.Equal("Frobnicate", violation.Literal);
        Assert.Contains("PublishReport", violation.Message);
    }

    [Fact]
    public void ControlFlowKeywordsDoNotSwallowNestedInvocations()
    {
        string source =
            "internal sealed class Mode\n{\n"
            + "    private void Run()\n    {\n"
            + "        if (Guard(\"if\")) { }\n"
            + "        while (Guard(\"while\")) { }\n"
            + "        for (int i = 0; Guard(\"for\"); i++) { }\n"
            + "        foreach (int item in GuardItems(\"foreach\")) { }\n"
            + "        switch (Guard(\"switch\")) { default: break; }\n"
            + "        using (GuardResource(\"using\")) { }\n"
            + "        lock (GuardLock(\"lock\")) { }\n"
            + "        try { } catch (System.Exception) when (Guard(\"when\")) { }\n"
            + "        fixed (int* value = GuardPointer(\"fixed\")) { }\n"
            + "    }\n}\n";

        IReadOnlyList<SourceInvocation> invocations = GuiEnglishScanner.ScanInvocations(source);

        Assert.DoesNotContain(
            invocations,
            item => item.MethodName == "if"
                || item.MethodName == "while"
                || item.MethodName == "for"
                || item.MethodName == "foreach"
                || item.MethodName == "switch"
                || item.MethodName == "using"
                || item.MethodName == "lock"
                || item.MethodName == "catch"
                || item.MethodName == "fixed"
                || item.MethodName == "when");
        Assert.Contains(invocations, item => item.MethodName == "Guard" && item.Line == 5);
        Assert.Contains(invocations, item => item.MethodName == "GuardItems" && item.Line == 8);
        Assert.Contains(invocations, item => item.MethodName == "GuardResource" && item.Line == 10);
        Assert.Contains(invocations, item => item.MethodName == "GuardLock" && item.Line == 11);
        Assert.Contains(invocations, item => item.MethodName == "Guard" && item.Line == 12);
        Assert.Contains(invocations, item => item.MethodName == "GuardPointer" && item.Line == 13);
    }

    [Fact]
    public void ALoggerCallIsNotAReportEntry()
    {
        string source =
            "internal sealed class Mode\n{\n"
            + "    private void Run()\n    {\n"
            + "        ModLog.Error(\"English log text\");\n"
            + "    }\n}\n";

        Assert.Empty(GuiEnglishScanner.EvaluateReportAuthoring(
            Sources(("Blasphemous.EditorMode/EditorMode.cs", source)),
            ParseAllowList([])));
    }

    [Fact]
    public void AnInfoBodyLiteralIsAcceptedBecauseInfoIsNeverDrawn()
    {
        string source =
            "internal sealed class Mode\n{\n"
            + "    private void Run(ApplyReport report)\n    {\n"
            + "        report.Info(ReportCodes.PreviewDisposed, \"preview\", \"Log-only text\");\n"
            + "    }\n}\n";

        Assert.Empty(GuiEnglishScanner.EvaluateReportAuthoring(
            Sources(("Blasphemous.EditorMode/EditorMode.cs", source)),
            ParseAllowList([])));
    }

    [Fact]
    public void TheCurrentProductionTreeHasNoUnkeyedReportText()
    {
        string root = RepositoryRoot();
        List<KeyValuePair<string, string>> sources = [];
        foreach (string file in GuiEnglishScanner.DiscoverProductionFiles(root))
        {
            string path = Path.Combine(root, file.Replace('/', Path.DirectorySeparatorChar));
            sources.Add(new KeyValuePair<string, string>(file, File.ReadAllText(path)));
        }

        UnkeyedReportInventory inventory = ReadInventory();
        IReadOnlyList<GuiEnglishViolation> violations =
            GuiEnglishScanner.EvaluateReportAuthoring(sources, ReadAllowList(), inventory);

        Assert.True(violations.Count == 0, FormatViolations(violations));
        Assert.NotEmpty(inventory.Entries);
    }

    [Fact]
    public void TheCheckedInUnkeyedReportInventoryHasNoParseViolations()
    {
        UnkeyedReportInventory inventory = ReadInventory();

        Assert.True(
            inventory.Violations.Count == 0,
            FormatViolations(inventory.Violations));
        Assert.NotEmpty(inventory.Entries);
        Assert.Contains(
            inventory.Entries,
            entry => entry.ReasonKind == UnkeyedReportReasonKind.FrameworkDiagnostic);
        Assert.Contains(
            inventory.Entries,
            entry => entry.ReasonKind == UnkeyedReportReasonKind.PureLogicError);
        Assert.Contains(
            inventory.Entries,
            entry => entry.ReasonKind == UnkeyedReportReasonKind.RuntimeText);
    }

    [Fact]
    public void AnEnumValuePassedAsAReportArgumentIsAViolationNamingFileLineAndValue()
    {
        string source =
            "internal enum EditorPage\n{\n    Additions\n}\n\n"
            + "internal sealed class Mode\n{\n"
            + "    private void Run(ApplyReport report)\n    {\n"
            + "        report.WarningKey(ReportCodes.PageCommand, \"page\", \"body\", "
            + "LocalizationKeys.ReportMessagePageCommandUnavailable, EditorPage.Additions);\n"
            + "    }\n}\n";

        IReadOnlyList<GuiEnglishViolation> violations = EvaluateReportArguments(
            ParseAllowList([]),
            ("Blasphemous.EditorMode/EditorMode.cs", source));

        GuiEnglishViolation violation = Assert.Single(
            violations,
            item => item.Kind == GuiEnglishViolationKind.UntranslatedReportArgument);
        Assert.Equal("Blasphemous.EditorMode/EditorMode.cs", violation.File);
        Assert.Equal(10, violation.Line);
        Assert.Equal("EditorPage.Additions", violation.Literal);
        Assert.Contains("EditorPage.Additions", violation.Message);
        Assert.Contains("WarningKey", violation.Message);
        Assert.Contains(":10", violation.Message);
    }

    [Fact]
    public void AnEnumValueDeclaredInAnotherSourceIsStillAViolation()
    {
        string enumSource =
            "internal enum OriginalObjectProvenance\n{\n    LevelFramework\n}\n";
        string callSource =
            "internal sealed class Mode\n{\n"
            + "    private void Run(ApplyReport report)\n    {\n"
            + "        report.WarningKey(ReportCodes.PageCommand, \"page\", \"body\", "
            + "LocalizationKeys.ReportMessagePageCommandUnavailable, "
            + "OriginalObjectProvenance.LevelFramework);\n"
            + "    }\n}\n";

        GuiEnglishViolation violation = Assert.Single(EvaluateReportArguments(
            ParseAllowList([]),
            ("Blasphemous.EditorMode/Editing/OriginalObjectCatalog.cs", enumSource),
            ("Blasphemous.EditorMode/EditorMode.cs", callSource)));

        Assert.Equal("Blasphemous.EditorMode/EditorMode.cs", violation.File);
        Assert.Equal(5, violation.Line);
        Assert.Equal("OriginalObjectProvenance.LevelFramework", violation.Literal);
    }

    [Fact]
    public void AnEnumCastPassedAsAReportArgumentIsAViolation()
    {
        string source =
            "internal enum EditorPage\n{\n    Additions\n}\n\n"
            + "internal sealed class Mode\n{\n"
            + "    private void Run(ApplyReport report, object value)\n    {\n"
            + "        report.ErrorKey(ReportCodes.PageCommand, \"page\", \"body\", "
            + "LocalizationKeys.ReportMessagePageCommandUnavailable, (EditorPage)value);\n"
            + "    }\n}\n";

        GuiEnglishViolation violation = Assert.Single(EvaluateReportArguments(
            ParseAllowList([]),
            ("Blasphemous.EditorMode/EditorMode.cs", source)));

        Assert.Equal(GuiEnglishViolationKind.UntranslatedReportArgument, violation.Kind);
        Assert.Equal(10, violation.Line);
        Assert.Equal("(EditorPage)", violation.Literal);
        Assert.Contains("ErrorKey", violation.Message);
    }

    [Fact]
    public void AnEnumTypedMemberPassedAsAReportArgumentIsAViolation()
    {
        string source =
            "internal enum OriginalObjectProvenance\n{\n    Baseline\n}\n\n"
            + "internal sealed class Entry\n{\n"
            + "    internal OriginalObjectProvenance Provenance { get; }\n}\n\n"
            + "internal sealed class Mode\n{\n"
            + "    private void Run(ApplyReport report, Entry entry)\n    {\n"
            + "        report.WarningKey(ReportCodes.PageCommand, \"page\", \"body\", "
            + "LocalizationKeys.ReportMessagePageCommandUnavailable, entry.Provenance);\n"
            + "    }\n}\n";

        GuiEnglishViolation violation = Assert.Single(EvaluateReportArguments(
            ParseAllowList([]),
            ("Blasphemous.EditorMode/EditorMode.cs", source)));

        Assert.Equal(15, violation.Line);
        Assert.Equal("entry.Provenance", violation.Literal);
        Assert.Contains("entry.Provenance", violation.Message);
    }

    [Fact]
    public void AnEnumToStringPassedAsAReportArgumentIsAViolation()
    {
        string source =
            "internal enum EditorPage\n{\n    Additions\n}\n\n"
            + "internal sealed class Mode\n{\n"
            + "    private EditorPage ActivePage { get; }\n\n"
            + "    private void Run(ApplyReport report)\n    {\n"
            + "        report.WarningKey(ReportCodes.PageCommand, \"page\", \"body\", "
            + "LocalizationKeys.ReportMessagePageCommandUnavailable, ActivePage.ToString());\n"
            + "    }\n}\n";

        GuiEnglishViolation violation = Assert.Single(EvaluateReportArguments(
            ParseAllowList([]),
            ("Blasphemous.EditorMode/EditorMode.cs", source)));

        Assert.Equal(12, violation.Line);
        Assert.Equal("ActivePage", violation.Literal);
        Assert.Contains("Enum text argument 'ActivePage'", violation.Message);
    }

    [Fact]
    public void AConcatenatedEnumPassedAsAReportArgumentIsAViolation()
    {
        string source =
            "internal enum EditorPage\n{\n    Additions\n}\n\n"
            + "internal sealed class Mode\n{\n"
            + "    private EditorPage ActivePage { get; }\n\n"
            + "    private void Run(ApplyReport report)\n    {\n"
            + "        report.WarningKey(ReportCodes.PageCommand, \"page\", \"body\", "
            + "LocalizationKeys.ReportMessagePageCommandUnavailable, \"Page: \" + ActivePage);\n"
            + "    }\n}\n";

        GuiEnglishViolation violation = Assert.Single(EvaluateReportArguments(
            ParseAllowList([]),
            ("Blasphemous.EditorMode/EditorMode.cs", source)));

        Assert.Equal(12, violation.Line);
        Assert.Equal("ActivePage", violation.Literal);
        Assert.Contains("Enum text argument 'ActivePage'", violation.Message);
    }

    [Fact]
    public void AnInterpolatedEnumPassedAsAReportArgumentIsAViolation()
    {
        string source =
            "internal enum EditorPage\n{\n    Additions\n}\n\n"
            + "internal sealed class Mode\n{\n"
            + "    private EditorPage ActivePage { get; }\n\n"
            + "    private void Run(ApplyReport report)\n    {\n"
            + "        report.WarningKey(ReportCodes.PageCommand, \"page\", \"body\", "
            + "LocalizationKeys.ReportMessagePageCommandUnavailable, $\"{ActivePage}\");\n"
            + "    }\n}\n";

        GuiEnglishViolation violation = Assert.Single(EvaluateReportArguments(
            ParseAllowList([]),
            ("Blasphemous.EditorMode/EditorMode.cs", source)));

        Assert.Equal(12, violation.Line);
        Assert.Equal("ActivePage", violation.Literal);
        Assert.Contains("Enum text argument 'ActivePage'", violation.Message);
    }

    [Fact]
    public void AStableOperationLiteralPassedAsAReportArgumentIsAViolation()
    {
        string source =
            "internal sealed class Mode\n{\n"
            + "    private void Run(ApplyReport report)\n    {\n"
            + "        report.WarningKey(ReportCodes.PageCommand, \"page\", \"body\", "
            + "LocalizationKeys.ReportMessagePageCommandUnavailable, \"Delete Original Object\");\n"
            + "    }\n}\n";
        GuiEnglishAllowList allowList = ParseAllowList(
            "file: " + GuiEnglishScanner.OperationDisplayKeySource,
            "Delete Original Object");

        GuiEnglishViolation violation = Assert.Single(EvaluateReportArguments(
            allowList,
            ("Blasphemous.EditorMode/EditorMode.cs", source)));

        Assert.Equal(GuiEnglishViolationKind.UntranslatedReportArgument, violation.Kind);
        Assert.Equal(5, violation.Line);
        Assert.Equal("Delete Original Object", violation.Literal);
        Assert.Equal(
            "Operation literal 'Delete Original Object' at Blasphemous.EditorMode/EditorMode.cs:5"
            + " is passed to WarningKey as a template argument. Pass its display name as "
            + "ReportTextArgument.Operation so the translated sentence never formats the id.",
            violation.Message);
    }

    [Fact]
    public void AConcatenatedStableOperationIdPassedAsAReportArgumentIsAViolation()
    {
        string source =
            "internal sealed class Mode\n{\n"
            + "    private void Run(ApplyReport report)\n    {\n"
            + "        report.WarningKey(ReportCodes.PageCommand, \"page\", \"body\", "
            + "LocalizationKeys.ReportMessagePageCommandUnavailable, "
            + "\"Delete Original \" + \"Object\");\n"
            + "    }\n}\n";
        GuiEnglishAllowList allowList = ParseAllowList(
            "file: " + GuiEnglishScanner.OperationDisplayKeySource,
            "Delete Original Object");

        GuiEnglishViolation violation = Assert.Single(EvaluateReportArguments(
            allowList,
            ("Blasphemous.EditorMode/EditorMode.cs", source)));

        Assert.Equal(5, violation.Line);
        Assert.Equal("Delete Original Object", violation.Literal);
        Assert.Contains("Operation literal 'Delete Original Object'", violation.Message);
    }

    [Fact]
    public void AReportTextArgumentIsAcceptedAsADrawnArgument()
    {
        string source =
            "internal enum EditorPage\n{\n    Additions\n}\n\n"
            + "internal static class Names\n{\n"
            + "    internal static ReportTextArgument DrawnName(EditorPage page)\n    {\n"
            + "        return ReportTextArgument.Keyed(null);\n    }\n}\n\n"
            + "internal sealed class Mode\n{\n"
            + "    private void Run(ApplyReport report)\n    {\n"
            + "        report.WarningKey(\n"
            + "            ReportCodes.PageCommand,\n"
            + "            \"page\",\n"
            + "            \"body\",\n"
            + "            LocalizationKeys.ReportMessagePageCommandUnavailable,\n"
            + "            ReportTextArgument.Operation(\"Undo\"),\n"
            + "            ReportTextArgument.Page(EditorPage.Additions),\n"
            + "            ReportTextArgument.Keyed(LocalizationKeys.ReportMessagePageCommandUnavailable),\n"
            + "            Names.DrawnName(EditorPage.Additions));\n"
            + "    }\n}\n";
        GuiEnglishAllowList allowList = ParseAllowList(
            "file: " + GuiEnglishScanner.OperationDisplayKeySource,
            "Undo");

        Assert.Empty(EvaluateReportArguments(
            allowList,
            ("Blasphemous.EditorMode/EditorMode.cs", source)));
    }

    [Fact]
    public void AuthoredDataArgumentsAreAccepted()
    {
        string source =
            "internal sealed class Mode\n{\n"
            + "    private void Run(\n"
            + "        ApplyReport report,\n"
            + "        string key,\n"
            + "        string kind,\n"
            + "        System.Exception error,\n"
            + "        int count)\n    {\n"
            + "        report.WarningKey(ReportCodes.PageCommand, \"page\", \"body\", "
            + "LocalizationKeys.ReportMessagePageCommandUnavailable, kind, error.Message, "
            + "count, key);\n"
            + "    }\n}\n";

        Assert.Empty(EvaluateReportArguments(
            ParseAllowList([]),
            ("Blasphemous.EditorMode/EditorMode.cs", source)));
    }

    [Fact]
    public void AKeyedReportCallWithNoTemplateArgumentsIsAccepted()
    {
        string source =
            "internal sealed class Mode\n{\n"
            + "    private void Run(ApplyReport report)\n    {\n"
            + "        report.WarningKey(ReportCodes.PageCommand, \"page\", \"body\", "
            + "LocalizationKeys.ReportMessagePageCommandUnavailable);\n"
            + "        report.ErrorKey(ReportCodes.PageCommand, \"page\", \"body\", false, "
            + "LocalizationKeys.ReportMessagePageCommandUnavailable);\n"
            + "        report.InfoKey(ReportCodes.PageCommand, \"page\", \"body\", "
            + "LocalizationKeys.ReportMessagePageCommandUnavailable);\n"
            + "    }\n}\n";

        Assert.Empty(EvaluateReportArguments(
            ParseAllowList([]),
            ("Blasphemous.EditorMode/EditorMode.cs", source)));
    }

    [Fact]
    public void AParamsArrayPassedPositionallyIsCheckedElementByElement()
    {
        string source =
            "internal sealed class Mode\n{\n"
            + "    private void Run(ApplyReport report)\n    {\n"
            + "        report.WarningKey(\n"
            + "            ReportCodes.PageCommand,\n"
            + "            \"page\",\n"
            + "            \"body\",\n"
            + "            LocalizationKeys.ReportMessagePageCommandUnavailable,\n"
            + "            new object[] { \"Delete Original Object\", 3 });\n"
            + "    }\n}\n";
        GuiEnglishAllowList allowList = ParseAllowList(
            "file: " + GuiEnglishScanner.OperationDisplayKeySource,
            "Delete Original Object");

        GuiEnglishViolation violation = Assert.Single(EvaluateReportArguments(
            allowList,
            ("Blasphemous.EditorMode/EditorMode.cs", source)));

        Assert.Equal(10, violation.Line);
        Assert.Equal("Delete Original Object", violation.Literal);
        Assert.Contains("Operation literal 'Delete Original Object'", violation.Message);
    }

    [Fact]
    public void ANamedMessageArgumentsArrayIsCheckedElementByElement()
    {
        string source =
            "internal sealed class Mode\n{\n"
            + "    private void Run(ApplyReport report)\n    {\n"
            + "        report.WarningKey(\n"
            + "            ReportCodes.PageCommand,\n"
            + "            \"page\",\n"
            + "            \"body\",\n"
            + "            LocalizationKeys.ReportMessagePageCommandUnavailable,\n"
            + "            messageArguments: new object[] { \"Delete Original Object\", 3 });\n"
            + "    }\n}\n";
        GuiEnglishAllowList allowList = ParseAllowList(
            "file: " + GuiEnglishScanner.OperationDisplayKeySource,
            "Delete Original Object");

        GuiEnglishViolation violation = Assert.Single(EvaluateReportArguments(
            allowList,
            ("Blasphemous.EditorMode/EditorMode.cs", source)));

        Assert.Equal(10, violation.Line);
        Assert.Equal("Delete Original Object", violation.Literal);
    }

    [Fact]
    public void CommentsAndStringBodiesInsideAReportCallDoNotConfuseTheRule()
    {
        string source =
            "internal sealed class Mode\n{\n"
            + "    private void Run(ApplyReport report, string key, string sample)\n    {\n"
            + "        // report.WarningKey(ReportCodes.PageCommand, \"page\", \"body\", "
            + "LocalizationKeys.ReportMessagePageCommandUnavailable, \"Delete Original Object\");\n"
            + "        report.WarningKey(ReportCodes.PageCommand, \"page\", \"body\", "
            + "LocalizationKeys.ReportMessagePageCommandUnavailable, key, sample, "
            + "\"EditorPage.Additions is text, not code\");\n"
            + "    }\n}\n";
        GuiEnglishAllowList allowList = ParseAllowList(
            "file: " + GuiEnglishScanner.OperationDisplayKeySource,
            "Delete Original Object");

        Assert.Empty(EvaluateReportArguments(
            allowList,
            ("Blasphemous.EditorMode/EditorMode.cs", source)));
    }

    [Fact]
    public void OnlyArgumentsAfterTheMessageKeyAreInspected()
    {
        string source =
            "internal enum EditorPage\n{\n    Additions\n}\n\n"
            + "internal sealed class Mode\n{\n"
            + "    private EditorPage ActivePage { get; }\n\n"
            + "    private void Run(ApplyReport report)\n    {\n"
            + "        report.WarningKey(ReportCodes.PageCommand, ActivePage.ToString(), "
            + "\"body\", LocalizationKeys.ReportMessagePageCommandUnavailable);\n"
            + "    }\n}\n";

        Assert.Empty(EvaluateReportArguments(
            ParseAllowList([]),
            ("Blasphemous.EditorMode/EditorMode.cs", source)));
    }

    [Fact]
    public void TheCurrentProductionTreeHasNoUntranslatedReportArguments()
    {
        string root = RepositoryRoot();
        List<KeyValuePair<string, string>> sources = [];
        foreach (string file in GuiEnglishScanner.DiscoverProductionFiles(root))
        {
            string path = Path.Combine(root, file.Replace('/', Path.DirectorySeparatorChar));
            sources.Add(new KeyValuePair<string, string>(file, File.ReadAllText(path)));
        }

        IReadOnlyList<GuiEnglishViolation> violations =
            GuiEnglishScanner.EvaluateReportArguments(sources, ReadAllowList());

        Assert.True(violations.Count == 0, FormatViolations(violations));
    }

    private static IReadOnlyList<GuiEnglishViolation> EvaluateReportArguments(
        GuiEnglishAllowList allowList,
        params (string Path, string Text)[] sources)
    {
        return GuiEnglishScanner.EvaluateReportArguments(Sources(sources), allowList);
    }

    private static IEnumerable<KeyValuePair<string, string>> Sources(
        params (string Path, string Text)[] sources)
    {
        return sources.Select(source => new KeyValuePair<string, string>(source.Path, source.Text));
    }

    private static GuiEnglishAllowList ReadAllowList()
    {
        return GuiEnglishScanner.ParseAllowList(File.ReadAllLines(AllowListPath()));
    }

    private static string AllowListPath()
    {
        return Path.Combine(
            RepositoryRoot(),
            GuiEnglishScanner.AllowListRelativePath.Replace('/', Path.DirectorySeparatorChar));
    }

    private static UnkeyedReportInventory ReadInventory()
    {
        return GuiEnglishScanner.ParseUnkeyedReportInventory(
            File.ReadAllLines(InventoryPath()));
    }

    private static string InventoryPath()
    {
        return Path.Combine(
            RepositoryRoot(),
            GuiEnglishScanner.UnkeyedReportInventoryRelativePath.Replace(
                '/',
                Path.DirectorySeparatorChar));
    }

    private static UnkeyedReportInventory ParseInventory(params string[] lines)
    {
        return GuiEnglishScanner.ParseUnkeyedReportInventory(lines);
    }

    private static string[] Values(IReadOnlyList<ScannedLiteral> literals)
    {
        return literals.Select(literal => literal.Value).ToArray();
    }

    private static ScannedSource Source(string path, string text)
    {
        return new ScannedSource(path, GuiEnglishScanner.Scan(text));
    }

    private static GuiEnglishAllowList ParseAllowList(params string[] lines)
    {
        return GuiEnglishScanner.ParseAllowList(lines);
    }

    private static string FormatViolations(IReadOnlyList<GuiEnglishViolation> violations)
    {
        return string.Join(Environment.NewLine, violations.Select(violation => violation.Message));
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

    private static LocalizationDocument ShippedLocalization()
    {
        string path = Path.Combine(RepositoryRoot(), "resources", "localization", "Editor Mode.txt");
        Assert.True(File.Exists(path), "The shipped localization file is missing at '" + path + "'.");
        return LocalizationFileParser.Parse(File.ReadAllLines(path));
    }
}