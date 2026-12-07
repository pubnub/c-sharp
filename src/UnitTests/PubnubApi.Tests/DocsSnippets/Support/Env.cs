using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace PubnubApi.DocsSnippets.Support;

/// <summary>
/// Reads the live test keys. The process environment wins over the env file, which is LIVE_ENV_FILE
/// or, by default, .env.local in the repository root. Nothing here logs a value.
/// </summary>
public static class Env
{
    private static readonly string[] OpenNames =
    {
        "CSHARP_PUBLISH_KEY",
        "CSHARP_SUBSCRIBE_KEY",
    };

    private static readonly string[] PamNames =
    {
        "CSHARP_PAM_PUBLISH_KEY",
        "CSHARP_PAM_SUBSCRIBE_KEY",
        "CSHARP_PAM_SECRET_KEY",
    };

    private static readonly string[] DataSyncNames =
    {
        "CSHARP_DS_PUBLISH_KEY",
        "CSHARP_DS_SUBSCRIBE_KEY",
        "CSHARP_DS_SECRET_KEY",
    };

    private static readonly string[] KeyNames = OpenNames
        .Concat(PamNames)
        .Concat(DataSyncNames)
        .Append("PUBNUB_ADMIN_API_KEY")
        .ToArray();

    private static readonly object loadLock = new object();
    private static IReadOnlyDictionary<string, string>? fileValues;

    /// <summary>Admin API key, used only by the preflight and janitor maintenance code.</summary>
    public static string? AdminApiKey => Get("PUBNUB_ADMIN_API_KEY");

    /// <summary>Returns the first non-empty value of a name: the process environment, then the env file.</summary>
    public static string? Get(string name)
    {
        var fromProcess = System.Environment.GetEnvironmentVariable(name);
        if (!string.IsNullOrEmpty(fromProcess))
        {
            return fromProcess;
        }

        return FileValues().TryGetValue(name, out var fromFile) && !string.IsNullOrEmpty(fromFile)
            ? fromFile
            : null;
    }

    /// <summary>True when every key name of the role has a value. The open role has no secret key.</summary>
    public static bool HasRole(Role role) => MissingNames(role).Count == 0;

    /// <summary>Returns the keys of the role, or throws naming the missing variables (never their values).</summary>
    public static Keys KeysOf(Role role)
    {
        var missing = MissingNames(role);
        if (missing.Count > 0)
        {
            throw new InvalidOperationException(
                $"missing keys: the {RoleName(role)} keyset is not configured, set {string.Join(", ", missing)}");
        }

        var names = RoleNames(role);
        return new Keys(
            Get(names[0])!,
            Get(names[1])!,
            names.Length > 2 ? Get(names[2]) : null);
    }

    /// <summary>Names of the roles and what is missing, for example "roles: open set, pam set, datasync missing (CSHARP_DS_SECRET_KEY)".</summary>
    public static string RoleReport()
    {
        var parts = new List<string>();
        foreach (var role in Enum.GetValues<Role>())
        {
            var missing = MissingNames(role);
            parts.Add(missing.Count == 0
                ? $"{RoleName(role)} set"
                : $"{RoleName(role)} missing ({string.Join(", ", missing)})");
        }

        return "roles: " + string.Join(", ", parts);
    }

    /// <summary>Every non-empty key value and the admin key, longest first, for redaction.</summary>
    public static IReadOnlyList<string> SecretValues()
    {
        return KeyNames
            .Select(name => Get(name))
            .Where(value => !string.IsNullOrEmpty(value))
            .Select(value => value!)
            .Distinct(StringComparer.Ordinal)
            .OrderByDescending(value => value.Length)
            .ToList();
    }

    /// <summary>Keyset id of the role, from DOCS_SNIPPETS_CSHARP_*_KEYSET_ID.</summary>
    public static string? KeysetId(Role role) => role switch
    {
        Role.Open => Get("DOCS_SNIPPETS_CSHARP_OPEN_KEYSET_ID"),
        Role.Pam => Get("DOCS_SNIPPETS_CSHARP_PAM_KEYSET_ID"),
        Role.DataSync => Get("DOCS_SNIPPETS_CSHARP_DS_KEYSET_ID"),
        _ => throw new ArgumentOutOfRangeException(nameof(role)),
    };

    /// <summary>Reads a switch. off, 0, false and no mean false; on, 1, true and yes mean true; unset or unknown means the default.</summary>
    public static bool Switch(string name, bool defaultValue)
    {
        var value = Get(name);
        if (string.IsNullOrEmpty(value))
        {
            return defaultValue;
        }

        switch (value!.Trim().ToLowerInvariant())
        {
            case "off":
            case "0":
            case "false":
            case "no":
                return false;
            case "on":
            case "1":
            case "true":
            case "yes":
                return true;
            default:
                return defaultValue;
        }
    }

    private static string[] RoleNames(Role role) => role switch
    {
        Role.Open => OpenNames,
        Role.Pam => PamNames,
        Role.DataSync => DataSyncNames,
        _ => throw new ArgumentOutOfRangeException(nameof(role)),
    };

    private static string RoleName(Role role) => role.ToString().ToLowerInvariant();

    private static List<string> MissingNames(Role role) =>
        RoleNames(role).Where(name => string.IsNullOrEmpty(Get(name))).ToList();

    private static IReadOnlyDictionary<string, string> FileValues()
    {
        lock (loadLock)
        {
            fileValues ??= ReadEnvFile(EnvFilePath());
            return fileValues;
        }
    }

    private static string? EnvFilePath()
    {
        var configured = System.Environment.GetEnvironmentVariable("LIVE_ENV_FILE");
        if (!string.IsNullOrWhiteSpace(configured))
        {
            return configured.Trim();
        }

        var root = RepositoryRoot();
        return root == null ? null : Path.Combine(root, ".env.local");
    }

    /// <summary>The folder holding src/Pubnub.sln, found by walking up from the test binary. Null when not found.</summary>
    public static string? RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "src", "Pubnub.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        return null;
    }

    private static IReadOnlyDictionary<string, string> ReadEnvFile(string? path)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            return values;
        }

        foreach (var raw in File.ReadAllLines(path))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            var separator = line.IndexOf('=');
            if (separator <= 0)
            {
                continue;
            }

            var name = line.Substring(0, separator).Trim();
            values[name] = Unquote(line.Substring(separator + 1).Trim());
        }

        return values;
    }

    private static string Unquote(string value)
    {
        if (value.Length >= 2
            && (value[0] == '"' || value[0] == '\'')
            && value[value.Length - 1] == value[0])
        {
            return value.Substring(1, value.Length - 2);
        }

        return value;
    }
}
