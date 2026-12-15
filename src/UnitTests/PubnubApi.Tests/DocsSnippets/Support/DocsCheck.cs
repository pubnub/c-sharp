using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace PubnubApi.DocsSnippets.Support;

/// <summary>One EmbeddedCode tag of a docs page that points at this repository.</summary>
/// <param name="File">Page path relative to the docs root, with forward slashes.</param>
/// <param name="Line">Line of the tag, 1-based.</param>
/// <param name="Url">The url prop.</param>
/// <param name="Snippets">The snippet ids, blank ones removed. Empty means the whole file.</param>
/// <param name="Prefixes">The prefixes prop, or null for the default list.</param>
/// <param name="Remove">The remove patterns.</param>
/// <param name="HasLineRange">True when a start or end prop is set.</param>
/// <param name="DynamicProp">The name of a prop that is not a static literal, or null.</param>
public sealed record EmbedTag(
    string File,
    int Line,
    string Url,
    IReadOnlyList<string> Snippets,
    IReadOnlyList<string>? Prefixes,
    IReadOnlyList<string> Remove,
    bool HasLineRange,
    string? DynamicProp);

/// <summary>One line of the report: a NOT COVERED or REF finding, or one classified item.</summary>
public sealed record DocsCheckLine(string Location, string Target, string Status, string Reason);

/// <summary>The result of a docs check.</summary>
public sealed class DocsCheckReport
{
    /// <summary>Creates a report.</summary>
    public DocsCheckReport(int pages, int pagesWithTags, int tags, int otherUrlTags, IReadOnlyDictionary<string, int> counts, IReadOnlyList<DocsCheckLine> problems)
    {
        Pages = pages;
        PagesWithTags = pagesWithTags;
        Tags = tags;
        OtherUrlTags = otherUrlTags;
        Counts = counts;
        Problems = problems;
    }

    /// <summary>Markdown and MDX pages scanned, every page under docs/.</summary>
    public int Pages { get; }

    /// <summary>Pages that hold at least one EmbeddedCode tag whose url points at pubnub/c-sharp.</summary>
    public int PagesWithTags { get; }

    /// <summary>EmbeddedCode tags whose url points at pubnub/c-sharp.</summary>
    public int Tags { get; }

    /// <summary>EmbeddedCode tags that point elsewhere (not counted).</summary>
    public int OtherUrlTags { get; }

    /// <summary>Count per status: live, compile-only, exception, NOT COVERED and REF.</summary>
    public IReadOnlyDictionary<string, int> Counts { get; }

    /// <summary>Every NOT COVERED and REF line.</summary>
    public IReadOnlyList<DocsCheckLine> Problems { get; }
}

/// <summary>
/// The docs check. It reads the EmbeddedCode tags of every .md and .mdx page under docs/ (a checkout or a git archive),
/// and classifies every (tag, id) and every whole-file tag that points at pubnub/c-sharp, wherever the page is. A
/// classification is live, compile-only or exception, or NOT COVERED: the file is missing from the repository working
/// tree, the extractor does not find the id with the tag's remove and prefixes, or coverage.json does not list it for
/// that path. The file and id are the ones that repoint.json gives for the embed, or the embed's own when it has no
/// entry. A ref other than refs/heads/master is REF.
/// </summary>
public static class DocsCheck
{
    private const string TagName = "<EmbeddedCode";
    private const string RawMarker = "raw.githubusercontent.com/pubnub/c-sharp/";
    private const string MasterRef = "refs/heads/master";

    /// <summary>Runs the check. The docs root holds a docs/ folder.</summary>
    /// <param name="docsRoot">A docs checkout, or a folder that holds the same two paths.</param>
    /// <param name="repoRoot">The repository working tree that the urls point at.</param>
    /// <param name="projectFolder">The DocsSnippets folder, which holds coverage.json and snippet-exceptions.json.</param>
    public static DocsCheckReport Run(string docsRoot, string repoRoot, string projectFolder)
    {
        var coverage = LoadCoverage(Path.Combine(projectFolder, "coverage.json"));
        var exceptions = LoadExceptions(Path.Combine(projectFolder, "snippet-exceptions.json"));
        var repoint = Equivalence.LoadRepoint(Path.Combine(projectFolder, "repoint.json"));

        var pages = DocsPages(docsRoot);
        var counts = new Dictionary<string, int>
        {
            ["live"] = 0,
            ["compile-only"] = 0,
            ["exception"] = 0,
            ["NOT COVERED"] = 0,
            ["REF"] = 0,
        };
        var problems = new List<DocsCheckLine>();
        var tagCount = 0;
        var pagesWithTags = 0;
        var otherUrlTags = 0;

        foreach (var page in pages)
        {
            var text = Equivalence.ReadRepoText(docsRoot, page);
            var pageHasTag = false;
            foreach (var tag in ParseEmbeds(text, page))
            {
                if (!tag.Url.Contains(RawMarker, StringComparison.Ordinal))
                {
                    otherUrlTags++;
                    continue;
                }

                tagCount++;
                pageHasTag = true;
                var location = $"{tag.File}:{tag.Line}";
                var (gitRef, repoPath) = ParseRawUrl(tag.Url);
                if (gitRef != MasterRef)
                {
                    counts["REF"]++;
                    problems.Add(new DocsCheckLine(location, repoPath, "REF", $"ref is {gitRef}, not {MasterRef}"));
                }

                if (tag.DynamicProp != null)
                {
                    counts["NOT COVERED"]++;
                    problems.Add(new DocsCheckLine(location, repoPath, "NOT COVERED", $"prop {tag.DynamicProp} is not a static literal"));
                    continue;
                }

                if (tag.Snippets.Count == 0)
                {
                    var (status, reason) = ClassifyWholeFile(repoRoot, repoPath, tag, coverage, exceptions, repoint);
                    Count(counts, status);
                    if (status == "NOT COVERED")
                    {
                        problems.Add(new DocsCheckLine(location, repoPath, status, reason));
                    }

                    continue;
                }

                foreach (var id in tag.Snippets)
                {
                    var (status, reason) = ClassifyId(repoRoot, repoPath, id, tag, coverage, exceptions, repoint);
                    Count(counts, status);
                    if (status == "NOT COVERED")
                    {
                        problems.Add(new DocsCheckLine(location, $"{repoPath}#{id}", status, reason));
                    }
                }
            }

            if (pageHasTag)
            {
                pagesWithTags++;
            }
        }

        return new DocsCheckReport(pages.Count, pagesWithTags, tagCount, otherUrlTags, counts, problems);
    }

    /// <summary>The report as text: the counts table, then every NOT COVERED and REF line.</summary>
    public static string Format(DocsCheckReport report)
    {
        var builder = new StringBuilder();
        builder.Append($"docs check: {report.Tags} C# tags on {report.PagesWithTags} of {report.Pages} pages scanned under docs/ ({report.OtherUrlTags} tags point elsewhere, not counted)\n");
        foreach (var entry in report.Counts)
        {
            builder.Append($"  {entry.Key,-14} {entry.Value}\n");
        }

        foreach (var line in report.Problems)
        {
            builder.Append($"{line.Status} {line.Location} {line.Target}: {line.Reason}\n");
        }

        return builder.ToString().TrimEnd();
    }

    /// <summary>Parses every EmbeddedCode tag of one page. Tags can span lines.</summary>
    public static IReadOnlyList<EmbedTag> ParseEmbeds(string text, string file)
    {
        var tags = new List<EmbedTag>();
        var position = 0;
        while ((position = text.IndexOf(TagName, position, StringComparison.Ordinal)) >= 0)
        {
            var after = position + TagName.Length;
            if (after < text.Length && !(char.IsWhiteSpace(text[after]) || text[after] == '/' || text[after] == '>'))
            {
                position = after;
                continue;
            }

            var (attributes, end) = ParseAttributes(text, after);
            tags.Add(ToEmbedTag(file, LineOf(text, position), attributes));
            position = end;
        }

        return tags;
    }

    /// <summary>Splits a raw.githubusercontent.com url of pubnub/c-sharp into the ref and the repository path.</summary>
    public static (string Ref, string Path) ParseRawUrl(string url)
    {
        var index = url.IndexOf(RawMarker, StringComparison.Ordinal);
        var rest = url.Substring(index + RawMarker.Length);
        var cut = rest.IndexOfAny(new[] { '?', '#' });
        if (cut >= 0)
        {
            rest = rest.Substring(0, cut);
        }

        const string headsPrefix = "refs/heads/";
        if (rest.StartsWith(headsPrefix, StringComparison.Ordinal))
        {
            var afterHeads = rest.Substring(headsPrefix.Length);
            var slash = afterHeads.IndexOf('/');
            return slash < 0 ? (rest, string.Empty) : (headsPrefix + afterHeads.Substring(0, slash), afterHeads.Substring(slash + 1));
        }

        var first = rest.IndexOf('/');
        return first < 0 ? (rest, string.Empty) : (rest.Substring(0, first), rest.Substring(first + 1));
    }

    private static (string Status, string Reason) ClassifyWholeFile(
        string repoRoot,
        string repoPath,
        EmbedTag tag,
        Coverage coverage,
        IReadOnlyList<ExceptionRow> exceptions,
        Repoint repoint)
    {
        var filePath = WholeFileLocation(repoint, repoPath);
        if (!File.Exists(FullPath(repoRoot, filePath)))
        {
            return ("NOT COVERED", "file is missing from the repository working tree");
        }

        if (tag.HasLineRange)
        {
            return ("NOT COVERED", "start and end line ranges are not covered by the check");
        }

        var excepted = exceptions.Any(e => e.Path == filePath);
        var row = coverage.Files.FirstOrDefault(f => f.Path == filePath);
        return Decide(row?.Mode, excepted, "whole file", filePath);
    }

    private static (string Status, string Reason) ClassifyId(
        string repoRoot,
        string repoPath,
        string id,
        EmbedTag tag,
        Coverage coverage,
        IReadOnlyList<ExceptionRow> exceptions,
        Repoint repoint)
    {
        var (filePath, fileId) = IdLocation(repoint, repoPath, id);
        if (!File.Exists(FullPath(repoRoot, filePath)))
        {
            return ("NOT COVERED", "file is missing from the repository working tree");
        }

        var text = Equivalence.ReadRepoText(repoRoot, filePath);
        var resolved = SnippetExtractor.ResolveSnippet(text, new SnippetOptions
        {
            Snippets = new[] { fileId },
            Remove = tag.Remove,
            Prefixes = tag.Prefixes,
        });
        if (resolved.MissingIds.Count > 0)
        {
            var prefixes = tag.Prefixes == null ? "default" : string.Join(", ", tag.Prefixes.Select(p => "\"" + p + "\""));
            return ("NOT COVERED", $"id is not found by the port with prefixes {prefixes}");
        }

        var excepted = exceptions.Any(e => e.Path == filePath && (e.Ids.Count == 0 || e.Ids.Contains(fileId)));
        var row = coverage.Snippets.FirstOrDefault(s => s.Path == filePath && s.Id == fileId);
        return Decide(row?.Mode, excepted, $"id {fileId}", filePath);
    }

    /// <summary>
    /// The file and id that the check reads for an embed. An embed that has a repoint.json entry is resolved to the
    /// entry's new path and id, and its old file is not looked at. Without an entry the embed is its own, and the old
    /// path is checked as before. After the docs repoint, the embeds name the new paths and have no entry.
    /// </summary>
    private static (string Path, string Id) IdLocation(Repoint repoint, string repoPath, string id)
    {
        var entry = repoint.Entries.FirstOrDefault(e => e.OldPath == repoPath && e.OldId == id);
        return entry == null ? (repoPath, id) : (entry.NewPath, entry.NewId);
    }

    /// <summary>The file that the check reads for a whole-file embed, from the matching whole-file entry of repoint.json.</summary>
    private static string WholeFileLocation(Repoint repoint, string repoPath)
    {
        var entry = repoint.WholeFiles.FirstOrDefault(f => f.OldPath == repoPath);
        return entry == null ? repoPath : entry.NewPath;
    }

    private static string FullPath(string repoRoot, string repoPath)
    {
        return Path.Combine(repoRoot, repoPath.Replace('/', Path.DirectorySeparatorChar));
    }

    private static (string Status, string Reason) Decide(string? mode, bool excepted, string what, string repoPath)
    {
        if (mode == "live" || mode == "compile-only")
        {
            return (mode, string.Empty);
        }

        if (mode == "exception")
        {
            return excepted
                ? ("exception", string.Empty)
                : ("NOT COVERED", $"coverage.json says exception, but snippet-exceptions.json has no entry for {what} of {repoPath}");
        }

        if (mode != null)
        {
            return ("NOT COVERED", $"coverage.json mode {mode} is not live, compile-only or exception");
        }

        return excepted
            ? ("exception", string.Empty)
            : ("NOT COVERED", $"{what} of {repoPath} is not listed in coverage.json");
    }

    private static void Count(Dictionary<string, int> counts, string status)
    {
        counts[status] = counts.TryGetValue(status, out var value) ? value + 1 : 1;
    }

    /// <summary>Every .md and .mdx page under docs/, as docs-root-relative paths with forward slashes, in ordinal order.</summary>
    private static List<string> DocsPages(string docsRoot)
    {
        var pages = new List<string>();
        var folder = Path.Combine(docsRoot, "docs");
        if (Directory.Exists(folder))
        {
            foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
            {
                var extension = Path.GetExtension(file);
                if (extension == ".md" || extension == ".mdx")
                {
                    pages.Add(Path.GetRelativePath(docsRoot, file).Replace(Path.DirectorySeparatorChar, '/'));
                }
            }
        }

        pages.Sort(StringComparer.Ordinal);
        return pages;
    }

    private static int LineOf(string text, int index)
    {
        var line = 1;
        for (var i = 0; i < index; i++)
        {
            if (text[i] == '\n')
            {
                line++;
            }
        }

        return line;
    }

    /// <summary>Reads the attributes of a tag that starts at <paramref name="start"/>, up to and including its end.</summary>
    private static (Dictionary<string, object> Attributes, int End) ParseAttributes(string text, int start)
    {
        var attributes = new Dictionary<string, object>(StringComparer.Ordinal);
        var i = start;
        while (true)
        {
            i = SkipWhitespace(text, i);
            if (i >= text.Length)
            {
                throw new FormatException("an EmbeddedCode tag is not closed");
            }

            if (text[i] == '/' && i + 1 < text.Length && text[i + 1] == '>')
            {
                return (attributes, i + 2);
            }

            if (text[i] == '>')
            {
                return (attributes, i + 1);
            }

            var nameStart = i;
            while (i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] == '_' || text[i] == '-'))
            {
                i++;
            }

            if (i == nameStart)
            {
                throw new FormatException($"unexpected character '{text[i]}' in an EmbeddedCode tag");
            }

            var name = text.Substring(nameStart, i - nameStart);
            var afterName = SkipWhitespace(text, i);
            if (afterName < text.Length && text[afterName] == '=')
            {
                i = SkipWhitespace(text, afterName + 1);
                attributes[name] = ReadValue(text, ref i);
            }
            else
            {
                attributes[name] = new Literal("true");
            }
        }
    }

    private static object ReadValue(string text, ref int i)
    {
        if (i >= text.Length)
        {
            throw new FormatException("an EmbeddedCode attribute has no value");
        }

        if (text[i] == '"' || text[i] == '\'')
        {
            var quote = text[i];
            var close = text.IndexOf(quote, i + 1);
            if (close < 0)
            {
                throw new FormatException("an EmbeddedCode attribute string is not closed");
            }

            var value = text.Substring(i + 1, close - i - 1);
            i = close + 1;
            return value;
        }

        if (text[i] == '{')
        {
            var end = MatchingBrace(text, i);
            var expression = text.Substring(i + 1, end - i - 1);
            i = end + 1;
            return ParseExpression(expression.Trim());
        }

        throw new FormatException("an EmbeddedCode attribute value is not a string or an expression");
    }

    /// <summary>Index of the brace that closes the one at <paramref name="open"/>, skipping string literals.</summary>
    private static int MatchingBrace(string text, int open)
    {
        var depth = 0;
        for (var i = open; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\'' || c == '"' || c == '`')
            {
                i = SkipString(text, i);
                continue;
            }

            if (c == '{')
            {
                depth++;
            }
            else if (c == '}')
            {
                depth--;
                if (depth == 0)
                {
                    return i;
                }
            }
        }

        throw new FormatException("an EmbeddedCode expression is not closed");
    }

    /// <summary>Index of the closing quote of the string literal that starts at <paramref name="open"/>.</summary>
    private static int SkipString(string text, int open)
    {
        var quote = text[open];
        for (var i = open + 1; i < text.Length; i++)
        {
            if (text[i] == '\\')
            {
                i++;
                continue;
            }

            if (text[i] == quote)
            {
                return i;
            }
        }

        throw new FormatException("a string literal in an EmbeddedCode tag is not closed");
    }

    /// <summary>
    /// Parses a JSX expression: a string literal, an array of string literals, or anything else as a raw literal
    /// (true, false, numbers). Anything else is a dynamic value.
    /// </summary>
    private static object ParseExpression(string expression)
    {
        if (expression.Length == 0)
        {
            throw new FormatException("an empty EmbeddedCode expression");
        }

        if (IsQuote(expression[0]))
        {
            var (value, next) = ReadStringLiteral(expression, 0);
            return SkipWhitespace(expression, next) == expression.Length
                ? value
                : new Dynamic(expression);
        }

        if (expression[0] == '[')
        {
            var items = new List<string>();
            var i = SkipWhitespace(expression, 1);
            while (i < expression.Length && expression[i] != ']')
            {
                if (!IsQuote(expression[i]))
                {
                    return new Dynamic(expression);
                }

                var (item, next) = ReadStringLiteral(expression, i);
                items.Add(item);
                i = SkipWhitespace(expression, next);
                if (i < expression.Length && expression[i] == ',')
                {
                    i = SkipWhitespace(expression, i + 1);
                }
            }

            return i < expression.Length && expression[i] == ']' && SkipWhitespace(expression, i + 1) == expression.Length
                ? items
                : new Dynamic(expression);
        }

        return new Literal(expression);
    }

    private static (string Value, int Next) ReadStringLiteral(string text, int open)
    {
        var quote = text[open];
        var builder = new StringBuilder();
        for (var i = open + 1; i < text.Length; i++)
        {
            var c = text[i];
            if (c == quote)
            {
                return (builder.ToString(), i + 1);
            }

            if (quote == '`' && c == '$' && i + 1 < text.Length && text[i + 1] == '{')
            {
                throw new FormatException("a template literal with an expression is not static");
            }

            if (c != '\\')
            {
                builder.Append(c);
                continue;
            }

            i++;
            var escaped = text[i];
            switch (escaped)
            {
                case 'n':
                    builder.Append('\n');
                    break;
                case 't':
                    builder.Append('\t');
                    break;
                case 'r':
                    builder.Append('\r');
                    break;
                case 'u':
                    builder.Append((char)Convert.ToInt32(text.Substring(i + 1, 4), 16));
                    i += 4;
                    break;
                default:
                    builder.Append(escaped);
                    break;
            }
        }

        throw new FormatException("a string literal in an EmbeddedCode tag is not closed");
    }

    private static bool IsQuote(char c) => c == '\'' || c == '"' || c == '`';

    private static int SkipWhitespace(string text, int i)
    {
        while (i < text.Length && char.IsWhiteSpace(text[i]))
        {
            i++;
        }

        return i;
    }

    private static EmbedTag ToEmbedTag(string file, int line, Dictionary<string, object> attributes)
    {
        string? dynamicProp = null;

        string url = "";
        if (attributes.TryGetValue("url", out var urlValue))
        {
            if (urlValue is string s)
            {
                url = s;
            }
            else
            {
                dynamicProp ??= "url";
            }
        }

        var snippets = ListProp(attributes, "snippets", ref dynamicProp) ?? new List<string>();
        var remove = ListProp(attributes, "remove", ref dynamicProp) ?? new List<string>();
        var prefixes = attributes.ContainsKey("prefixes")
            ? ListProp(attributes, "prefixes", ref dynamicProp)
            : null;

        var hasLineRange = attributes.ContainsKey("start") || attributes.ContainsKey("end");
        var blankFiltered = snippets.Where(id => SnippetExtractor.JsTrim(id) != string.Empty).ToList();
        return new EmbedTag(file, line, url, blankFiltered, prefixes, remove, hasLineRange, dynamicProp);
    }

    /// <summary>A string or an array of strings. A string is one item, as the docs treat it. Anything else is dynamic.</summary>
    private static List<string>? ListProp(Dictionary<string, object> attributes, string name, ref string? dynamicProp)
    {
        if (!attributes.TryGetValue(name, out var value))
        {
            return null;
        }

        switch (value)
        {
            case string s:
                return new List<string> { s };
            case List<string> list:
                return list;
            default:
                dynamicProp ??= name;
                return null;
        }
    }

    private static Coverage LoadCoverage(string path)
    {
        if (!File.Exists(path))
        {
            return new Coverage(new List<CoverageSnippet>(), new List<CoverageFile>());
        }

        using var document = JsonDocument.Parse(Equivalence.ReadLf(path));
        var root = document.RootElement;
        var snippets = new List<CoverageSnippet>();
        if (root.TryGetProperty("snippets", out var snippetArray))
        {
            foreach (var item in snippetArray.EnumerateArray())
            {
                snippets.Add(new CoverageSnippet(
                    item.GetProperty("path").GetString()!,
                    item.GetProperty("id").GetString()!,
                    item.GetProperty("mode").GetString()!));
            }
        }

        var files = new List<CoverageFile>();
        if (root.TryGetProperty("files", out var fileArray))
        {
            foreach (var item in fileArray.EnumerateArray())
            {
                files.Add(new CoverageFile(
                    item.GetProperty("path").GetString()!,
                    item.GetProperty("mode").GetString()!));
            }
        }

        return new Coverage(snippets, files);
    }

    private static IReadOnlyList<ExceptionRow> LoadExceptions(string path)
    {
        var rows = new List<ExceptionRow>();
        if (!File.Exists(path))
        {
            return rows;
        }

        using var document = JsonDocument.Parse(Equivalence.ReadLf(path));
        if (!document.RootElement.TryGetProperty("exceptions", out var array))
        {
            return rows;
        }

        foreach (var item in array.EnumerateArray())
        {
            var ids = item.TryGetProperty("ids", out var idArray)
                ? idArray.EnumerateArray().Select(id => id.GetString()!).ToList()
                : new List<string>();
            rows.Add(new ExceptionRow(item.GetProperty("path").GetString()!, ids));
        }

        return rows;
    }

    private sealed record Literal(string Text);

    private sealed record Dynamic(string Text);

    private sealed record Coverage(IReadOnlyList<CoverageSnippet> Snippets, IReadOnlyList<CoverageFile> Files);

    private sealed record CoverageSnippet(string Path, string Id, string Mode);

    private sealed record CoverageFile(string Path, string Mode);

    private sealed record ExceptionRow(string Path, IReadOnlyList<string> Ids);
}
