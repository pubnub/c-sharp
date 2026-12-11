using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using NUnit.Framework;
using PubnubApi.DocsSnippets.Support;

namespace PubnubApi.DocsSnippets.Offline;

/// <summary>
/// Runs the extractor's remove step on the fixtures made by the docs' own resolveSnippet (origin/master, lines 180-189).
/// The first case is the whole-file sample with the remove list of the tag at docs/sdks/c-sharp.md.
/// </summary>
[TestFixture]
public sealed class RemoveFixtureTests
{
    /// <summary>One remove fixture. A string <c>remove</c> in the file is one pattern, as the docs treat it.</summary>
    public sealed record RemoveCase(string Name, string Text, IReadOnlyList<string> Remove, bool RemoveWasString, string Expected)
    {
        /// <summary>The name shown by NUnit.</summary>
        public override string ToString() => Name;
    }

    /// <summary>The remove cases, read from the copy in the output folder.</summary>
    public static IEnumerable<TestCaseData> Cases()
    {
        var path = Path.Combine(Equivalence.FixtureFolder, "remove-fixtures.json");
        using var document = JsonDocument.Parse(File.ReadAllText(path, new UTF8Encoding(false)));
        foreach (var item in document.RootElement.GetProperty("cases").EnumerateArray())
        {
            var remove = item.GetProperty("remove");
            var isString = remove.ValueKind == JsonValueKind.String;
            var patterns = isString
                ? new List<string> { remove.GetString()! }
                : remove.EnumerateArray().Select(pattern => pattern.GetString()!).ToList();
            var fixture = new RemoveCase(
                item.GetProperty("name").GetString()!,
                item.GetProperty("text").GetString()!,
                patterns,
                isString,
                item.GetProperty("expected").GetString()!);
            yield return new TestCaseData(fixture).SetName(fixture.Name);
        }
    }

    /// <summary>The extractor's ApplyRemove, and resolveSnippet with only remove, both give the stored text.</summary>
    [TestCaseSource(nameof(Cases))]
    public void PortMatchesTheDocsRemove(RemoveCase fixture)
    {
        var applied = SnippetExtractor.ApplyRemove(fixture.Text, fixture.Remove);
        Assert.That(applied, Is.EqualTo(fixture.Expected), "ApplyRemove");

        var resolved = SnippetExtractor.ResolveSnippet(fixture.Text, new SnippetOptions { Remove = fixture.Remove });
        Assert.That(resolved.Content, Is.EqualTo(fixture.Expected), "ResolveSnippet with remove only");
        Assert.That(resolved.MissingIds, Is.Empty);
    }
}
