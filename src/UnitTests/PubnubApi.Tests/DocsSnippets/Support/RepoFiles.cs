using System;
using System.IO;
using System.Text;

namespace PubnubApi.DocsSnippets.Support;

/// <summary>
/// Where the docs snippet project finds its files, and how it reads them. The docs fetch LF blobs from the branch, so
/// every text read for a comparison or a parse turns CRLF into LF. A Windows checkout then reads the same text as an
/// LF checkout.
/// </summary>
public static class RepoFiles
{
    /// <summary>Folder that holds the copies of the fixtures made at build time (the Fixtures folder of the output).</summary>
    public static string FixtureFolder => Path.Combine(AppContext.BaseDirectory, "Fixtures");

    /// <summary>The DocsSnippets project folder in the source tree (holds coverage.json and snippet-exceptions.json).</summary>
    public static string ProjectFolder()
    {
        return FindUp(AppContext.BaseDirectory, dir => File.Exists(Path.Combine(dir, "PubnubApi.DocsSnippets.Tests.csproj")))
            ?? throw new InvalidOperationException("PubnubApi.DocsSnippets.Tests.csproj was not found above " + AppContext.BaseDirectory);
    }

    /// <summary>The repository root (the folder holding src/Pubnub.sln), found as <see cref="Env"/> finds it.</summary>
    public static string RepoRoot()
    {
        return FindUp(AppContext.BaseDirectory, dir => File.Exists(Path.Combine(dir, "src", "Pubnub.sln")))
            ?? throw new InvalidOperationException("src/Pubnub.sln was not found above " + AppContext.BaseDirectory);
    }

    /// <summary>
    /// Reads a repository file the way the extractor sees it: the bytes decoded as UTF-8, with a byte order mark kept
    /// as U+FEFF (the docs fetch the raw bytes), and CRLF turned into LF (the docs fetch the LF blob, and a Windows
    /// checkout writes CRLF).
    /// </summary>
    public static string ReadRepoText(string repoRoot, string repoPath)
    {
        var full = Path.Combine(repoRoot, repoPath.Replace('/', Path.DirectorySeparatorChar));
        return NormalizeNewlines(new UTF8Encoding(false).GetString(File.ReadAllBytes(full)));
    }

    /// <summary>
    /// Reads a text file for comparison or parsing, with CRLF turned into LF and a byte order mark dropped, as
    /// <see cref="File.ReadAllText(string)"/> drops it. Use this for JSON, manifests and sources that are parsed or
    /// compared, so a Windows checkout reads the same text as an LF checkout.
    /// </summary>
    public static string ReadLf(string fullPath)
    {
        return NormalizeNewlines(File.ReadAllText(fullPath, new UTF8Encoding(false)));
    }

    /// <summary>Turns every CRLF into LF. A lone carriage return is left alone.</summary>
    public static string NormalizeNewlines(string text)
    {
        return text.Replace("\r\n", "\n");
    }

    private static string? FindUp(string start, Func<string, bool> matches)
    {
        string? dir = Path.GetFullPath(start);
        while (dir != null)
        {
            if (matches(dir))
            {
                return dir;
            }

            dir = Path.GetDirectoryName(dir);
        }

        return null;
    }
}
