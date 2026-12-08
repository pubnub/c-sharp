using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PubnubApi.DocsSnippets.Support;

namespace PubnubApi.DocsSnippets.Offline;

/// <summary>
/// Offline checks of the marker lint: the real tree lints clean, every rule has a self-test that proves it reports
/// the defect on the right line, a clean example passes, and the brace tracker keeps the scopes right.
/// </summary>
[TestFixture]
public class LintTests
{
    private static readonly string[] RequiredRules =
    {
        "M1", "M2", "M3", "M4", "M5", "M6", "M7", "M8", "H1", "H2", "H3", "H4", "H5", "H6", "W1", "R1",
    };

    /// <summary>One self-test file: it must report Rule on the first line that contains Anchor (the Nth one).</summary>
    private sealed record Case(string Rule, string FileName, string Anchor, int Nth, string Text);

    [Test]
    public void RealTreeLintsWithoutErrors()
    {
        var root = Env.RepositoryRoot();
        Assert.That(root, Is.Not.Null, "the repository root holding src/Pubnub.sln was not found");

        var report = LintMarkers.Run(root!);
        TestContext.Progress.WriteLine($"lint warnings on the real tree: {report.Warnings.Count}");
        Assert.That(report.Errors, Is.Empty, Describe(report.Errors));
    }

    [Test]
    public void SelfTestProvesEachRule()
    {
        var root = NewTempRoot();
        try
        {
            var dir = Path.Combine(SnippetScan.ProjectDir(root), "Live", "Lint");
            Directory.CreateDirectory(dir);
            var cases = Cases();
            foreach (var testCase in cases)
            {
                File.WriteAllText(Path.Combine(dir, testCase.FileName + ".cs"), testCase.Text);
            }

            File.WriteAllText(Path.Combine(dir, "CleanExample.cs"), CleanExample);
            WriteResources(root);

            var report = LintMarkers.Run(root);
            var all = report.Errors.Concat(report.Warnings).ToList();
            var failures = new List<string>();
            var proven = new SortedSet<string>(StringComparer.Ordinal);
            foreach (var testCase in cases)
            {
                var suffix = "/Live/Lint/" + testCase.FileName + ".cs";
                var line = AnchorLine(testCase.Text, testCase.Anchor, testCase.Nth);
                if (line < 0)
                {
                    failures.Add($"{testCase.Rule} case {testCase.FileName}: the anchor is not in the fixture");
                    continue;
                }

                var hit = all.Any(finding =>
                    finding.Rule == testCase.Rule && finding.Line == line && finding.Path.EndsWith(suffix, StringComparison.Ordinal));
                if (hit)
                {
                    proven.Add(testCase.Rule);
                }
                else
                {
                    failures.Add($"{testCase.Rule} not reported at {testCase.FileName} line {line}");
                }
            }

            foreach (var rule in RequiredRules.Where(rule => !proven.Contains(rule)))
            {
                failures.Add($"rule {rule} has no self-test case that it reports");
            }

            var cleanPath = "/Live/Lint/CleanExample.cs";
            foreach (var finding in all.Where(finding => finding.Path.EndsWith(cleanPath, StringComparison.Ordinal)))
            {
                failures.Add($"the clean example reports {finding.Rule} on line {finding.Line}: {finding.Message}");
            }

            TestContext.Progress.WriteLine("lint self-test proved rules: " + string.Join(", ", proven));
            Assert.That(failures, Is.Empty, string.Join("\n", failures));
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Test]
    public void ResourcesRuleFiresOnlyOnUnlistedNames()
    {
        var root = NewTempRoot();
        try
        {
            WriteResources(root);
            var dir = Path.Combine(SnippetScan.ProjectDir(root), "Live", "Lint");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "R1Unlisted.cs"), Fixture(R1Unlisted));
            File.WriteAllText(Path.Combine(dir, "R1Listed.cs"), Fixture(R1Listed));

            var report = LintMarkers.Run(root);
            var r1 = report.Errors.Where(finding => finding.Rule == "R1").ToList();
            Assert.That(
                r1.Any(finding => finding.Path.EndsWith("/Live/Lint/R1Unlisted.cs", StringComparison.Ordinal)),
                Is.True,
                "R1 did not report the unlisted name");
            Assert.That(
                r1.Any(finding => finding.Path.EndsWith("/Live/Lint/R1Listed.cs", StringComparison.Ordinal)),
                Is.False,
                "R1 reported a name that is listed in Resources");
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Test]
    public void NameRuleIgnoresCaseOnly()
    {
        var root = NewTempRoot();
        try
        {
            var dir = Path.Combine(SnippetScan.ProjectDir(root), "Live", "Lint");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "W1CaseOnly.cs"), Fixture(W1CaseOnly));
            File.WriteAllText(Path.Combine(dir, "W1RealMismatch.cs"), Fixture(W1RealMismatch));
            WriteResources(root);

            var report = LintMarkers.Run(root);
            var w1 = report.Warnings.Where(finding => finding.Rule == "W1").ToList();
            Assert.That(
                w1.Any(finding => finding.Path.EndsWith("/Live/Lint/W1CaseOnly.cs", StringComparison.Ordinal)),
                Is.False,
                "W1 reported AddDataSyncListener for add_datasync_listener, which differs only in case");
            var line = AnchorLine(Fixture(W1RealMismatch), "// snippet.add_datasync_listener", 1);
            Assert.That(
                w1.Any(finding => finding.Path.EndsWith("/Live/Lint/W1RealMismatch.cs", StringComparison.Ordinal)
                    && finding.Line == line),
                Is.True,
                $"W1 did not report AddOtherListener at line {line}");
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Test]
    public void ListedRegionNeedsNoLintComment()
    {
        var root = NewTempRoot();
        try
        {
            var dir = Path.Combine(SnippetScan.ProjectDir(root), "Live", "Lint");
            Directory.CreateDirectory(dir);
            var listedFile = "src/UnitTests/PubnubApi.Tests/DocsSnippets/Live/Lint/ExceptionFixture.cs";
            var wholeFile = "src/UnitTests/PubnubApi.Tests/DocsSnippets/Live/Lint/WholeFileFixture.cs";
            File.WriteAllText(Path.Combine(dir, "ExceptionFixture.cs"), Fixture(ExceptionMembers));
            File.WriteAllText(Path.Combine(dir, "WholeFileFixture.cs"), Fixture(WholeFileMembers));
            File.WriteAllText(Path.Combine(SnippetScan.ProjectDir(root), "snippet-exceptions.json"), $$"""
                {
                  "exceptions": [
                    { "path": "{{listedFile}}", "ids": ["listed_region"], "reason": "self-test" },
                    { "path": "{{wholeFile}}", "ids": [], "reason": "self-test" }
                  ]
                }
                """);
            WriteResources(root);

            var report = LintMarkers.Run(root);
            var h1 = report.Errors.Where(finding => finding.Rule == "H1").ToList();
            var unlistedLine = AnchorLine(Fixture(ExceptionMembers), "// snippet.unlisted_region", 1);
            Assert.That(
                h1.Any(finding => finding.Path.EndsWith("/Live/Lint/ExceptionFixture.cs", StringComparison.Ordinal)
                    && finding.Line == unlistedLine),
                Is.True,
                $"H1 did not report the unlisted region at line {unlistedLine}");
            Assert.That(
                h1.Any(finding => finding.Path.EndsWith("/Live/Lint/ExceptionFixture.cs", StringComparison.Ordinal)
                    && finding.Line == AnchorLine(Fixture(ExceptionMembers), "// snippet.listed_region", 1)),
                Is.False,
                "H1 reported the listed region, which needs no lint comment");
            Assert.That(
                h1.Any(finding => finding.Path.EndsWith("/Live/Lint/WholeFileFixture.cs", StringComparison.Ordinal)),
                Is.False,
                "H1 reported a region of a file that is listed with an empty ids list");

            var scan = SnippetScan.Scan(root);
            Assert.That(scan.Regions.Single(item => item.Id == "listed_region").Mode, Is.EqualTo("exception"),
                "the listed region did not get mode exception");
            Assert.That(scan.Regions.Single(item => item.Id == "whole_file_region").Mode, Is.EqualTo("exception"),
                "the region of the whole-file exception did not get mode exception");
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Test]
    public void BraceTrackerKeepsScopesRight()
    {
        var root = NewTempRoot();
        try
        {
            var dir = Path.Combine(SnippetScan.ProjectDir(root), "Live", "Braces");
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "BraceTracker.cs"), BraceTracker);
            WriteResources(root);

            var report = LintMarkers.Run(root);
            var findings = report.Errors.Concat(report.Warnings)
                .Where(finding => finding.Path.EndsWith("/Live/Braces/BraceTracker.cs", StringComparison.Ordinal))
                .ToList();
            Assert.That(findings, Is.Empty, string.Join("\n", findings.Select(f => $"{f.Rule} line {f.Line}: {f.Message}")));

            var scan = SnippetScan.Scan(root);
            var region = scan.Regions.Single(item => item.Id == "after_braces");
            Assert.That(region.TestMethod?.Name, Is.EqualTo("AfterBraces"), "the region is in the wrong method");
            Assert.That(region.Mode, Is.EqualTo("live"));
            var second = scan.Regions.Single(item => item.Id == "second_region");
            Assert.That(second.TestMethod?.Name, Is.EqualTo("SecondRegion"), "the second region is in the wrong method");
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    /// <summary>The temporary tree's Support/Resources.cs: the names the R1 self-tests may use.</summary>
    private static void WriteResources(string root)
    {
        var dir = Path.Combine(SnippetScan.ProjectDir(root), "Support");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "Resources.cs"), ResourcesFixture);
    }

    private static string NewTempRoot()
    {
        var root = Path.Combine(Path.GetTempPath(), "docs-lint-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        return root;
    }

    private static string Describe(IEnumerable<LintFinding> findings) =>
        string.Join("\n", findings.Select(finding => $"{finding.Rule} {finding.Path}:{finding.Line} {finding.Message}"));

    private static int AnchorLine(string text, string anchor, int nth)
    {
        var count = 0;
        var lines = text.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            if (lines[i].Contains(anchor, StringComparison.Ordinal) && ++count == nth)
            {
                return i + 1;
            }
        }

        return -1;
    }

    private static string Fixture(string members) =>
        "namespace PubnubApi.DocsSnippets.Live.Lint;\n\npublic sealed class LintFixtureDocsTests\n{\n" + members + "\n}\n";

    private static IReadOnlyList<Case> Cases() => new List<Case>
    {
        new("M1", "M1NoSpace", "//snippet.bad_marker", 1, Fixture(M1NoSpace)),
        new("M1", "M1Triple", "/// snippet.triple_slash", 1, Fixture(M1Triple)),
        new("M1", "M1Text", "// snippet.with_text extra", 1, Fixture(M1Text)),
        new("M1", "M1BadId", "// snippet.bad.id", 1, Fixture(M1BadId)),
        new("M1", "M1Inline", "var x = 1; // snippet.inline_marker", 1, Fixture(M1Inline)),
        new("M2", "M2MissingEnd", "// snippet.never_ends", 1, Fixture(M2MissingEnd)),
        new("M2", "M2StartInside", "// snippet.inner_two", 1, Fixture(M2StartInside)),
        new("M2", "M2EndAlone", "// snippet.end", 1, Fixture(M2EndAlone)),
        new("M3", "M3HideNoShow", "// snippet.hide", 1, Fixture(M3HideNoShow)),
        new("M3", "M3ShowNoHide", "// snippet.show", 1, Fixture(M3ShowNoHide)),
        new("M4", "M4DuplicateId", "// snippet.dup_id", 2, Fixture(M4DuplicateId)),
        new("M5", "M5Empty", "// snippet.empty_region", 1, Fixture(M5Empty)),
        new("M6", "M6TestOnly", "inside_marker", 1, Fixture(M6TestOnly)),
        new("M7", "M7Catch", "// snippet.catch_region", 1, Fixture(M7Catch)),
        new("M8", "M8LongHidden", "// snippet.hide", 1, Fixture(M8LongHidden)),
        new("H1", "H1Helper", "// snippet.helper_region", 1, Fixture(H1Helper)),
        new("H1", "H1Member", "// snippet.member_region", 1, Fixture(H1Member)),
        new("H2", "H2NoAssert", "// snippet.no_assert_region", 1, Fixture(H2NoAssert)),
        new("H3", "H3Return", "return;", 1, Fixture(H3Return)),
        new("H4", "H4Skip", "[Ignore(", 1, Fixture(H4Skip)),
        new("H5", "OrphanSample", "// snippet.orphan_region", 1, H5OrphanSample),
        new("H6", "H6Retry", "// snippet.retry_region", 1, Fixture(H6Retry)),
        new("W1", "W1Name", "// snippet.publish_basic_usage", 1, Fixture(W1Name)),
        new("R1", "R1Unlisted", ".Channel(\"lint-self-test-unlisted\")", 1, Fixture(R1Unlisted)),
    };

    private const string M1NoSpace = """
        [Test]
        public async Task BadMarker()
        {
            //snippet.bad_marker
            var a = 1;
        }
        """;

    private const string M1Triple = """
        [Test]
        public async Task TripleSlash()
        {
            /// snippet.triple_slash
            var a = 1;
        }
        """;

    private const string M1Text = """
        [Test]
        public async Task TrailingText()
        {
            // snippet.with_text extra
            var a = 1;
        }
        """;

    private const string M1BadId = """
        [Test]
        public async Task BadId()
        {
            // snippet.bad.id
            var a = 1;
        }
        """;

    private const string M1Inline = """
        [Test]
        public async Task Inline()
        {
            var x = 1; // snippet.inline_marker
        }
        """;

    private const string M2MissingEnd = """
        [Test]
        public async Task NeverEnds()
        {
            // snippet.never_ends
            var a = 1;
        }
        """;

    private const string M2StartInside = """
        [Test]
        public async Task Nested()
        {
            // snippet.outer_one
            var a = 1;
            // snippet.inner_two
            var b = 2;
            // snippet.end
            Assertions.NoError(a, "after");
        }
        """;

    private const string M2EndAlone = """
        [Test]
        public async Task EndAlone()
        {
            // snippet.end
            var a = 1;
        }
        """;

    private const string M3HideNoShow = """
        [Test]
        public async Task HideNoShow()
        {
            // snippet.sample_one
            // snippet.hide
            var hidden = 1;
            // snippet.end
            Assertions.NoError(hidden, "after");
        }
        """;

    private const string M3ShowNoHide = """
        [Test]
        public async Task ShowNoHide()
        {
            // snippet.sample_one
            var a = 1;
            // snippet.show
            // snippet.end
            Assertions.NoError(a, "after");
        }
        """;

    private const string M4DuplicateId = """
        [Test]
        public async Task Twice()
        {
            // snippet.dup_id
            var a = 1;
            // snippet.end
            Assertions.NoError(a, "one");
            // snippet.dup_id
            var b = 2;
            // snippet.end
            Assertions.NoError(b, "two");
        }
        """;

    private const string M5Empty = """
        [Test]
        public async Task Empty()
        {
            // snippet.empty_region
            // snippet.end
            Assertions.NoError(status, "after");
        }
        """;

    private const string M6TestOnly = """
        [Test]
        public async Task TestOnly()
        {
            // snippet.test_only_region
            Assertions.NoError(status, "inside_marker");
            // snippet.end
            Assertions.NoError(status, "after");
        }
        """;

    private const string M7Catch = """
        [Test]
        public async Task Catches()
        {
            // snippet.catch_region
            try
            {
                await pubnub.Publish().Channel("c").ExecuteAsync();
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.Message);
            }
            // snippet.end
            Assertions.NoError(status, "after");
        }
        """;

    private const string M8LongHidden = """
        [Test]
        public async Task LongHidden()
        {
            // snippet.long_hidden
            // snippet.hide
            var h1 = 1;
            var h2 = 2;
            var h3 = 3;
            var h4 = 4;
            // snippet.show
            var visible = 5;
            // snippet.end
            Assertions.NoError(visible, "after");
        }
        """;

    private const string H1Helper = """
        public void Helper()
        {
            // snippet.helper_region
            var a = 1;
            // snippet.end
        }
        """;

    private const string H1Member = """
        // snippet.member_region
        public int Field = 1;
        // snippet.end
        """;

    private const string H2NoAssert = """
        [Test]
        public async Task NoAssert()
        {
            // snippet.no_assert_region
            var a = 1;
            // snippet.end
        }
        """;

    private const string H3Return = """
        [Test]
        public async Task EarlyReturn()
        {
            // snippet.early_return_region
            var a = 1;
            if (a > 0) { Console.WriteLine("branch"); }
            return;
            // snippet.end
            Assertions.NoError(a, "after");
        }
        """;

    private const string H4Skip = """
        [Ignore("not yet")]
        [Test]
        public async Task Skipped()
        {
            // snippet.skipped_region
            var a = 1;
            // snippet.end
            Assertions.NoError(a, "after");
        }
        """;

    private const string H5OrphanSample = """
        namespace PubnubApi.DocsSnippets.Live.Lint;

        public sealed class OrphanSample
        {
            // snippet.orphan_region
            public static int Value = 1;
            // snippet.end
            // lint: compile-only fixture
        }
        """;

    private const string H6Retry = """
        [Test]
        public async Task RetriedRegion()
        {
            await Retry.RetryTransient(async () =>
            {
                // snippet.retry_region
                var a = 1;
                // snippet.end
            }, "label");
            Assertions.NoError(a, "after");
        }
        """;

    private const string W1Name = """
        [Test]
        public async Task WrongName()
        {
            // snippet.publish_basic_usage
            var a = 1;
            // snippet.end
            Assertions.NoError(a, "after");
        }
        """;

    private const string W1CaseOnly = """
        [Test]
        public async Task AddDataSyncListener()
        {
            // snippet.add_datasync_listener
            var a = 1;
            // snippet.end
            Assertions.NoError(a, "after");
        }
        """;

    private const string W1RealMismatch = """
        [Test]
        public async Task AddOtherListener()
        {
            // snippet.add_datasync_listener
            var a = 1;
            // snippet.end
            Assertions.NoError(a, "after");
        }
        """;

    private const string ExceptionMembers = """
        // snippet.listed_region
        public int Listed = 1;
        // snippet.end

        // snippet.unlisted_region
        public int Unlisted = 2;
        // snippet.end
        """;

    private const string WholeFileMembers = """
        // snippet.whole_file_region
        public int Whole = 3;
        // snippet.end

        [Test]
        public void NoRegion()
        {
        }
        """;

    private const string CleanExample = """
        // snippet.using
        using PubnubApi;
        using System.Threading.Tasks;
        // snippet.end
        using NUnit.Framework;

        namespace PubnubApi.DocsSnippets.Live.Publish;

        public sealed class PublishDocsTests
        {
            private static Pubnub pubnub;

            [Test]
            public async Task PublishBasicUsage()
            {
                var recorder = DocsClients.RecorderOf(pubnub);
                var mark = recorder.Mark();
                // snippet.publish_basic_usage
                PNResult<PNPublishResult> publishResponse = await pubnub.Publish()
                    .Channel("my_channel")
                    .Message("Hello World")
                    .ExecuteAsync();
                // snippet.end
                Assertions.NoError(publishResponse.Status, "publish");
                var call = await recorder.WaitFor(PNOperationType.PNPublishOperation, TimeSpan.FromSeconds(10), mark);
            }

            [Test]
            public void NoRequestExample()
            {
                // snippet.no_request_example
                try
                {
                    throw new ArgumentException("local check");
                }
                catch (ArgumentException ex)
                {
                    Console.WriteLine(ex.Message);
                }
                // snippet.end
                // lint: no-request the check is local, so no request is sent
                Assert.That(true, Is.True, "after");
            }

            // snippet.member_example
            private static readonly int Limit = 3;
            // snippet.end
            // lint: used-by UsesMember

            [Test]
            public void UsesMember()
            {
                Assertions.NoError(Limit, "member");
            }
        }
        """;

    private const string ResourcesFixture = """
        namespace PubnubApi.DocsSnippets.Support;

        public static class Resources
        {
            public static readonly IReadOnlyList<string> Channels = new[]
            {
                "my_channel",
                "lint-self-test-listed",
            };
        }
        """;

    private const string R1Unlisted = """
        [Test]
        public async Task UnlistedName()
        {
            // snippet.unlisted_name
            var result = await pubnub.Publish().Channel("lint-self-test-unlisted").Message("x").ExecuteAsync();
            // snippet.end
            Assertions.NoError(result.Status, "publish");
        }
        """;

    private const string R1Listed = """
        [Test]
        public async Task ListedName()
        {
            // snippet.listed_name
            var result = await pubnub.Publish().Channel("lint-self-test-listed").Message("x").ExecuteAsync();
            // snippet.end
            Assertions.NoError(result.Status, "publish");
        }
        """;

    private const string BraceTracker = """"
        using NUnit.Framework;

        namespace PubnubApi.DocsSnippets.Live.Braces;

        public sealed class BraceDocsTests
        {
            [Test]
            public async Task AfterBraces()
            {
                var text = "{ not a block";
                var verbatim = @"quote "" and { brace";
                var interpolated = $"{text}{{literal}}";
                var raw = """
                    { raw brace }
                    """;
                // a comment with a brace {
                var character = '{';
                // snippet.after_braces
                var response = await pubnub.Publish().Channel("my_channel").Message("m").ExecuteAsync();
                // snippet.end
                Assertions.NoError(response.Status, "publish");
            }

            [Test]
            public async Task SecondRegion()
            {
                // snippet.second_region
                var x = 1;
                // snippet.end
                Assertions.NoError(x, "second");
            }
        }
        """";
}
