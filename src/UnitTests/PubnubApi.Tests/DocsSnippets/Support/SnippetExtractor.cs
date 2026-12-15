using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace PubnubApi.DocsSnippets.Support;

/// <summary>
/// The options of <see cref="SnippetExtractor.ResolveSnippet"/>, named after the EmbeddedCode props.
/// A string prop of the docs (for example <c>remove="..."</c>) is one pattern, so it is passed as a one-item list.
/// </summary>
public sealed class SnippetOptions
{
    /// <summary>First line (1-based) of the line-based fallback. 0 means no start.</summary>
    public int Start { get; init; }

    /// <summary>Last line of the line-based fallback. 0 means no end.</summary>
    public int End { get; init; }

    /// <summary>Regex patterns removed from the source before extraction, in order.</summary>
    public IReadOnlyList<string>? Remove { get; init; }

    /// <summary>Snippet ids to extract. Null or blank ids request nothing, so the whole source is returned.</summary>
    public IReadOnlyList<string>? Snippets { get; init; }

    /// <summary>Comment prefixes of the markers. Null means <see cref="SnippetExtractor.DefaultPrefixes"/>.</summary>
    public IReadOnlyList<string>? Prefixes { get; init; }
}

/// <summary>What the docs show for one embed: the resolved text, or the ids that were not found.</summary>
/// <param name="Content">The resolved text. Empty when some id is missing.</param>
/// <param name="MissingIds">The requested ids with no code under any of the prefixes.</param>
public sealed record ResolvedSnippet(string Content, IReadOnlyList<string> MissingIds);

/// <summary>
/// A line-by-line C# translation of the docs' snippet extractor (<c>src/helper/codeSnippetFetcher.ts</c> on docs
/// <c>origin/master</c>, blob unchanged since <c>3c69203dc</c>). Method names follow the TypeScript functions.
/// Every block cites the TypeScript lines it translates.
/// The regex patterns go through <see cref="TranslatePattern"/>, which gives them JavaScript semantics
/// (ASCII <c>\d</c> and <c>\w</c>, the JavaScript whitespace set for <c>\s</c>, <c>.</c> not matching CR, and
/// <c>$</c> matching only at the end of the input), so that .NET matches exactly what the docs match.
/// The <c>debug</c> option of the TypeScript code is not supported, because it only writes to the console.
/// </summary>
public static class SnippetExtractor
{
    /// <summary>Default comment prefixes of the markers (codeSnippetFetcher.ts line 142).</summary>
    public static readonly IReadOnlyList<string> DefaultPrefixes = Array.AsReadOnly(new[] { "// ", "# ", "/* ", "<!-- ", "<%-- " });

    // JavaScript WhiteSpace and LineTerminator, the set of \s and String.prototype.trim.
    // Built from code points so that the source holds no raw line separators.
    private static readonly string JsWhitespaceBody = @"\t\n\v\f\r " + (char)0xA0 + (char)0x1680
        + (char)0x2000 + "-" + (char)0x200A + (char)0x2028 + (char)0x2029 + (char)0x202F + (char)0x205F
        + (char)0x3000 + (char)0xFEFF;
    private const string WordClassBody = "a-zA-Z0-9_";
    private const string WordBoundary = "(?:(?<=[a-zA-Z0-9_])(?![a-zA-Z0-9_])|(?<![a-zA-Z0-9_])(?=[a-zA-Z0-9_]))";
    private const string NotWordBoundary = "(?:(?<=[a-zA-Z0-9_])(?=[a-zA-Z0-9_])|(?<![a-zA-Z0-9_])(?![a-zA-Z0-9_]))";

    /// <summary>True for the characters JavaScript treats as whitespace (\s, trim).</summary>
    public static bool IsJsWhitespace(char c)
    {
        switch (c)
        {
            case '\t':
            case '\n':
            case '\v':
            case '\f':
            case '\r':
            case ' ':
            case (char)0xA0:
            case (char)0x1680:
            case (char)0x2028:
            case (char)0x2029:
            case (char)0x202F:
            case (char)0x205F:
            case (char)0x3000:
            case (char)0xFEFF:
                return true;
            default:
                return c >= (char)0x2000 && c <= (char)0x200A;
        }
    }

    /// <summary>JavaScript <c>String.prototype.trim</c>.</summary>
    public static string JsTrim(string text)
    {
        var start = 0;
        var end = text.Length;
        while (start < end && IsJsWhitespace(text[start])) start++;
        while (end > start && IsJsWhitespace(text[end - 1])) end--;
        return text.Substring(start, end - start);
    }

    /// <summary>
    /// Resolves the content to show from already-fetched source text. Translation of <c>resolveSnippet</c>
    /// (codeSnippetFetcher.ts lines 168-235). The docs' remove patterns run first (lines 178-189).
    /// </summary>
    public static ResolvedSnippet ResolveSnippet(string source, SnippetOptions options)
    {
        // Lines 176-177: start and end default to 0; prefixes default to the list above.
        var start = options.Start;
        var end = options.End;
        var prefixes = options.Prefixes ?? DefaultPrefixes;

        // Lines 178-189: the regex removals, in order, on the whole source.
        var data = ApplyRemove(source, options.Remove ?? Array.Empty<string>());

        // Line 200: blank ids request nothing.
        var requested = (options.Snippets ?? Array.Empty<string>())
            .Where(id => JsTrim(id) != string.Empty)
            .ToList();

        // Lines 201-226: extraction, then the missing check, which wins over any content.
        if (requested.Count > 0)
        {
            var extracted = ExtractSnippets(data, requested, prefixes);
            var missing = FindMissingSnippetIds(data, requested, prefixes);
            if (missing.Count > 0)
            {
                return new ResolvedSnippet(string.Empty, missing);
            }

            return new ResolvedSnippet(string.Join("\n", extracted), Array.Empty<string>());
        }

        // Lines 228-234: line-based fallback, the whole source when start and end are 0.
        var lines = Slice(data.Split('\n'), start, end);
        return new ResolvedSnippet(string.Join("\n", lines), Array.Empty<string>());
    }

    /// <summary>
    /// Removes every match of each pattern, in order, with the empty string. Translation of the loop at
    /// codeSnippetFetcher.ts lines 186-189 (<c>data.replace(new RegExp(pattern, 'g'), "")</c>), which is what the
    /// EmbeddedCode component and the remark plugin both run for a <c>remove</c> prop (through resolveSnippet).
    /// </summary>
    public static string ApplyRemove(string content, IReadOnlyList<string> patterns)
    {
        var data = content;
        foreach (var pattern in patterns)
        {
            data = CreateRegex(pattern).Replace(data, string.Empty);
        }

        return data;
    }

    /// <summary>
    /// Returns the source lines from <paramref name="start"/> (1-based) to <paramref name="end"/>. Translation of
    /// <c>slice</c> (codeSnippetFetcher.ts lines 288-298). Zero means no bound.
    /// </summary>
    public static IReadOnlyList<string> Slice(IReadOnlyList<string> lines, int start, int end)
    {
        var result = lines.ToList();
        if (end > 0)
        {
            result = result.Take(end).ToList();
        }

        if (start > 0)
        {
            result = result.Skip(start - 1).ToList();
        }

        return result;
    }

    /// <summary>
    /// Extracts the lines of each requested id. Translation of <c>extractSnippets</c> (codeSnippetFetcher.ts lines 360-573).
    /// The result is the lines of all ids in request order, with no separator. An id with no lines is skipped.
    /// </summary>
    public static IReadOnlyList<string> ExtractSnippets(string content, IReadOnlyList<string> snippetIds, IReadOnlyList<string> prefixInput)
    {
        // Lines 367-369: no ids means the whole content.
        if (snippetIds.Count == 0)
        {
            return new[] { content };
        }

        // Lines 372-375. The TypeScript pushes '// ' onto the caller's array. This translation copies the list instead,
        // which gives the same results because every call that needs the list adds the same default.
        var prefixes = prefixInput.ToList();
        if (prefixes.Count == 0)
        {
            prefixes.Add("// ");
        }

        // Line 381: split on LF only, as String.prototype.split('\n') does.
        var lines = content.Split('\n');
        var result = new List<string>();

        // Lines 391-394: createAnySnippetPattern.
        var anySnippetWithAnyPrefix = CreateRegex(
            "^\\s*(" + CreatePrefixPattern(prefixes) + ")\\s*snippet\\.([a-zA-Z0-9_-]+)\\s*$");

        // Lines 400-408: createHideShowPatterns.
        var combined = CreatePrefixPattern(prefixes);
        var hidePattern = CreateRegex("^\\s*(" + combined + ")\\s*snippet\\.hide\\s*$");
        var showPattern = CreateRegex("^\\s*(" + combined + ")\\s*snippet\\.show\\s*$");

        // Line 415: createBlueprintPattern (lines 345-348).
        var blueprintPattern = CreateRegex(
            "^\\s*(" + combined + ")\\s*blueprint\\.[a-zA-Z0-9_-]+\\s*$");

        // Line 418: each requested id.
        foreach (var snippetId in snippetIds)
        {
            // Line 422: each prefix, tried in order.
            foreach (var prefix in prefixes)
            {
                // Lines 428-432: the id is not escaped, as in the TypeScript code.
                var escapedPrefix = EscapeRegex(prefix);
                var startPattern = CreateRegex("^\\s*" + escapedPrefix + "\\s*snippet\\." + snippetId + "\\s*$");
                var endPattern = CreateRegex("^\\s*" + escapedPrefix + "\\s*snippet\\.end\\s*$");

                // Lines 437-446: the first start marker with this prefix.
                var startIndex = -1;
                for (var i = 0; i < lines.Length; i++)
                {
                    if (startPattern.IsMatch(lines[i]))
                    {
                        startIndex = i + 1;
                        break;
                    }
                }

                // Lines 449-454: try the next prefix.
                if (startIndex == -1)
                {
                    continue;
                }

                // Lines 460-497: the end is the explicit end with the same prefix, or the next marker of
                // another id under any prefix. Hide and show markers and same-id markers are skipped.
                var endIndex = -1;
                for (var i = startIndex; i < lines.Length; i++)
                {
                    var line = lines[i];
                    if (endPattern.IsMatch(line))
                    {
                        endIndex = i;
                        break;
                    }

                    var match = anySnippetWithAnyPrefix.Match(line);
                    if (match.Success)
                    {
                        var matchedId = match.Groups[2].Value;
                        if (matchedId == "hide" || matchedId == "show")
                        {
                            continue;
                        }

                        if (matchedId == snippetId)
                        {
                            continue;
                        }

                        endIndex = i;
                        break;
                    }
                }

                // Lines 500-505: no end marker means the end of the content.
                if (endIndex == -1)
                {
                    endIndex = lines.Length;
                }

                // Line 508: lines.slice(startIndex, endIndex).
                var snippetLines = lines.Skip(startIndex).Take(endIndex - startIndex).ToList();

                // Lines 513-548: hide and show sections, and blueprint markers are dropped.
                var processedLines = new List<string>();
                var isHidden = false;
                foreach (var line in snippetLines)
                {
                    if (hidePattern.IsMatch(line))
                    {
                        isHidden = true;
                        continue;
                    }

                    if (showPattern.IsMatch(line))
                    {
                        isHidden = false;
                        continue;
                    }

                    if (blueprintPattern.IsMatch(line))
                    {
                        continue;
                    }

                    if (!isHidden)
                    {
                        processedLines.Add(line);
                    }
                }

                // Line 551: common indentation.
                var unindentedLines = UnindentCode(processedLines);

                // Lines 553-559: a non-empty block ends the search over prefixes for this id.
                if (unindentedLines.Count > 0)
                {
                    result.AddRange(unindentedLines);
                    break;
                }
            }
        }

        return result;
    }

    /// <summary>
    /// The requested ids that yield no code. Translation of <c>findMissingSnippetIds</c> (codeSnippetFetcher.ts lines 582-590),
    /// which asks <see cref="ExtractSnippets"/> one id at a time.
    /// </summary>
    public static IReadOnlyList<string> FindMissingSnippetIds(string content, IReadOnlyList<string> snippetIds, IReadOnlyList<string> prefixInput)
    {
        return snippetIds
            .Where(snippetId => ExtractSnippets(content, new[] { snippetId }, prefixInput).Count == 0)
            .ToList();
    }

    /// <summary>
    /// Removes the common indentation of the non-blank lines. Translation of <c>unindentCode</c> (codeSnippetFetcher.ts
    /// lines 304-328). Indentation is counted in UTF-16 characters. Blank lines are returned as they are.
    /// </summary>
    internal static IReadOnlyList<string> UnindentCode(IReadOnlyList<string> lines)
    {
        if (lines.Count == 0)
        {
            return lines;
        }

        // Lines 308-316: the smallest indent of a non-blank line.
        var minIndent = int.MaxValue;
        foreach (var line in lines)
        {
            if (!IsBlank(line))
            {
                var indent = FirstNonWhitespace(line);
                if (indent != -1 && indent < minIndent)
                {
                    minIndent = indent;
                }
            }
        }

        // Lines 319-321.
        if (minIndent == int.MaxValue || minIndent == 0)
        {
            return lines;
        }

        // Lines 324-327.
        return lines
            .Select(line => IsBlank(line) ? line : line.Substring(minIndent))
            .ToList();
    }

    /// <summary>Line 336 (createPrefixPattern): the escaped prefixes joined with |.</summary>
    internal static string CreatePrefixPattern(IReadOnlyList<string> prefixes)
    {
        return string.Join("|", prefixes.Select(EscapeRegex));
    }

    /// <summary>Lines 428 and 336: escapes the characters <c>[.*+?^${}()|[\]\\]</c>, as the TypeScript regex does.</summary>
    internal static string EscapeRegex(string text)
    {
        const string special = ".*+?^${}()|[]\\";
        var builder = new StringBuilder(text.Length);
        foreach (var c in text)
        {
            if (special.IndexOf(c) >= 0)
            {
                builder.Append('\\');
            }

            builder.Append(c);
        }

        return builder.ToString();
    }

    private static bool IsBlank(string line)
    {
        foreach (var c in line)
        {
            if (!IsJsWhitespace(c))
            {
                return false;
            }
        }

        return true;
    }

    private static int FirstNonWhitespace(string line)
    {
        for (var i = 0; i < line.Length; i++)
        {
            if (!IsJsWhitespace(line[i]))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Builds a .NET regex with JavaScript semantics (see <see cref="TranslatePattern"/>).</summary>
    internal static Regex CreateRegex(string jsPattern)
    {
        return new Regex(TranslatePattern(jsPattern), RegexOptions.CultureInvariant);
    }

    /// <summary>
    /// Rewrites a JavaScript pattern (no flags) into an equivalent .NET pattern. <c>\s</c>, <c>\d</c>, <c>\w</c>
    /// and <c>\b</c> are ASCII or JavaScript-set classes, <c>.</c> excludes LF, CR, U+2028 and U+2029, and
    /// <c>$</c> means the end of the input. <c>\S</c>, <c>\D</c> and <c>\W</c> inside a class are refused,
    /// because the docs' patterns do not use them and they cannot be written as a plain class body.
    /// </summary>
    internal static string TranslatePattern(string js)
    {
        var builder = new StringBuilder(js.Length + 16);
        var inClass = false;
        for (var i = 0; i < js.Length; i++)
        {
            var c = js[i];
            if (c == '\\')
            {
                if (i + 1 >= js.Length)
                {
                    throw new ArgumentException("pattern ends with a backslash: " + js);
                }

                var escaped = js[++i];
                switch (escaped)
                {
                    case 's':
                        builder.Append(inClass ? JsWhitespaceBody : "[" + JsWhitespaceBody + "]");
                        break;
                    case 'S':
                        builder.Append(NegatedClass('S', inClass, "[^" + JsWhitespaceBody + "]"));
                        break;
                    case 'd':
                        builder.Append(inClass ? "0-9" : "[0-9]");
                        break;
                    case 'D':
                        builder.Append(NegatedClass('D', inClass, "[^0-9]"));
                        break;
                    case 'w':
                        builder.Append(inClass ? WordClassBody : "[" + WordClassBody + "]");
                        break;
                    case 'W':
                        builder.Append(NegatedClass('W', inClass, "[^" + WordClassBody + "]"));
                        break;
                    case 'b':
                        builder.Append(inClass ? "\\b" : WordBoundary);
                        break;
                    case 'B':
                        builder.Append(NegatedClass('B', inClass, NotWordBoundary));
                        break;
                    case 'p':
                    case 'P':
                        // Without the u flag JavaScript reads \p as the letter p.
                        builder.Append(escaped);
                        break;
                    default:
                        builder.Append('\\').Append(escaped);
                        break;
                }

                continue;
            }

            if (inClass)
            {
                if (c == ']')
                {
                    inClass = false;
                }
                else if (c == '[')
                {
                    builder.Append("\\[");
                    continue;
                }

                builder.Append(c);
                continue;
            }

            switch (c)
            {
                case '[':
                    if (i + 1 < js.Length && js[i + 1] == ']')
                    {
                        // [] matches nothing in JavaScript.
                        builder.Append("(?!)");
                        i++;
                    }
                    else if (i + 2 < js.Length && js[i + 1] == '^' && js[i + 2] == ']')
                    {
                        // [^] matches any character in JavaScript.
                        builder.Append("[\\s\\S]");
                        i += 2;
                    }
                    else
                    {
                        inClass = true;
                        builder.Append('[');
                    }

                    break;
                case '.':
                    builder.Append("[^\\n\\r\\u2028\\u2029]");
                    break;
                case '$':
                    builder.Append("\\z");
                    break;
                default:
                    builder.Append(c);
                    break;
            }
        }

        return builder.ToString();
    }

    private static string NegatedClass(char escaped, bool inClass, string outsideClass)
    {
        if (inClass)
        {
            throw new NotSupportedException($"\\{escaped} inside a character class is not supported");
        }

        return outsideClass;
    }
}
