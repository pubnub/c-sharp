using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using NUnit.Framework;

namespace PubnubApi.DocsSnippets.Support;

/// <summary>
/// Builds the clients the docs snippet tests use and keeps track of them, so teardown can leave and destroy them.
/// </summary>
public static class DocsClients
{
    private static readonly object gate = new object();
    private static readonly List<Pubnub> tracked = new List<Pubnub>();
    private static readonly ConditionalWeakTable<Pubnub, RecordingHttpClientService> recorders =
        new ConditionalWeakTable<Pubnub, RecordingHttpClientService>();
    private static readonly List<PresenceRegistration> presence = new List<PresenceRegistration>();

    /// <summary>A tracked client with the role's publish and subscribe keys, no secret key, and a recorder.</summary>
    public static Pubnub Recording(Role role, string userId = "docs-snippets-user", Action<PNConfiguration>? configure = null)
    {
        return Build(role, userId, withSecret: false, configure);
    }

    /// <summary>
    /// A tracked client with the given publish and subscribe keys, no secret key, and a recorder. For a keyset that a sample
    /// uses itself, such as the public demo keyset. Never pass a secret key here.
    /// </summary>
    /// <param name="publishKey">The publish key of the client.</param>
    /// <param name="subscribeKey">The subscribe key of the client.</param>
    /// <param name="userId">The user id of the client.</param>
    public static Pubnub RecordingWithKeys(string publishKey, string subscribeKey, string userId)
    {
        var config = new PNConfiguration(new UserId(userId))
        {
            PublishKey = publishKey,
            SubscribeKey = subscribeKey,
            Secure = true,
        };
        var recorder = new RecordingHttpClientService(config);
        var pubnub = new Pubnub(config, recorder);
        recorders.Add(pubnub, recorder);
        return Track(pubnub);
    }

    /// <summary>A tracked client with the role's secret key, for server-side calls. Throws when the role has no secret.</summary>
    public static Pubnub Server(Role role, string userId = "docs-snippets-server")
    {
        return Build(role, userId, withSecret: true, configure: null);
    }

    /// <summary>A new tracked client on every call, for observing a channel from another client.</summary>
    public static Pubnub Observer(Role role, string userId = "docs-snippets-observer")
    {
        return Build(role, userId, withSecret: false, configure: null);
    }

    /// <summary>Tracks a client that a sample built itself, and returns it.</summary>
    public static T Track<T>(T client) where T : Pubnub
    {
        lock (gate)
        {
            tracked.Add(client);
        }

        return client;
    }

    /// <summary>The recorder of a client built here. Throws for a client without one.</summary>
    public static RecordingHttpClientService RecorderOf(Pubnub client)
    {
        if (recorders.TryGetValue(client, out var recorder))
        {
            return recorder;
        }

        throw new InvalidOperationException("the client was not built by DocsClients, it has no recorder");
    }

    /// <summary>
    /// Records that the test's users join presence on the channels. The teardown waits until a HereNow of those channels
    /// lists none of the user ids. The record is cleared by the destroy step after the teardown.
    /// </summary>
    /// <param name="role">The keyset the users are on. The wait uses a new observer of the same role.</param>
    /// <param name="channels">Channels the users are present on.</param>
    /// <param name="userIds">User ids that must leave presence.</param>
    public static void UsePresence(Role role, IEnumerable<string> channels, IEnumerable<string> userIds)
    {
        var registration = new PresenceRegistration(role, channels.ToArray(), userIds.ToArray());
        lock (gate)
        {
            presence.Add(registration);
        }
    }

    /// <summary>
    /// Unsubscribes every tracked client, newest first. Then, for each presence registration, waits until a HereNow of its
    /// channels, by a new observer of the same role, lists none of its user ids. Failures print one line and never throw.
    /// </summary>
    internal static async Task LeaveAllAsync()
    {
        foreach (var client in NewestFirst())
        {
            try
            {
                client.UnsubscribeAll<object>();
            }
            catch (Exception ex)
            {
                Report("leave failed for a tracked client", ex);
            }
        }

        List<PresenceRegistration> registrations;
        lock (gate)
        {
            registrations = presence.AsEnumerable().Reverse().ToList();
        }

        foreach (var registration in registrations)
        {
            await WaitForLeaveAsync(registration).ConfigureAwait(false);
        }
    }

    private static async Task WaitForLeaveAsync(PresenceRegistration registration)
    {
        try
        {
            var observer = Observer(registration.Role);
            await Wait.Eventually(
                    () => ListedUserIdsAsync(observer, registration),
                    listed => listed.Count == 0,
                    "presence leave",
                    timeout: Wait.PresenceEventTimeout,
                    describe: () => $"{registration.UserIds.Length} registered user ids were still listed")
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Report("presence leave did not complete", ex);
        }
    }

    private static async Task<IReadOnlyList<string>> ListedUserIdsAsync(
        Pubnub observer,
        PresenceRegistration registration)
    {
        var result = await observer.HereNow()
            .Channels(registration.Channels)
            .IncludeUUIDs(true)
            .ExecuteAsync()
            .ConfigureAwait(false);
        if (result.Status.Error)
        {
            throw new InvalidOperationException(
                $"HereNow failed: category {result.Status.Category}, status {result.Status.StatusCode}");
        }

        var occupants = result.Result?.Channels.Values
                .SelectMany(channel => channel.Occupants)
                .Select(occupant => occupant.Uuid)
            ?? Enumerable.Empty<string>();
        var registered = new HashSet<string>(registration.UserIds, StringComparer.Ordinal);
        return occupants.Where(registered.Contains).Distinct().ToList();
    }

    /// <summary>Destroys every tracked client, newest first, with Console.Out muted, then clears the list.</summary>
    internal static void DestroyAll()
    {
        var clients = NewestFirst();
        var previous = Console.Out;
        Console.SetOut(TextWriter.Null);
        try
        {
            foreach (var client in clients)
            {
                try
                {
                    client.Destroy();
                }
                catch (Exception ex)
                {
                    Report("destroy failed for a tracked client", ex);
                }
            }
        }
        finally
        {
            Console.SetOut(previous);
            lock (gate)
            {
                tracked.Clear();
                presence.Clear();
            }
        }
    }

    private static Pubnub Build(Role role, string userId, bool withSecret, Action<PNConfiguration>? configure)
    {
        var keys = Env.KeysOf(role);
        var config = new PNConfiguration(new UserId(userId))
        {
            PublishKey = keys.PublishKey,
            SubscribeKey = keys.SubscribeKey,
        };

        if (withSecret)
        {
            if (string.IsNullOrEmpty(keys.SecretKey))
            {
                throw new InvalidOperationException(
                    $"missing secret key: the {RoleName(role)} keyset has no secret key, set the secret key name of that role");
            }

            config.SecretKey = keys.SecretKey;
        }

        configure?.Invoke(config);

        var recorder = new RecordingHttpClientService(config);
        var pubnub = new Pubnub(config, recorder);
        recorders.Add(pubnub, recorder);
        return Track(pubnub);
    }

    private static List<Pubnub> NewestFirst()
    {
        lock (gate)
        {
            return tracked.AsEnumerable().Reverse().ToList();
        }
    }

    private static string RoleName(Role role) => role.ToString().ToLowerInvariant();

    private sealed record PresenceRegistration(Role Role, string[] Channels, string[] UserIds);

    private static void Report(string what, Exception ex)
    {
        try
        {
            var message = Redact.Text(ex.Message).Replace('\r', ' ').Replace('\n', ' ');
            TestContext.Progress.WriteLine($"docs snippets: {what}: {message}");
        }
        catch (Exception)
        {
            // Reporting must never fail a test or a teardown.
        }
    }
}
