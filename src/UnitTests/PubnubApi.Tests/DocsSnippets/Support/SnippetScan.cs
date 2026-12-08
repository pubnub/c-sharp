using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace PubnubApi.DocsSnippets.Support;

/// <summary>The brace scopes the line based scanner tracks.</summary>
public enum ScopeKind
{
    /// <summary>The file outside every brace.</summary>
    Root,

    /// <summary>A namespace declared with braces.</summary>
    Namespace,

    /// <summary>A class, struct, interface, record or enum.</summary>
    Type,

    /// <summary>A method declared directly in a type.</summary>
    Method,

    /// <summary>Any other brace: a block, a lambda, an initializer or an accessor.</summary>
    Block,
}

/// <summary>Where a region sits: inside a method body, directly in a type, or at file scope.</summary>
public enum RegionContext
{
    /// <summary>Outside every type and method.</summary>
    FileScope,

    /// <summary>Inside a type but outside every method.</summary>
    ClassMember,

    /// <summary>Inside a method body.</summary>
    Method,
}

/// <summary>One finding of the marker scan or the lint. Line is 1-based.</summary>
public sealed record LintFinding(string Rule, string Severity, string Path, int Line, string Message);

/// <summary>A brace scope. Line numbers are 0-based, and EndLine is -1 while the scope is not closed.</summary>
public sealed class ScanScope
{
    internal ScanScope(ScopeKind kind, string name, string fqn, ScanScope? parent, int startLine, bool isTest)
    {
        Kind = kind;
        Name = name;
        Fqn = fqn;
        Parent = parent;
        StartLine = startLine;
        IsTest = isTest;
    }

    /// <summary>The kind of scope.</summary>
    public ScopeKind Kind { get; }

    /// <summary>The simple name of a namespace, type or method. Empty for blocks.</summary>
    public string Name { get; }

    /// <summary>The fully qualified name. Nested types use a plus sign, methods add the method name.</summary>
    public string Fqn { get; }

    /// <summary>The enclosing scope, null for the root.</summary>
    public ScanScope? Parent { get; }

    /// <summary>The line holding the opening brace.</summary>
    public int StartLine { get; }

    /// <summary>The line holding the closing brace, or -1 when the scope is never closed.</summary>
    public int EndLine { get; internal set; } = -1;

    /// <summary>True for a method with a NUnit Test or TestCase attribute.</summary>
    public bool IsTest { get; }

    internal StringBuilder Header { get; } = new StringBuilder();
}

/// <summary>A return keyword: its 0-based line and the number of open braces where it sits.</summary>
public sealed record ReturnToken(int Line, int Depth);

/// <summary>A test class: a class with at least one [Test] method, with the roles its body uses.</summary>
public sealed record TestClassInfo(string Fqn, string Path, IReadOnlyList<string> Roles);

/// <summary>One file of the Live folder after the scan.</summary>
public sealed class ScannedFile
{
    internal ScannedFile(string repoPath, string[] lines, string[] code)
    {
        RepoPath = repoPath;
        Lines = lines;
        Code = code;
        MarkerLine = new bool[lines.Length];
    }

    /// <summary>Repository path with forward slashes.</summary>
    public string RepoPath { get; }

    /// <summary>The raw lines, without the line break.</summary>
    public string[] Lines { get; }

    /// <summary>The lines with comments, strings and char literals blanked. Braces and code stay.</summary>
    public string[] Code { get; }

    /// <summary>True for each line that carries a comment marker, valid or not.</summary>
    public bool[] MarkerLine { get; }

    /// <summary>The number of valid start, end, hide and show markers.</summary>
    public int MarkerCount { get; internal set; }

    /// <summary>The 0-based line of the first valid marker, or -1.</summary>
    public int FirstMarkerLine { get; internal set; } = -1;

    /// <summary>Every brace scope of the file, in the order they open.</summary>
    public List<ScanScope> Scopes { get; } = new();

    /// <summary>The regions of the file, in the order they start.</summary>
    public List<SnippetRegion> Regions { get; } = new();

    /// <summary>Every return keyword of the file.</summary>
    public List<ReturnToken> Returns { get; } = new();

    /// <summary>The findings of this file.</summary>
    public List<LintFinding> Findings { get; } = new();

    internal Dictionary<int, (ScanScope[] Scopes, string[] Parens)> Snapshots { get; } = new();

    internal void Error(string rule, int line, string message) =>
        Findings.Add(new LintFinding(rule, "error", RepoPath, line + 1, message));

    internal void Warning(string rule, int line, string message) =>
        Findings.Add(new LintFinding(rule, "warning", RepoPath, line + 1, message));
}

/// <summary>One snippet region: the lines between snippet.id and snippet.end, with its context and mode.</summary>
public sealed class SnippetRegion
{
    internal SnippetRegion(ScannedFile file, string id, int startLine, int endLine, RegionContext context, int depth,
        IReadOnlyList<string> parenOpeners)
    {
        File = file;
        Id = id;
        StartLine = startLine;
        EndLine = endLine;
        Context = context;
        Depth = depth;
        ParenOpeners = parenOpeners;
    }

    /// <summary>The file holding the region.</summary>
    public ScannedFile File { get; }

    /// <summary>The repository path of the file.</summary>
    public string Path => File.RepoPath;

    /// <summary>The snippet id.</summary>
    public string Id { get; }

    /// <summary>The 0-based line of the start marker.</summary>
    public int StartLine { get; }

    /// <summary>The 0-based line of the end marker.</summary>
    public int EndLine { get; }

    /// <summary>Where the region sits.</summary>
    public RegionContext Context { get; }

    /// <summary>The number of open braces at the start marker.</summary>
    public int Depth { get; }

    /// <summary>The names of the calls whose parentheses are open at the start marker.</summary>
    public IReadOnlyList<string> ParenOpeners { get; }

    /// <summary>The 0-based lines inside a hide and show pair.</summary>
    public List<int> HiddenLines { get; } = new();

    /// <summary>The 0-based lines readers see: inside the region, not hidden and not a marker.</summary>
    public List<int> VisibleLines { get; } = new();

    /// <summary>The enclosing method when the region sits in one.</summary>
    public ScanScope? Method { get; internal set; }

    /// <summary>The enclosing type, or the class of the test method.</summary>
    public ScanScope? TypeScope { get; internal set; }

    /// <summary>The [Test] method that runs the region, or null.</summary>
    public ScanScope? TestMethod { get; internal set; }

    /// <summary>live, compile-only, or empty when the region breaks rule H1.</summary>
    public string Mode { get; internal set; } = "";

    /// <summary>The reason given in a compile-only lint comment.</summary>
    public string LintNote { get; internal set; } = "";

    /// <summary>The reason given in a no-request lint comment after the end marker, or empty.</summary>
    public string NoRequestNote { get; internal set; } = "";
}

/// <summary>Everything the scan found: files, regions, test classes and the scan findings.</summary>
public sealed class ScanResult
{
    internal ScanResult(string repoRoot)
    {
        RepoRoot = repoRoot;
    }

    /// <summary>The repository root that was scanned.</summary>
    public string RepoRoot { get; }

    /// <summary>The files under Live, sorted by path.</summary>
    public List<ScannedFile> Files { get; } = new();

    /// <summary>Every region, sorted by path and start line.</summary>
    public List<SnippetRegion> Regions { get; } = new();

    /// <summary>Every test class under Live.</summary>
    public List<TestClassInfo> TestClasses { get; } = new();

    /// <summary>The findings of the marker scan (M1 to M4, M8 and H1).</summary>
    public List<LintFinding> Findings { get; } = new();
}

/// <summary>
/// Line based scan of the snippet markers in the Live folder. It needs no Roslyn: a small lexer blanks comments,
/// strings and char literals, then a brace tracker builds the scopes of each file.
/// </summary>
public static class SnippetScan
{
    private static readonly Regex TestAttribute = new(@"\[\s*(Test|TestCase\w*)\s*[\]\(,]");
    private static readonly Regex RoleToken = new(@"\bRole\.(Open|Pam|DataSync)\b");
    private static readonly Regex MarkerPrefix = new(@"^/*\s*snippet\.");
    private static readonly Regex StrictMarker = new(@"^ snippet\.(\S*)\s*$");
    private static readonly Regex IdPattern = new(@"^[a-zA-Z0-9_-]+$");
    private static readonly Regex OpenerPattern = new(@"([\w.]+)\s*(<[^<>()]*>)?\s*$");
    private static readonly Regex TypeKeyword = new(@"\b(class|struct|interface|record|enum)\s+(\w+)");
    private static readonly Regex BlockNamespace = new(@"\bnamespace ([\w.]+)$");
    private static readonly Regex FileNamespace = new(@"^namespace ([\w.]+)$");
    private static readonly Regex MethodName = new(@"(\w+)\s*(<[^<>]*>)?\s*$");
    private static readonly Regex AttributeBlock = new(@"\[[^\[\]]*\]");
    private static readonly Regex UsedBy = new(@"^// lint: used-by ([A-Za-z_]\w*)$");
    private static readonly Regex CompileOnly = new(@"^// lint: compile-only (\S.*)$");
    private static readonly Regex NoRequest = new(@"^// lint: no-request (\S.*)$");

    /// <summary>The DocsSnippets folder under a repository root.</summary>
    public static string ProjectDir(string repoRoot) =>
        Path.Combine(repoRoot, "src", "UnitTests", "PubnubApi.Tests", "DocsSnippets");

    /// <summary>Scans every .cs file under Live of the repository root.</summary>
    public static ScanResult Scan(string repoRoot)
    {
        var result = new ScanResult(repoRoot);
        var liveDir = Path.Combine(ProjectDir(repoRoot), "Live");
        if (!Directory.Exists(liveDir))
        {
            return result;
        }

        var paths = Directory.EnumerateFiles(liveDir, "*.cs", SearchOption.AllDirectories)
            .OrderBy(path => RepoPathOf(repoRoot, path), StringComparer.Ordinal)
            .ToList();
        var exceptions = Manifest.ReadExceptionsOrEmpty(ProjectDir(repoRoot));
        foreach (var path in paths)
        {
            var file = ScanFile(repoRoot, path, exceptions);
            result.Files.Add(file);
            result.Findings.AddRange(file.Findings);
            result.Regions.AddRange(file.Regions);
            result.TestClasses.AddRange(TestClassesOf(file));
        }

        return result;
    }

    /// <summary>The roles (open, pam, datasync) named in the code lines from to to, sorted and distinct.</summary>
    public static IReadOnlyList<string> RolesIn(ScannedFile file, int from, int to)
    {
        var roles = new SortedSet<string>(StringComparer.Ordinal);
        for (var line = Math.Max(0, from); line <= to && line < file.Code.Length; line++)
        {
            foreach (Match match in RoleToken.Matches(file.Code[line]))
            {
                roles.Add(match.Groups[1].Value.ToLowerInvariant());
            }
        }

        return roles.ToList();
    }

    /// <summary>The first role named in the code lines from to to, in source order, or null.</summary>
    public static string? FirstRoleIn(ScannedFile file, int from, int to)
    {
        for (var line = Math.Max(0, from); line <= to && line < file.Code.Length; line++)
        {
            var match = RoleToken.Match(file.Code[line]);
            if (match.Success)
            {
                return match.Groups[1].Value.ToLowerInvariant();
            }
        }

        return null;
    }

    /// <summary>The repository path of a file, with forward slashes.</summary>
    internal static string RepoPathOf(string repoRoot, string fullPath) =>
        Path.GetRelativePath(repoRoot, fullPath).Replace('\\', '/');

    /// <summary>The 0-based last line of a scope, or the last line of the file when the scope is not closed.</summary>
    internal static int LastLineOf(ScannedFile file, ScanScope scope) =>
        scope.EndLine < 0 ? file.Code.Length - 1 : scope.EndLine;

    private enum MarkerKind
    {
        None,
        Start,
        End,
        Hide,
        Show,
        Invalid,
    }

    private sealed class RawRegion
    {
        public string Id { get; init; } = "";
        public int Start { get; init; }
        public int End { get; set; } = -1;
        public List<int> Hidden { get; } = new();
    }

    private static ScannedFile ScanFile(string repoRoot, string fullPath, IReadOnlyList<SnippetException> exceptions)
    {
        var text = File.ReadAllText(fullPath).Replace("\r\n", "\n");
        var lex = CodeLexer.Run(text);
        var file = new ScannedFile(RepoPathOf(repoRoot, fullPath), lex.Lines, lex.Code);
        var raws = ParseMarkers(file, lex);
        BuildStructure(file, raws);
        BuildRegions(file, raws, exceptions);
        return file;
    }

    private static List<RawRegion> ParseMarkers(ScannedFile file, LexResult lex)
    {
        var regions = new List<RawRegion>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        RawRegion? open = null;
        var hideAt = -1;
        var markers = 0;
        for (var line = 0; line < file.Lines.Length; line++)
        {
            var kind = Classify(file.Lines[line], lex.CommentColumn[line], lex.CommentText[line], out var id,
                out var problem);
            if (kind == MarkerKind.None)
            {
                continue;
            }

            file.MarkerLine[line] = true;
            if (kind == MarkerKind.Invalid)
            {
                file.Error("M1", line, problem);
                continue;
            }

            markers++;
            if (file.FirstMarkerLine < 0)
            {
                file.FirstMarkerLine = line;
            }

            switch (kind)
            {
                case MarkerKind.Start:
                    if (open != null)
                    {
                        file.Error("M2", line,
                            $"snippet.{id} starts inside the open region {open.Id} that starts on line {open.Start + 1}");
                        break;
                    }

                    open = new RawRegion { Id = id, Start = line };
                    hideAt = -1;
                    if (!seen.Add(id))
                    {
                        file.Error("M4", line, $"the id {id} appears twice in this file");
                    }

                    break;
                case MarkerKind.Hide:
                    if (open == null)
                    {
                        file.Error("M3", line, "snippet.hide outside a region");
                    }
                    else if (hideAt >= 0)
                    {
                        file.Error("M3", line, "snippet.hide inside a hidden block");
                    }
                    else
                    {
                        hideAt = line;
                    }

                    break;
                case MarkerKind.Show:
                    if (open == null)
                    {
                        file.Error("M3", line, "snippet.show outside a region");
                    }
                    else if (hideAt < 0)
                    {
                        file.Error("M3", line, "snippet.show without snippet.hide");
                    }
                    else
                    {
                        var count = line - hideAt - 1;
                        if (count == 0)
                        {
                            file.Error("M8", hideAt, "the hidden block is empty");
                        }
                        else if (count > 3)
                        {
                            file.Error("M8", hideAt, $"the hidden block holds {count} lines, the limit is 3");
                        }

                        for (var hidden = hideAt + 1; hidden < line; hidden++)
                        {
                            open.Hidden.Add(hidden);
                        }

                        hideAt = -1;
                    }

                    break;
                case MarkerKind.End:
                    if (open == null)
                    {
                        file.Error("M2", line, "snippet.end without a start marker");
                        break;
                    }

                    if (hideAt >= 0)
                    {
                        file.Error("M3", hideAt, "snippet.hide without snippet.show");
                        hideAt = -1;
                    }

                    open.End = line;
                    regions.Add(open);
                    open = null;
                    break;
            }
        }

        if (open != null)
        {
            file.Error("M2", open.Start, $"the region {open.Id} has no snippet.end");
        }

        file.MarkerCount = markers;
        return regions;
    }

    private static MarkerKind Classify(string raw, int column, string content, out string id, out string problem)
    {
        id = "";
        problem = "";
        if (column < 0 || !MarkerPrefix.IsMatch(content))
        {
            return MarkerKind.None;
        }

        var leading = raw.Length - raw.TrimStart().Length == column;
        if (!leading)
        {
            problem = "a marker must stand alone on its line";
            return MarkerKind.Invalid;
        }

        var match = StrictMarker.Match(content);
        if (!match.Success)
        {
            problem = "the marker is not exactly `// snippet.<id>` with one space";
            return MarkerKind.Invalid;
        }

        id = match.Groups[1].Value;
        switch (id)
        {
            case "end":
                return MarkerKind.End;
            case "hide":
                return MarkerKind.Hide;
            case "show":
                return MarkerKind.Show;
        }

        if (id.Length == 0)
        {
            problem = "the marker has no id";
            return MarkerKind.Invalid;
        }

        if (!IdPattern.IsMatch(id))
        {
            problem = $"the id {id} has a character outside [a-zA-Z0-9_-]";
            return MarkerKind.Invalid;
        }

        return MarkerKind.Start;
    }

    private static void BuildStructure(ScannedFile file, IReadOnlyList<RawRegion> raws)
    {
        var starts = new HashSet<int>(raws.Select(raw => raw.Start));
        var root = new ScanScope(ScopeKind.Root, "", "", null, -1, false);
        var stack = new List<ScanScope> { root };
        var parens = new List<string>();
        var fileNamespace = "";
        for (var line = 0; line < file.Code.Length; line++)
        {
            var text = file.Code[line];
            if (starts.Contains(line))
            {
                file.Snapshots[line] = (stack.ToArray(), parens.ToArray());
            }

            for (var col = 0; col < text.Length; col++)
            {
                var top = stack[stack.Count - 1];
                var ch = text[col];
                if (ch == 'r' && IsWordAt(text, col, "return"))
                {
                    file.Returns.Add(new ReturnToken(line, stack.Count - 1));
                }

                switch (ch)
                {
                    case '{':
                    {
                        var header = Normalize(top.Header.ToString());
                        top.Header.Clear();
                        var child = OpenScope(top, header, line, fileNamespace);
                        stack.Add(child);
                        file.Scopes.Add(child);
                        break;
                    }
                    case '}':
                        if (stack.Count > 1)
                        {
                            top.EndLine = line;
                            stack.RemoveAt(stack.Count - 1);
                        }

                        stack[stack.Count - 1].Header.Clear();
                        break;
                    case ';':
                        if (top.Kind == ScopeKind.Root)
                        {
                            var match = FileNamespace.Match(Normalize(top.Header.ToString()));
                            if (match.Success)
                            {
                                fileNamespace = match.Groups[1].Value;
                            }
                        }

                        top.Header.Clear();
                        break;
                    case '(':
                        parens.Add(OpenerBefore(text, col));
                        top.Header.Append(ch);
                        break;
                    case ')':
                        if (parens.Count > 0)
                        {
                            parens.RemoveAt(parens.Count - 1);
                        }

                        top.Header.Append(ch);
                        break;
                    default:
                        top.Header.Append(ch);
                        break;
                }
            }

            stack[stack.Count - 1].Header.Append(' ');
        }

        // Scopes never closed keep EndLine -1, which the checks treat as the end of the file.
    }

    private static ScanScope OpenScope(ScanScope parent, string header, int line, string fileNamespace)
    {
        if (parent.Kind is ScopeKind.Root or ScopeKind.Namespace)
        {
            var block = BlockNamespace.Match(header);
            if (block.Success)
            {
                var name = block.Groups[1].Value;
                var fqn = parent.Kind == ScopeKind.Namespace ? $"{parent.Fqn}.{name}" : name;
                return new ScanScope(ScopeKind.Namespace, name, fqn, parent, line, false);
            }
        }

        var stripped = StripAttributes(header);
        if (parent.Kind is ScopeKind.Root or ScopeKind.Namespace or ScopeKind.Type)
        {
            var type = TypeKeyword.Match(stripped);
            if (type.Success)
            {
                var name = type.Groups[2].Value;
                var fqn = parent.Kind == ScopeKind.Type
                    ? $"{parent.Fqn}+{name}"
                    : Qualify(NamespaceOf(parent, fileNamespace), name);
                return new ScanScope(ScopeKind.Type, name, fqn, parent, line, false);
            }
        }

        if (parent.Kind == ScopeKind.Type && stripped.Contains('('))
        {
            var before = stripped.Substring(0, stripped.IndexOf('('));
            if (!before.Contains('='))
            {
                var name = MethodName.Match(before);
                if (name.Success)
                {
                    var method = name.Groups[1].Value;
                    return new ScanScope(ScopeKind.Method, method, $"{parent.Fqn}.{method}", parent, line,
                        TestAttribute.IsMatch(header));
                }
            }
        }

        return new ScanScope(ScopeKind.Block, "", "", parent, line, false);
    }

    private static string NamespaceOf(ScanScope scope, string fileNamespace)
    {
        for (var current = scope; current != null; current = current.Parent)
        {
            if (current.Kind == ScopeKind.Namespace)
            {
                return current.Fqn;
            }

            if (current.Kind == ScopeKind.Root)
            {
                break;
            }
        }

        return fileNamespace;
    }

    private static string Qualify(string ns, string name) => ns.Length == 0 ? name : $"{ns}.{name}";

    private static void BuildRegions(ScannedFile file, IReadOnlyList<RawRegion> raws, IReadOnlyList<SnippetException> exceptions)
    {
        foreach (var raw in raws)
        {
            var (scopes, parens) = file.Snapshots[raw.Start];
            ScanScope? method = null;
            ScanScope? type = null;
            foreach (var scope in scopes)
            {
                if (scope.Kind == ScopeKind.Method)
                {
                    method = scope;
                }
                else if (scope.Kind == ScopeKind.Type)
                {
                    type = scope;
                }
            }

            var context = method != null
                ? RegionContext.Method
                : type != null
                    ? RegionContext.ClassMember
                    : RegionContext.FileScope;
            var region = new SnippetRegion(file, raw.Id, raw.Start, raw.End, context, scopes.Length - 1, parens);
            region.HiddenLines.AddRange(raw.Hidden);
            if (method != null)
            {
                region.Method = method;
                region.TypeScope = method.Parent;
            }
            else
            {
                region.TypeScope = type;
            }

            ResolveMode(file, region, exceptions);
            var hidden = new HashSet<int>(raw.Hidden);
            for (var line = raw.Start + 1; line < raw.End; line++)
            {
                if (!hidden.Contains(line) && !file.MarkerLine[line])
                {
                    region.VisibleLines.Add(line);
                }
            }

            file.Regions.Add(region);
        }
    }

    private static void ResolveMode(ScannedFile file, SnippetRegion region, IReadOnlyList<SnippetException> exceptions)
    {
        // A no-request comment after the end marker says the region sends no request, so a catch in it needs no wait (M7).
        var following = region.EndLine + 1 < file.Lines.Length ? file.Lines[region.EndLine + 1].Trim() : "";
        var noRequest = NoRequest.Match(following);
        if (noRequest.Success)
        {
            region.NoRequestNote = noRequest.Groups[1].Value.Trim();
        }

        if (region.Context == RegionContext.Method)
        {
            if (region.Method!.IsTest)
            {
                region.Mode = "live";
                region.TestMethod = region.Method;
            }
            else if (Manifest.IsException(exceptions, file.RepoPath, region.Id))
            {
                // A region of a whole-file sample sits in the sample's own method. The exception list names it, and a test
                // that names the sample's class runs it (rule H5).
                region.Mode = "exception";
            }
            else
            {
                file.Error("H1", region.StartLine,
                    $"the region {region.Id} sits in the method {region.Method.Name}, which has no [Test] attribute");
            }

            return;
        }

        if (region.Id == "using" && region.Context == RegionContext.FileScope)
        {
            region.Mode = "compile-only";
            region.LintNote = "using directives";
            return;
        }

        var next = region.EndLine + 1 < file.Lines.Length ? file.Lines[region.EndLine + 1].Trim() : "";
        var usedBy = UsedBy.Match(next);
        if (usedBy.Success)
        {
            var name = usedBy.Groups[1].Value;
            var target = file.Scopes.FirstOrDefault(scope =>
                scope.Kind == ScopeKind.Method && scope.IsTest && scope.Name == name);
            if (target == null)
            {
                file.Error("H1", region.StartLine,
                    $"the lint comment names {name}, which is no [Test] method of this file");
                return;
            }

            region.Mode = "live";
            region.TestMethod = target;
            return;
        }

        var compileOnly = CompileOnly.Match(next);
        if (compileOnly.Success)
        {
            region.Mode = "compile-only";
            region.LintNote = compileOnly.Groups[1].Value.Trim();
            return;
        }

        // A region listed in snippet-exceptions.json needs no lint comment. Its mode is exception, so no test runs it.
        if (Manifest.IsException(exceptions, file.RepoPath, region.Id))
        {
            region.Mode = "exception";
            return;
        }

        file.Error("H1", region.StartLine,
            $"the region {region.Id} is neither in a [Test] method nor followed by a lint comment");
    }

    private static IEnumerable<TestClassInfo> TestClassesOf(ScannedFile file)
    {
        foreach (var type in file.Scopes.Where(scope => scope.Kind == ScopeKind.Type))
        {
            var hasTest = file.Scopes.Any(scope =>
                scope.Kind == ScopeKind.Method && scope.IsTest && scope.Parent == type);
            if (hasTest)
            {
                yield return new TestClassInfo(type.Fqn, file.RepoPath,
                    RolesIn(file, type.StartLine, LastLineOf(file, type)));
            }
        }
    }

    private static string OpenerBefore(string text, int column)
    {
        var from = Math.Max(0, column - 200);
        var match = OpenerPattern.Match(text.Substring(from, column - from));
        return match.Success ? match.Groups[1].Value : "";
    }

    private static string Normalize(string header) => Regex.Replace(header, @"\s+", " ").Trim();

    private static string StripAttributes(string header)
    {
        var previous = header;
        var current = AttributeBlock.Replace(header, " ");
        while (current != previous)
        {
            previous = current;
            current = AttributeBlock.Replace(current, " ");
        }

        return current;
    }

    private static bool IsWordAt(string text, int column, string word)
    {
        if (column + word.Length > text.Length || string.CompareOrdinal(text, column, word, 0, word.Length) != 0)
        {
            return false;
        }

        var before = column == 0 || !IsIdentifierChar(text[column - 1]);
        var afterIndex = column + word.Length;
        var after = afterIndex == text.Length || !IsIdentifierChar(text[afterIndex]);
        return before && after;
    }

    private static bool IsIdentifierChar(char ch) => char.IsLetterOrDigit(ch) || ch == '_';

    /// <summary>The pascal case form of a snippet id: publish_basic_usage becomes PublishBasicUsage.</summary>
    internal static string PascalCase(string id) =>
        string.Concat(id.Split('_', '-')
            .Where(part => part.Length > 0)
            .Select(part => char.ToUpperInvariant(part[0]) + part.Substring(1)));

    /// <summary>The kinds of a lexer frame.</summary>
    private enum FrameKind
    {
        Code,
        Hole,
        Block,
        Str,
        Chr,
    }

    /// <summary>The output of the lexer: the raw lines, the blanked code lines, and each line comment.</summary>
    internal sealed record LexResult(string[] Lines, string[] Code, int[] CommentColumn, string[] CommentText);

    /// <summary>
    /// Blanks comments, strings and char literals. Interpolation holes stay code, and the braces that open and close
    /// them stay in the output, so the brace tracker sees every structural brace.
    /// </summary>
    internal sealed class CodeLexer
    {
        private sealed class Frame
        {
            public FrameKind Kind { get; init; }

            public bool Verbatim { get; init; }

            public bool Interpolated { get; init; }

            public bool Raw { get; init; }

            public int Quotes { get; init; } = 1;

            public int Dollars { get; init; }

            public int HoleDepth { get; set; }
        }

        private readonly string text;
        private readonly char[] mask;
        private readonly string[] lines;
        private readonly int[] commentColumn;
        private readonly string[] commentText;
        private readonly List<Frame> stack = new();
        private int pos;
        private int line;
        private int lineStart;

        private CodeLexer(string text)
        {
            this.text = text;
            mask = text.ToCharArray();
            lines = text.Split('\n');
            commentColumn = Enumerable.Repeat(-1, lines.Length).ToArray();
            commentText = Enumerable.Repeat("", lines.Length).ToArray();
        }

        /// <summary>Lexes a whole file. The text must use LF line breaks.</summary>
        internal static LexResult Run(string text)
        {
            var lexer = new CodeLexer(text);
            lexer.Walk();
            return new LexResult(lexer.lines, new string(lexer.mask).Split('\n'), lexer.commentColumn,
                lexer.commentText);
        }

        private void Walk()
        {
            stack.Add(new Frame { Kind = FrameKind.Code });
            while (pos < text.Length)
            {
                var top = stack[stack.Count - 1];
                switch (top.Kind)
                {
                    case FrameKind.Block:
                        WalkBlock();
                        break;
                    case FrameKind.Chr:
                        WalkChar();
                        break;
                    case FrameKind.Str:
                        WalkString(top);
                        break;
                    default:
                        WalkCode(top);
                        break;
                }
            }
        }

        private char Peek(int offset) => pos + offset < text.Length ? text[pos + offset] : '\0';

        private void Advance(int count, bool blank)
        {
            for (var k = 0; k < count && pos < text.Length; k++)
            {
                if (text[pos] == '\n')
                {
                    line++;
                    lineStart = pos + 1;
                }
                else if (blank)
                {
                    mask[pos] = ' ';
                }

                pos++;
            }
        }

        private void Push(FrameKind kind) => stack.Add(new Frame { Kind = kind });

        private void Pop() => stack.RemoveAt(stack.Count - 1);

        private int RunLength(int index, char ch)
        {
            var count = 0;
            while (index + count < text.Length && text[index + count] == ch)
            {
                count++;
            }

            return count;
        }

        private void WalkBlock()
        {
            if (text[pos] == '*' && Peek(1) == '/')
            {
                Advance(2, true);
                Pop();
            }
            else
            {
                Advance(1, true);
            }
        }

        private void WalkChar()
        {
            if (text[pos] == '\\')
            {
                Advance(2, true);
            }
            else if (text[pos] == '\'')
            {
                Advance(1, true);
                Pop();
            }
            else
            {
                Advance(1, true);
            }
        }

        private void WalkString(Frame frame)
        {
            var c = text[pos];
            if (frame.Raw)
            {
                if (RunLength(pos, '"') >= frame.Quotes)
                {
                    Advance(frame.Quotes, true);
                    Pop();
                    return;
                }

                if (frame.Interpolated && c == '{')
                {
                    var braces = RunLength(pos, '{');
                    if (braces >= frame.Dollars)
                    {
                        Advance(frame.Dollars, false);
                        Push(FrameKind.Hole);
                    }
                    else
                    {
                        Advance(braces, true);
                    }

                    return;
                }

                Advance(1, true);
                return;
            }

            if (!frame.Verbatim && c == '\\')
            {
                Advance(2, true);
                return;
            }

            if (c == '"')
            {
                if (frame.Verbatim && Peek(1) == '"')
                {
                    Advance(2, true);
                    return;
                }

                Advance(1, true);
                Pop();
                return;
            }

            if (frame.Interpolated && c == '{')
            {
                if (Peek(1) == '{')
                {
                    Advance(2, true);
                    return;
                }

                Advance(1, false);
                Push(FrameKind.Hole);
                return;
            }

            if (frame.Interpolated && c == '}' && Peek(1) == '}')
            {
                Advance(2, true);
                return;
            }

            Advance(1, true);
        }

        private void WalkCode(Frame top)
        {
            var c = text[pos];
            var next = Peek(1);
            if (c == '/' && next == '/')
            {
                var end = text.IndexOf('\n', pos);
                if (end < 0)
                {
                    end = text.Length;
                }

                commentColumn[line] = pos - lineStart;
                commentText[line] = text.Substring(pos + 2, end - pos - 2);
                Advance(end - pos, true);
                return;
            }

            if (c == '/' && next == '*')
            {
                Push(FrameKind.Block);
                Advance(2, true);
                return;
            }

            if (c == '\'')
            {
                Push(FrameKind.Chr);
                Advance(1, true);
                return;
            }

            if (c == '"')
            {
                var run = RunLength(pos, '"');
                var dollars = 0;
                var at = false;
                for (var back = pos - 1; back >= 0 && (text[back] == '$' || text[back] == '@'); back--)
                {
                    if (text[back] == '$')
                    {
                        dollars++;
                    }
                    else
                    {
                        at = true;
                    }
                }

                if (run >= 3)
                {
                    stack.Add(new Frame
                    {
                        Kind = FrameKind.Str,
                        Raw = true,
                        Quotes = run,
                        Interpolated = dollars > 0,
                        Dollars = dollars,
                    });
                    Advance(run, true);
                }
                else
                {
                    stack.Add(new Frame
                    {
                        Kind = FrameKind.Str,
                        Verbatim = at,
                        Interpolated = dollars > 0,
                    });
                    Advance(1, true);
                }

                return;
            }

            if (c == '{' && top.Kind == FrameKind.Hole)
            {
                top.HoleDepth++;
            }
            else if (c == '}' && top.Kind == FrameKind.Hole)
            {
                if (top.HoleDepth == 0)
                {
                    Advance(1, false);
                    Pop();
                    return;
                }

                top.HoleDepth--;
            }

            Advance(1, false);
        }
    }
}
