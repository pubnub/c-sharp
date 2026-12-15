using System;
using System.IO;
using System.Text;
using NUnit.Framework;
using PubnubApi.DocsSnippets.Support;

namespace PubnubApi.DocsSnippets.Offline;

/// <summary>The file reads of the docs check: a CRLF copy of a sample reads the same as its LF file.</summary>
[TestFixture]
public sealed class RepoFilesTests
{
    /// <summary>
    /// A file copy with CRLF line endings gives the same text and the same extracted snippet as the LF file. A Windows
    /// checkout writes CRLF, so the docs check reads every repository file through <see cref="RepoFiles.ReadRepoText"/>.
    /// </summary>
    [Test]
    public void CrlfCopyGivesTheSameSnippetAsTheLfFile()
    {
        var root = Path.Combine(Path.GetTempPath(), "docs-repo-files-crlf-" + Guid.NewGuid().ToString("N"));
        try
        {
            var full = Path.Combine(root, "src", "sample.cs");
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);

            const string lfText = "// snippet.a\nvar x = 1;\n// snippet.end\n";
            var options = new SnippetOptions { Snippets = new[] { "a" } };

            File.WriteAllText(full, lfText, new UTF8Encoding(false));
            var lfRead = RepoFiles.ReadRepoText(root, "src/sample.cs");
            var lfSnippet = SnippetExtractor.ResolveSnippet(lfRead, options);

            File.WriteAllText(full, lfText.Replace("\n", "\r\n"), new UTF8Encoding(false));
            Assert.That(File.ReadAllText(full), Does.Contain("\r\n"), "the copy must really have CRLF");
            var crlfRead = RepoFiles.ReadRepoText(root, "src/sample.cs");
            var crlfSnippet = SnippetExtractor.ResolveSnippet(crlfRead, options);

            Assert.That(crlfRead, Is.EqualTo(lfText));
            Assert.That(lfSnippet.MissingIds, Is.Empty);
            Assert.That(crlfSnippet.MissingIds, Is.Empty);
            Assert.That(crlfSnippet.Content, Is.EqualTo(lfSnippet.Content));
            Assert.That(crlfSnippet.Content, Is.EqualTo("var x = 1;"));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }
}
