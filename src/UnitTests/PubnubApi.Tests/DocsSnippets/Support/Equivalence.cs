using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace PubnubApi.DocsSnippets.Support;

/// <summary>One golden: the text the docs show for an id of a file, as extracted from the origin/master blob.</summary>
/// <param name="Path">Repository path of the sample file.</param>
/// <param name="Id">Snippet id.</param>
/// <param name="Text">The text the docs show.</param>
public sealed record GoldenSnippet(string Path, string Id, string Text);

/// <summary>A whole-file golden: the text of a file after the tag's remove patterns.</summary>
/// <param name="Path">Repository path of the sample file.</param>
/// <param name="Remove">The remove patterns of the tag.</param>
/// <param name="Text">The text the docs show.</param>
public sealed record GoldenWholeFile(string Path, IReadOnlyList<string> Remove, string Text);

/// <summary>The goldens file: the id goldens and the whole-file goldens.</summary>
public sealed record Goldens(IReadOnlyList<GoldenSnippet> Snippets, IReadOnlyList<GoldenWholeFile> WholeFiles);

/// <summary>A recorded decision that the docs text changes. The text replaces the golden for the check.</summary>
/// <param name="Date">Approval date, YYYY-MM-DD.</param>
/// <param name="Note">Why the text changed.</param>
/// <param name="Text">The approved text.</param>
public sealed record Approval(string Date, string Note, string Text);

/// <summary>Where a golden id now lives in the repository.</summary>
public sealed record RepointEntry(string OldPath, string OldId, string NewPath, string NewId, Approval? Approved);

/// <summary>Where a whole-file golden now lives in the repository, with the remove patterns to apply.</summary>
public sealed record RepointWholeFile(string OldPath, string NewPath, IReadOnlyList<string> Remove, Approval? Approved);

/// <summary>The repoint file: which goldens have a new location.</summary>
public sealed record Repoint(IReadOnlyList<RepointEntry> Entries, IReadOnlyList<RepointWholeFile> WholeFiles);

/// <summary>
/// The equivalence check: every golden that has a repoint entry must equal the text the extractor extracts from the
/// new file, byte for byte (or the approved text). The docs fetch LF blobs from the branch, so every repository file
/// is read through <see cref="ReadRepoText"/>, which turns CRLF into LF. A Windows checkout then compares the same as
/// an LF checkout. The pure functions take in-memory text and refuse a carriage return in it, and the file functions
/// wrap them.
/// </summary>
public static class Equivalence
{
    /// <summary>Folder that holds the goldens and the extractor fixtures copied to the output folder.</summary>
    public static string FixtureFolder => Path.Combine(AppContext.BaseDirectory, "Fixtures");

    /// <summary>The DocsSnippets project folder in the source tree (holds repoint.json and the coverage files).</summary>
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

    /// <summary>Loads goldens.json.</summary>
    public static Goldens LoadGoldens(string path)
    {
        using var document = JsonDocument.Parse(ReadLf(path));
        var root = document.RootElement;
        var snippets = root.GetProperty("snippets").EnumerateArray()
            .Select(item => new GoldenSnippet(
                item.GetProperty("path").GetString()!,
                item.GetProperty("id").GetString()!,
                item.GetProperty("text").GetString()!))
            .ToList();
        var wholeFiles = new List<GoldenWholeFile>();
        if (root.TryGetProperty("wholeFiles", out var wholeArray))
        {
            foreach (var item in wholeArray.EnumerateArray())
            {
                wholeFiles.Add(new GoldenWholeFile(
                    item.GetProperty("path").GetString()!,
                    ReadStrings(item.GetProperty("remove")),
                    item.GetProperty("text").GetString()!));
            }
        }

        return new Goldens(snippets, wholeFiles);
    }

    /// <summary>Loads repoint.json. A missing file is an error, because the check needs it.</summary>
    public static Repoint LoadRepoint(string path)
    {
        using var document = JsonDocument.Parse(ReadLf(path));
        var root = document.RootElement;
        var entries = root.GetProperty("entries").EnumerateArray()
            .Select(item => new RepointEntry(
                item.GetProperty("oldPath").GetString()!,
                item.GetProperty("oldId").GetString()!,
                item.GetProperty("newPath").GetString()!,
                item.GetProperty("newId").GetString()!,
                ReadApproval(item)))
            .ToList();
        var wholeFiles = root.GetProperty("wholeFiles").EnumerateArray()
            .Select(item => new RepointWholeFile(
                item.GetProperty("oldPath").GetString()!,
                item.GetProperty("newPath").GetString()!,
                ReadStrings(item.GetProperty("remove")),
                ReadApproval(item)))
            .ToList();
        return new Repoint(entries, wholeFiles);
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

    /// <summary>Returns the CRLF message when the text contains a carriage return, otherwise null.</summary>
    public static string? RefuseCarriageReturn(string path, string text)
    {
        return text.IndexOf('\r') >= 0 ? $"CRLF in {path}, the docs fetch LF" : null;
    }

    /// <summary>
    /// Compares two texts byte for byte. Returns null when equal, otherwise the first differing line with both
    /// lines shown, spaces as the middle dot and tabs as an arrow.
    /// </summary>
    public static string? CompareText(string label, string expected, string actual)
    {
        if (string.Equals(expected, actual, StringComparison.Ordinal))
        {
            return null;
        }

        var expectedLines = expected.Split('\n');
        var actualLines = actual.Split('\n');
        var count = Math.Max(expectedLines.Length, actualLines.Length);
        for (var i = 0; i < count; i++)
        {
            var expectedLine = i < expectedLines.Length ? expectedLines[i] : null;
            var actualLine = i < actualLines.Length ? actualLines[i] : null;
            if (!string.Equals(expectedLine, actualLine, StringComparison.Ordinal))
            {
                return $"{label}: differs at line {i + 1}\n  golden: {Show(expectedLine)}\n  new:    {Show(actualLine)}";
            }
        }

        return $"{label}: differs";
    }

    /// <summary>Makes a line visible for a message: a space is a middle dot and a tab is an arrow.</summary>
    public static string Visible(string line)
    {
        return line.Replace(' ', (char)0xB7).Replace('\t', (char)0x2192);
    }

    /// <summary>
    /// Checks one golden id against its repoint entry, given the text of the new file. Returns null when it passes.
    /// The new id is extracted with the extractor and the default prefixes. The text must be LF: a carriage return
    /// is refused, and the file functions give LF text from <see cref="ReadRepoText"/>.
    /// </summary>
    public static string? CheckSnippetText(GoldenSnippet golden, RepointEntry entry, string newFileText)
    {
        var label = $"{golden.Path}#{golden.Id} -> {entry.NewPath}#{entry.NewId}";
        if (string.IsNullOrWhiteSpace(entry.NewId))
        {
            return $"{label}: the new id is blank";
        }

        var crlf = RefuseCarriageReturn(entry.NewPath, newFileText);
        if (crlf != null)
        {
            return crlf;
        }

        var resolved = SnippetExtractor.ResolveSnippet(newFileText, new SnippetOptions { Snippets = new[] { entry.NewId } });
        if (resolved.MissingIds.Count > 0)
        {
            return $"{label}: id {entry.NewId} is not found in {entry.NewPath}";
        }

        var expected = entry.Approved?.Text ?? golden.Text;
        return CompareText(label, expected, resolved.Content);
    }

    /// <summary>
    /// Checks one whole-file golden against its repoint entry, given the text of the new file. The entry's remove
    /// patterns run first, as the docs do. Returns null when it passes.
    /// </summary>
    public static string? CheckWholeFileText(GoldenWholeFile golden, RepointWholeFile entry, string newFileText)
    {
        var label = $"{golden.Path} (whole file) -> {entry.NewPath}";
        var crlf = RefuseCarriageReturn(entry.NewPath, newFileText);
        if (crlf != null)
        {
            return crlf;
        }

        var actual = SnippetExtractor.ApplyRemove(newFileText, entry.Remove);
        var expected = entry.Approved?.Text ?? golden.Text;
        return CompareText(label, expected, actual);
    }

    /// <summary>File version of <see cref="CheckSnippetText"/>: the new file is read from the repository working tree.</summary>
    public static string? CheckSnippetFile(GoldenSnippet golden, RepointEntry entry, string repoRoot)
    {
        var full = Path.Combine(repoRoot, entry.NewPath.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(full))
        {
            return $"{golden.Path}#{golden.Id} -> {entry.NewPath}#{entry.NewId}: {entry.NewPath} does not exist in the working tree";
        }

        return CheckSnippetText(golden, entry, ReadRepoText(repoRoot, entry.NewPath));
    }

    /// <summary>File version of <see cref="CheckWholeFileText"/>.</summary>
    public static string? CheckWholeFileFile(GoldenWholeFile golden, RepointWholeFile entry, string repoRoot)
    {
        var full = Path.Combine(repoRoot, entry.NewPath.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(full))
        {
            return $"{golden.Path} (whole file) -> {entry.NewPath}: {entry.NewPath} does not exist in the working tree";
        }

        return CheckWholeFileText(golden, entry, ReadRepoText(repoRoot, entry.NewPath));
    }

    private static string Show(string? line)
    {
        return line == null ? "<no line>" : "\"" + Visible(line) + "\"";
    }

    private static Approval? ReadApproval(JsonElement item)
    {
        if (!item.TryGetProperty("approved", out var approved) || approved.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        return new Approval(
            approved.GetProperty("date").GetString()!,
            approved.GetProperty("note").GetString()!,
            approved.GetProperty("text").GetString()!);
    }

    private static IReadOnlyList<string> ReadStrings(JsonElement array)
    {
        return array.EnumerateArray().Select(item => item.GetString()!).ToList();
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
