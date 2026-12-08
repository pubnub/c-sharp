using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace PubnubApi.DocsSnippets.Support;

/// <summary>The result of the marker lint. Errors fail the offline run, warnings are printed.</summary>
public sealed record LintReport(IReadOnlyList<LintFinding> Errors, IReadOnlyList<LintFinding> Warnings);

/// <summary>
/// Static checks of the snippet markers under Live, and of the skip ban under DocsSnippets. Rules:
/// M1 to M4 and M8 and H1 come from the scan. M5 empty region, M6 test-only code in the visible text,
/// M7 catch needs a WaitFor after the end marker, H2 an assertion after the end marker, H3 no return at the
/// region depth, H4 no skips, H5 whole-file samples named by a test, H6 no region inside Retry or Wait calls,
/// W1 the test method name matches its first region, ignoring case (warning), R1 a literal resource name in a region is listed in
/// Support/Resources.cs.
/// </summary>
public static class LintMarkers
{
    private static readonly Regex[] TestOnlyPatterns =
    {
        new(@"(?<![\w.])(Assert|Assume|Is|Does|Has|Throws|Env|Redact|Cleanup|Wait|Watch|Statuses|Retry|Unique|Assertions)\."),
        new(@"\bTestContext\b"),
        new(@"\bDocsClients\b"),
        new(@"\bConsoleCapture\b"),
        new(@"\bRecorderOf\b"),
        new(@"\bWaitFor\("),
        new(@"PubnubApi\.DocsSnippets"),
    };

    private static readonly string[] AssertionTokens =
    {
        "Assert.", "Assertions.", ".WaitFor(", ".WaitForLine(", "Wait.Eventually", "Wait.Settled", ".Next", "Statuses.",
    };

    private static readonly string[] SkipTokens =
    {
        "[Ignore", "[Explicit", "Assert.Ignore", "Assert.Inconclusive", "Assume.That", "Assert.Pass",
    };

    private static readonly Regex CatchWord = new(@"\bcatch\b");
    private static readonly Regex RetryOpener = new(@"(^|\.)Retry\.|(^|\.)Wait\.(Eventually|Settled)$");

    /// <summary>The calls whose literal arguments are resource names (rule R1).</summary>
    private static readonly Regex ResourceCall = new(
        @"(?<![A-Za-z0-9_])(Channels?|ChannelGroups?|Uuids?|PushToken|DeviceId|Id|ChannelMetadata|UserMetadata)\s*\(",
        RegexOptions.CultureInvariant);

    /// <summary>A plain or verbatim string literal. An interpolated one ($"...") is not a plain name.</summary>
    private static readonly Regex PlainLiteral = new(@"(?<!\$)""([^""\\\r\n]*)""", RegexOptions.CultureInvariant);

    private static readonly Regex ListedLiteral = new(@"""([^""\\]*)""", RegexOptions.CultureInvariant);

    private const int MaxCallLines = 10;

    /// <summary>Scans the repository and runs every lint rule.</summary>
    public static LintReport Run(string repoRoot)
    {
        var scan = SnippetScan.Scan(repoRoot);
        var findings = new List<LintFinding>(scan.Findings);
        var listed = ListedNames(repoRoot);
        foreach (var region in scan.Regions)
        {
            CheckRegion(region, findings, listed);
        }

        CheckTestMethodNames(scan, findings);
        CheckWholeFileSamples(scan, findings);
        CheckSkips(repoRoot, findings);

        var ordered = findings
            .OrderBy(finding => finding.Path, StringComparer.Ordinal)
            .ThenBy(finding => finding.Line)
            .ThenBy(finding => finding.Rule, StringComparer.Ordinal)
            .ToList();
        return new LintReport(
            ordered.Where(finding => finding.Severity == "error").ToList(),
            ordered.Where(finding => finding.Severity == "warning").ToList());
    }

    private static void CheckRegion(SnippetRegion region, List<LintFinding> findings, HashSet<string> listed)
    {
        var file = region.File;
        void Add(string rule, string severity, int line, string message) =>
            findings.Add(new LintFinding(rule, severity, file.RepoPath, line + 1, message));

        var visible = region.VisibleLines;
        if (visible.All(line => file.Lines[line].Trim().Length == 0))
        {
            Add("M5", "error", region.StartLine, $"the region {region.Id} is empty");
        }

        foreach (var line in visible)
        {
            var hit = TestOnlyPatterns
                .Select(pattern => pattern.Match(file.Lines[line]))
                .FirstOrDefault(match => match.Success);
            if (hit != null)
            {
                Add("M6", "error", line, $"test-only code {hit.Value} in the visible text of the region {region.Id}");
            }
        }

        var assertions = AssertionCode(region);
        // An exception region of a whole-file sample is run by the test that names its class, which asserts its effects,
        // so the wait rule does not apply to it. A region with a no-request lint comment catches an error raised before any
        // request (a constructor, for example), so it has no request to wait for.
        if (region.Mode != "exception"
            && string.IsNullOrEmpty(region.NoRequestReason)
            && visible.Any(line => CatchWord.IsMatch(file.Code[line]))
            && !assertions.Any(code => code.Contains(".WaitFor(", StringComparison.Ordinal)))
        {
            Add("M7", "error", region.StartLine,
                $"the region {region.Id} catches an error, so a .WaitFor( call must assert its recorded request");
        }

        if (region.Mode == "live"
            && !assertions.Any(code => AssertionTokens.Any(token => code.Contains(token, StringComparison.Ordinal))))
        {
            Add("H2", "error", region.StartLine,
                $"no assertion follows snippet.end of the region {region.Id} in the same method");
        }

        foreach (var ret in file.Returns)
        {
            if (ret.Line > region.StartLine && ret.Line < region.EndLine && ret.Depth == region.Depth)
            {
                Add("H3", "error", ret.Line, $"return inside the region {region.Id} would skip its assertions");
            }
        }

        if (region.ParenOpeners.Any(opener => RetryOpener.IsMatch(opener)))
        {
            Add("H6", "error", region.StartLine,
                $"the region {region.Id} sits inside an open Retry or Wait call");
        }

        CheckResourceNames(region, findings, listed);
    }

    /// <summary>
    /// R1: a string literal that is an argument of a name call (Channel, Channels, ChannelGroup, Uuid, PushToken, DeviceId,
    /// Id, and the entity factories) must be written in Support/Resources.cs, so the janitor cleans it.
    /// </summary>
    private static void CheckResourceNames(SnippetRegion region, List<LintFinding> findings, HashSet<string> listed)
    {
        var file = region.File;
        foreach (var line in region.VisibleLines)
        {
            foreach (Match call in ResourceCall.Matches(file.Code[line]))
            {
                var open = call.Index + call.Length - 1;
                var arguments = ArgumentText(file, line, open);
                foreach (Match literal in PlainLiteral.Matches(arguments))
                {
                    var name = literal.Groups[1].Value;
                    if (name.Contains('{') || listed.Contains(name))
                    {
                        continue;
                    }

                    findings.Add(new LintFinding("R1", "error", file.RepoPath, line + 1,
                        $"the name \"{name}\" in the region {region.Id} is not listed in Support/Resources.cs"));
                }
            }
        }
    }

    /// <summary>
    /// The raw text of an argument list, from its opening parenthesis to the matching close, over at most a few lines.
    /// Parentheses are counted on the code text, where strings and comments are blank.
    /// </summary>
    private static string ArgumentText(ScannedFile file, int line, int openColumn)
    {
        var text = new StringBuilder();
        var depth = 0;
        for (var current = line; current < file.Lines.Length && current < line + MaxCallLines; current++)
        {
            var raw = file.Lines[current];
            var code = file.Code[current];
            var start = current == line ? openColumn : 0;
            for (var column = start; column < raw.Length && column < code.Length; column++)
            {
                var symbol = code[column];
                if (symbol == '(')
                {
                    depth++;
                }
                else if (symbol == ')')
                {
                    depth--;
                }

                text.Append(raw[column]);
                if (depth == 0)
                {
                    return text.ToString();
                }
            }

            text.Append('\n');
        }

        return text.ToString();
    }

    /// <summary>
    /// The string literals written in Support/Resources.cs, comment lines excluded. Empty when the file does not exist.
    /// </summary>
    private static HashSet<string> ListedNames(string repoRoot)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        var path = Path.Combine(SnippetScan.ProjectDir(repoRoot), "Support", "Resources.cs");
        if (!File.Exists(path))
        {
            return names;
        }

        foreach (var raw in File.ReadAllLines(path))
        {
            var line = raw.TrimStart();
            if (line.StartsWith("//", StringComparison.Ordinal))
            {
                continue;
            }

            foreach (Match literal in ListedLiteral.Matches(line))
            {
                names.Add(literal.Groups[1].Value);
            }
        }

        return names;
    }

    /// <summary>The code lines where an assertion may follow the region: after the end marker of its method, or the whole body of a used-by test.</summary>
    private static List<string> AssertionCode(SnippetRegion region)
    {
        var result = new List<string>();
        var test = region.TestMethod;
        if (region.Mode != "live" || test == null)
        {
            return result;
        }

        var file = region.File;
        var from = region.Context == RegionContext.Method ? region.EndLine + 1 : test.StartLine;
        var to = SnippetScan.LastLineOf(file, test);
        for (var line = from; line <= to && line < file.Code.Length; line++)
        {
            result.Add(file.Code[line]);
        }

        return result;
    }

    private static void CheckTestMethodNames(ScanResult scan, List<LintFinding> findings)
    {
        foreach (var file in scan.Files)
        {
            foreach (var method in file.Scopes.Where(scope => scope.Kind == ScopeKind.Method && scope.IsTest))
            {
                var first = scan.Regions
                    .Where(region => region.Method == method)
                    .OrderBy(region => region.StartLine)
                    .FirstOrDefault();
                if (first == null)
                {
                    continue;
                }

                var expected = SnippetScan.PascalCase(first.Id);
                if (!string.Equals(method.Name, expected, StringComparison.OrdinalIgnoreCase))
                {
                    findings.Add(new LintFinding("W1", "warning", file.RepoPath, first.StartLine + 1,
                        $"the test method {method.Name} should be named {expected}, the PascalCase of {first.Id}"));
                }
            }
        }
    }

    private static void CheckWholeFileSamples(ScanResult scan, List<LintFinding> findings)
    {
        var testBodies = new List<string>();
        foreach (var file in scan.Files)
        {
            foreach (var method in file.Scopes.Where(scope => scope.Kind == ScopeKind.Method && scope.IsTest))
            {
                var last = SnippetScan.LastLineOf(file, method);
                testBodies.Add(string.Join("\n", file.Code.Skip(method.StartLine).Take(last - method.StartLine + 1)));
            }
        }

        foreach (var file in scan.Files)
        {
            if (file.MarkerCount == 0 || file.Scopes.Any(scope => scope.Kind == ScopeKind.Method && scope.IsTest))
            {
                continue;
            }

            var named = file.Scopes
                .Where(scope => scope.Kind == ScopeKind.Type)
                .Any(type => testBodies.Any(body =>
                    Regex.IsMatch(body, @"\b" + Regex.Escape(type.Name) + @"\b")));
            if (!named)
            {
                findings.Add(new LintFinding("H5", "error", file.RepoPath, file.FirstMarkerLine + 1,
                    "the whole-file sample has no test method that names its class"));
            }
        }
    }

    private static void CheckSkips(string repoRoot, List<LintFinding> findings)
    {
        var dir = SnippetScan.ProjectDir(repoRoot);
        if (!Directory.Exists(dir))
        {
            return;
        }

        var paths = Directory.EnumerateFiles(dir, "*.cs", SearchOption.AllDirectories)
            .Where(path =>
            {
                var slashed = path.Replace('\\', '/');
                return !slashed.Contains("/bin/", StringComparison.Ordinal)
                    && !slashed.Contains("/obj/", StringComparison.Ordinal);
            })
            .OrderBy(path => path, StringComparer.Ordinal);
        foreach (var path in paths)
        {
            var lex = SnippetScan.CodeLexer.Run(File.ReadAllText(path).Replace("\r\n", "\n"));
            var repoPath = SnippetScan.RepoPathOf(repoRoot, path);
            for (var line = 0; line < lex.Code.Length; line++)
            {
                foreach (var token in SkipTokens)
                {
                    if (lex.Code[line].Contains(token, StringComparison.Ordinal))
                    {
                        findings.Add(new LintFinding("H4", "error", repoPath, line + 1,
                            $"{token} skips a test, which is not allowed under DocsSnippets"));
                    }
                }
            }
        }
    }
}
