using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using PubnubApi.DocsSnippets.Support;
using DocsChecker = PubnubApi.DocsSnippets.Support.DocsCheck;

namespace PubnubApi.DocsSnippets.Offline;

/// <summary>
/// The docs check's repoint rule on a temporary docs page and repository. An embed with a repoint.json entry is checked
/// at the entry's new path and id, and its old file is not read. An embed without an entry is checked at its own path.
/// The check also reads the pages under docs/ outside docs/sdks, so an embed on such a page is checked the same way.
/// </summary>
[TestFixture]
public sealed class DocsCheckRepointTests
{
    private const string OldPath = "src/PubnubApi.Snippets/Area/OldSample.cs";
    private const string NewPath = "src/UnitTests/PubnubApi.Tests/DocsSnippets/Live/Area/AreaDocsTests.cs";
    private const string SampleText = "namespace Sample;\n// snippet.a\nvar value = 1;\n// snippet.end\n";
    private const string MissingCodePath = "src/PubnubApi.Snippets/Area/MissingSample.cs";
    private const string OutsideMarkdownPage = "docs/pub-sub/subscribe/example.md";
    private const string OutsideMdxPage = "docs/data-storage/example.mdx";
    private const string MissingFile = "file is missing from the repository working tree";

    /// <summary>A repointed embed whose old file is gone is covered when its new file has the id.</summary>
    [Test]
    public void RepointedEmbedWhoseOldFileIsMissingIsCovered()
    {
        using var fixture = new TempDocs(repoint: true, newId: "a");
        fixture.WriteRepoFile(NewPath, SampleText);

        var report = fixture.Run();

        Assert.That(report.Counts["NOT COVERED"], Is.EqualTo(0), DocsChecker.Format(report));
        Assert.That(report.Counts["live"], Is.EqualTo(1), DocsChecker.Format(report));
        Assert.That(report.Problems, Is.Empty);
    }

    /// <summary>A repointed embed does not fall back to its old file when the new file is missing.</summary>
    [Test]
    public void RepointedEmbedDoesNotFallBackToTheOldFile()
    {
        using var fixture = new TempDocs(repoint: true, newId: "a");
        fixture.WriteRepoFile(OldPath, SampleText);

        var report = fixture.Run();

        Assert.That(report.Counts["NOT COVERED"], Is.EqualTo(1), DocsChecker.Format(report));
        Assert.That(report.Problems[0].Reason, Is.EqualTo(MissingFile));
    }

    /// <summary>The extractor must find the repointed id in the new file.</summary>
    [Test]
    public void RepointedEmbedNeedsTheNewIdInTheNewFile()
    {
        using var fixture = new TempDocs(repoint: true, newId: "b");
        fixture.WriteRepoFile(NewPath, SampleText);

        var report = fixture.Run();

        Assert.That(report.Counts["NOT COVERED"], Is.EqualTo(1), DocsChecker.Format(report));
        Assert.That(report.Problems[0].Reason, Does.StartWith("id is not found by the port"));
    }

    /// <summary>An embed without a repoint entry is checked at its own path, as before.</summary>
    [Test]
    public void EmbedWithoutEntryIsCheckedAtItsOwnPath()
    {
        using var fixture = new TempDocs(repoint: false, newId: "a");
        fixture.WriteRepoFile(NewPath, SampleText);

        var report = fixture.Run();

        Assert.That(report.Counts["NOT COVERED"], Is.EqualTo(1), DocsChecker.Format(report));
        Assert.That(report.Problems[0].Reason, Is.EqualTo(MissingFile));
    }

    /// <summary>An embed on a page outside docs/sdks is checked like any other, and its page is counted.</summary>
    [Test]
    public void EmbedOnPageOutsideSdksIsChecked()
    {
        using var fixture = new TempDocs(repoint: false, newId: "a");
        fixture.WriteRepoFile(OldPath, SampleText);
        fixture.WriteDocsPage(OutsideMarkdownPage, OutsidePageText(OldPath, "a"));

        var report = fixture.Run();

        Assert.That(report.Pages, Is.EqualTo(2), DocsChecker.Format(report));
        Assert.That(report.PagesWithTags, Is.EqualTo(2), DocsChecker.Format(report));
        Assert.That(report.Tags, Is.EqualTo(2), DocsChecker.Format(report));
        Assert.That(report.Counts["live"], Is.EqualTo(2), DocsChecker.Format(report));
        Assert.That(report.Counts["NOT COVERED"], Is.EqualTo(0), DocsChecker.Format(report));
        Assert.That(report.Problems, Is.Empty);
    }

    /// <summary>A NOT COVERED embed on an .mdx page outside docs/sdks is reported at that page and line.</summary>
    [Test]
    public void UncoveredEmbedOnPageOutsideSdksIsReported()
    {
        using var fixture = new TempDocs(repoint: false, newId: "a");
        fixture.WriteRepoFile(OldPath, SampleText);
        fixture.WriteDocsPage(OutsideMdxPage, OutsidePageText(MissingCodePath, "a"));

        var report = fixture.Run();

        Assert.That(report.Counts["NOT COVERED"], Is.EqualTo(1), DocsChecker.Format(report));
        Assert.That(report.Problems[0].Location, Is.EqualTo(OutsideMdxPage + ":3"), DocsChecker.Format(report));
        Assert.That(report.Problems[0].Reason, Is.EqualTo(MissingFile));
    }

    /// <summary>A page with an embed of the given file and id, on line 3.</summary>
    private static string OutsidePageText(string repoPath, string id)
    {
        return "# Other page\n\n<EmbeddedCode url=\"https://raw.githubusercontent.com/pubnub/c-sharp/refs/heads/master/"
            + repoPath + "\" snippets=\"" + id + "\" />\n";
    }

    /// <summary>A temporary docs root, project folder and repository, removed on dispose.</summary>
    private sealed class TempDocs : IDisposable
    {
        private readonly string root;
        private readonly string docsRoot;
        private readonly string repoRoot;
        private readonly string projectFolder;

        public TempDocs(bool repoint, string newId)
        {
            root = Path.Combine(Path.GetTempPath(), "docs-check-repoint-" + Guid.NewGuid().ToString("N"));
            docsRoot = root;
            repoRoot = Path.Combine(root, "repo");
            projectFolder = Path.Combine(root, "project");
            Directory.CreateDirectory(repoRoot);
            Directory.CreateDirectory(projectFolder);

            var coveredPath = repoint ? NewPath : OldPath;
            var coveredId = repoint ? newId : "a";
            var entries = repoint
                ? "{ \"oldPath\": \"" + OldPath + "\", \"oldId\": \"a\", \"newPath\": \"" + NewPath
                    + "\", \"newId\": \"" + newId + "\", \"approved\": null }"
                : string.Empty;

            WriteText(Path.Combine(docsRoot, "docs", "sdks", "c-sharp.md"),
                "# Sample\n\n<EmbeddedCode url=\"https://raw.githubusercontent.com/pubnub/c-sharp/refs/heads/master/"
                + OldPath + "\" snippets=\"a\" />\n");
            WriteText(Path.Combine(projectFolder, "coverage.json"),
                "{ \"snippets\": [ { \"path\": \"" + coveredPath + "\", \"id\": \"" + coveredId
                + "\", \"mode\": \"live\" } ], \"files\": [] }");
            WriteText(Path.Combine(projectFolder, "snippet-exceptions.json"), "{ \"exceptions\": [] }");
            WriteText(Path.Combine(projectFolder, "repoint.json"),
                "{ \"entries\": [" + entries + "], \"wholeFiles\": [] }");
        }

        /// <summary>Writes a file into the temporary repository working tree.</summary>
        public void WriteRepoFile(string repoPath, string text)
        {
            WriteText(Path.Combine(repoRoot, repoPath.Replace('/', Path.DirectorySeparatorChar)), text);
        }

        /// <summary>Writes a page under the temporary docs folder, such as docs/pub-sub/example.md.</summary>
        public void WriteDocsPage(string docsPath, string text)
        {
            WriteText(Path.Combine(docsRoot, docsPath.Replace('/', Path.DirectorySeparatorChar)), text);
        }

        /// <summary>Runs the docs check on the temporary folders.</summary>
        public DocsCheckReport Run()
        {
            return DocsChecker.Run(docsRoot, repoRoot, projectFolder);
        }

        public void Dispose()
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }

        private static void WriteText(string path, string text)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, text, new UTF8Encoding(false));
        }
    }
}
