using System.Text;
using System.Text.RegularExpressions;

namespace Blasphemous.EditorMode.Tests;

/// <summary>
/// Unity-free scanner for the quoted literals of the GUI construction and string-composition
/// sources, the parser for the checked-in allow-list, and the evaluator that decides whether a
/// literal is accounted for.
/// </summary>
/// <remarks>
/// <para>
/// The scanned set is every <c>.cs</c> file under <c>Blasphemous.EditorMode/Components/</c>,
/// discovered from disk so a new component file is gated automatically, plus
/// <see cref="AdditionalSources"/>. Those additional files are the non-component sources that
/// build the strings the interface draws: edit-step jumps, the level-export workflow, the creator
/// catalog controller and action router, and the diagnostics report/status/recovery composition.
/// They are listed explicitly because the rest of <c>Editing/</c>, <c>Content/</c>, and
/// <c>Diagnostics/</c> is model or runtime code whose literals never reach a label; adding a file
/// that composes visible text to this list is deliberate.
/// </para>
/// <para>
/// Scanning strips line comments, block comments, and character literals before collecting
/// regular, verbatim, and interpolated string literals. The literal value is the runtime value
/// (escapes unescaped), and an interpolated string keeps its hole text verbatim, so
/// <c>$"Row {0} of {1}"</c> scans as <c>Row {0} of {1}</c>. Empty values are skipped.
/// </para>
/// <para>
/// The allow-list lives at <see cref="AllowListRelativePath"/> and records its own expiry rule:
/// every literal must be a registered key reference or an entry in its file's group, a stale
/// entry is a failure, and a new scanned file with literals but no group is a failure. That rule
/// is repeated in the file header so an author editing the list sees it where the list lives.
/// </para>
/// </remarks>
internal static class GuiEnglishScanner
{
    /// <summary>Repository-relative path of the checked-in allow-list.</summary>
    internal const string AllowListRelativePath = "tools/localization/gui-english-allowlist.txt";

    /// <summary>
    /// String-composition sources outside <c>Components/</c> that can put text on the interface.
    /// </summary>
    /// <remarks>
    /// <c>Components/HistoryPanelPresenter.cs</c> is covered by the folder rule; it is deliberately
    /// not repeated here. Files are repository-relative with forward slashes.
    /// </remarks>
    internal static readonly string[] AdditionalSources =
    [
        "Blasphemous.EditorMode/Editing/EditStepJumpRouter.cs",
        "Blasphemous.EditorMode/Editing/LevelExportWorkflow.cs",
        "Blasphemous.EditorMode/Content/CreatorCatalogController.cs",
        "Blasphemous.EditorMode/Content/CreatorCatalogActionRouter.cs",
        "Blasphemous.EditorMode/Diagnostics/ApplyReportStatusText.cs",
        "Blasphemous.EditorMode/Diagnostics/ApplyReportSurface.cs",
        "Blasphemous.EditorMode/Diagnostics/ApplyReportUiTextComposer.cs",
        "Blasphemous.EditorMode/Diagnostics/StatusParagraphComposer.cs",
        "Blasphemous.EditorMode/Diagnostics/OriginalObjectStatusComposer.cs",
        "Blasphemous.EditorMode/Diagnostics/EditorFlowRecovery.cs",
        "Blasphemous.EditorMode/Diagnostics/ApplyReport.cs",
    ];

    private static readonly Regex KeyPattern = new Regex(
        "^editor\\.(ui|status|report|history)\\.[a-z0-9]+(\\.[a-z0-9]+)*$",
        RegexOptions.CultureInvariant);

    /// <summary>Every source the gate scans, as repository-relative forward-slash paths.</summary>
    internal static IReadOnlyList<string> DiscoverScannedFiles(string repositoryRoot)
    {
        if (string.IsNullOrEmpty(repositoryRoot))
        {
            throw new ArgumentException("A repository root is required.", nameof(repositoryRoot));
        }

        string componentRoot = Path.Combine(repositoryRoot, "Blasphemous.EditorMode", "Components");
        if (!Directory.Exists(componentRoot))
        {
            throw new DirectoryNotFoundException(
                "The component source folder is missing at '" + componentRoot + "'.");
        }

        SortedSet<string> paths = new SortedSet<string>(StringComparer.Ordinal);
        foreach (string file in Directory.EnumerateFiles(componentRoot, "*.cs", SearchOption.AllDirectories))
        {
            paths.Add(ToRepositoryRelativePath(repositoryRoot, file));
        }

        foreach (string file in AdditionalSources)
        {
            paths.Add(file);
        }

        return paths.ToList();
    }

    /// <summary>Reads one source file and returns its scanned literals.</summary>
    internal static IReadOnlyList<ScannedLiteral> ScanFile(string repositoryRoot, string relativePath)
    {
        string path = Path.Combine(repositoryRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
        return Scan(File.ReadAllText(path));
    }

    /// <summary>Collects the quoted literals of one C# source text in source order.</summary>
    internal static IReadOnlyList<ScannedLiteral> Scan(string source)
    {
        List<ScannedLiteral> literals = [];
        int index = 0;
        int line = 1;
        while (index < source.Length)
        {
            char current = source[index];
            if (current == '\n')
            {
                line++;
                index++;
                continue;
            }

            if (current == '/' && Peek(source, index + 1) == '/')
            {
                index = SkipLineComment(source, index);
                continue;
            }

            if (current == '/' && Peek(source, index + 1) == '*')
            {
                index = SkipBlockComment(source, index, ref line);
                continue;
            }

            if (current == '\'')
            {
                index = SkipCharacterLiteral(source, index, ref line);
                continue;
            }

            if (TryReadStringStart(source, index, out int quoteIndex, out bool verbatim))
            {
                int startLine = line;
                int endIndex;
                string value = ReadStringLiteral(
                    source,
                    quoteIndex,
                    verbatim,
                    ref line,
                    out endIndex);
                if (value.Length > 0)
                {
                    literals.Add(new ScannedLiteral(
                        startLine,
                        value,
                        IsLocalizeArgument(source, index)));
                }

                index = endIndex;
                continue;
            }

            index++;
        }

        return literals;
    }

    /// <summary>Parses allow-list lines into groups and parser-level violations.</summary>
    internal static GuiEnglishAllowList ParseAllowList(IEnumerable<string> lines)
    {
        Dictionary<string, List<GuiEnglishAllowListEntry>> entriesByFile =
            new Dictionary<string, List<GuiEnglishAllowListEntry>>(StringComparer.Ordinal);
        List<GuiEnglishViolation> violations = [];
        string currentFile = null;
        int lineNumber = 0;

        foreach (string line in lines)
        {
            lineNumber++;
            if (line.Length == 0)
            {
                continue;
            }

            if (line[0] == '#')
            {
                continue;
            }

            if (line.StartsWith("file:", StringComparison.Ordinal))
            {
                string path = line.Substring("file:".Length).Trim();
                if (path.Length == 0)
                {
                    violations.Add(GuiEnglishViolation.MalformedAllowList(
                        lineNumber,
                        "A 'file:' group has no path."));
                    currentFile = null;
                    continue;
                }

                currentFile = path;
                if (!entriesByFile.ContainsKey(path))
                {
                    entriesByFile.Add(path, []);
                }
                else
                {
                    violations.Add(GuiEnglishViolation.DuplicateFileGroup(lineNumber, path));
                }

                continue;
            }

            if (currentFile == null)
            {
                violations.Add(GuiEnglishViolation.MalformedAllowList(
                    lineNumber,
                    "An allow-list literal appears before the first 'file:' group."));
                continue;
            }

            string value = DecodeEntry(line);
            List<GuiEnglishAllowListEntry> group = entriesByFile[currentFile];
            if (group.Any(entry => string.Equals(entry.Value, value, StringComparison.Ordinal)))
            {
                violations.Add(GuiEnglishViolation.DuplicateEntry(lineNumber, currentFile, value));
                continue;
            }

            group.Add(new GuiEnglishAllowListEntry(value, lineNumber));
        }

        return new GuiEnglishAllowList(entriesByFile, violations);
    }

    /// <summary>
    /// Evaluates scanned sources against the allow-list and the shipped English key set.
    /// </summary>
    /// <remarks>
    /// A literal is accounted for when it is a localization key reference that resolves in the
    /// English section, or when the group for its file contains the exact value. Every remaining
    /// literal, every stale entry, every group for an unknown file, and every scanned file with
    /// non-key literals but no group is a violation.
    /// </remarks>
    internal static IReadOnlyList<GuiEnglishViolation> Evaluate(
        IEnumerable<ScannedSource> sources,
        GuiEnglishAllowList allowList,
        IEnumerable<string> englishKeys)
    {
        HashSet<string> keys = new HashSet<string>(englishKeys, StringComparer.Ordinal);
        List<GuiEnglishViolation> violations = new List<GuiEnglishViolation>(allowList.Violations);
        List<ScannedSource> sourceList = sources.ToList();
        HashSet<string> sourcePaths = new HashSet<string>(StringComparer.Ordinal);
        foreach (ScannedSource source in sourceList)
        {
            sourcePaths.Add(source.Path);
        }

        foreach (string groupPath in allowList.EntriesByFile.Keys)
        {
            if (!sourcePaths.Contains(groupPath))
            {
                violations.Add(GuiEnglishViolation.UnknownFileGroup(groupPath));
            }
        }

        foreach (ScannedSource source in sourceList)
        {
            bool hasGroup = allowList.EntriesByFile.TryGetValue(
                source.Path,
                out IReadOnlyList<GuiEnglishAllowListEntry> group);
            HashSet<string> found = new HashSet<string>(
                source.Literals.Select(literal => literal.Value),
                StringComparer.Ordinal);
            HashSet<string> allowed = hasGroup
                ? new HashSet<string>(
                    group.Select(entry => entry.Value),
                    StringComparer.Ordinal)
                : new HashSet<string>(StringComparer.Ordinal);

            bool hasNonKeyLiteral = false;
            foreach (ScannedLiteral literal in source.Literals)
            {
                if (literal.IsLocalizeArgument || IsLocalizationKey(literal.Value))
                {
                    if (!KeyPattern.IsMatch(literal.Value) || !keys.Contains(literal.Value))
                    {
                        violations.Add(GuiEnglishViolation.InvalidKeyLiteral(
                            source.Path,
                            literal.Line,
                            literal.Value));
                    }

                    continue;
                }

                hasNonKeyLiteral = true;
                if (!hasGroup || !allowed.Contains(literal.Value))
                {
                    violations.Add(GuiEnglishViolation.UnlistedLiteral(
                        source.Path,
                        literal.Line,
                        literal.Value));
                }
            }

            if (!hasGroup && hasNonKeyLiteral)
            {
                violations.Add(GuiEnglishViolation.MissingFileGroup(source.Path));
            }

            if (!hasGroup)
            {
                continue;
            }

            foreach (GuiEnglishAllowListEntry entry in group)
            {
                if (!found.Contains(entry.Value))
                {
                    violations.Add(GuiEnglishViolation.StaleEntry(
                        source.Path,
                        entry.Line,
                        entry.Value));
                }
            }
        }

        return violations;
    }

    /// <summary>True when the value participates in the <c>editor.*</c> key namespace.</summary>
    internal static bool IsLocalizationKey(string value)
    {
        return value.StartsWith("editor.", StringComparison.Ordinal);
    }

    /// <summary>True when the value follows the surface-first key convention.</summary>
    internal static bool MatchesKeyPattern(string value)
    {
        return KeyPattern.IsMatch(value);
    }

    private static string DecodeEntry(string line)
    {
        StringBuilder builder = new StringBuilder(line.Length);
        int index = 0;
        while (index < line.Length)
        {
            char current = line[index];
            if (current != '\\' || index + 1 >= line.Length)
            {
                builder.Append(current);
                index++;
                continue;
            }

            char escaped = line[index + 1];
            switch (escaped)
            {
                case '\\':
                    builder.Append('\\');
                    index += 2;
                    break;
                case '"':
                    builder.Append('"');
                    index += 2;
                    break;
                case 'n':
                    builder.Append('\n');
                    index += 2;
                    break;
                case 'r':
                    builder.Append('\r');
                    index += 2;
                    break;
                case 't':
                    builder.Append('\t');
                    index += 2;
                    break;
                case '0':
                    builder.Append('\0');
                    index += 2;
                    break;
                case 'u':
                    if (index + 5 < line.Length
                        && TryParseHex(line.Substring(index + 2, 4), out int codePoint))
                    {
                        builder.Append((char)codePoint);
                        index += 6;
                    }
                    else
                    {
                        builder.Append(current);
                        index++;
                    }

                    break;
                default:
                    builder.Append(current);
                    index++;
                    break;
            }
        }

        return builder.ToString();
    }

    private static bool TryParseHex(string text, out int value)
    {
        value = 0;
        foreach (char character in text)
        {
            int digit = character >= '0' && character <= '9'
                ? character - '0'
                : character >= 'a' && character <= 'f'
                    ? character - 'a' + 10
                    : character >= 'A' && character <= 'F'
                        ? character - 'A' + 10
                        : -1;
            if (digit < 0)
            {
                return false;
            }

            value = (value * 16) + digit;
        }

        return true;
    }

    private static string ReadStringLiteral(
        string source,
        int quoteIndex,
        bool verbatim,
        ref int line,
        out int endIndex)
    {
        StringBuilder builder = new StringBuilder();
        int index = quoteIndex + 1;
        while (index < source.Length)
        {
            char current = source[index];
            if (verbatim && current == '"')
            {
                if (Peek(source, index + 1) == '"')
                {
                    builder.Append('"');
                    index += 2;
                    continue;
                }

                index++;
                break;
            }

            if (!verbatim && current == '"')
            {
                index++;
                break;
            }

            if (!verbatim && current == '\\')
            {
                index = ReadEscape(source, index, builder);
                continue;
            }

            if (current == '\n')
            {
                line++;
            }

            builder.Append(current);
            index++;
        }

        endIndex = index;
        return builder.ToString();
    }

    private static int ReadEscape(string source, int index, StringBuilder builder)
    {
        if (index + 1 >= source.Length)
        {
            return index + 1;
        }

        char escaped = source[index + 1];
        switch (escaped)
        {
            case 'n':
                builder.Append('\n');
                return index + 2;
            case 't':
                builder.Append('\t');
                return index + 2;
            case 'r':
                builder.Append('\r');
                return index + 2;
            case '0':
                builder.Append('\0');
                return index + 2;
            case 'a':
                builder.Append('\a');
                return index + 2;
            case 'b':
                builder.Append('\b');
                return index + 2;
            case 'f':
                builder.Append('\f');
                return index + 2;
            case 'v':
                builder.Append('\v');
                return index + 2;
            case '\\':
                builder.Append('\\');
                return index + 2;
            case '"':
                builder.Append('"');
                return index + 2;
            case '\'':
                builder.Append('\'');
                return index + 2;
            case 'u':
                if (index + 5 < source.Length
                    && TryParseHex(source.Substring(index + 2, 4), out int codePoint))
                {
                    builder.Append((char)codePoint);
                    return index + 6;
                }

                builder.Append(escaped);
                return index + 2;
            default:
                builder.Append(escaped);
                return index + 2;
        }
    }

    private static bool TryReadStringStart(
        string source,
        int index,
        out int quoteIndex,
        out bool verbatim)
    {
        quoteIndex = index;
        verbatim = false;
        int cursor = index;
        while (cursor < source.Length
            && cursor - index < 2
            && (source[cursor] == '@' || source[cursor] == '$'))
        {
            if (source[cursor] == '@')
            {
                verbatim = true;
            }

            cursor++;
        }

        if (cursor < source.Length && source[cursor] == '"')
        {
            quoteIndex = cursor;
            return true;
        }

        if (source[index] == '"')
        {
            quoteIndex = index;
            verbatim = false;
            return true;
        }

        return false;
    }

    private static int SkipLineComment(string source, int index)
    {
        while (index < source.Length && source[index] != '\n')
        {
            index++;
        }

        return index;
    }

    private static int SkipBlockComment(string source, int index, ref int line)
    {
        index += 2;
        while (index < source.Length)
        {
            if (source[index] == '*' && Peek(source, index + 1) == '/')
            {
                return index + 2;
            }

            if (source[index] == '\n')
            {
                line++;
            }

            index++;
        }

        return index;
    }

    private static int SkipCharacterLiteral(string source, int index, ref int line)
    {
        index++;
        while (index < source.Length)
        {
            char current = source[index];
            if (current == '\\')
            {
                index += 2;
                continue;
            }

            if (current == '\'')
            {
                return index + 1;
            }

            if (current == '\n')
            {
                line++;
            }

            index++;
        }

        return index;
    }

    private static bool IsLocalizeArgument(string source, int literalStart)
    {
        int cursor = literalStart - 1;
        while (cursor >= 0 && char.IsWhiteSpace(source[cursor]))
        {
            cursor--;
        }

        if (cursor < 0 || source[cursor] != '(')
        {
            return false;
        }

        cursor--;
        while (cursor >= 0 && char.IsWhiteSpace(source[cursor]))
        {
            cursor--;
        }

        int identifierEnd = cursor;
        while (cursor >= 0
            && (char.IsLetterOrDigit(source[cursor]) || source[cursor] == '_'))
        {
            cursor--;
        }

        return identifierEnd - cursor == "Localize".Length
            && string.CompareOrdinal(
                source,
                cursor + 1,
                "Localize",
                0,
                "Localize".Length) == 0;
    }

    private static char Peek(string source, int index)
    {
        return index >= 0 && index < source.Length ? source[index] : '\0';
    }

    private static string ToRepositoryRelativePath(string repositoryRoot, string path)
    {
        string root = Path.GetFullPath(repositoryRoot)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        string fullPath = Path.GetFullPath(path);
        if (!fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "The file '" + fullPath + "' is outside the repository root '" + root + "'.");
        }

        return fullPath.Substring(root.Length).Replace('\\', '/');
    }
}

/// <summary>One quoted literal found in a scanned source, with its one-based opening line.</summary>
internal sealed class ScannedLiteral
{
    internal ScannedLiteral(int line, string value, bool isLocalizeArgument)
    {
        Line = line;
        Value = value;
        IsLocalizeArgument = isLocalizeArgument;
    }

    internal int Line { get; }

    internal string Value { get; }

    /// <summary>True when the source passes this literal directly to <c>Localize(...)</c>.</summary>
    internal bool IsLocalizeArgument { get; }
}

/// <summary>One scanned source file and the literals discovered in it.</summary>
internal sealed class ScannedSource
{
    internal ScannedSource(string path, IReadOnlyList<ScannedLiteral> literals)
    {
        Path = path;
        Literals = literals;
    }

    internal string Path { get; }

    internal IReadOnlyList<ScannedLiteral> Literals { get; }
}

/// <summary>One allow-listed literal value and the allow-list line that declares it.</summary>
internal sealed class GuiEnglishAllowListEntry
{
    internal GuiEnglishAllowListEntry(string value, int line)
    {
        Value = value;
        Line = line;
    }

    internal string Value { get; }

    internal int Line { get; }
}

/// <summary>A parsed allow-list: one entry group per source file plus parser violations.</summary>
internal sealed class GuiEnglishAllowList
{
    private readonly Dictionary<string, IReadOnlyList<GuiEnglishAllowListEntry>> _entriesByFile;

    internal GuiEnglishAllowList(
        Dictionary<string, List<GuiEnglishAllowListEntry>> entriesByFile,
        IReadOnlyList<GuiEnglishViolation> violations)
    {
        Dictionary<string, IReadOnlyList<GuiEnglishAllowListEntry>> frozen =
            new Dictionary<string, IReadOnlyList<GuiEnglishAllowListEntry>>(StringComparer.Ordinal);
        foreach (KeyValuePair<string, List<GuiEnglishAllowListEntry>> pair in entriesByFile)
        {
            frozen.Add(pair.Key, pair.Value);
        }

        _entriesByFile = frozen;
        Violations = violations;
    }

    internal IReadOnlyDictionary<string, IReadOnlyList<GuiEnglishAllowListEntry>> EntriesByFile
    {
        get { return _entriesByFile; }
    }

    internal IReadOnlyList<GuiEnglishViolation> Violations { get; }
}

/// <summary>Why the GUI English gate rejected a source, an allow-list entry, or the allow-list.</summary>
internal enum GuiEnglishViolationKind
{
    UnlistedLiteral,
    StaleEntry,
    UnknownFileGroup,
    MissingFileGroup,
    InvalidKeyLiteral,
    DuplicateFileGroup,
    DuplicateEntry,
    MalformedAllowList,
}

/// <summary>One gate finding, with the file and line a CI log needs to name the fix.</summary>
internal sealed class GuiEnglishViolation
{
    private GuiEnglishViolation(
        GuiEnglishViolationKind kind,
        string file,
        int line,
        string literal,
        string message)
    {
        Kind = kind;
        File = file;
        Line = line;
        Literal = literal;
        Message = message;
    }

    internal GuiEnglishViolationKind Kind { get; }

    internal string File { get; }

    /// <summary>One-based line, or zero when the finding belongs to a whole file or group.</summary>
    internal int Line { get; }

    internal string Literal { get; }

    internal string Message { get; }

    internal static GuiEnglishViolation UnlistedLiteral(string file, int line, string literal)
    {
        return new GuiEnglishViolation(
            GuiEnglishViolationKind.UnlistedLiteral,
            file,
            line,
            literal,
            "Unlisted literal '" + literal + "' at " + file + ":" + line
            + ". Register a localization key at its use, or add the literal to the "
            + "allow-list group for this file.");
    }

    internal static GuiEnglishViolation StaleEntry(string file, int line, string literal)
    {
        return new GuiEnglishViolation(
            GuiEnglishViolationKind.StaleEntry,
            file,
            line,
            literal,
            "Stale allow-list entry '" + literal + "' at " + AllowListLabel + ":" + line
            + " no longer occurs in '" + file + "'. Remove the entry or fix the source.");
    }

    internal static GuiEnglishViolation UnknownFileGroup(string file)
    {
        return new GuiEnglishViolation(
            GuiEnglishViolationKind.UnknownFileGroup,
            file,
            0,
            null,
            "The allow-list has a group for '" + file + "', which is not in the scanned set.");
    }

    internal static GuiEnglishViolation MissingFileGroup(string file)
    {
        return new GuiEnglishViolation(
            GuiEnglishViolationKind.MissingFileGroup,
            file,
            0,
            null,
            "Scanned file '" + file + "' has literals but no allow-list group.");
    }

    internal static GuiEnglishViolation InvalidKeyLiteral(string file, int line, string literal)
    {
        return new GuiEnglishViolation(
            GuiEnglishViolationKind.InvalidKeyLiteral,
            file,
            line,
            literal,
            "Key literal '" + literal + "' at " + file + ":" + line
            + " is not a surface-first editor.* key or is missing from the English section.");
    }

    internal static GuiEnglishViolation DuplicateFileGroup(int line, string file)
    {
        return new GuiEnglishViolation(
            GuiEnglishViolationKind.DuplicateFileGroup,
            file,
            line,
            null,
            "The allow-list opens a second group for '" + file + "' at "
            + AllowListLabel + ":" + line + ".");
    }

    internal static GuiEnglishViolation DuplicateEntry(int line, string file, string literal)
    {
        return new GuiEnglishViolation(
            GuiEnglishViolationKind.DuplicateEntry,
            file,
            line,
            literal,
            "Duplicate allow-list entry '" + literal + "' for '" + file + "' at "
            + AllowListLabel + ":" + line + ".");
    }

    internal static GuiEnglishViolation MalformedAllowList(int line, string message)
    {
        return new GuiEnglishViolation(
            GuiEnglishViolationKind.MalformedAllowList,
            AllowListLabel,
            line,
            null,
            message + " (" + AllowListLabel + ":" + line + ")");
    }

    private const string AllowListLabel = GuiEnglishScanner.AllowListRelativePath;
}