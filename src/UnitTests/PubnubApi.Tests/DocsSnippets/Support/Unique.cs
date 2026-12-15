using System;
using System.Collections.Generic;
using System.Security.Cryptography;

namespace PubnubApi.DocsSnippets.Support;

/// <summary>
/// Run-unique names for channels, users and other objects a test creates. A suffix is 14 characters of [0-9a-z]: the
/// time in milliseconds in base 36 (8 characters) and 6 random base-36 characters. A suffix is never issued twice in the process.
/// </summary>
public static class Unique
{
    private const string Alphabet = "0123456789abcdefghijklmnopqrstuvwxyz";
    private const int TimeLength = 8;
    private const int RandomLength = 6;

    private static readonly object gate = new object();
    private static readonly HashSet<string> issued = new HashSet<string>(StringComparer.Ordinal);

    /// <summary>Returns a new 14 character suffix, never returned before in this process.</summary>
    public static string Suffix()
    {
        lock (gate)
        {
            while (true)
            {
                var candidate = Candidate();
                if (issued.Add(candidate))
                {
                    return candidate;
                }
            }
        }
    }

    /// <summary>Returns the prefix, a dash and a new suffix, for example "docs-snippets-channel-0000ab12cd34ef".</summary>
    /// <param name="prefix">The fixed part of the name.</param>
    public static string Name(string prefix) => prefix + "-" + Suffix();

    private static string Candidate()
    {
        var millis = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var time = ToBase36(millis);
        if (time.Length > TimeLength)
        {
            time = time.Substring(time.Length - TimeLength);
        }

        time = time.PadLeft(TimeLength, '0');

        var random = new char[RandomLength];
        for (var i = 0; i < random.Length; i++)
        {
            random[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
        }

        return time + new string(random);
    }

    private static string ToBase36(long value)
    {
        if (value == 0)
        {
            return "0";
        }

        var digits = new List<char>();
        var rest = value;
        while (rest > 0)
        {
            digits.Add(Alphabet[(int)(rest % 36)]);
            rest /= 36;
        }

        digits.Reverse();
        return new string(digits.ToArray());
    }
}
