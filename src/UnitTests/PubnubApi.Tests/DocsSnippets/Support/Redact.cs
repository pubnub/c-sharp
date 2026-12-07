using System;
using System.Text.RegularExpressions;

namespace PubnubApi.DocsSnippets.Support;

/// <summary>Masks keys and key-like tokens in any text that may reach the console or a failure message.</summary>
public static class Redact
{
    private static readonly Regex KeyShape = new Regex(@"(pub|sub|sec)-c-[0-9a-fA-F-]{20,}", RegexOptions.CultureInvariant);
    private static readonly Regex TokenShape = new Regex(@"[A-Za-z0-9_\-+/=]{60,}", RegexOptions.CultureInvariant);

    /// <summary>Replaces every known key value, every key shape and every long token-like run.</summary>
    public static string Text(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var result = text!;
        foreach (var secret in Env.SecretValues())
        {
            result = result.Replace(secret, "<redacted>", StringComparison.Ordinal);
            var escaped = Uri.EscapeDataString(secret);
            if (escaped.Length > 0 && escaped != secret)
            {
                result = result.Replace(escaped, "<redacted>", StringComparison.Ordinal);
            }
        }

        result = KeyShape.Replace(result, "<key>");
        return TokenShape.Replace(result, "<token>");
    }
}
