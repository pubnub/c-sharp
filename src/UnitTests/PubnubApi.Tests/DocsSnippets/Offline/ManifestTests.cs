using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;
using PubnubApi.DocsSnippets.Support;

namespace PubnubApi.DocsSnippets.Offline;

/// <summary>
/// The coverage manifest. ManifestIsCurrent compares coverage.json with the scan. With LIVE_MANIFEST_WRITE=1 it writes
/// the file instead, which is what docs-snippets.sh manifest does. The other tests check the role and mode rules on a
/// temporary tree and the shape of snippet-exceptions.json.
/// </summary>
[TestFixture]
public class ManifestTests
{
    [Test]
    public void ManifestIsCurrent()
    {
        var root = Env.RepositoryRoot();
        Assert.That(root, Is.Not.Null, "the repository root holding src/Pubnub.sln was not found");

        var generated = Manifest.Build(root!);
        var path = Path.Combine(SnippetScan.ProjectDir(root!), Manifest.CoverageFile);
        if (string.Equals(System.Environment.GetEnvironmentVariable("LIVE_MANIFEST_WRITE"), "1", StringComparison.Ordinal))
        {
            File.WriteAllText(path, generated, new System.Text.UTF8Encoding(false));
            TestContext.Progress.WriteLine("wrote " + Manifest.CoverageFile);
            return;
        }

        var committed = File.Exists(path) ? Equivalence.ReadLf(path) : "";
        Assert.That(StripOneNewline(committed), Is.EqualTo(StripOneNewline(generated)),
            "coverage.json is stale. Run: docs-snippets.sh manifest");
    }

    [Test]
    public void ManifestTakesRoleModeAndGroupFromTheScan()
    {
        var root = NewTempRoot();
        try
        {
            var dir = Path.Combine(SnippetScan.ProjectDir(root), "Live", "Manifest");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "RoleDocsTests.cs"), RoleFixture);
            File.WriteAllText(Path.Combine(dir, "SkippedDocsTests.cs"), ExceptionFixture);
            var projectDir = SnippetScan.ProjectDir(root);
            File.WriteAllText(Path.Combine(projectDir, Manifest.GroupsFile),
                """{ "groups": [ { "name": "messaging", "roles": ["open", "pam"], "classes": ["PubnubApi.DocsSnippets.Live.Manifest.RoleDocsTests"] } ] }""");
            File.WriteAllText(Path.Combine(projectDir, Manifest.ExceptionsFile),
                """{ "exceptions": [ { "path": "src/UnitTests/PubnubApi.Tests/DocsSnippets/Live/Manifest/SkippedDocsTests.cs", "ids": ["skipped_region"], "reason": "fixture" } ] }""");

            var json = Manifest.Build(root);
            using var document = JsonDocument.Parse(json);
            var snippets = document.RootElement.GetProperty("snippets").EnumerateArray().ToList();
            Assert.That(snippets.Count, Is.EqualTo(2));

            var role = snippets.Single(item => item.GetProperty("id").GetString() == "role_region");
            Assert.That(role.GetProperty("role").GetString(), Is.EqualTo("pam"), "the first role of the test method wins");
            Assert.That(role.GetProperty("group").GetString(), Is.EqualTo("messaging"));
            Assert.That(role.GetProperty("class").GetString(),
                Is.EqualTo("PubnubApi.DocsSnippets.Live.Manifest.RoleDocsTests"));
            Assert.That(role.GetProperty("test").GetString(),
                Is.EqualTo("PubnubApi.DocsSnippets.Live.Manifest.RoleDocsTests.RoleRegion"));
            Assert.That(role.GetProperty("mode").GetString(), Is.EqualTo("live"));

            var skipped = snippets.Single(item => item.GetProperty("id").GetString() == "skipped_region");
            Assert.That(skipped.GetProperty("mode").GetString(), Is.EqualTo("exception"), "the exception wins");
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Test]
    public void ExceptionsFileHasTheShape()
    {
        var root = Env.RepositoryRoot();
        Assert.That(root, Is.Not.Null, "the repository root holding src/Pubnub.sln was not found");

        var path = Path.Combine(SnippetScan.ProjectDir(root!), Manifest.ExceptionsFile);
        Assert.That(File.Exists(path), Is.True, "snippet-exceptions.json is missing");
        using var document = JsonDocument.Parse(Equivalence.ReadLf(path));
        var items = document.RootElement.GetProperty("exceptions").EnumerateArray().ToList();
        foreach (var item in items)
        {
            var entryPath = item.TryGetProperty("path", out var pathValue) ? pathValue.GetString() : null;
            var reason = item.TryGetProperty("reason", out var reasonValue) ? reasonValue.GetString() : null;
            Assert.That(entryPath, Is.Not.Null.And.Not.Empty, "an exception has no path");
            Assert.That(reason, Is.Not.Null.And.Not.Empty, $"the exception for {entryPath} has no reason");
        }
    }

    private static string StripOneNewline(string text) =>
        text.EndsWith("\n", StringComparison.Ordinal) ? text.Substring(0, text.Length - 1) : text;

    private static string NewTempRoot()
    {
        var root = Path.Combine(Path.GetTempPath(), "docs-manifest-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        Directory.CreateDirectory(SnippetScan.ProjectDir(root));
        return root;
    }

    private const string RoleFixture = """
        namespace PubnubApi.DocsSnippets.Live.Manifest;

        public sealed class RoleDocsTests
        {
            [Test]
            public async Task RoleRegion()
            {
                var recorder = DocsClients.Recording(Role.Pam, "user");
                // snippet.role_region
                var a = 1;
                // snippet.end
                Assertions.NoError(a, "after");
                var other = Role.Open;
            }
        }
        """;

    private const string ExceptionFixture = """
        namespace PubnubApi.DocsSnippets.Live.Manifest;

        public sealed class SkippedDocsTests
        {
            [Test]
            public async Task SkippedRegion()
            {
                // snippet.skipped_region
                var a = 1;
                // snippet.end
                Assertions.NoError(a, "after");
            }
        }
        """;
}
