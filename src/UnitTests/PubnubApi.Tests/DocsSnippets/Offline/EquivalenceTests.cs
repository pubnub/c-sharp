using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using PubnubApi.DocsSnippets.Support;

namespace PubnubApi.DocsSnippets.Offline;

/// <summary>
/// Equivalence of the goldens with the new files (repoint.json), plus self-tests on in-memory text.
/// LIVE_EQUIVALENCE_STRICT=1 also fails when a golden has no new location yet.
/// </summary>
[TestFixture]
public sealed class EquivalenceTests
{
    private const string SampleId = "a";

    /// <summary>Every repoint entry names a golden, a new file that exists, a new id that exists, and the same text.</summary>
    [Test]
    public void RepointedGoldensMatchTheNewText()
    {
        var goldens = Equivalence.LoadGoldens(Path.Combine(Equivalence.FixtureFolder, "goldens.json"));
        var repoint = Equivalence.LoadRepoint(Path.Combine(Equivalence.ProjectFolder(), "repoint.json"));
        var repoRoot = Equivalence.RepoRoot();
        var failures = new List<string>();

        foreach (var entry in repoint.Entries)
        {
            var golden = goldens.Snippets.FirstOrDefault(g => g.Path == entry.OldPath && g.Id == entry.OldId);
            if (golden == null)
            {
                failures.Add($"{entry.OldPath}#{entry.OldId}: no golden has this path and id");
                continue;
            }

            var message = Equivalence.CheckSnippetFile(golden, entry, repoRoot);
            if (message != null)
            {
                failures.Add(message);
            }
        }

        foreach (var entry in repoint.WholeFiles)
        {
            var golden = goldens.WholeFiles.FirstOrDefault(g => g.Path == entry.OldPath);
            if (golden == null)
            {
                failures.Add($"{entry.OldPath} (whole file): no whole-file golden has this path");
                continue;
            }

            var message = Equivalence.CheckWholeFileFile(golden, entry, repoRoot);
            if (message != null)
            {
                failures.Add(message);
            }
        }

        Assert.That(failures, Is.Empty, string.Join("\n\n", failures));
    }

    /// <summary>Goldens without a new location are counted. Strict mode fails on them.</summary>
    [Test]
    public void GoldensWithoutAnEntryAreReportedOrFailedInStrictMode()
    {
        var goldens = Equivalence.LoadGoldens(Path.Combine(Equivalence.FixtureFolder, "goldens.json"));
        var repoint = Equivalence.LoadRepoint(Path.Combine(Equivalence.ProjectFolder(), "repoint.json"));

        var ported = repoint.Entries.Select(e => (e.OldPath, e.OldId)).ToHashSet();
        var portedWhole = repoint.WholeFiles.Select(e => e.OldPath).ToHashSet();
        var pending = goldens.Snippets.Where(g => !ported.Contains((g.Path, g.Id))).Select(g => $"{g.Path}#{g.Id}").ToList();
        var pendingWhole = goldens.WholeFiles.Where(g => !portedWhole.Contains(g.Path)).Select(g => g.Path).ToList();

        TestContext.Progress.WriteLine($"not yet ported: {pending.Count} ids");
        if (pendingWhole.Count > 0)
        {
            TestContext.Progress.WriteLine($"not yet ported: {pendingWhole.Count} whole files");
        }

        var strict = System.Environment.GetEnvironmentVariable("LIVE_EQUIVALENCE_STRICT") == "1";
        if (strict && pending.Count + pendingWhole.Count > 0)
        {
            var listed = pending.Concat(pendingWhole.Select(p => p + " (whole file)"));
            Assert.Fail("LIVE_EQUIVALENCE_STRICT=1: goldens without a new location (" + (pending.Count + pendingWhole.Count) + "):\n  "
                + string.Join("\n  ", listed));
        }
    }

    /// <summary>A one-character difference in the text is caught and the message names the line.</summary>
    [Test]
    public void OneCharacterDifferenceIsCaught()
    {
        var golden = new GoldenSnippet("src/x.cs", SampleId, "var x = 1;");
        var entry = Entry(SampleId);
        var message = Equivalence.CheckSnippetText(golden, entry, "// snippet.a\nvar x = 2;\n// snippet.end\n");
        Assert.That(message, Is.Not.Null);
        Assert.That(message, Does.Contain("line 1"));
    }

    /// <summary>A trailing space is a difference, and the message shows it as a middle dot.</summary>
    [Test]
    public void TrailingSpaceDifferenceIsCaught()
    {
        var golden = new GoldenSnippet("src/x.cs", SampleId, "var x = 1;");
        var entry = Entry(SampleId);
        var message = Equivalence.CheckSnippetText(golden, entry, "// snippet.a\nvar x = 1; \n// snippet.end\n");
        Assert.That(message, Is.Not.Null);
        Assert.That(message, Does.Contain("var·x·=·1;·\""));
    }

    /// <summary>
    /// A file copy with CRLF line endings gives the same result as the LF file, for a snippet and for a whole file.
    /// A Windows checkout writes CRLF, so the file checks read through <see cref="Equivalence.ReadRepoText"/>.
    /// </summary>
    [Test]
    public void CrlfCopyGivesTheSameResultAsTheLfFile()
    {
        var root = Path.Combine(Path.GetTempPath(), "docs-equivalence-crlf-" + Guid.NewGuid().ToString("N"));
        try
        {
            var full = Path.Combine(root, "src", "new.cs");
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);

            const string lfSnippet = "// snippet.a\nvar x = 1;\n// snippet.end\n";
            var golden = new GoldenSnippet("src/x.cs", SampleId, "var x = 1;");
            var entry = Entry(SampleId);

            File.WriteAllText(full, lfSnippet, new UTF8Encoding(false));
            var lfResult = Equivalence.CheckSnippetFile(golden, entry, root);

            File.WriteAllText(full, lfSnippet.Replace("\n", "\r\n"), new UTF8Encoding(false));
            Assert.That(File.ReadAllText(full), Does.Contain("\r\n"), "the copy must really have CRLF");
            var crlfResult = Equivalence.CheckSnippetFile(golden, entry, root);

            Assert.That(lfResult, Is.Null);
            Assert.That(crlfResult, Is.EqualTo(lfResult));
            Assert.That(Equivalence.ReadRepoText(root, "src/new.cs"), Is.EqualTo(lfSnippet));

            const string lfWhole = "keep\n// snippet.end\n";
            var wholeGolden = new GoldenWholeFile("src/w.cs", new[] { "// snippet.end" }, "keep\n\n");
            var wholeEntry = new RepointWholeFile("src/w.cs", "src/new.cs", new[] { "// snippet.end" }, null);

            File.WriteAllText(full, lfWhole, new UTF8Encoding(false));
            var lfWholeResult = Equivalence.CheckWholeFileFile(wholeGolden, wholeEntry, root);

            File.WriteAllText(full, lfWhole.Replace("\n", "\r\n"), new UTF8Encoding(false));
            var crlfWholeResult = Equivalence.CheckWholeFileFile(wholeGolden, wholeEntry, root);

            Assert.That(lfWholeResult, Is.Null);
            Assert.That(crlfWholeResult, Is.EqualTo(lfWholeResult));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    /// <summary>The pure check refuses a carriage return in the text it is given, so only LF text reaches the extractor.</summary>
    [Test]
    public void CrlfTextIsRefusedByThePureCheck()
    {
        var golden = new GoldenSnippet("src/x.cs", SampleId, "var x = 1;");
        var entry = Entry(SampleId);
        var message = Equivalence.CheckSnippetText(golden, entry, "// snippet.a\r\nvar x = 1;\r\n// snippet.end\r\n");
        Assert.That(message, Is.EqualTo("CRLF in src/new.cs, the docs fetch LF"));
    }

    /// <summary>An approved text replaces the golden: the new text passes, and the old golden text fails.</summary>
    [Test]
    public void ApprovedTextIsHonored()
    {
        var golden = new GoldenSnippet("src/x.cs", SampleId, "old line");
        var approval = new Approval("2026-12-07", "self-test", "var x = 1;");
        var entry = Entry(SampleId, approval);
        var approved = Equivalence.CheckSnippetText(golden, entry, "// snippet.a\nvar x = 1;\n// snippet.end\n");
        Assert.That(approved, Is.Null);

        var old = Equivalence.CheckSnippetText(golden, entry, "// snippet.a\nold line\n// snippet.end\n");
        Assert.That(old, Is.Not.Null);
    }

    /// <summary>A whole-file golden is compared after the entry's remove patterns.</summary>
    [Test]
    public void WholeFileIsComparedAfterRemove()
    {
        var golden = new GoldenWholeFile("src/w.cs", new[] { "// snippet.end" }, "keep\n\n");
        var entry = new RepointWholeFile("src/w.cs", "src/w2.cs", new[] { "// snippet.end" }, null);
        var passing = Equivalence.CheckWholeFileText(golden, entry, "keep\n// snippet.end\n");
        Assert.That(passing, Is.Null);

        var failing = Equivalence.CheckWholeFileText(golden, entry, "keep\n// snippet.end\nmore\n");
        Assert.That(failing, Is.Not.Null);
    }

    /// <summary>The newly-added id must exist, so a blank or unknown id fails.</summary>
    [Test]
    public void UnknownNewIdFails()
    {
        var golden = new GoldenSnippet("src/x.cs", SampleId, "var x = 1;");
        var unknown = new RepointEntry("src/x.cs", SampleId, "src/new.cs", "missing", null);
        var message = Equivalence.CheckSnippetText(golden, unknown, "// snippet.a\nvar x = 1;\n// snippet.end\n");
        Assert.That(message, Does.Contain("is not found"));
    }

    private static RepointEntry Entry(string id, Approval? approval = null)
    {
        return new RepointEntry("src/x.cs", id, "src/new.cs", id, approval);
    }
}
