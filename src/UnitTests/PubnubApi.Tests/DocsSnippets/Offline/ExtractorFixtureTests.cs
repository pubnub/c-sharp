using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using NUnit.Framework;
using PubnubApi.DocsSnippets.Support;

namespace PubnubApi.DocsSnippets.Offline;

/// <summary>Runs the extractor on the 77 extractor fixtures, whose expected values come from the docs' TypeScript code.</summary>
[TestFixture]
public sealed class ExtractorFixtureTests
{
    /// <summary>One fixture case, as stored in Fixtures/extractor-fixtures.json.</summary>
    public sealed record FixtureCase(
        string Name,
        string Text,
        IReadOnlyList<string> Ids,
        IReadOnlyList<string> Prefixes,
        IReadOnlyList<string> Expected,
        string Resolved,
        IReadOnlyList<string> MissingIds)
    {
        /// <summary>The name shown by NUnit.</summary>
        public override string ToString() => Name;
    }

    /// <summary>The fixture cases, read once from the copy in the output folder.</summary>
    public static IEnumerable<TestCaseData> Cases()
    {
        var path = Path.Combine(Equivalence.FixtureFolder, "extractor-fixtures.json");
        using var document = JsonDocument.Parse(File.ReadAllText(path, new UTF8Encoding(false)));
        foreach (var item in document.RootElement.GetProperty("cases").EnumerateArray())
        {
            var fixture = new FixtureCase(
                item.GetProperty("name").GetString()!,
                item.GetProperty("text").GetString()!,
                Strings(item.GetProperty("ids")),
                Strings(item.GetProperty("prefixes")),
                Strings(item.GetProperty("expected")),
                item.GetProperty("resolved").GetString()!,
                Strings(item.GetProperty("missingIds")));
            yield return new TestCaseData(fixture).SetName(fixture.Name);
        }
    }

    /// <summary>The extractor gives the stored lines of extractSnippets, the stored resolved text and the stored missing ids.</summary>
    [TestCaseSource(nameof(Cases))]
    public void PortMatchesTheDocsOutput(FixtureCase fixture)
    {
        var lines = SnippetExtractor.ExtractSnippets(fixture.Text, fixture.Ids, fixture.Prefixes);
        Assert.That(lines.ToArray(), Is.EqualTo(fixture.Expected.ToArray()), "extractSnippets lines");

        var resolved = SnippetExtractor.ResolveSnippet(
            fixture.Text,
            new SnippetOptions { Snippets = fixture.Ids, Prefixes = fixture.Prefixes });
        Assert.That(resolved.Content, Is.EqualTo(fixture.Resolved), "resolved text");
        Assert.That(resolved.MissingIds.ToArray(), Is.EqualTo(fixture.MissingIds.ToArray()), "missing ids");
    }

    private static IReadOnlyList<string> Strings(JsonElement array)
    {
        return array.EnumerateArray().Select(item => item.GetString()!).ToList();
    }
}
