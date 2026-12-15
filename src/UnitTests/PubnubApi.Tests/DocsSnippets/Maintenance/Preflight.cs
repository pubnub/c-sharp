using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using NUnit.Framework;
using PubnubApi.DocsSnippets.Support;

namespace PubnubApi.DocsSnippets.Maintenance;

/// <summary>
/// Checks the keysets before a live run. Two parts, each feature printed on its own line:
/// 1. The Admin API, read only: when the admin key and the keyset id of a role are set, the keyset of that id must hold the
///    role's subscribe key, and its config must have every feature the role's tests use. Skipped with a line otherwise.
/// 2. Live probes, always run for the roles that have keys: publish, Message Persistence, Delete-From-History, Presence,
///    Files, Mobile Push and App Context on the open keyset, Access Manager on pam, DataSync on datasync.
/// Each probe prints "ok" or "FAILED" with a redacted reason. When anything failed, the run fails with one message that
/// lists every failed feature. Never prints a key, a token or an Admin API answer.
/// </summary>
public static class Preflight
{
    private const string AdminKeysets = "https://admin-api.pubnub.com/v2/keysets";
    private const string AdminApiVersion = "2026-11-23";
    private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };

    /// <summary>
    /// Runs the Admin API checks and the live probes of the roles that have keys.
    /// </summary>
    /// <param name="roles">The roles to check.</param>
    /// <exception cref="InvalidOperationException">At least one feature failed. The message lists every failed feature.</exception>
    public static async Task RunAsync(IReadOnlyCollection<Role> roles)
    {
        var report = new Report();
        foreach (var role in roles)
        {
            if (!Env.HasRole(role))
            {
                report.Note($"{RoleName(role)} skipped, no keys");
                continue;
            }

            await CheckKeysetAsync(role, report).ConfigureAwait(false);
            switch (role)
            {
                case Role.Open:
                    await ProbeOpenKeysetAsync(report).ConfigureAwait(false);
                    break;
                case Role.Pam:
                    await Probe(report, "Access Manager", ProbeAccessManagerAsync).ConfigureAwait(false);
                    break;
                case Role.DataSync:
                    await Probe(report, "DataSync", ProbeDataSyncAsync).ConfigureAwait(false);
                    break;
            }
        }

        if (report.FailedFeatures.Count > 0)
        {
            throw new InvalidOperationException(Redact.Text(
                $"preflight failed for {report.FailedFeatures.Count} feature(s): {string.Join(", ", report.FailedFeatures)}. " +
                "The lines above give the reason of each."));
        }
    }

    /// <summary>One feature of a keyset config. Check reads the config root and returns true when the feature is there.</summary>
    private sealed record Feature(string Name, string Path, Func<JsonElement, bool> Check);

    private static readonly Dictionary<Role, Feature[]> RequiredFeatures = new Dictionary<Role, Feature[]>
    {
        [Role.Open] = Persistence()
            .Concat(PresenceFeatures())
            .Concat(AppContextFeatures(disallowGetAll: false))
            .Concat(new[]
            {
                Flag("Files", "files.enabled", true, "files", "enabled"),
                Flag("Stream Controller", "streamController.enabled", true, "streamController", "enabled"),
                Flag("Stream Controller: wildcard subscribe", "streamController.wildcardSubscribe", true, "streamController", "wildcardSubscribe"),
                Flag("No Access Manager", "accessManager.enabled", false, "accessManager", "enabled"),
            })
            .ToArray(),
        [Role.Pam] = new[]
            {
                Flag("Access Manager", "accessManager.enabled", true, "accessManager", "enabled"),
                Flag("Access Manager: token revocation", "accessManager.tokenRevoke", true, "accessManager", "tokenRevoke"),
            }
            .Concat(Persistence())
            .Concat(PresenceFeatures())
            .Concat(AppContextFeatures(disallowGetAll: true))
            .Concat(new[]
            {
                Flag("Files", "files.enabled", true, "files", "enabled"),
                Flag("Stream Controller", "streamController.enabled", true, "streamController", "enabled"),
                Flag("Stream Controller: wildcard subscribe", "streamController.wildcardSubscribe", true, "streamController", "wildcardSubscribe"),
            })
            .ToArray(),
        [Role.DataSync] = new[]
            {
                Flag("DataSync", "dataSync.enabled", true, "dataSync", "enabled"),
                new Feature("DataSync: region", "dataSync.region", root =>
                    Node(root, "dataSync", "region") is { ValueKind: JsonValueKind.String } region && region.GetString()!.Length > 0),
                Flag("Access Manager", "accessManager.enabled", true, "accessManager", "enabled"),
                Flag("Access Manager: token revocation", "accessManager.tokenRevoke", true, "accessManager", "tokenRevoke"),
            }
            .Concat(Persistence())
            .Concat(PresenceFeatures())
            .Concat(new[]
            {
                Flag("Stream Controller", "streamController.enabled", true, "streamController", "enabled"),
                Flag("Stream Controller: wildcard subscribe", "streamController.wildcardSubscribe", true, "streamController", "wildcardSubscribe"),
            })
            .ToArray(),
    };

    private static IEnumerable<Feature> Persistence() => new[]
    {
        Flag("Message Persistence", "messagePersistence.enabled", true, "messagePersistence", "enabled"),
        Flag("Message Persistence: Delete-From-History", "messagePersistence.deleteFromHistory", true, "messagePersistence", "deleteFromHistory"),
        // 0 means unlimited, so any number is a retention. Only a missing value fails.
        new Feature("Message Persistence: retention set", "messagePersistence.retention", root =>
            Node(root, "messagePersistence", "retention") is { ValueKind: JsonValueKind.Number }),
    };

    private static IEnumerable<Feature> PresenceFeatures() => new[]
    {
        Flag("Presence", "presence.enabled", true, "presence", "enabled"),
        new Feature("Presence: tracking rule for *", "presence.rules", root => TracksEverything(Node(root, "presence", "rules"))),
    };

    private static IEnumerable<Feature> AppContextFeatures(bool disallowGetAll)
    {
        var state = disallowGetAll ? "disallowed" : "allowed";
        return new[]
        {
            Flag("App Context", "appContext.enabled", true, "appContext", "enabled"),
            Flag("App Context: user metadata events", "appContext.userMetadataEvents", true, "appContext", "userMetadataEvents"),
            Flag("App Context: channel metadata events", "appContext.channelMetadataEvents", true, "appContext", "channelMetadataEvents"),
            Flag("App Context: membership events", "appContext.membershipEvents", true, "appContext", "membershipEvents"),
            Flag("App Context: referential integrity off", "appContext.referentialIntegrity", false, "appContext", "referentialIntegrity"),
            Flag($"App Context: get all user metadata {state}", "appContext.disallowGetAllUserMetadata", disallowGetAll,
                "appContext", "disallowGetAllUserMetadata"),
            Flag($"App Context: get all channel metadata {state}", "appContext.disallowGetAllChannelMetadata", disallowGetAll,
                "appContext", "disallowGetAllChannelMetadata"),
        };
    }

    private static Feature Flag(string name, string path, bool expected, params string[] keys)
    {
        return new Feature(name, path, root =>
            Node(root, keys) is { ValueKind: JsonValueKind.True or JsonValueKind.False } value
            && value.GetBoolean() == expected);
    }

    private static JsonElement? Node(JsonElement root, params string[] keys)
    {
        var current = root;
        foreach (var key in keys)
        {
            if (current.ValueKind != JsonValueKind.Object || !current.TryGetProperty(key, out var next))
            {
                return null;
            }

            current = next;
        }

        return current;
    }

    private static bool TracksEverything(JsonElement? rules)
    {
        if (rules is not { ValueKind: JsonValueKind.Array } list)
        {
            return false;
        }

        foreach (var rule in list.EnumerateArray())
        {
            if (rule.ValueKind == JsonValueKind.Object
                && rule.TryGetProperty("pattern", out var pattern) && pattern.ValueKind == JsonValueKind.String
                && pattern.GetString() == "*"
                && rule.TryGetProperty("tracking", out var tracking) && tracking.ValueKind == JsonValueKind.Object
                && tracking.TryGetProperty("enabled", out var enabled) && enabled.ValueKind == JsonValueKind.True)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Reads the keyset and its config through the Admin API and reports each missing feature. Reads only.</summary>
    private static async Task CheckKeysetAsync(Role role, Report report)
    {
        var adminKey = Env.AdminApiKey;
        var keysetId = Env.KeysetId(role);
        if (string.IsNullOrEmpty(adminKey))
        {
            report.Note($"Admin API check of {RoleName(role)} skipped, the admin key is not set");
            return;
        }

        if (string.IsNullOrEmpty(keysetId))
        {
            report.Note($"Admin API check of {RoleName(role)} skipped, the keyset id of the role is not set");
            return;
        }

        try
        {
            var detail = await GetAdminAsync($"{AdminKeysets}/{keysetId}", adminKey).ConfigureAwait(false);
            var keyset = detail.TryGetProperty("keyset", out var inner) ? inner : detail;
            var subscribeKey = keyset.TryGetProperty("subscribeKey", out var found) ? found.GetString() : null;
            if (subscribeKey == null || subscribeKey != Env.KeysOf(role).SubscribeKey)
            {
                report.Failed($"keyset of {RoleName(role)} (Admin API)", "the keyset id does not hold the subscribe key of the role");
                return;
            }

            var config = await GetAdminAsync($"{AdminKeysets}/{keysetId}/config", adminKey).ConfigureAwait(false);
            var root = config.TryGetProperty("config", out var inside) ? inside : config;
            var missing = 0;
            foreach (var feature in RequiredFeatures[role])
            {
                if (!feature.Check(root))
                {
                    missing++;
                    report.Failed($"{feature.Name} ({RoleName(role)} keyset)", $"the keyset config differs at {feature.Path}");
                }
            }

            if (missing == 0)
            {
                report.Ok($"keyset features of {RoleName(role)} ({RequiredFeatures[role].Length})");
            }
        }
        catch (Exception ex)
        {
            report.Failed($"keyset of {RoleName(role)} (Admin API)", ex.Message);
        }
    }

    private static async Task<JsonElement> GetAdminAsync(string url, string adminKey)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.TryAddWithoutValidation("Authorization", adminKey);
        request.Headers.TryAddWithoutValidation("PubNub-Version", AdminApiVersion);
        using var response = await Http.SendAsync(request).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"Admin API answered HTTP {(int)response.StatusCode}");
        }

        using var document = JsonDocument.Parse(body);
        return document.RootElement.Clone();
    }

    /// <summary>
    /// The probes of the open keyset. Each one is a separate call. Presence, Files and Mobile Push use the keyset as the
    /// tests use it, on the listed names of Resources.
    /// </summary>
    private static async Task ProbeOpenKeysetAsync(Report report)
    {
        var client = NewClient(Role.Open, Resources.DefaultUser, withSecret: false);
        try
        {
            await ProbeOpenCallsAsync(client, report).ConfigureAwait(false);
        }
        finally
        {
            client.Destroy();
        }
    }

    private static async Task ProbeOpenCallsAsync(Pubnub client, Report report)
    {
        long? published = null;

        await Probe(report, "publish", async () =>
        {
            var result = await client.Publish()
                .Channel(Resources.PreflightChannel)
                .Message("preflight")
                .ShouldStore(true)
                .ExecuteAsync()
                .ConfigureAwait(false);
            if (result.Status.Error)
            {
                return Describe(result.Status);
            }

            published = result.Result.Timetoken;
            return null;
        }).ConfigureAwait(false);

        await Probe(report, "Message Persistence", () => FetchBackAsync(client, published)).ConfigureAwait(false);

        await Probe(report, "Delete-From-History", async () =>
        {
            var result = await client.DeleteMessages()
                .Channel(Resources.PreflightChannel)
                .Start(1)
                .End(2)
                .ExecuteAsync()
                .ConfigureAwait(false);
            return result.Status.Error ? Describe(result.Status) : null;
        }).ConfigureAwait(false);

        await Probe(report, "Presence", async () =>
        {
            var result = await client.HereNow()
                .Channels(new[] { Resources.PreflightChannel })
                .ExecuteAsync()
                .ConfigureAwait(false);
            return result.Status.Error ? Describe(result.Status) : null;
        }).ConfigureAwait(false);

        await Probe(report, "Files", async () =>
        {
            var result = await client.ListFiles()
                .Channel(Resources.FileChannel)
                .ExecuteAsync()
                .ConfigureAwait(false);
            return result.Status.Error ? Describe(result.Status) : null;
        }).ConfigureAwait(false);

        await Probe(report, "Mobile Push", async () =>
        {
            var result = await client.AuditPushChannelProvisions()
                .PushType(PNPushType.FCM)
                .DeviceId(Resources.PreflightPushDevice)
                .ExecuteAsync()
                .ConfigureAwait(false);
            return result.Status.Error ? Describe(result.Status) : null;
        }).ConfigureAwait(false);

        await Probe(report, "App Context", async () =>
        {
            var result = await client.GetUuidMetadata()
                .Uuid(Resources.DefaultUser)
                .ExecuteAsync()
                .ConfigureAwait(false);
            // A 404 means the user does not exist, which is not a feature error.
            return !result.Status.Error || result.Status.StatusCode == 404 ? null : Describe(result.Status);
        }).ConfigureAwait(false);
    }

    private static async Task<string?> FetchBackAsync(Pubnub client, long? published)
    {
        if (published == null)
        {
            return "the publish probe did not succeed, so there is no message to fetch";
        }

        var timetoken = published.Value;
        await Wait.Eventually(
                async () => await client.FetchHistory()
                    .Channels(new[] { Resources.PreflightChannel })
                    .ExecuteAsync()
                    .ConfigureAwait(false),
                result => !result.Status.Error
                    && result.Result != null
                    && result.Result.Messages != null
                    && result.Result.Messages.TryGetValue(Resources.PreflightChannel, out var items)
                    && items.Any(item => item.Timetoken == timetoken),
                "Message Persistence fetch",
                timeout: TimeSpan.FromSeconds(15))
            .ConfigureAwait(false);
        return null;
    }

    private static async Task<string?> ProbeAccessManagerAsync()
    {
        var server = NewClient(Role.Pam, "docs-snippets-preflight", withSecret: true);
        PNResult<PNAccessManagerTokenResult> result;
        try
        {
            result = await server.GrantToken()
            .TTL(1)
            .AuthorizedUuid(Resources.DefaultUser)
                .Resources(new PNTokenResources
                {
                    Channels = new Dictionary<string, PNTokenAuthValues>
                    {
                        [Resources.PreflightChannel] = new PNTokenAuthValues { Read = true },
                    },
                })
                .ExecuteAsync()
                .ConfigureAwait(false);
        }
        finally
        {
            server.Destroy();
        }

        if (result.Status.Error)
        {
            return Describe(result.Status);
        }

        // The token is not printed. Only its presence is checked.
        return string.IsNullOrEmpty(result.Result?.Token) ? "the grant returned no token" : null;
    }

    private static async Task<string?> ProbeDataSyncAsync()
    {
        var client = NewClient(Role.DataSync, "docs-snippets-preflight", withSecret: true);
        try
        {
            var result = await client.DataSync
                .GetUsers(new GetUsersParameters { Limit = 1 })
                .ConfigureAwait(false);
            return result.Status.Error ? Describe(result.Status) : null;
        }
        finally
        {
            client.Destroy();
        }
    }

    /// <summary>Runs one probe. A thrown exception is a failed feature with its message as the reason.</summary>
    private static async Task Probe(Report report, string feature, Func<Task<string?>> probe)
    {
        string? reason;
        try
        {
            reason = await probe().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            reason = ex.Message;
        }

        if (reason == null)
        {
            report.Ok(feature);
        }
        else
        {
            report.Failed(feature, reason);
        }
    }

    private static Pubnub NewClient(Role role, string userId, bool withSecret)
    {
        var keys = Env.KeysOf(role);
        var config = new PNConfiguration(new UserId(userId))
        {
            PublishKey = keys.PublishKey,
            SubscribeKey = keys.SubscribeKey,
        };
        if (withSecret)
        {
            config.SecretKey = keys.SecretKey
                ?? throw new InvalidOperationException(
                    $"missing secret key: the {RoleName(role)} keyset has no secret key, set the secret key name of that role");
        }

        return new Pubnub(config);
    }

    private static string Describe(PNStatus status)
    {
        var information = status.ErrorData?.Information ?? string.Empty;
        return $"{status.Category} status {status.StatusCode} {information}".Trim();
    }

    private static string RoleName(Role role) => role.ToString().ToLowerInvariant();

    /// <summary>Prints the lines and collects the failed features.</summary>
    private sealed class Report
    {
        public List<string> FailedFeatures { get; } = new List<string>();

        public void Ok(string feature)
        {
            Say($"preflight: ok {feature}");
        }

        public void Failed(string feature, string reason)
        {
            FailedFeatures.Add(feature);
            var oneLine = Redact.Text(reason).Replace('\r', ' ').Replace('\n', ' ');
            Say($"preflight: FAILED {feature}: {oneLine}");
        }

        public void Note(string text)
        {
            Say($"preflight: {text}");
        }

        private static void Say(string line)
        {
            try
            {
                TestContext.Progress.WriteLine(Redact.Text(line));
            }
            catch (Exception)
            {
                // Reporting must never fail the preflight.
            }
        }
    }
}
