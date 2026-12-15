using System.Globalization;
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
/// A second, structural pass covers every production source without an allow-list group. It
/// inspects report authoring calls: a literal operation id must already have a display key, and a
/// body passed to <c>ApplyReport.Error</c> or <c>ApplyReport.Warning</c> must not be a literal or
/// an unclassified variable, because that entry can become the actionable message the widget
/// draws. Variable bodies are accepted only when their call site is classified in the checked-in
/// inventory at <see cref="UnkeyedReportInventoryRelativePath"/> as a framework diagnostic, a
/// pure-logic <c>out string error</c>, or copied runtime text; a literal body is never accepted,
/// and a stale inventory entry is a violation. The identity is the source path, enclosing member,
/// normalized message argument, and occurrence, so line edits do not invalidate an entry.
/// <c>Info</c> bodies are excluded because no surface reads them; see
/// <see cref="EvaluateReportAuthoring"/>.
/// </para>
/// <para>
/// A third, structural pass covers the same production sources. A keyed report call may not pass
/// a domain enum value, an enum or operation-id string conversion, or a stable operation id as a
/// template argument, because that argument is drawn inside a translated sentence. The accepted
/// shape for a value that must be drawn in the player's language is <c>ReportTextArgument</c> or a
/// helper that returns it; see <see cref="EvaluateReportArguments"/>.
/// </para>
/// <para>
/// The allow-list lives at <see cref="AllowListRelativePath"/> and records its own expiry rule:
/// every literal must be a registered key reference or an entry in its file's group, a stale
/// entry is a failure, and a new scanned file with literals but no group is a failure. That rule
/// is repeated in the file header so an author editing the list sees it where the list lives. The
/// unkeyed report-body inventory at <see cref="UnkeyedReportInventoryRelativePath"/> carries the
/// same expiry rule for call sites: an entry whose file, member, normalized body, or occurrence no
/// longer matches an <c>ApplyReport.Error</c>/<c>Warning</c> call is a failure, so the inventory
/// cannot silently keep a justification for a call site that no longer exists.
/// </para>
/// </remarks>
internal static class GuiEnglishScanner
{
    /// <summary>Repository-relative path of the checked-in allow-list.</summary>
    internal const string AllowListRelativePath = "tools/localization/gui-english-allowlist.txt";

    /// <summary>
    /// Repository-relative path of the checked-in inventory that classifies every unkeyed report
    /// body the production tree still authors.
    /// </summary>
    internal const string UnkeyedReportInventoryRelativePath =
        "tools/localization/gui-english-unkeyed-report-bodies.txt";

    /// <summary>
    /// Source that maps every stable operation id to the key its display name resolves through.
    /// </summary>
    /// <remarks>
    /// The allow-list group for this file is the registry the operation rule checks against: the
    /// switch labels are literals in a scanned source, so a new label must be added to the group,
    /// and a removed label makes its group entry stale. That keeps the registry in step with the
    /// mapping without a second hand-kept list.
    /// </remarks>
    internal const string OperationDisplayKeySource =
        "Blasphemous.EditorMode/Diagnostics/ApplyReportUiTextComposer.cs";

    /// <summary>
    /// Source that defines an operation id carried by a constant rather than a publish literal.
    /// </summary>
    /// <remarks>
    /// The edit-step router publishes <see cref="OperationConstantSource"/>'s operation constant,
    /// and the composer maps that id through its default branch. Its allow-list group therefore
    /// contributes to the operation registry as well.
    /// </remarks>
    internal const string OperationConstantSource =
        "Blasphemous.EditorMode/Editing/EditStepJumpRouter.cs";

    /// <summary>
    /// Methods that accept a stable operation id and eventually publish it to the report surface,
    /// with the zero-based position of that argument.
    /// </summary>
    /// <remarks>
    /// A literal operation id is drawn by <c>ApplyReportUiTextComposer</c> when the id has no
    /// display key, so each of these arguments is checked against the operation registry. Direct
    /// <c>PublishReport</c> calls are the common case; the other entries are the local helpers that
    /// forward an operation id into it. <c>RequireAdditionsPage</c> is the Additions-page gate every
    /// Additions-only command routes through before its own publish sink.
    /// </remarks>
    private static readonly Dictionary<string, int> OperationSinkArguments =
        new Dictionary<string, int>(StringComparer.Ordinal)
        {
            { "PublishReport", 0 },
            { "Publish", 0 },
            { "RunManagerCommand", 0 },
            { "ReportPageCommandUnavailable", 0 },
            { "PublishCatalogActionUnavailable", 0 },
            { "TryPickPlacement", 1 },
            { "RequireAdditionsPage", 0 },
        };

    /// <summary>
    /// Methods that author a keyed report entry whose template draws its positional arguments.
    /// </summary>
    /// <remarks>
    /// Each helper takes the stable message key after the log-only identity arguments and then a
    /// <c>params object[]</c> the translated template formats. Those trailing arguments are the
    /// slots the player reads, so they are checked by <see cref="EvaluateReportArguments"/>.
    /// </remarks>
    private static readonly HashSet<string> KeyedReportMethods =
        new HashSet<string>(StringComparer.Ordinal)
        {
            { "ErrorKey" },
            { "InfoKey" },
            { "WarningKey" },
        };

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

    private const string UnknownMember = "<unknown>";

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

    /// <summary>
    /// Every production source, as repository-relative forward-slash paths.
    /// </summary>
    /// <remarks>
    /// The report-authoring rules inspect calls, not literals, so they can cover a whole source
    /// tree without a per-file allow-list. Build output directories are skipped because their
    /// generated files cannot author report text.
    /// </remarks>
    internal static IReadOnlyList<string> DiscoverProductionFiles(string repositoryRoot)
    {
        if (string.IsNullOrEmpty(repositoryRoot))
        {
            throw new ArgumentException("A repository root is required.", nameof(repositoryRoot));
        }

        string productionRoot = Path.Combine(repositoryRoot, "Blasphemous.EditorMode");
        if (!Directory.Exists(productionRoot))
        {
            throw new DirectoryNotFoundException(
                "The production source folder is missing at '" + productionRoot + "'.");
        }

        SortedSet<string> paths = new SortedSet<string>(StringComparer.Ordinal);
        foreach (string file in Directory.EnumerateFiles(
            productionRoot,
            "*.cs",
            SearchOption.AllDirectories))
        {
            string relative = ToRepositoryRelativePath(repositoryRoot, file);
            if (!IsBuildOutputPath(relative))
            {
                paths.Add(relative);
            }
        }

        return paths.ToList();
    }

    /// <summary>Reads one source file and returns its scanned literals.</summary>
    internal static IReadOnlyList<ScannedLiteral> ScanFile(string repositoryRoot, string relativePath)
    {
        string path = Path.Combine(repositoryRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
        return Scan(File.ReadAllText(path));
    }

    /// <summary>
    /// Finds English that can be drawn from a report authoring call without a localization key.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Two rules apply to every production source. A literal passed as a stable operation id to a
    /// publish sink must have a display key, because an unmapped id is drawn as its own text in
    /// the last-report line. The message argument of a non-keyed <c>Error</c> or <c>Warning</c>
    /// helper is the second rule: a body containing a string literal is always a violation,
    /// because editor prose can never be justified. A body passed through a variable is a
    /// violation unless its call site is classified in the checked-in inventory at
    /// <see cref="UnkeyedReportInventoryRelativePath"/> as a framework diagnostic, a pure-logic
    /// <c>out string error</c>, or copied runtime text. An inventory entry that no longer matches
    /// a call site is stale.
    /// </para>
    /// <para>
    /// The inventory identity is the source path, the enclosing member, the normalized message
    /// argument, and a one-based occurrence number among identical sites in that member. Line
    /// numbers are deliberately absent, so inserting a blank line or a comment does not invalidate
    /// an entry, while changing the member, the body expression, or removing a call site does.
    /// Normalization removes comments, collapses whitespace, drops a leading <c>message:</c>
    /// label, and trims the result.
    /// </para>
    /// <para>
    /// <c>Info</c> bodies are deliberately outside the second rule. <c>ApplyReportSurface</c>
    /// skips Info entries when it selects the actionable message and <c>ApplyReportStatusText</c>
    /// skips them when it groups diagnostic codes, so an Info body only reaches the log.
    /// </para>
    /// <para>
    /// Logger calls such as <c>ModLog.Error</c> are not report entries and are skipped by receiver
    /// name.
    /// </para>
    /// </remarks>
    internal static IReadOnlyList<GuiEnglishViolation> EvaluateReportAuthoring(
        IEnumerable<KeyValuePair<string, string>> sources,
        GuiEnglishAllowList allowList,
        UnkeyedReportInventory inventory)
    {
        if (inventory == null)
        {
            throw new ArgumentNullException(nameof(inventory));
        }

        HashSet<string> operations = MappedOperationIds(allowList);
        List<GuiEnglishViolation> violations = new List<GuiEnglishViolation>(inventory.Violations);
        Dictionary<string, int> occurrencesBySite = new Dictionary<string, int>(StringComparer.Ordinal);
        HashSet<string> matchedEntries = new HashSet<string>(StringComparer.Ordinal);
        foreach (KeyValuePair<string, string> source in sources)
        {
            foreach (SourceInvocation invocation in ScanInvocations(source.Value))
            {
                if (OperationSinkArguments.TryGetValue(
                    invocation.MethodName,
                    out int operationArgument)
                    && invocation.Arguments.Count > operationArgument)
                {
                    foreach (ScannedLiteral literal in invocation.Arguments[operationArgument].Literals)
                    {
                        if (!operations.Contains(literal.Value))
                        {
                            violations.Add(GuiEnglishViolation.UnkeyedOperationLiteral(
                                source.Key,
                                literal.Line,
                                literal.Value,
                                invocation.MethodName));
                        }
                    }
                }

                if ((string.Equals(invocation.MethodName, "Error", StringComparison.Ordinal)
                        || string.Equals(invocation.MethodName, "Warning", StringComparison.Ordinal))
                    && !IsLoggerReceiver(invocation.Receiver))
                {
                    InvocationArgument message = FindMessageArgument(invocation);
                    if (message == null)
                    {
                        continue;
                    }

                    if (message.Literals.Count > 0)
                    {
                        foreach (ScannedLiteral literal in message.Literals)
                        {
                            violations.Add(GuiEnglishViolation.UnkeyedReportMessage(
                                source.Key,
                                literal.Line,
                                literal.Value,
                                invocation.MethodName));
                        }

                        continue;
                    }

                    string member = FindEnclosingMember(source.Value, invocation.Offset)
                        ?? UnknownMember;
                    string body = NormalizeReportBody(message.Text);
                    string site = UnkeyedReportInventory.SiteIdentity(
                        source.Key,
                        member,
                        body);
                    occurrencesBySite.TryGetValue(site, out int occurrence);
                    occurrence++;
                    occurrencesBySite[site] = occurrence;
                    string identity = UnkeyedReportInventory.SiteIdentity(site, occurrence);
                    if (inventory.Contains(identity))
                    {
                        matchedEntries.Add(identity);
                    }
                    else
                    {
                        violations.Add(GuiEnglishViolation.UninventoriedReportBody(
                            source.Key,
                            message.Line,
                            invocation.MethodName,
                            member,
                            body,
                            occurrence));
                    }
                }
            }
        }

        foreach (UnkeyedReportInventoryEntry entry in inventory.Entries)
        {
            if (!matchedEntries.Contains(entry.Identity))
            {
                violations.Add(GuiEnglishViolation.StaleUnkeyedReportEntry(entry));
            }
        }

        return violations;
    }

    /// <summary>
    /// Evaluates report authoring against an empty inventory, so every variable body is
    /// unclassified.
    /// </summary>
    internal static IReadOnlyList<GuiEnglishViolation> EvaluateReportAuthoring(
        IEnumerable<KeyValuePair<string, string>> sources,
        GuiEnglishAllowList allowList)
    {
        return EvaluateReportAuthoring(sources, allowList, UnkeyedReportInventory.Empty);
    }

    /// <summary>
    /// Finds untranslated values passed as the template arguments of a keyed report call.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A keyed report body is a translated sentence with positional slots, so a slot must be text
    /// that is already in the player's language or authored data read as itself. Three shapes that
    /// reached a slot as raw identity in review are rejected: a domain enum value or a cast of
    /// one, a string conversion of an enum (<c>ToString()</c>, string concatenation, or an
    /// interpolation hole), and a string literal or literal concatenation that is a stable
    /// operation id. A value that must be drawn in the player's language is passed as a
    /// <see cref="ReportTextArgument"/>, or through a helper whose return type is that struct, so
    /// the composer resolves the drawn name when it composes the sentence.
    /// </para>
    /// <para>
    /// The rule derives its type facts from the same sources it inspects: every <c>enum</c>
    /// declaration is a domain enum, a name declared with an enum type is an enum-typed value, and
    /// a method whose return type is <c>ReportTextArgument</c> produces drawn text. A plain string
    /// variable that is authored data - a location, a runtime hit-test detail, a framework
    /// diagnostic - stays accepted. Only the arguments after the message key are inspected,
    /// because those are the slots the translated template draws.
    /// </para>
    /// <para>
    /// The check is structural rather than semantic. It does not follow a value through a local
    /// alias, an inferred <c>var</c>, a method that returns an enum, or a framework type, and it
    /// compares operation ids as literals or literal concatenations, so an id held in a string
    /// variable is outside it. What it does cover is the shape the review rounds missed: a direct
    /// enum, cast, conversion, or id literal written into a drawn slot.
    /// </para>
    /// </remarks>
    internal static IReadOnlyList<GuiEnglishViolation> EvaluateReportArguments(
        IEnumerable<KeyValuePair<string, string>> sources,
        GuiEnglishAllowList allowList)
    {
        List<KeyValuePair<string, string>> sourceList = sources.ToList();
        HashSet<string> operations = MappedOperationIds(allowList);
        ReportArgumentFacts facts = ReportArgumentFacts.Collect(sourceList);
        List<GuiEnglishViolation> violations = [];
        foreach (KeyValuePair<string, string> source in sourceList)
        {
            HashSet<string> enumTypedNames = facts.EnumTypedNamesIn(source.Key);
            foreach (SourceInvocation invocation in ScanInvocations(source.Value))
            {
                if (!KeyedReportMethods.Contains(invocation.MethodName))
                {
                    continue;
                }

                foreach (ReportTemplateArgument argument in TemplateArguments(invocation))
                {
                    GuiEnglishViolation violation = EvaluateTemplateArgument(
                        source.Key,
                        invocation.MethodName,
                        argument,
                        operations,
                        facts,
                        enumTypedNames);
                    if (violation != null)
                    {
                        violations.Add(violation);
                    }
                }
            }
        }

        return violations;
    }

    /// <summary>
    /// Returns the drawn template arguments of one keyed report call, in source order.
    /// </summary>
    /// <remarks>
    /// The message key is the named <c>messageKey</c> argument or, positionally, the fourth
    /// argument, or the fifth when the fourth is the explicit <c>skipped</c> flag. A named
    /// <c>messageArguments</c> argument and an initializer array passed for <c>params</c> are
    /// expanded into their elements, because each element is one drawn slot.
    /// </remarks>
    private static IReadOnlyList<ReportTemplateArgument> TemplateArguments(SourceInvocation invocation)
    {
        IReadOnlyList<InvocationArgument> arguments = invocation.Arguments;
        for (int index = 0; index < arguments.Count; index++)
        {
            if (HasNamedArgument(arguments[index], "messageArguments"))
            {
                return ExpandInitializerArguments(
                    NamedArgumentValue(arguments[index], "messageArguments"));
            }
        }

        int messageKeyIndex = -1;
        for (int index = 0; index < arguments.Count; index++)
        {
            if (HasNamedArgument(arguments[index], "messageKey"))
            {
                messageKeyIndex = index;
                break;
            }
        }

        if (messageKeyIndex < 0)
        {
            if (arguments.Count >= 5 && IsSkippedArgument(arguments[3]))
            {
                messageKeyIndex = 4;
            }
            else if (arguments.Count >= 4)
            {
                messageKeyIndex = 3;
            }
            else
            {
                return [];
            }
        }

        List<ReportTemplateArgument> templateArguments = [];
        for (int index = messageKeyIndex + 1; index < arguments.Count; index++)
        {
            templateArguments.AddRange(ExpandInitializerArguments(
                new ReportTemplateArgument(arguments[index].Text, arguments[index].Line)));
        }

        return templateArguments;
    }

    private static bool HasNamedArgument(InvocationArgument argument, string name)
    {
        string text = argument.Text;
        if (!text.StartsWith(name, StringComparison.Ordinal))
        {
            return false;
        }

        int index = name.Length;
        while (index < text.Length && char.IsWhiteSpace(text[index]))
        {
            index++;
        }

        return index < text.Length && text[index] == ':';
    }

    private static ReportTemplateArgument NamedArgumentValue(InvocationArgument argument, string name)
    {
        int colon = argument.Text.IndexOf(':', name.Length);
        if (colon < 0)
        {
            return new ReportTemplateArgument(string.Empty, argument.Line);
        }

        string value = argument.Text.Substring(colon + 1);
        return new ReportTemplateArgument(
            value,
            argument.Line + CountNewlines(argument.Text, 0, colon + 1));
    }

    private static bool IsSkippedArgument(InvocationArgument argument)
    {
        string text = argument.Text;
        return string.Equals(text, "true", StringComparison.Ordinal)
            || string.Equals(text, "false", StringComparison.Ordinal)
            || string.Equals(text, "skipped", StringComparison.Ordinal)
            || HasNamedArgument(argument, "skipped");
    }

    private static IReadOnlyList<ReportTemplateArgument> ExpandInitializerArguments(
        ReportTemplateArgument argument)
    {
        ReportTemplateArgument trimmed = TrimArgument(argument);
        if (trimmed.Text.Length == 0)
        {
            return [];
        }

        int openBrace = FindInitializerOpenBrace(trimmed.Text);
        if (openBrace < 0)
        {
            return [trimmed];
        }

        return SplitInitializerElements(trimmed, openBrace);
    }

    private static ReportTemplateArgument TrimArgument(ReportTemplateArgument argument)
    {
        string text = argument.Text;
        int start = 0;
        while (start < text.Length && char.IsWhiteSpace(text[start]))
        {
            start++;
        }

        int end = text.Length;
        while (end > start && char.IsWhiteSpace(text[end - 1]))
        {
            end--;
        }

        if (start == 0 && end == text.Length)
        {
            return argument;
        }

        return new ReportTemplateArgument(
            text.Substring(start, end - start),
            argument.Line + CountNewlines(text, 0, start));
    }

    /// <summary>
    /// Returns the brace that opens an array initializer passed for <c>params</c>, or -1.
    /// </summary>
    private static int FindInitializerOpenBrace(string text)
    {
        int index = 0;
        while (index < text.Length && char.IsWhiteSpace(text[index]))
        {
            index++;
        }

        if (index >= text.Length || !IsIdentifierStart(text[index]))
        {
            return -1;
        }

        int wordEnd = ReadIdentifierEnd(text, index);
        if (!string.Equals(text.Substring(index, wordEnd - index), "new", StringComparison.Ordinal))
        {
            return -1;
        }

        for (int cursor = wordEnd; cursor < text.Length; cursor++)
        {
            char current = text[cursor];
            if (current == '{')
            {
                return cursor;
            }

            if (char.IsWhiteSpace(current)
                || IsIdentifierPart(current)
                || current == '['
                || current == ']'
                || current == '.'
                || current == '<'
                || current == '>'
                || current == '?'
                || current == ',')
            {
                continue;
            }

            return -1;
        }

        return -1;
    }

    private static IReadOnlyList<ReportTemplateArgument> SplitInitializerElements(
        ReportTemplateArgument argument,
        int openBrace)
    {
        string text = argument.Text;
        List<ReportTemplateArgument> elements = [];
        int elementStart = openBrace + 1;
        int parentheses = 0;
        int brackets = 0;
        int braces = 0;
        int index = elementStart;
        while (index < text.Length)
        {
            char current = text[index];
            if (current == '/' && Peek(text, index + 1) == '/')
            {
                index = SkipLineComment(text, index);
                continue;
            }

            if (current == '/' && Peek(text, index + 1) == '*')
            {
                int commentLine = 0;
                index = SkipBlockComment(text, index, ref commentLine);
                continue;
            }

            if (current == '\'')
            {
                int characterLine = 0;
                index = SkipCharacterLiteral(text, index, ref characterLine);
                continue;
            }

            if (TryReadStringStart(text, index, out int quoteIndex, out bool verbatim))
            {
                int stringLine = 0;
                _ = ReadStringLiteral(text, quoteIndex, verbatim, ref stringLine, out int endIndex);
                index = endIndex;
                continue;
            }

            switch (current)
            {
                case '(':
                    {
                        parentheses++;
                        break;
                    }

                case ')':
                    {
                        if (parentheses > 0)
                        {
                            parentheses--;
                        }

                        break;
                    }

                case '[':
                    {
                        brackets++;
                        break;
                    }

                case ']':
                    {
                        if (brackets > 0)
                        {
                            brackets--;
                        }

                        break;
                    }

                case '{':
                    {
                        braces++;
                        break;
                    }

                case '}':
                    {
                        if (braces == 0 && parentheses == 0 && brackets == 0)
                        {
                            AddInitializerElement(argument, elementStart, index, elements);
                            return elements;
                        }

                        if (braces > 0)
                        {
                            braces--;
                        }

                        break;
                    }

                case ',':
                    {
                        if (braces == 0 && parentheses == 0 && brackets == 0)
                        {
                            AddInitializerElement(argument, elementStart, index, elements);
                            elementStart = index + 1;
                        }

                        break;
                    }
            }

            index++;
        }

        AddInitializerElement(argument, elementStart, text.Length, elements);
        return elements;
    }

    private static void AddInitializerElement(
        ReportTemplateArgument argument,
        int start,
        int end,
        List<ReportTemplateArgument> elements)
    {
        string text = argument.Text;
        int first = start;
        while (first < end && char.IsWhiteSpace(text[first]))
        {
            first++;
        }

        int last = end;
        while (last > first && char.IsWhiteSpace(text[last - 1]))
        {
            last--;
        }

        if (first >= last)
        {
            return;
        }

        elements.Add(new ReportTemplateArgument(
            text.Substring(first, last - first),
            argument.Line + CountNewlines(text, 0, first)));
    }

    private static GuiEnglishViolation EvaluateTemplateArgument(
        string file,
        string method,
        ReportTemplateArgument argument,
        HashSet<string> operations,
        ReportArgumentFacts facts,
        HashSet<string> enumTypedNames)
    {
        ArgumentScan scan = ScanArgument(argument.Text, argument.Line);
        if (IsDrawnTextArgument(scan.MaskedText, facts.DrawnTextProducers))
        {
            return null;
        }

        List<TextRange> drawnRanges = [];
        string masked = BlankDrawnTextCalls(scan.MaskedText, facts.DrawnTextProducers, drawnRanges);

        EnumArgumentReference reference = FindEnumArgument(
            masked,
            facts.EnumNames,
            enumTypedNames,
            facts.EnumTypedMemberNames);
        if (reference != null)
        {
            return GuiEnglishViolation.UntranslatedEnumArgument(
                file,
                argument.Line,
                reference.Text,
                method,
                reference.IsTextConversion);
        }

        foreach (ArgumentLiteral literal in scan.Literals)
        {
            if (!literal.IsInterpolated || IsInsideAny(literal.Start, drawnRanges))
            {
                continue;
            }

            EnumArgumentReference hole = FindInterpolationEnumArgument(
                literal.Value,
                facts,
                enumTypedNames);
            if (hole != null)
            {
                return GuiEnglishViolation.UntranslatedEnumArgument(
                    file,
                    literal.Line,
                    hole.Text,
                    method,
                    true);
            }
        }

        string operation = FindOperationLiteral(
            scan.MaskedText,
            scan.Literals,
            drawnRanges,
            operations);
        if (operation != null)
        {
            return GuiEnglishViolation.UntranslatedOperationArgument(
                file,
                argument.Line,
                operation,
                method);
        }

        return null;
    }

    /// <summary>
    /// True when the argument expression is a <c>ReportTextArgument</c> call or a helper that
    /// returns the struct, which is the one accepted way to draw a name in the player's language.
    /// </summary>
    private static bool IsDrawnTextArgument(string maskedText, HashSet<string> producers)
    {
        int start = 0;
        while (start < maskedText.Length && char.IsWhiteSpace(maskedText[start]))
        {
            start++;
        }

        if (start >= maskedText.Length || !IsIdentifierStart(maskedText[start]))
        {
            return false;
        }

        int openParen = -1;
        for (int index = start; index < maskedText.Length; index++)
        {
            char current = maskedText[index];
            if (char.IsWhiteSpace(current) || current == '.')
            {
                continue;
            }

            if (current == '(')
            {
                openParen = index;
                break;
            }

            if (!IsIdentifierPart(current))
            {
                return false;
            }
        }

        if (openParen < 0)
        {
            return false;
        }

        int nameEnd = PreviousSignificantIndex(maskedText, openParen);
        if (nameEnd < start || !IsIdentifierPart(maskedText[nameEnd]))
        {
            return false;
        }

        int nameStart = nameEnd;
        while (nameStart > start && IsIdentifierPart(maskedText[nameStart - 1]))
        {
            nameStart--;
        }

        string name = maskedText.Substring(nameStart, nameEnd - nameStart + 1);
        string root = maskedText.Substring(start, ReadIdentifierEnd(maskedText, start) - start);
        return string.Equals(root, "ReportTextArgument", StringComparison.Ordinal)
            || producers.Contains(name);
    }

    private static EnumArgumentReference FindEnumArgument(
        string masked,
        HashSet<string> enumNames,
        HashSet<string> enumTypedNames,
        HashSet<string> enumTypedMemberNames)
    {
        int index = 0;
        while (index < masked.Length)
        {
            if (!IsIdentifierStart(masked[index]))
            {
                index++;
                continue;
            }

            int start = index;
            index = ReadIdentifierEnd(masked, index);
            string token = masked.Substring(start, index - start);
            if (enumNames.Contains(token))
            {
                int dot = SkipWhitespace(masked, index);
                if (dot < masked.Length && masked[dot] == '.')
                {
                    int memberStart = SkipWhitespace(masked, dot + 1);
                    if (memberStart < masked.Length && IsIdentifierStart(masked[memberStart]))
                    {
                        int memberEnd = ReadIdentifierEnd(masked, memberStart);
                        string member = masked.Substring(memberStart, memberEnd - memberStart);
                        return new EnumArgumentReference(
                            token + "." + member,
                            IsTextConversion(masked, memberEnd));
                    }

                    continue;
                }

                int previous = PreviousSignificantIndex(masked, start);
                int next = SkipWhitespace(masked, index);
                if (previous >= 0
                    && masked[previous] == '('
                    && next < masked.Length
                    && masked[next] == ')')
                {
                    return new EnumArgumentReference(
                        "(" + token + ")",
                        IsTextConversion(masked, next));
                }

                continue;
            }

            int before = PreviousSignificantIndex(masked, start);
            bool isMemberAccess = before >= 0 && masked[before] == '.';
            if (!enumTypedNames.Contains(token)
                && !(isMemberAccess && enumTypedMemberNames.Contains(token)))
            {
                continue;
            }

            string display = isMemberAccess
                ? MemberDisplayText(masked, start, token)
                : token;
            return new EnumArgumentReference(display, IsTextConversion(masked, index));
        }

        return null;
    }

    /// <summary>
    /// True when the reference is converted to text before it reaches the template slot:
    /// <c>ToString()</c>, a concatenation operand, or an interpolation hole.
    /// </summary>
    private static bool IsTextConversion(string masked, int position)
    {
        int index = position;
        while (index < masked.Length)
        {
            if (masked[index] != '.')
            {
                index++;
                continue;
            }

            int nameStart = SkipWhitespace(masked, index + 1);
            if (nameStart + "ToString".Length <= masked.Length
                && string.CompareOrdinal(
                    masked,
                    nameStart,
                    "ToString",
                    0,
                    "ToString".Length) == 0
                && (nameStart + "ToString".Length == masked.Length
                    || !IsIdentifierPart(masked[nameStart + "ToString".Length])))
            {
                int openParen = SkipWhitespace(masked, nameStart + "ToString".Length);
                if (openParen < masked.Length && masked[openParen] == '(')
                {
                    return true;
                }
            }

            index++;
        }

        return HasConcatenationOperator(masked);
    }

    private static bool HasConcatenationOperator(string masked)
    {
        for (int index = 0; index < masked.Length; index++)
        {
            if (masked[index] != '+')
            {
                continue;
            }

            char previous = index > 0 ? masked[index - 1] : '\0';
            char next = index + 1 < masked.Length ? masked[index + 1] : '\0';
            if (previous == '+' || next == '+' || next == '=')
            {
                continue;
            }

            return true;
        }

        return false;
    }

    private static string MemberDisplayText(string masked, int start, string token)
    {
        int dot = PreviousSignificantIndex(masked, start);
        if (dot < 0 || masked[dot] != '.')
        {
            return token;
        }

        int receiverEnd = PreviousSignificantIndex(masked, dot);
        if (receiverEnd < 0 || !IsIdentifierPart(masked[receiverEnd]))
        {
            return token;
        }

        int receiverStart = receiverEnd;
        while (receiverStart > 0 && IsIdentifierPart(masked[receiverStart - 1]))
        {
            receiverStart--;
        }

        return masked.Substring(receiverStart, receiverEnd - receiverStart + 1) + "." + token;
    }

    private static EnumArgumentReference FindInterpolationEnumArgument(
        string value,
        ReportArgumentFacts facts,
        HashSet<string> enumTypedNames)
    {
        int index = 0;
        while (index < value.Length)
        {
            char current = value[index];
            if (current == '{' && Peek(value, index + 1) == '{')
            {
                index += 2;
                continue;
            }

            if (current == '}' && Peek(value, index + 1) == '}')
            {
                index += 2;
                continue;
            }

            if (current != '{')
            {
                index++;
                continue;
            }

            int end = index;
            int depth = 0;
            while (end < value.Length)
            {
                if (value[end] == '{')
                {
                    depth++;
                }
                else if (value[end] == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        break;
                    }
                }

                end++;
            }

            if (end >= value.Length)
            {
                return null;
            }

            string hole = value.Substring(index + 1, end - index - 1);
            int separator = HoleExpressionEnd(hole);
            if (separator >= 0)
            {
                hole = hole.Substring(0, separator);
            }

            hole = hole.Trim();
            if (hole.Length > 0)
            {
                EnumArgumentReference reference = FindEnumArgument(
                    MaskText(hole),
                    facts.EnumNames,
                    enumTypedNames,
                    facts.EnumTypedMemberNames);
                if (reference != null)
                {
                    return reference;
                }
            }

            index = end + 1;
        }

        return null;
    }

    private static int HoleExpressionEnd(string hole)
    {
        int parentheses = 0;
        int brackets = 0;
        for (int index = 0; index < hole.Length; index++)
        {
            char current = hole[index];
            if (current == '(')
            {
                parentheses++;
            }
            else if (current == ')' && parentheses > 0)
            {
                parentheses--;
            }
            else if (current == '[')
            {
                brackets++;
            }
            else if (current == ']' && brackets > 0)
            {
                brackets--;
            }
            else if (parentheses == 0
                && brackets == 0
                && (current == ':' || current == ','))
            {
                return index;
            }
        }

        return -1;
    }

    private static string FindOperationLiteral(
        string masked,
        IReadOnlyList<ArgumentLiteral> literals,
        IReadOnlyList<TextRange> drawnRanges,
        HashSet<string> operations)
    {
        List<ArgumentLiteral> visible = [];
        foreach (ArgumentLiteral literal in literals)
        {
            if (!IsInsideAny(literal.Start, drawnRanges))
            {
                visible.Add(literal);
            }
        }

        foreach (ArgumentLiteral literal in visible)
        {
            if (operations.Contains(literal.Value))
            {
                return literal.Value;
            }
        }

        int index = 0;
        while (index < visible.Count)
        {
            StringBuilder builder = new StringBuilder(visible[index].Value);
            int end = index;
            while (end + 1 < visible.Count
                && IsConcatenationGap(masked, visible[end], visible[end + 1]))
            {
                end++;
                builder.Append(visible[end].Value);
            }

            if (end > index)
            {
                string concatenated = builder.ToString();
                if (operations.Contains(concatenated))
                {
                    return concatenated;
                }
            }

            index = end + 1;
        }

        return null;
    }

    private static bool IsConcatenationGap(
        string masked,
        ArgumentLiteral left,
        ArgumentLiteral right)
    {
        if (right.Start < left.End)
        {
            return false;
        }

        int plus = 0;
        for (int index = left.End; index < right.Start; index++)
        {
            char current = masked[index];
            if (char.IsWhiteSpace(current))
            {
                continue;
            }

            if (current == '+')
            {
                plus++;
                continue;
            }

            if (current == '(' || current == ')')
            {
                continue;
            }

            return false;
        }

        return plus == 1;
    }

    private static bool IsInsideAny(int position, IReadOnlyList<TextRange> ranges)
    {
        foreach (TextRange range in ranges)
        {
            if (position >= range.Start && position < range.End)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Scans one argument expression into masked source plus string literals.</summary>
    private static ArgumentScan ScanArgument(string text, int firstLine)
    {
        char[] masked = text.ToCharArray();
        List<ArgumentLiteral> literals = [];
        int index = 0;
        int line = firstLine;
        while (index < text.Length)
        {
            char current = text[index];
            if (current == '\n')
            {
                line++;
                index++;
                continue;
            }

            if (current == '/' && Peek(text, index + 1) == '/')
            {
                int end = SkipLineComment(text, index);
                MaskRange(masked, index, end);
                index = end;
                continue;
            }

            if (current == '/' && Peek(text, index + 1) == '*')
            {
                int commentLine = 0;
                int end = SkipBlockComment(text, index, ref commentLine);
                line += CountNewlines(text, index, end);
                MaskRange(masked, index, end);
                index = end;
                continue;
            }

            if (current == '\'')
            {
                int characterLine = 0;
                int end = SkipCharacterLiteral(text, index, ref characterLine);
                line += CountNewlines(text, index, end);
                MaskRange(masked, index, end);
                index = end;
                continue;
            }

            if (TryReadStringStart(text, index, out int quoteIndex, out bool verbatim))
            {
                int stringLine = 0;
                string value = ReadStringLiteral(
                    text,
                    quoteIndex,
                    verbatim,
                    ref stringLine,
                    out int endIndex);
                bool interpolated = HasInterpolationPrefix(text, index, quoteIndex);
                literals.Add(new ArgumentLiteral(value, line, index, endIndex, interpolated));
                line += stringLine;
                MaskRange(masked, index, endIndex);
                index = endIndex;
                continue;
            }

            index++;
        }

        return new ArgumentScan(new string(masked), literals);
    }

    private static bool HasInterpolationPrefix(string text, int start, int quoteIndex)
    {
        for (int index = start; index < quoteIndex; index++)
        {
            if (text[index] == '$')
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Blanks every <c>ReportTextArgument</c> producer call so its arguments are not mistaken for
    /// raw identity, and records the blanked ranges so their string literals are skipped too.
    /// </summary>
    private static string BlankDrawnTextCalls(
        string masked,
        HashSet<string> producers,
        List<TextRange> ranges)
    {
        char[] blanked = masked.ToCharArray();
        int index = 0;
        while (index < masked.Length)
        {
            if (!IsIdentifierStart(masked[index]))
            {
                index++;
                continue;
            }

            int start = index;
            index = ReadIdentifierEnd(masked, index);
            string token = masked.Substring(start, index - start);
            int callStart = -1;
            if (string.Equals(token, "ReportTextArgument", StringComparison.Ordinal))
            {
                int dot = SkipWhitespace(masked, index);
                if (dot < masked.Length && masked[dot] == '.')
                {
                    int nameStart = SkipWhitespace(masked, dot + 1);
                    if (nameStart < masked.Length && IsIdentifierStart(masked[nameStart]))
                    {
                        int nameEnd = ReadIdentifierEnd(masked, nameStart);
                        string name = masked.Substring(nameStart, nameEnd - nameStart);
                        int openParen = SkipWhitespace(masked, nameEnd);
                        if (producers.Contains(name)
                            && openParen < masked.Length
                            && masked[openParen] == '(')
                        {
                            callStart = start;
                        }
                    }
                }
            }
            else if (producers.Contains(token))
            {
                int openParen = SkipWhitespace(masked, index);
                if (openParen < masked.Length && masked[openParen] == '(')
                {
                    callStart = start;
                }
            }

            if (callStart < 0)
            {
                continue;
            }

            int open = masked.IndexOf('(', callStart);
            int close = open < 0 ? -1 : FindMatchingParenthesis(masked, open);
            if (close < 0)
            {
                continue;
            }

            MaskRange(blanked, callStart, close + 1);
            ranges.Add(new TextRange(callStart, close + 1));
            index = close + 1;
        }

        return new string(blanked);
    }

    private static int FindMatchingParenthesis(string text, int openIndex)
    {
        int depth = 0;
        for (int index = openIndex; index < text.Length; index++)
        {
            if (text[index] == '(')
            {
                depth++;
            }
            else if (text[index] == ')')
            {
                depth--;
                if (depth == 0)
                {
                    return index;
                }
            }
        }

        return -1;
    }

    /// <summary>Masks comments, character literals, and string literals in one source text.</summary>
    private static string MaskText(string source)
    {
        char[] masked = source.ToCharArray();
        int index = 0;
        while (index < source.Length)
        {
            char current = source[index];
            if (current == '/' && Peek(source, index + 1) == '/')
            {
                int end = SkipLineComment(source, index);
                MaskRange(masked, index, end);
                index = end;
                continue;
            }

            if (current == '/' && Peek(source, index + 1) == '*')
            {
                int commentLine = 0;
                int end = SkipBlockComment(source, index, ref commentLine);
                MaskRange(masked, index, end);
                index = end;
                continue;
            }

            if (current == '\'')
            {
                int characterLine = 0;
                int end = SkipCharacterLiteral(source, index, ref characterLine);
                MaskRange(masked, index, end);
                index = end;
                continue;
            }

            if (TryReadStringStart(source, index, out int quoteIndex, out bool verbatim))
            {
                int stringLine = 0;
                _ = ReadStringLiteral(source, quoteIndex, verbatim, ref stringLine, out int endIndex);
                MaskRange(masked, index, endIndex);
                index = endIndex;
                continue;
            }

            index++;
        }

        return new string(masked);
    }

    private static void MaskRange(char[] masked, int start, int end)
    {
        for (int index = start; index < end && index < masked.Length; index++)
        {
            if (masked[index] != '\n')
            {
                masked[index] = ' ';
            }
        }
    }

    private static void CollectEnumDeclarations(string masked, HashSet<string> enumNames)
    {
        int index = 0;
        while (index < masked.Length)
        {
            if (!IsIdentifierStart(masked[index]))
            {
                index++;
                continue;
            }

            int start = index;
            index = ReadIdentifierEnd(masked, index);
            string token = masked.Substring(start, index - start);
            if (!string.Equals(token, "enum", StringComparison.Ordinal))
            {
                continue;
            }

            int nameStart = SkipWhitespace(masked, index);
            if (nameStart >= masked.Length || !IsIdentifierStart(masked[nameStart]))
            {
                continue;
            }

            int nameEnd = ReadIdentifierEnd(masked, nameStart);
            enumNames.Add(masked.Substring(nameStart, nameEnd - nameStart));
            index = nameEnd;
        }
    }

    private static void CollectEnumTypedNames(
        string masked,
        HashSet<string> enumNames,
        HashSet<string> names)
    {
        int index = 0;
        while (index < masked.Length)
        {
            if (!IsIdentifierStart(masked[index]))
            {
                index++;
                continue;
            }

            int start = index;
            index = ReadIdentifierEnd(masked, index);
            string token = masked.Substring(start, index - start);
            if (!enumNames.Contains(token))
            {
                continue;
            }

            int previous = PreviousSignificantIndex(masked, start);
            if (previous >= 0 && (masked[previous] == '.' || masked[previous] == '<'))
            {
                continue;
            }

            string previousWord = ReadIdentifierBefore(masked, start);
            if (string.Equals(previousWord, "enum", StringComparison.Ordinal)
                || string.Equals(previousWord, "typeof", StringComparison.Ordinal)
                || string.Equals(previousWord, "default", StringComparison.Ordinal)
                || string.Equals(previousWord, "sizeof", StringComparison.Ordinal)
                || string.Equals(previousWord, "nameof", StringComparison.Ordinal))
            {
                continue;
            }

            int cursor = SkipWhitespace(masked, index);
            if (cursor < masked.Length && masked[cursor] == '?')
            {
                cursor = SkipWhitespace(masked, cursor + 1);
            }

            while (cursor < masked.Length && masked[cursor] == '[')
            {
                int close = masked.IndexOf(']', cursor);
                if (close < 0)
                {
                    break;
                }

                cursor = SkipWhitespace(masked, close + 1);
            }

            if (cursor >= masked.Length || !IsIdentifierStart(masked[cursor]))
            {
                continue;
            }

            int nameEnd = ReadIdentifierEnd(masked, cursor);
            string name = masked.Substring(cursor, nameEnd - cursor);
            if (!IsDeclarationName(masked, nameEnd))
            {
                continue;
            }

            names.Add(name);
            index = nameEnd;
        }
    }

    /// <summary>
    /// Records every identifier that is declared with an identifier-typed first token, so a member
    /// name shared by an enum and a string (for example <c>Type</c>) can be excluded from the
    /// member-access check instead of matching the wrong declaration.
    /// </summary>
    private static void CollectDeclaredTypes(
        string masked,
        Dictionary<string, HashSet<string>> typeTokensByMemberName)
    {
        int index = 0;
        while (index < masked.Length)
        {
            if (!IsIdentifierStart(masked[index]))
            {
                index++;
                continue;
            }

            int typeStart = index;
            int typeEnd = ReadIdentifierEnd(masked, index);
            int nameStart = SkipWhitespace(masked, typeEnd);
            if (nameStart >= masked.Length || !IsIdentifierStart(masked[nameStart]))
            {
                index = typeEnd;
                continue;
            }

            int nameEnd = ReadIdentifierEnd(masked, nameStart);
            string name = masked.Substring(nameStart, nameEnd - nameStart);
            if (IsDeclarationName(masked, nameEnd))
            {
                if (!typeTokensByMemberName.TryGetValue(name, out HashSet<string> tokens))
                {
                    tokens = new HashSet<string>(StringComparer.Ordinal);
                    typeTokensByMemberName.Add(name, tokens);
                }

                tokens.Add(masked.Substring(typeStart, typeEnd - typeStart));
            }

            index = nameEnd;
        }
    }

    private static bool IsDeclarationName(string masked, int nameEnd)
    {
        int next = SkipWhitespace(masked, nameEnd);
        if (next >= masked.Length)
        {
            return true;
        }

        char current = masked[next];
        if (current == ';' || current == ',' || current == ')' || current == '('
            || current == '=' || current == '{' || current == '}' || current == ':')
        {
            return true;
        }

        if (!IsIdentifierStart(current))
        {
            return false;
        }

        int wordEnd = ReadIdentifierEnd(masked, next);
        string word = masked.Substring(next, wordEnd - next);
        return string.Equals(word, "in", StringComparison.Ordinal)
            || string.Equals(word, "when", StringComparison.Ordinal);
    }

    private static void CollectDrawnTextProducers(string masked, HashSet<string> producers)
    {
        int index = 0;
        while (index < masked.Length)
        {
            if (!IsIdentifierStart(masked[index]))
            {
                index++;
                continue;
            }

            int start = index;
            index = ReadIdentifierEnd(masked, index);
            string token = masked.Substring(start, index - start);
            if (!string.Equals(token, "ReportTextArgument", StringComparison.Ordinal))
            {
                continue;
            }

            int nameStart = SkipWhitespace(masked, index);
            if (nameStart >= masked.Length || !IsIdentifierStart(masked[nameStart]))
            {
                continue;
            }

            int nameEnd = ReadIdentifierEnd(masked, nameStart);
            int openParen = SkipWhitespace(masked, nameEnd);
            if (openParen < masked.Length && masked[openParen] == '(')
            {
                producers.Add(masked.Substring(nameStart, nameEnd - nameStart));
            }

            index = nameEnd;
        }
    }

    private static int ReadIdentifierEnd(string text, int index)
    {
        while (index < text.Length && IsIdentifierPart(text[index]))
        {
            index++;
        }

        return index;
    }

    private static string ReadIdentifierBefore(string text, int index)
    {
        int end = PreviousSignificantIndex(text, index);
        if (end < 0 || !IsIdentifierPart(text[end]))
        {
            return null;
        }

        int start = end;
        while (start > 0 && IsIdentifierPart(text[start - 1]))
        {
            start--;
        }

        return text.Substring(start, end - start + 1);
    }

    private static int SkipWhitespace(string text, int index)
    {
        while (index < text.Length && char.IsWhiteSpace(text[index]))
        {
            index++;
        }

        return index;
    }

    private static int PreviousSignificantIndex(string text, int index)
    {
        int cursor = index - 1;
        while (cursor >= 0 && char.IsWhiteSpace(text[cursor]))
        {
            cursor--;
        }

        return cursor;
    }

    private static int CountNewlines(string text, int start, int end)
    {
        int count = 0;
        for (int index = start; index < end && index < text.Length; index++)
        {
            if (text[index] == '\n')
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>Collects the stable operation ids that have a display key.</summary>
    internal static HashSet<string> MappedOperationIds(GuiEnglishAllowList allowList)
    {
        HashSet<string> operations = new HashSet<string>(StringComparer.Ordinal);
        AddGroupValues(allowList, OperationDisplayKeySource, operations);
        AddGroupValues(allowList, OperationConstantSource, operations);
        return operations;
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

    /// <summary>Parses the checked-in unkeyed report-body inventory.</summary>
    /// <remarks>
    /// Each entry is a <c>member:</c>, <c>body:</c>, optional <c>occurrence:</c>, and
    /// <c>reason:</c> block under a <c>file:</c> group. The reason must start with one of the
    /// three classification prefixes, so an entry cannot record editor prose as "accepted" without
    /// claiming a framework, pure-logic, or runtime origin. A duplicate identity, a missing field,
    /// an unknown line, and an invalid occurrence are parser violations.
    /// </remarks>
    internal static UnkeyedReportInventory ParseUnkeyedReportInventory(
        IEnumerable<string> lines)
    {
        List<UnkeyedReportInventoryEntry> entries = [];
        List<GuiEnglishViolation> violations = [];
        Dictionary<string, UnkeyedReportInventoryEntry> identities =
            new Dictionary<string, UnkeyedReportInventoryEntry>(StringComparer.Ordinal);
        string file = null;
        string member = null;
        string body = null;
        string reason = null;
        UnkeyedReportReasonKind reasonKind = default;
        int occurrence = 1;
        bool hasOccurrence = false;
        int entryLine = 0;
        bool entryStarted = false;
        bool entryInvalid = false;
        int lineNumber = 0;

        void ResetEntry()
        {
            member = null;
            body = null;
            reason = null;
            reasonKind = default;
            occurrence = 1;
            hasOccurrence = false;
            entryLine = 0;
            entryStarted = false;
            entryInvalid = false;
        }

        void FinishEntry()
        {
            if (!entryStarted)
            {
                return;
            }

            if (entryInvalid)
            {
                ResetEntry();
                return;
            }

            if (body == null)
            {
                violations.Add(GuiEnglishViolation.MalformedUnkeyedReportInventory(
                    entryLine,
                    "The entry for member '" + member + "' has no 'body:' line."));
                ResetEntry();
                return;
            }

            if (reason == null)
            {
                violations.Add(GuiEnglishViolation.MalformedUnkeyedReportInventory(
                    entryLine,
                    "The entry for member '" + member + "' and body '" + body + "' has no 'reason:' line."));
                ResetEntry();
                return;
            }

            UnkeyedReportInventoryEntry entry = new UnkeyedReportInventoryEntry(
                file,
                member,
                body,
                occurrence,
                reasonKind,
                reason,
                entryLine);
            if (identities.TryGetValue(entry.Identity, out UnkeyedReportInventoryEntry existing))
            {
                violations.Add(GuiEnglishViolation.DuplicateUnkeyedReportEntry(
                    entryLine,
                    existing.Line,
                    file,
                    member,
                    body,
                    occurrence));
                ResetEntry();
                return;
            }

            identities.Add(entry.Identity, entry);
            entries.Add(entry);
            ResetEntry();
        }

        foreach (string line in lines)
        {
            lineNumber++;
            string trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed[0] == '#')
            {
                continue;
            }

            if (trimmed.StartsWith("file:", StringComparison.Ordinal))
            {
                FinishEntry();
                string path = trimmed.Substring("file:".Length).Trim();
                if (path.Length == 0)
                {
                    violations.Add(GuiEnglishViolation.MalformedUnkeyedReportInventory(
                        lineNumber,
                        "A 'file:' group has no path."));
                    file = null;
                    continue;
                }

                file = path;
                continue;
            }

            if (trimmed.StartsWith("member:", StringComparison.Ordinal))
            {
                FinishEntry();
                string value = trimmed.Substring("member:".Length).Trim();
                if (file == null)
                {
                    violations.Add(GuiEnglishViolation.MalformedUnkeyedReportInventory(
                        lineNumber,
                        "A 'member:' entry appears before the first 'file:' group."));
                    continue;
                }

                if (value.Length == 0)
                {
                    violations.Add(GuiEnglishViolation.MalformedUnkeyedReportInventory(
                        lineNumber,
                        "A 'member:' entry has no name."));
                    continue;
                }

                member = value;
                entryLine = lineNumber;
                entryStarted = true;
                continue;
            }

            if (!entryStarted)
            {
                violations.Add(GuiEnglishViolation.MalformedUnkeyedReportInventory(
                    lineNumber,
                    "A field appears before the first 'member:' entry."));
                continue;
            }

            if (trimmed.StartsWith("body:", StringComparison.Ordinal))
            {
                string value = trimmed.Substring("body:".Length).Trim();
                if (body != null || value.Length == 0)
                {
                    violations.Add(GuiEnglishViolation.MalformedUnkeyedReportInventory(
                        lineNumber,
                        "An entry must have exactly one non-empty 'body:' line."));
                    entryInvalid = true;
                    continue;
                }

                body = value;
                continue;
            }

            if (trimmed.StartsWith("occurrence:", StringComparison.Ordinal))
            {
                string value = trimmed.Substring("occurrence:".Length).Trim();
                if (hasOccurrence
                    || !int.TryParse(
                        value,
                        NumberStyles.None,
                        CultureInfo.InvariantCulture,
                        out occurrence)
                    || occurrence < 1)
                {
                    violations.Add(GuiEnglishViolation.MalformedUnkeyedReportInventory(
                        lineNumber,
                        "An 'occurrence:' line must appear once and be a positive integer."));
                    entryInvalid = true;
                    continue;
                }

                hasOccurrence = true;
                continue;
            }

            if (trimmed.StartsWith("reason:", StringComparison.Ordinal))
            {
                string value = trimmed.Substring("reason:".Length).Trim();
                if (reason != null
                    || !TryParseUnkeyedReportReason(value, out reasonKind, out string detail))
                {
                    violations.Add(GuiEnglishViolation.MalformedUnkeyedReportInventory(
                        lineNumber,
                        "A 'reason:' line must appear once and start with 'framework diagnostic:', "
                        + "'pure-logic error:', or 'runtime text:'."));
                    entryInvalid = true;
                    continue;
                }

                reason = detail;
                continue;
            }

            violations.Add(GuiEnglishViolation.MalformedUnkeyedReportInventory(
                lineNumber,
                "Unrecognized inventory line '" + trimmed + "'."));
            entryInvalid = true;
        }

        FinishEntry();
        return new UnkeyedReportInventory(entries, violations);
    }

    private static bool TryParseUnkeyedReportReason(
        string value,
        out UnkeyedReportReasonKind kind,
        out string detail)
    {
        const string FrameworkPrefix = "framework diagnostic:";
        const string PureLogicPrefix = "pure-logic error:";
        const string RuntimePrefix = "runtime text:";
        if (value.StartsWith(FrameworkPrefix, StringComparison.Ordinal))
        {
            kind = UnkeyedReportReasonKind.FrameworkDiagnostic;
            detail = value.Substring(FrameworkPrefix.Length).Trim();
            return detail.Length > 0;
        }

        if (value.StartsWith(PureLogicPrefix, StringComparison.Ordinal))
        {
            kind = UnkeyedReportReasonKind.PureLogicError;
            detail = value.Substring(PureLogicPrefix.Length).Trim();
            return detail.Length > 0;
        }

        if (value.StartsWith(RuntimePrefix, StringComparison.Ordinal))
        {
            kind = UnkeyedReportReasonKind.RuntimeText;
            detail = value.Substring(RuntimePrefix.Length).Trim();
            return detail.Length > 0;
        }

        kind = default;
        detail = null;
        return false;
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

    /// <summary>Collects the invocations of one C# source text in source order.</summary>
    /// <remarks>
    /// An invocation is an identifier followed by a parenthesized argument list. Comments,
    /// character literals, and string literals are skipped while looking for identifiers, so text
    /// inside them cannot open or close a call. Each argument keeps its source text, the literals
    /// found anywhere inside it, and the line of its first token. A control-flow keyword is not an
    /// invocation: its parenthesized condition is scanned normally, so a report sink nested there
    /// is still found, while every other invocation consumes its argument list exactly once.
    /// </remarks>
    internal static IReadOnlyList<SourceInvocation> ScanInvocations(string source)
    {
        List<SourceInvocation> invocations = [];
        int[] lineStarts = BuildLineStarts(source);
        int index = 0;
        while (index < source.Length)
        {
            char current = source[index];
            if (current == '/' && Peek(source, index + 1) == '/')
            {
                index = SkipLineComment(source, index);
                continue;
            }

            if (current == '/' && Peek(source, index + 1) == '*')
            {
                int line = 0;
                index = SkipBlockComment(source, index, ref line);
                continue;
            }

            if (current == '\'')
            {
                int line = 0;
                index = SkipCharacterLiteral(source, index, ref line);
                continue;
            }

            if (TryReadStringStart(source, index, out int quoteIndex, out bool verbatim))
            {
                int line = 0;
                _ = ReadStringLiteral(source, quoteIndex, verbatim, ref line, out int endIndex);
                index = endIndex;
                continue;
            }

            if (!IsIdentifierStart(current))
            {
                index++;
                continue;
            }

            int identifierStart = index;
            index++;
            while (index < source.Length && IsIdentifierPart(source[index]))
            {
                index++;
            }

            string methodName = source.Substring(identifierStart, index - identifierStart);
            int cursor = index;
            while (cursor < source.Length && char.IsWhiteSpace(source[cursor]))
            {
                cursor++;
            }

            if (cursor >= source.Length || source[cursor] != '(')
            {
                continue;
            }

            if (IsControlFlowKeyword(methodName))
            {
                index = cursor + 1;
                continue;
            }

            IReadOnlyList<InvocationArgument> arguments = ReadArguments(
                source,
                cursor,
                lineStarts,
                out int closeIndex);
            if (IsMethodDeclaration(source, identifierStart, closeIndex))
            {
                index = closeIndex + 1;
                continue;
            }

            invocations.Add(new SourceInvocation(
                methodName,
                ReadReceiver(source, identifierStart),
                LineAt(lineStarts, identifierStart),
                arguments,
                identifierStart));
            index = closeIndex + 1;
        }

        return invocations;
    }

    private static IReadOnlyList<InvocationArgument> ReadArguments(
        string source,
        int openParenIndex,
        int[] lineStarts,
        out int closeIndex)
    {
        List<InvocationArgument> arguments = [];
        List<ScannedLiteral> literals = [];
        int argumentStart = openParenIndex + 1;
        int depth = 0;
        int index = argumentStart;
        while (index < source.Length)
        {
            char current = source[index];
            if (current == '/' && Peek(source, index + 1) == '/')
            {
                index = SkipLineComment(source, index);
                continue;
            }

            if (current == '/' && Peek(source, index + 1) == '*')
            {
                int commentLine = 0;
                index = SkipBlockComment(source, index, ref commentLine);
                continue;
            }

            if (current == '\'')
            {
                int characterLine = 0;
                index = SkipCharacterLiteral(source, index, ref characterLine);
                continue;
            }

            if (TryReadStringStart(source, index, out int quoteIndex, out bool verbatim))
            {
                int startLine = LineAt(lineStarts, index);
                int stringLine = 0;
                string value = ReadStringLiteral(
                    source,
                    quoteIndex,
                    verbatim,
                    ref stringLine,
                    out int endIndex);
                if (value.Length > 0)
                {
                    literals.Add(new ScannedLiteral(startLine, value, false));
                }

                index = endIndex;
                continue;
            }

            if (current == '(' || current == '[' || current == '{')
            {
                depth++;
                index++;
                continue;
            }

            if (current == ')')
            {
                if (depth == 0)
                {
                    AddArgument(source, argumentStart, index, literals, lineStarts, arguments);
                    closeIndex = index;
                    return arguments;
                }

                depth--;
                index++;
                continue;
            }

            if (current == ']' || current == '}')
            {
                if (depth > 0)
                {
                    depth--;
                }

                index++;
                continue;
            }

            if (current == ',' && depth == 0)
            {
                AddArgument(source, argumentStart, index, literals, lineStarts, arguments);
                literals = [];
                index++;
                argumentStart = index;
                continue;
            }

            index++;
        }

        closeIndex = source.Length;
        return arguments;
    }

    private static void AddArgument(
        string source,
        int start,
        int end,
        List<ScannedLiteral> literals,
        int[] lineStarts,
        List<InvocationArgument> arguments)
    {
        int first = start;
        while (first < end && char.IsWhiteSpace(source[first]))
        {
            first++;
        }

        int last = end;
        while (last > first && char.IsWhiteSpace(source[last - 1]))
        {
            last--;
        }

        string text = first < last ? source.Substring(first, last - first) : string.Empty;
        arguments.Add(new InvocationArgument(
            text,
            LineAt(lineStarts, first < end ? first : start),
            literals.ToArray()));
    }

    private static InvocationArgument FindMessageArgument(SourceInvocation invocation)
    {
        foreach (InvocationArgument argument in invocation.Arguments)
        {
            if (argument.Text.StartsWith("message:", StringComparison.Ordinal))
            {
                return argument;
            }
        }

        return invocation.Arguments.Count > 2 ? invocation.Arguments[2] : null;
    }

    /// <summary>
    /// Finds the member whose brace range encloses a call site, for the inventory identity.
    /// </summary>
    /// <remarks>
    /// The innermost brace pair containing the call names the member. A method body is preceded by
    /// its parameter list, so the identifier before that list is the method name. Property,
    /// accessor, and nested block braces are handled by skipping accessor and control keywords and
    /// walking outward. A lambda body has no name of its own and is attributed to the member that
    /// contains it.
    /// </remarks>
    private static string FindEnclosingMember(string source, int offset)
    {
        string masked = MaskText(source);
        Stack<int> openBraces = new Stack<int>();
        string innermost = null;
        int innermostOpen = -1;
        for (int index = 0; index < masked.Length; index++)
        {
            if (masked[index] == '{')
            {
                openBraces.Push(index);
                continue;
            }

            if (masked[index] != '}' || openBraces.Count == 0)
            {
                continue;
            }

            int open = openBraces.Pop();
            if (open >= offset || index <= offset || open <= innermostOpen)
            {
                continue;
            }

            string name = MemberNameBefore(masked, open);
            if (name != null)
            {
                innermost = name;
                innermostOpen = open;
            }
        }

        return innermost;
    }

    /// <summary>
    /// True when an identifier plus argument list is a method declaration rather than a call.
    /// </summary>
    /// <remarks>
    /// The report-authoring rules inspect calls, so the method declarations of
    /// <c>ApplyReport.Error</c> and <c>ApplyReport.Warning</c> must not be mistaken for unkeyed
    /// bodies. A declaration is followed by a body, an expression body, or a semicolon, and is
    /// preceded by a return type or modifier keyword; an expression prefix such as
    /// <c>return</c> marks a call instead.
    /// </remarks>
    private static bool IsMethodDeclaration(string source, int identifierStart, int closeIndex)
    {
        int after = SkipWhitespace(source, closeIndex + 1);
        if (after >= source.Length
            || (source[after] != '{' && source[after] != '=' && source[after] != ';'))
        {
            return false;
        }

        int before = PreviousSignificantIndex(source, identifierStart);
        if (before < 0)
        {
            return false;
        }

        if (source[before] == '>')
        {
            return true;
        }

        if (!IsIdentifierPart(source[before]))
        {
            return false;
        }

        string token = ReadIdentifierBefore(source, identifierStart);
        if (token == null)
        {
            return false;
        }

        if (IsDeclarationKeyword(token))
        {
            return true;
        }

        return !IsExpressionPrefixKeyword(token);
    }

    private static bool IsDeclarationKeyword(string name)
    {
        switch (name)
        {
            case "public":
            case "private":
            case "protected":
            case "internal":
            case "static":
            case "abstract":
            case "virtual":
            case "sealed":
            case "override":
            case "extern":
            case "unsafe":
            case "async":
            case "partial":
            case "readonly":
            case "void":
            case "string":
            case "bool":
            case "byte":
            case "sbyte":
            case "short":
            case "ushort":
            case "int":
            case "uint":
            case "long":
            case "ulong":
            case "float":
            case "double":
            case "decimal":
            case "char":
            case "object":
            case "dynamic":
                return true;
            default:
                return false;
        }
    }

    private static bool IsExpressionPrefixKeyword(string name)
    {
        switch (name)
        {
            case "return":
            case "await":
            case "throw":
            case "yield":
            case "case":
            case "else":
            case "in":
            case "out":
            case "ref":
            case "is":
            case "as":
            case "new":
            case "typeof":
            case "sizeof":
            case "default":
            case "nameof":
            case "when":
            case "and":
            case "or":
            case "not":
            case "with":
                return true;
            default:
                return false;
        }
    }

    private static string MemberNameBefore(string masked, int openBrace)
    {
        int previous = PreviousSignificantIndex(masked, openBrace);
        if (previous < 0)
        {
            return null;
        }

        if (masked[previous] == ')')
        {
            int openParenthesis = FindMatchingOpenParenthesis(masked, previous);
            if (openParenthesis < 0)
            {
                return null;
            }

            string methodName = ReadIdentifierBefore(masked, openParenthesis);
            return methodName != null && !IsControlKeyword(methodName) ? methodName : null;
        }

        if (!IsIdentifierPart(masked[previous]))
        {
            return null;
        }

        string name = ReadIdentifierBefore(masked, openBrace);
        return name != null && !IsBlockKeyword(name) ? name : null;
    }

    private static int FindMatchingOpenParenthesis(string masked, int closeParenthesis)
    {
        int depth = 0;
        for (int index = closeParenthesis; index >= 0; index--)
        {
            if (masked[index] == ')')
            {
                depth++;
            }
            else if (masked[index] == '(')
            {
                depth--;
                if (depth == 0)
                {
                    return index;
                }
            }
        }

        return -1;
    }

    private static bool IsControlKeyword(string name)
    {
        switch (name)
        {
            case "checked":
            case "unchecked":
            case "nameof":
            case "typeof":
            case "sizeof":
            case "default":
                return true;
            default:
                return IsControlFlowKeyword(name);
        }
    }

    private static bool IsControlFlowKeyword(string name)
    {
        switch (name)
        {
            case "if":
            case "for":
            case "foreach":
            case "while":
            case "switch":
            case "catch":
            case "using":
            case "lock":
            case "fixed":
            case "when":
                return true;
            default:
                return false;
        }
    }

    private static bool IsBlockKeyword(string name)
    {
        switch (name)
        {
            case "try":
            case "else":
            case "do":
            case "finally":
            case "unsafe":
            case "checked":
            case "unchecked":
            case "switch":
            case "get":
            case "set":
            case "init":
            case "add":
            case "remove":
            case "new":
            case "where":
                return true;
            default:
                return false;
        }
    }

    /// <summary>
    /// Normalizes a message-argument expression into the stable text the inventory matches.
    /// </summary>
    /// <remarks>
    /// Comments are removed, whitespace runs collapse to one space, a leading <c>message:</c>
    /// argument label is dropped, and the ends are trimmed. A literal body is excluded before this
    /// point, so masking its text never hides editor prose.
    /// </remarks>
    private static string NormalizeReportBody(string text)
    {
        string value = text.Trim();
        if (value.StartsWith("message:", StringComparison.Ordinal))
        {
            value = value.Substring("message:".Length).Trim();
        }

        string masked = MaskText(value);
        StringBuilder builder = new StringBuilder(masked.Length);
        bool pendingSpace = false;
        foreach (char character in masked)
        {
            if (char.IsWhiteSpace(character))
            {
                pendingSpace = builder.Length > 0;
                continue;
            }

            if (pendingSpace)
            {
                builder.Append(' ');
            }

            builder.Append(character);
            pendingSpace = false;
        }

        return builder.ToString();
    }

    private static bool IsLoggerReceiver(string receiver)
    {
        return string.Equals(receiver, "ModLog", StringComparison.Ordinal)
            || string.Equals(receiver, "Debug", StringComparison.Ordinal)
            || string.Equals(receiver, "Console", StringComparison.Ordinal)
            || string.Equals(receiver, "Logger", StringComparison.Ordinal)
            || string.Equals(receiver, "Log", StringComparison.Ordinal);
    }

    private static void AddGroupValues(
        GuiEnglishAllowList allowList,
        string path,
        HashSet<string> values)
    {
        if (!allowList.EntriesByFile.TryGetValue(
            path,
            out IReadOnlyList<GuiEnglishAllowListEntry> entries))
        {
            return;
        }

        foreach (GuiEnglishAllowListEntry entry in entries)
        {
            values.Add(entry.Value);
        }
    }

    private static bool IsBuildOutputPath(string path)
    {
        return path.IndexOf("/obj/", StringComparison.Ordinal) >= 0
            || path.IndexOf("/bin/", StringComparison.Ordinal) >= 0;
    }

    private static int[] BuildLineStarts(string source)
    {
        List<int> starts = [0];
        for (int index = 0; index < source.Length; index++)
        {
            if (source[index] == '\n')
            {
                starts.Add(index + 1);
            }
        }

        return starts.ToArray();
    }

    private static int LineAt(int[] lineStarts, int index)
    {
        int low = 0;
        int high = lineStarts.Length - 1;
        while (low <= high)
        {
            int middle = low + ((high - low) / 2);
            if (lineStarts[middle] <= index)
            {
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        return high + 1;
    }

    private static bool IsIdentifierStart(char value)
    {
        return char.IsLetter(value) || value == '_';
    }

    private static bool IsIdentifierPart(char value)
    {
        return char.IsLetterOrDigit(value) || value == '_';
    }

    private static string ReadReceiver(string source, int identifierStart)
    {
        int cursor = identifierStart - 1;
        while (cursor >= 0 && char.IsWhiteSpace(source[cursor]))
        {
            cursor--;
        }

        if (cursor < 0 || source[cursor] != '.')
        {
            return null;
        }

        cursor--;
        while (cursor >= 0 && char.IsWhiteSpace(source[cursor]))
        {
            cursor--;
        }

        int end = cursor + 1;
        while (cursor >= 0 && IsIdentifierPart(source[cursor]))
        {
            cursor--;
        }

        return end > cursor + 1 ? source.Substring(cursor + 1, end - cursor - 1) : null;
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

    /// <summary>One drawn template argument of a keyed report call and its first-token line.</summary>
    private sealed class ReportTemplateArgument
    {
        internal ReportTemplateArgument(string text, int line)
        {
            Text = text;
            Line = line;
        }

        /// <summary>Argument source text, or one element of a <c>params</c> array initializer.</summary>
        internal string Text { get; }

        /// <summary>One-based line of the argument's first non-whitespace character.</summary>
        internal int Line { get; }
    }

    /// <summary>One argument expression with its comments and literals masked out.</summary>
    private sealed class ArgumentScan
    {
        internal ArgumentScan(string maskedText, IReadOnlyList<ArgumentLiteral> literals)
        {
            MaskedText = maskedText;
            Literals = literals;
        }

        /// <summary>Argument source with comments and character/string literal text blanked.</summary>
        internal string MaskedText { get; }

        /// <summary>String literals found in the argument, with their offsets and lines.</summary>
        internal IReadOnlyList<ArgumentLiteral> Literals { get; }
    }

    /// <summary>One string literal of an argument expression.</summary>
    private sealed class ArgumentLiteral
    {
        internal ArgumentLiteral(string value, int line, int start, int end, bool interpolated)
        {
            Value = value;
            Line = line;
            Start = start;
            End = end;
            IsInterpolated = interpolated;
        }

        /// <summary>Runtime literal value, or the literal text when it is interpolated.</summary>
        internal string Value { get; }

        /// <summary>One-based line of the literal's opening quote.</summary>
        internal int Line { get; }

        /// <summary>Offset of the literal's first prefix character.</summary>
        internal int Start { get; }

        /// <summary>Offset just past the literal's closing quote.</summary>
        internal int End { get; }

        /// <summary>True when the literal carries interpolation holes.</summary>
        internal bool IsInterpolated { get; }
    }

    /// <summary>A half-open character range inside one argument expression.</summary>
    private readonly struct TextRange
    {
        internal TextRange(int start, int end)
        {
            Start = start;
            End = end;
        }

        internal int Start { get; }

        internal int End { get; }
    }

    /// <summary>One enum identity found in a report template argument.</summary>
    private sealed class EnumArgumentReference
    {
        internal EnumArgumentReference(string text, bool isTextConversion)
        {
            Text = text;
            IsTextConversion = isTextConversion;
        }

        /// <summary>Enum value spelling, such as <c>ActivePage</c> or <c>EditorPage.Additions</c>.</summary>
        internal string Text { get; }

        /// <summary>True when the value is converted to text before it reaches the slot.</summary>
        internal bool IsTextConversion { get; }
    }

    /// <summary>
    /// Type facts the report-argument rule derives from the production sources: enum names,
    /// enum-typed names per source, enum-typed member names, and drawn-text producer methods.
    /// </summary>
    private sealed class ReportArgumentFacts
    {
        private static readonly HashSet<string> EmptyNames = new HashSet<string>(StringComparer.Ordinal);

        private readonly Dictionary<string, HashSet<string>> _enumTypedNamesByFile;

        private ReportArgumentFacts(
            HashSet<string> enumNames,
            HashSet<string> enumTypedMemberNames,
            HashSet<string> drawnTextProducers,
            Dictionary<string, HashSet<string>> enumTypedNamesByFile)
        {
            EnumNames = enumNames;
            EnumTypedMemberNames = enumTypedMemberNames;
            DrawnTextProducers = drawnTextProducers;
            _enumTypedNamesByFile = enumTypedNamesByFile;
        }

        /// <summary>Every enum type declared by the scanned sources.</summary>
        internal HashSet<string> EnumNames { get; }

        /// <summary>Every enum-typed name whose casing marks it as a member.</summary>
        internal HashSet<string> EnumTypedMemberNames { get; }

        /// <summary>Methods whose return type is <c>ReportTextArgument</c>.</summary>
        internal HashSet<string> DrawnTextProducers { get; }

        internal static ReportArgumentFacts Collect(IEnumerable<KeyValuePair<string, string>> sources)
        {
            List<KeyValuePair<string, string>> sourceList = sources.ToList();
            List<KeyValuePair<string, string>> maskedSources = [];
            foreach (KeyValuePair<string, string> source in sourceList)
            {
                maskedSources.Add(new KeyValuePair<string, string>(
                    source.Key,
                    MaskText(source.Value)));
            }

            HashSet<string> enumNames = new HashSet<string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> source in maskedSources)
            {
                CollectEnumDeclarations(source.Value, enumNames);
            }

            Dictionary<string, HashSet<string>> byFile =
                new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            Dictionary<string, HashSet<string>> declaredTypesByMemberName =
                new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            HashSet<string> producers = new HashSet<string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, string> source in maskedSources)
            {
                HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
                CollectEnumTypedNames(source.Value, enumNames, names);
                CollectDeclaredTypes(source.Value, declaredTypesByMemberName);
                CollectDrawnTextProducers(source.Value, producers);
                byFile.Add(source.Key, names);
            }

            HashSet<string> memberNames = UnambiguousEnumTypedMemberNames(
                declaredTypesByMemberName,
                enumNames);
            return new ReportArgumentFacts(enumNames, memberNames, producers, byFile);
        }

        /// <summary>
        /// Keeps the member-looking names whose every recorded declaration is typed by an enum, so
        /// a shared name such as <c>Type</c> is never matched for the wrong member.
        /// </summary>
        private static HashSet<string> UnambiguousEnumTypedMemberNames(
            Dictionary<string, HashSet<string>> declaredTypesByMemberName,
            HashSet<string> enumNames)
        {
            HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
            foreach (KeyValuePair<string, HashSet<string>> pair in declaredTypesByMemberName)
            {
                string name = pair.Key;
                if (!char.IsUpper(name[0]) && name[0] != '_')
                {
                    continue;
                }

                bool allEnumTyped = true;
                foreach (string typeToken in pair.Value)
                {
                    if (!enumNames.Contains(typeToken))
                    {
                        allEnumTyped = false;
                        break;
                    }
                }

                if (allEnumTyped)
                {
                    names.Add(name);
                }
            }

            return names;
        }

        internal HashSet<string> EnumTypedNamesIn(string file)
        {
            return _enumTypedNamesByFile.TryGetValue(file, out HashSet<string> names)
                ? names
                : EmptyNames;
        }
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

/// <summary>One invocation found in a scanned source, with its receiver and arguments.</summary>
internal sealed class SourceInvocation
{
    internal SourceInvocation(
        string methodName,
        string receiver,
        int line,
        IReadOnlyList<InvocationArgument> arguments,
        int offset)
    {
        MethodName = methodName;
        Receiver = receiver;
        Line = line;
        Arguments = arguments;
        Offset = offset;
    }

    internal string MethodName { get; }

    /// <summary>Identifier before the dot, or null for an unqualified call.</summary>
    internal string Receiver { get; }

    /// <summary>One-based line of the method identifier.</summary>
    internal int Line { get; }

    /// <summary>Zero-based offset of the method identifier in the scanned source.</summary>
    internal int Offset { get; }

    internal IReadOnlyList<InvocationArgument> Arguments { get; }
}

/// <summary>One argument of an invocation, its text, and the literals found inside it.</summary>
internal sealed class InvocationArgument
{
    internal InvocationArgument(string text, int line, IReadOnlyList<ScannedLiteral> literals)
    {
        Text = text;
        Line = line;
        Literals = literals;
    }

    /// <summary>Trimmed argument source text.</summary>
    internal string Text { get; }

    /// <summary>One-based line of the argument's first non-whitespace token.</summary>
    internal int Line { get; }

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

/// <summary>Why an unkeyed report body is allowed to stay untranslated.</summary>
internal enum UnkeyedReportReasonKind
{
    /// <summary>Text authored by the Level Framework, a dependency, or the engine.</summary>
    FrameworkDiagnostic,

    /// <summary>A validation, identity, or serialization result returned through an out parameter.</summary>
    PureLogicError,

    /// <summary>Text authored by a runtime component and copied unchanged.</summary>
    RuntimeText,
}

/// <summary>One classified unkeyed report-body call site.</summary>
internal sealed class UnkeyedReportInventoryEntry
{
    internal UnkeyedReportInventoryEntry(
        string file,
        string member,
        string body,
        int occurrence,
        UnkeyedReportReasonKind reasonKind,
        string reason,
        int line)
    {
        File = file;
        Member = member;
        Body = body;
        Occurrence = occurrence;
        ReasonKind = reasonKind;
        Reason = reason;
        Line = line;
        Identity = UnkeyedReportInventory.SiteIdentity(
            UnkeyedReportInventory.SiteIdentity(file, member, body),
            occurrence);
    }

    /// <summary>Repository-relative production source path.</summary>
    internal string File { get; }

    /// <summary>Method or property whose body contains the call.</summary>
    internal string Member { get; }

    /// <summary>Normalized message-argument expression.</summary>
    internal string Body { get; }

    /// <summary>One-based index among identical file/member/body sites.</summary>
    internal int Occurrence { get; }

    /// <summary>Classification category that permits the body to stay untranslated.</summary>
    internal UnkeyedReportReasonKind ReasonKind { get; }

    /// <summary>Why this specific body belongs to the category.</summary>
    internal string Reason { get; }

    /// <summary>One-based inventory line where the entry begins.</summary>
    internal int Line { get; }

    /// <summary>Stable identity the evaluator matches against a call site.</summary>
    internal string Identity { get; }
}

/// <summary>The parsed unkeyed report-body inventory and its parser violations.</summary>
internal sealed class UnkeyedReportInventory
{
    internal static readonly UnkeyedReportInventory Empty = new UnkeyedReportInventory([], []);

    private readonly HashSet<string> _identities;

    internal UnkeyedReportInventory(
        IReadOnlyList<UnkeyedReportInventoryEntry> entries,
        IReadOnlyList<GuiEnglishViolation> violations)
    {
        Entries = entries;
        Violations = violations;
        _identities = new HashSet<string>(
            entries.Select(entry => entry.Identity),
            StringComparer.Ordinal);
    }

    internal IReadOnlyList<UnkeyedReportInventoryEntry> Entries { get; }

    internal IReadOnlyList<GuiEnglishViolation> Violations { get; }

    internal bool Contains(string identity)
    {
        return _identities.Contains(identity);
    }

    internal static string SiteIdentity(string file, string member, string body)
    {
        return file + "\u001F" + member + "\u001F" + body;
    }

    internal static string SiteIdentity(string site, int occurrence)
    {
        return site + "\u001F" + occurrence.ToString(CultureInfo.InvariantCulture);
    }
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
    UnkeyedOperationLiteral,
    UnkeyedReportMessage,
    UninventoriedReportBody,
    StaleUnkeyedReportEntry,
    MalformedUnkeyedReportInventory,
    DuplicateUnkeyedReportEntry,
    UntranslatedReportArgument,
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

    internal static GuiEnglishViolation UnkeyedOperationLiteral(
        string file,
        int line,
        string literal,
        string method)
    {
        return new GuiEnglishViolation(
            GuiEnglishViolationKind.UnkeyedOperationLiteral,
            file,
            line,
            literal,
            "Operation literal '" + literal + "' at " + file + ":" + line
            + " is passed to " + method + " without a display key. Register the id in "
            + "ApplyReportUiTextComposer.OperationDisplayKey and its allow-list group so the "
            + "last-report line draws a localized operation name.");
    }

    internal static GuiEnglishViolation UnkeyedReportMessage(
        string file,
        int line,
        string literal,
        string method)
    {
        return new GuiEnglishViolation(
            GuiEnglishViolationKind.UnkeyedReportMessage,
            file,
            line,
            literal,
            "Report message literal '" + literal + "' at " + file + ":" + line
            + " is passed to ApplyReport." + method + " without a key. Use the keyed "
            + method + "Key helper with an editor.report.message.* key; a literal body can never "
            + "be justified by the unkeyed-report inventory.");
    }

    internal static GuiEnglishViolation UninventoriedReportBody(
        string file,
        int line,
        string method,
        string member,
        string body,
        int occurrence)
    {
        return new GuiEnglishViolation(
            GuiEnglishViolationKind.UninventoriedReportBody,
            file,
            line,
            body,
            "Unkeyed report body '" + body + "' at " + file + ":" + line + " in member '"
            + member + "' (occurrence " + occurrence + ") is passed to ApplyReport." + method
            + " and is not classified. Use the keyed " + method + "Key helper, or add an entry "
            + "for this file, member, body, and occurrence to "
            + UnkeyedReportInventoryLabel + " with a framework-diagnostic, pure-logic-error, or "
            + "runtime-text reason.");
    }

    internal static GuiEnglishViolation StaleUnkeyedReportEntry(
        UnkeyedReportInventoryEntry entry)
    {
        return new GuiEnglishViolation(
            GuiEnglishViolationKind.StaleUnkeyedReportEntry,
            entry.File,
            entry.Line,
            entry.Body,
            "Stale unkeyed-report inventory entry for '" + entry.File + "' member '"
            + entry.Member + "' body '" + entry.Body + "' occurrence " + entry.Occurrence
            + " at " + UnkeyedReportInventoryLabel + ":" + entry.Line
            + " no longer matches an ApplyReport.Error or ApplyReport.Warning call site. "
            + "Remove the entry or restore the call site.");
    }

    internal static GuiEnglishViolation MalformedUnkeyedReportInventory(int line, string message)
    {
        return new GuiEnglishViolation(
            GuiEnglishViolationKind.MalformedUnkeyedReportInventory,
            UnkeyedReportInventoryLabel,
            line,
            null,
            message + " (" + UnkeyedReportInventoryLabel + ":" + line + ")");
    }

    internal static GuiEnglishViolation DuplicateUnkeyedReportEntry(
        int line,
        int existingLine,
        string file,
        string member,
        string body,
        int occurrence)
    {
        return new GuiEnglishViolation(
            GuiEnglishViolationKind.DuplicateUnkeyedReportEntry,
            UnkeyedReportInventoryLabel,
            line,
            body,
            "Duplicate unkeyed-report inventory entry for '" + file + "' member '" + member
            + "' body '" + body + "' occurrence " + occurrence + " at "
            + UnkeyedReportInventoryLabel + ":" + line + "; the same identity is already "
            + "declared at " + UnkeyedReportInventoryLabel + ":" + existingLine + ".");
    }

    internal static GuiEnglishViolation UntranslatedEnumArgument(
        string file,
        int line,
        string value,
        string method,
        bool isTextConversion)
    {
        string subject = isTextConversion ? "Enum text argument" : "Enum argument";
        return new GuiEnglishViolation(
            GuiEnglishViolationKind.UntranslatedReportArgument,
            file,
            line,
            value,
            subject + " '" + value + "' at " + file + ":" + line
            + " is passed to " + method + " as a template argument. Pass the drawn name as a "
            + "ReportTextArgument so the translated sentence never formats the enum spelling.");
    }

    internal static GuiEnglishViolation UntranslatedOperationArgument(
        string file,
        int line,
        string value,
        string method)
    {
        return new GuiEnglishViolation(
            GuiEnglishViolationKind.UntranslatedReportArgument,
            file,
            line,
            value,
            "Operation literal '" + value + "' at " + file + ":" + line
            + " is passed to " + method + " as a template argument. Pass its display name as "
            + "ReportTextArgument.Operation so the translated sentence never formats the id.");
    }

    private const string AllowListLabel = GuiEnglishScanner.AllowListRelativePath;

    private const string UnkeyedReportInventoryLabel =
        GuiEnglishScanner.UnkeyedReportInventoryRelativePath;
}