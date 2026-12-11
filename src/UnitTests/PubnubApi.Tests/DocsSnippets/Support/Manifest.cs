using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PubnubApi.DocsSnippets.Support;

/// <summary>One entry of snippet-exceptions.json. An empty Ids list means the whole file.</summary>
public sealed record SnippetException(string Path, IReadOnlyList<string> Ids, string Reason);

/// <summary>One region of coverage.json.</summary>
public sealed record SnippetEntry(string Path, string Id, string Class, string Test, string Group, string Role,
    string Mode);

/// <summary>One whole-file sample of coverage.json.</summary>
public sealed record FileEntry(string Path, string Class, string Test, string Group, string Mode);

/// <summary>
/// Builds coverage.json from the scan, the group of each class from groups.json, and the exceptions from
/// snippet-exceptions.json (mode exception wins). The output is 2-space indented with LF line breaks.
/// </summary>
public static class Manifest
{
    /// <summary>The generated file, in the project folder.</summary>
    public const string CoverageFile = "coverage.json";

    /// <summary>The hand maintained exceptions file, in the project folder.</summary>
    public const string ExceptionsFile = "snippet-exceptions.json";

    /// <summary>The groups file, in the project folder.</summary>
    public const string GroupsFile = "groups.json";

    /// <summary>Builds the coverage.json text, ending with one LF.</summary>
    public static string Build(string repoRoot)
    {
        var scan = SnippetScan.Scan(repoRoot);
        var projectDir = SnippetScan.ProjectDir(repoRoot);
        var groupOf = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var group in ReadGroupsOrEmpty(projectDir))
        {
            foreach (var name in group.Classes)
            {
                groupOf.TryAdd(name, group.Name);
            }
        }

        var exceptions = ReadExceptionsOrEmpty(projectDir);
        var snippets = new List<SnippetEntry>();
        foreach (var region in scan.Regions)
        {
            var test = region.TestMethod;
            var owner = test?.Parent ?? region.TypeScope;
            var classFqn = owner?.Fqn ?? "";
            var role = (test != null ? SnippetScan.FirstRoleIn(region.File, test.StartLine, SnippetScan.LastLineOf(region.File, test)) : null)
                ?? (owner != null ? SnippetScan.FirstRoleIn(region.File, owner.StartLine, SnippetScan.LastLineOf(region.File, owner)) : null)
                ?? "open";
            var mode = IsException(exceptions, region.Path, region.Id) ? "exception" : region.Mode;
            snippets.Add(new SnippetEntry(region.Path, region.Id, classFqn, test?.Fqn ?? "",
                groupOf.GetValueOrDefault(classFqn, ""), role, mode));
        }

        var bodies = new List<(ScanScope Method, string Body)>();
        foreach (var file in scan.Files)
        {
            foreach (var method in file.Scopes.Where(scope => scope.Kind == ScopeKind.Method && scope.IsTest))
            {
                var last = SnippetScan.LastLineOf(file, method);
                bodies.Add((method, string.Join("\n", file.Code.Skip(method.StartLine).Take(last - method.StartLine + 1))));
            }
        }

        var files = new List<FileEntry>();
        foreach (var file in scan.Files)
        {
            if (file.MarkerCount == 0 || file.Scopes.Any(scope => scope.Kind == ScopeKind.Method && scope.IsTest))
            {
                continue;
            }

            var className = "";
            var testName = "";
            var group = "";
            foreach (var type in file.Scopes.Where(scope => scope.Kind == ScopeKind.Type))
            {
                var hit = bodies.FirstOrDefault(entry =>
                    Regex.IsMatch(entry.Body, @"\b" + Regex.Escape(type.Name) + @"\b"));
                if (hit.Method != null)
                {
                    className = type.Fqn;
                    testName = hit.Method.Fqn;
                    group = groupOf.GetValueOrDefault(hit.Method.Parent?.Fqn ?? "", "");
                    break;
                }
            }

            var mode = IsWholeFileException(exceptions, file.RepoPath) ? "exception" : "live";
            files.Add(new FileEntry(file.RepoPath, className, testName, group, mode));
        }

        return Render(snippets, files);
    }

    /// <summary>Writes coverage.json into the project folder and returns its path.</summary>
    public static string Write(string repoRoot)
    {
        var path = Path.Combine(SnippetScan.ProjectDir(repoRoot), CoverageFile);
        File.WriteAllText(path, Build(repoRoot), new UTF8Encoding(false));
        return path;
    }

    /// <summary>Reads the entries of a snippet-exceptions.json text.</summary>
    public static IReadOnlyList<SnippetException> ReadExceptions(string json)
    {
        using var document = JsonDocument.Parse(json);
        var result = new List<SnippetException>();
        if (!document.RootElement.TryGetProperty("exceptions", out var items))
        {
            return result;
        }

        foreach (var item in items.EnumerateArray())
        {
            var path = item.TryGetProperty("path", out var pathValue) ? pathValue.GetString() ?? "" : "";
            var reason = item.TryGetProperty("reason", out var reasonValue) ? reasonValue.GetString() ?? "" : "";
            var ids = new List<string>();
            if (item.TryGetProperty("ids", out var idValues))
            {
                ids.AddRange(idValues.EnumerateArray().Select(value => value.GetString() ?? ""));
            }

            result.Add(new SnippetException(path, ids, reason));
        }

        return result;
    }

    private static IReadOnlyList<GroupDef> ReadGroupsOrEmpty(string projectDir)
    {
        var path = Path.Combine(projectDir, GroupsFile);
        return File.Exists(path) ? GroupsCheck.ReadGroups(Equivalence.ReadLf(path)) : Array.Empty<GroupDef>();
    }

    /// <summary>The entries of snippet-exceptions.json in the project folder, or none when the file does not exist.</summary>
    internal static IReadOnlyList<SnippetException> ReadExceptionsOrEmpty(string projectDir)
    {
        var path = Path.Combine(projectDir, ExceptionsFile);
        return File.Exists(path)
            ? ReadExceptions(Equivalence.ReadLf(path))
            : Array.Empty<SnippetException>();
    }

    /// <summary>True when the region id is listed for its file, or the whole file is listed with an empty ids list.</summary>
    internal static bool IsException(IReadOnlyList<SnippetException> exceptions, string path, string id) =>
        exceptions.Any(entry => entry.Path == path && (entry.Ids.Count == 0 || entry.Ids.Contains(id)));

    private static bool IsWholeFileException(IReadOnlyList<SnippetException> exceptions, string path) =>
        exceptions.Any(entry => entry.Path == path && entry.Ids.Count == 0);

    private static string Render(IReadOnlyList<SnippetEntry> snippets, IReadOnlyList<FileEntry> files)
    {
        var sb = new StringBuilder();
        sb.Append("{\n");
        sb.Append("  \"snippets\": ");
        if (snippets.Count == 0)
        {
            sb.Append("[],\n");
        }
        else
        {
            sb.Append("[\n");
            for (var i = 0; i < snippets.Count; i++)
            {
                var entry = snippets[i];
                sb.Append("    {\n");
                sb.Append("      \"path\": ").Append(Quote(entry.Path)).Append(",\n");
                sb.Append("      \"id\": ").Append(Quote(entry.Id)).Append(",\n");
                sb.Append("      \"class\": ").Append(Quote(entry.Class)).Append(",\n");
                sb.Append("      \"test\": ").Append(Quote(entry.Test)).Append(",\n");
                sb.Append("      \"group\": ").Append(Quote(entry.Group)).Append(",\n");
                sb.Append("      \"role\": ").Append(Quote(entry.Role)).Append(",\n");
                sb.Append("      \"mode\": ").Append(Quote(entry.Mode)).Append('\n');
                sb.Append(i < snippets.Count - 1 ? "    },\n" : "    }\n");
            }

            sb.Append("  ],\n");
        }

        sb.Append("  \"files\": ");
        if (files.Count == 0)
        {
            sb.Append("[]\n");
        }
        else
        {
            sb.Append("[\n");
            for (var i = 0; i < files.Count; i++)
            {
                var entry = files[i];
                sb.Append("    {\n");
                sb.Append("      \"path\": ").Append(Quote(entry.Path)).Append(",\n");
                sb.Append("      \"class\": ").Append(Quote(entry.Class)).Append(",\n");
                sb.Append("      \"test\": ").Append(Quote(entry.Test)).Append(",\n");
                sb.Append("      \"group\": ").Append(Quote(entry.Group)).Append(",\n");
                sb.Append("      \"mode\": ").Append(Quote(entry.Mode)).Append('\n');
                sb.Append(i < files.Count - 1 ? "    },\n" : "    }\n");
            }

            sb.Append("  ]\n");
        }

        sb.Append("}\n");
        return sb.ToString();
    }

    private static string Quote(string value)
    {
        var sb = new StringBuilder("\"");
        foreach (var ch in value)
        {
            switch (ch)
            {
                case '"':
                    sb.Append("\\\"");
                    break;
                case '\\':
                    sb.Append("\\\\");
                    break;
                case '\n':
                    sb.Append("\\n");
                    break;
                case '\r':
                    sb.Append("\\r");
                    break;
                case '\t':
                    sb.Append("\\t");
                    break;
                default:
                    if (ch < 0x20)
                    {
                        sb.Append("\\u").Append(((int)ch).ToString("x4"));
                    }
                    else
                    {
                        sb.Append(ch);
                    }

                    break;
            }
        }

        return sb.Append('"').ToString();
    }
}
