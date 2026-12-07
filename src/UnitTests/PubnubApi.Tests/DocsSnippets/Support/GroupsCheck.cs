using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PubnubApi.DocsSnippets.Support;

/// <summary>One group of groups.json: its name, the roles it runs with, and the test classes it holds.</summary>
public sealed record GroupDef(string Name, IReadOnlyList<string> Roles, IReadOnlyList<string> Classes);

/// <summary>
/// Checks groups.json against the test classes under Live and against the group input of the live workflow.
/// Every test class is in exactly one group, every listed class exists, every role a class uses is listed by its
/// group, and the workflow choices are the group names plus all.
/// </summary>
public static class GroupsCheck
{
    /// <summary>The file name of the live workflow, relative to the repository root.</summary>
    public const string WorkflowPath = ".github/workflows/live-integration.yml";

    /// <summary>Reads the groups of a groups.json text.</summary>
    public static IReadOnlyList<GroupDef> ReadGroups(string json)
    {
        using var document = JsonDocument.Parse(json);
        var result = new List<GroupDef>();
        if (!document.RootElement.TryGetProperty("groups", out var groups))
        {
            return result;
        }

        foreach (var item in groups.EnumerateArray())
        {
            var name = item.GetProperty("name").GetString() ?? "";
            var roles = Strings(item, "roles");
            var classes = Strings(item, "classes");
            result.Add(new GroupDef(name, roles, classes));
        }

        return result;
    }

    /// <summary>
    /// Reads the choices of the group input of a workflow file: the options list under the input named group.
    /// Returns null when the file has no such input.
    /// </summary>
    public static IReadOnlyList<string>? ReadWorkflowChoices(string yaml)
    {
        var lines = yaml.Replace("\r\n", "\n").Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var header = Regex.Match(lines[i], @"^(\s*)group:\s*$");
            if (!header.Success)
            {
                continue;
            }

            var indent = header.Groups[1].Value.Length;
            var choices = new List<string>();
            var inOptions = false;
            for (var j = i + 1; j < lines.Length; j++)
            {
                var line = lines[j];
                if (line.Trim().Length == 0)
                {
                    continue;
                }

                var lineIndent = line.Length - line.TrimStart().Length;
                if (lineIndent <= indent)
                {
                    break;
                }

                if (!inOptions)
                {
                    inOptions = Regex.IsMatch(line, @"^\s*options:\s*$");
                    continue;
                }

                var item = Regex.Match(line, @"^\s*-\s*['""]?([^'""]+?)['""]?\s*$");
                if (!item.Success)
                {
                    break;
                }

                choices.Add(item.Groups[1].Value);
            }

            return choices;
        }

        return null;
    }

    /// <summary>
    /// Runs every groups rule. The workflow choices are checked only when they are given (null skips that check).
    /// Returns one message per problem, empty when the groups are consistent.
    /// </summary>
    public static IReadOnlyList<string> Check(IReadOnlyList<GroupDef> groups, IReadOnlyList<TestClassInfo> classes,
        IReadOnlyList<string>? workflowChoices)
    {
        var problems = new List<string>();
        var classNames = new HashSet<string>(classes.Select(cls => cls.Fqn), StringComparer.Ordinal);

        foreach (var cls in classes)
        {
            var memberships = groups.Where(group => group.Classes.Contains(cls.Fqn, StringComparer.Ordinal)).ToList();
            if (memberships.Count == 0)
            {
                problems.Add($"test class {cls.Fqn} is in no group of groups.json");
                continue;
            }

            if (memberships.Count > 1)
            {
                problems.Add(
                    $"test class {cls.Fqn} is in two groups: {string.Join(", ", memberships.Select(group => group.Name))}");
            }

            foreach (var group in memberships)
            {
                var missing = cls.Roles.Where(role => !group.Roles.Contains(role, StringComparer.Ordinal)).ToList();
                if (missing.Count > 0)
                {
                    problems.Add(
                        $"test class {cls.Fqn} uses the role {string.Join(", ", missing)}, which group {group.Name} does not list");
                }
            }
        }

        foreach (var group in groups)
        {
            foreach (var name in group.Classes.Where(name => !classNames.Contains(name)))
            {
                problems.Add($"groups.json lists {name} in group {group.Name}, but no test class has that name");
            }
        }

        if (workflowChoices != null)
        {
            var expected = groups.Select(group => group.Name).Append("all").ToList();
            var missingChoices = expected.Except(workflowChoices, StringComparer.Ordinal).ToList();
            var extraChoices = workflowChoices.Except(expected, StringComparer.Ordinal).ToList();
            if (missingChoices.Count > 0)
            {
                problems.Add($"the workflow group input lacks the choices {string.Join(", ", missingChoices)}");
            }

            if (extraChoices.Count > 0)
            {
                problems.Add($"the workflow group input has the extra choices {string.Join(", ", extraChoices)}");
            }
        }

        return problems;
    }

    private static List<string> Strings(JsonElement item, string property)
    {
        if (!item.TryGetProperty(property, out var values))
        {
            return new List<string>();
        }

        return values.EnumerateArray().Select(value => value.GetString() ?? "").ToList();
    }
}
