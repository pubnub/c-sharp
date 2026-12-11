using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NUnit.Framework;
using PubnubApi.DocsSnippets.Support;

namespace PubnubApi.DocsSnippets.Maintenance;

/// <summary>
/// Removes the test objects named in <see cref="Resources"/> on the keysets of the roles that have keys. It cleans exactly
/// the listed names: it never lists objects to find more and never sweeps by pattern. Every call is made whether or not
/// it finds something to remove, so a second pass makes the same calls. A missing object is not a failure (404).
/// Each role prints one summary line with its call, removal and failure counts. Never prints a key.
/// </summary>
public static class Janitor
{
    private const string JanitorUser = "docs-snippets-janitor";
    private const int PresenceBatchSize = 20;
    private const int MemberLimit = 100;
    private const int ClosedRounds = 3;
    private const int ClosedTimeoutSeconds = 120;
    private static readonly Regex ApnsToken = new Regex("^([0-9a-fA-F]{40}|[0-9a-fA-F]{64})$", RegexOptions.CultureInvariant);

    /// <summary>
    /// Cleans the listed names on every role with keys, then prints one summary line per role. Roles without keys are
    /// skipped with a line. It throws after all roles ran when any call failed. The summary lines name the failures.
    /// </summary>
    /// <param name="roles">The roles to clean.</param>
    /// <exception cref="InvalidOperationException">At least one call failed.</exception>
    public static async Task RunAsync(IReadOnlyCollection<Role> roles)
    {
        var failed = new List<string>();
        foreach (var role in roles)
        {
            if (!Env.HasRole(role))
            {
                Say($"janitor: {RoleName(role)} skipped, no keys");
                continue;
            }

            var report = new Report(role);
            try
            {
                await CleanRoleAsync(role, report).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                report.Failed("the role run", ex.Message);
            }

            Say(report.Summary());
            if (report.Failures > 0)
            {
                failed.Add($"{RoleName(role)} {report.Failures} failed call(s)");
            }
        }

        if (failed.Count > 0)
        {
            throw new InvalidOperationException("janitor: " + string.Join("; ", failed) + ". The lines above name them.");
        }
    }

    /// <summary>
    /// Waits until a client without a secret key and without a token is refused on publish and on history read, three
    /// rounds in a row, on every secured role with keys (pam and datasync). Times out after 120 s.
    /// </summary>
    /// <param name="roles">The roles to check. The open role has no Access Manager and is skipped.</param>
    /// <exception cref="InvalidOperationException">The keyset still lets a client without a token through.</exception>
    public static async Task WaitGrantClosedAsync(IReadOnlyCollection<Role> roles)
    {
        foreach (var role in roles)
        {
            if (role == Role.Open || !Env.HasRole(role))
            {
                continue;
            }

            await WaitClosedAsync(role).ConfigureAwait(false);
        }
    }

    private static async Task CleanRoleAsync(Role role, Report report)
    {
        var secured = role != Role.Open;
        var client = NewClient(role, JanitorUser, withSecret: secured);
        try
        {
            if (secured)
            {
                await report.CallAsync(
                        "revoke the application level grant",
                        () => client.Grant().Read(false).Write(false).Manage(false).Delete(false).TTL(1).ExecuteAsync())
                    .ConfigureAwait(false);
            }

            if (role == Role.DataSync)
            {
                await CleanDataSyncAsync(client, report).ConfigureAwait(false);
                return;
            }

            await CleanMessagingAsync(client, report).ConfigureAwait(false);
            await CleanPresenceAsync(role, client, report).ConfigureAwait(false);
            if (role == Role.Open)
            {
                await CleanPushAsync(client, report).ConfigureAwait(false);
            }
        }
        finally
        {
            client.Destroy();
        }
    }

    private static async Task CleanMessagingAsync(Pubnub client, Report report)
    {
        var channels = PlainNames(Resources.Channels);
        var users = PlainNames(Resources.Users);

        foreach (var channel in channels)
        {
            await report.CallAsync(
                    $"delete history of {channel}",
                    () => client.DeleteMessages().Channel(channel).ExecuteAsync())
                .ConfigureAwait(false);
        }

        foreach (var channel in PlainNames(Resources.FileChannels))
        {
            var listed = await report.CallAsync(
                    $"list files of {channel}",
                    () => client.ListFiles().Channel(channel).ExecuteAsync())
                .ConfigureAwait(false);
            foreach (var file in listed?.Result?.FilesList ?? new List<PNFileResult>())
            {
                var deleted = await report.CallAsync(
                        $"delete file {file.Name} on {channel}",
                        () => client.DeleteFile().Channel(channel).FileId(file.Id).FileName(file.Name).ExecuteAsync())
                    .ConfigureAwait(false);
                if (deleted != null)
                {
                    report.Removed(1);
                }
            }
        }

        foreach (var group in PlainNames(Resources.ChannelGroups))
        {
            await report.CallAsync(
                    $"delete channel group {group}",
                    () => client.DeleteChannelGroup().ChannelGroup(group).ExecuteAsync())
                .ConfigureAwait(false);
        }

        foreach (var channel in channels)
        {
            var members = await report.CallAsync(
                    $"list members of {channel}",
                    () => client.GetChannelMembers().Channel(channel).Limit(MemberLimit).ExecuteAsync())
                .ConfigureAwait(false);
            var listedMembers = (members?.Result?.ChannelMembers ?? new List<PNChannelMembersItemResult>())
                .Select(member => member.UuidMetadata?.Uuid ?? string.Empty)
                .Where(uuid => users.Contains(uuid))
                .Distinct()
                .ToList();
            if (listedMembers.Count > 0)
            {
                var removed = await report.CallAsync(
                        $"remove the listed members of {channel}",
                        () => client.RemoveChannelMembers().Channel(channel).Uuids(listedMembers).ExecuteAsync())
                    .ConfigureAwait(false);
                if (removed != null)
                {
                    report.Removed(listedMembers.Count);
                }
            }

            await report.CallAsync(
                    $"remove the metadata of {channel}",
                    () => client.RemoveChannelMetadata().Channel(channel).ExecuteAsync())
                .ConfigureAwait(false);
        }

        foreach (var user in users)
        {
            var memberships = await report.CallAsync(
                    "list the memberships of a listed user",
                    () => client.GetMemberships().Uuid(user).Limit(MemberLimit).ExecuteAsync())
                .ConfigureAwait(false);
            var listedChannels = (memberships?.Result?.Memberships ?? new List<PNMembershipsItemResult>())
                .Select(membership => membership.ChannelMetadata?.Channel ?? string.Empty)
                .Where(name => channels.Contains(name))
                .Distinct()
                .ToList();
            if (listedChannels.Count > 0)
            {
                var removed = await report.CallAsync(
                        "remove the listed memberships of a listed user",
                        () => client.RemoveMemberships().Uuid(user).Channels(listedChannels).ExecuteAsync())
                    .ConfigureAwait(false);
                if (removed != null)
                {
                    report.Removed(listedChannels.Count);
                }
            }

            await report.CallAsync(
                    "remove the metadata of a listed user",
                    () => client.RemoveUuidMetadata().Uuid(user).ExecuteAsync())
                .ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Makes every listed user that is still present on a listed channel leave it. A client stopped without a leave stays
    /// present until its presence timeout, so a later HereNow would count it. Only listed user ids are touched.
    /// </summary>
    private static async Task CleanPresenceAsync(Role role, Pubnub client, Report report)
    {
        var channels = PlainNames(Resources.Channels);
        var users = new HashSet<string>(PlainNames(Resources.Users), StringComparer.Ordinal);
        var presentOn = new SortedDictionary<string, SortedSet<string>>(StringComparer.Ordinal);

        foreach (var batch in channels.Chunk(PresenceBatchSize))
        {
            var names = batch;
            var here = await report.CallAsync(
                    "list the occupants of listed channels",
                    () => client.HereNow().Channels(names).IncludeUUIDs(true).ExecuteAsync())
                .ConfigureAwait(false);
            foreach (var channel in here?.Result?.Channels?.Values ?? Enumerable.Empty<PNHereNowChannelData>())
            {
                foreach (var occupant in channel.Occupants.Where(item => users.Contains(item.Uuid)))
                {
                    if (!presentOn.TryGetValue(occupant.Uuid, out var userChannels))
                    {
                        userChannels = new SortedSet<string>(StringComparer.Ordinal);
                        presentOn[occupant.Uuid] = userChannels;
                    }

                    userChannels.Add(channel.ChannelName);
                }
            }
        }

        foreach (var entry in presentOn)
        {
            await LeaveAsync(role, entry.Key, entry.Value.ToArray(), report).ConfigureAwait(false);
        }
    }

    private static async Task LeaveAsync(Role role, string user, string[] channels, Report report)
    {
        await report.RunAsync(
                "make a listed user leave presence",
                async () =>
                {
                    var leaver = NewClient(role, user, withSecret: false);
                    try
                    {
                        var connected = Statuses.Connected(leaver, channels);
                        leaver.Subscribe<object>().Channels(channels).WithPresence().Execute();
                        await connected.ConfigureAwait(false);
                    }
                    finally
                    {
                        leaver.UnsubscribeAll<object>();
                        leaver.Destroy();
                    }
                })
            .ConfigureAwait(false);
    }

    private static async Task CleanPushAsync(Pubnub client, Report report)
    {
        var index = 0;
        foreach (var device in PlainNames(Resources.PushDevices))
        {
            index++;
            var token = device;
            var label = $"push device {index}";
            await report.CallAsync(
                    $"remove all channels of the FCM {label}",
                    () => client.RemoveAllPushNotificationsFromDeviceWithPushToken()
                        .PushType(PNPushType.FCM)
                        .DeviceId(token)
                        .ExecuteAsync())
                .ConfigureAwait(false);

            if (!ApnsToken.IsMatch(device))
            {
                continue;
            }

            foreach (var environment in new[] { PushEnvironment.Development, PushEnvironment.Production })
            {
                var target = environment;
                await report.CallAsync(
                        $"remove all channels of the APNs2 {label} in {target}",
                        () => client.RemoveAllPushNotificationsFromDeviceWithPushToken()
                            .PushType(PNPushType.APNS2)
                            .DeviceId(token)
                            .Topic(Resources.PushTopic)
                            .Environment(target)
                            .ExecuteAsync())
                    .ConfigureAwait(false);
            }
        }
    }

    private static async Task CleanDataSyncAsync(Pubnub client, Report report)
    {
        var ids = Resources.DataSync;
        var dataSync = client.DataSync;

        foreach (var id in ids.Relationships)
        {
            await report.CallAsync(
                    "remove a listed relationship",
                    () => dataSync.DeleteRelationship(new DeleteRelationshipParameters { Id = id }))
                .ConfigureAwait(false);
        }

        foreach (var id in ids.Memberships)
        {
            await report.CallAsync(
                    "remove a listed membership",
                    () => dataSync.DeleteMembership(new DeleteMembershipParameters { Id = id }))
                .ConfigureAwait(false);
        }

        foreach (var id in ids.Entities)
        {
            await report.CallAsync(
                    "remove a listed entity",
                    () => dataSync.DeleteEntity(new DeleteEntityParameters { Id = id }))
                .ConfigureAwait(false);
        }

        foreach (var id in ids.Users)
        {
            await report.CallAsync(
                    "remove a listed DataSync user",
                    () => dataSync.DeleteUser(new DeleteUserParameters { Id = id }))
                .ConfigureAwait(false);
        }

        foreach (var id in ids.Channels)
        {
            await report.CallAsync(
                    "remove a listed DataSync channel",
                    () => dataSync.DeleteChannel(new DeleteChannelParameters { Id = id }))
                .ConfigureAwait(false);
        }
    }

    private static async Task WaitClosedAsync(Role role)
    {
        var clock = Stopwatch.StartNew();
        var rounds = 0;
        var attempt = 0;
        while (true)
        {
            attempt++;
            var (open, unclear) = await ProbeRoundAsync(role).ConfigureAwait(false);
            if (open.Count == 0 && unclear.Count == 0)
            {
                rounds++;
                if (rounds >= ClosedRounds)
                {
                    var seconds = clock.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture);
                    Say($"janitor: {RoleName(role)} application grant closed, refused in {rounds} rounds after {seconds} s");
                    return;
                }

                await Task.Delay(TimeSpan.FromSeconds(1)).ConfigureAwait(false);
                continue;
            }

            rounds = 0;
            if (clock.Elapsed.TotalSeconds + 3 > ClosedTimeoutSeconds)
            {
                var seen = string.Join(", ", open.Concat(unclear));
                throw new InvalidOperationException(Redact.Text(
                    $"janitor: the {RoleName(role)} keyset still lets a client without a token through after " +
                    $"{ClosedTimeoutSeconds} s ({seen})"));
            }

            await Task.Delay(TimeSpan.FromSeconds(3)).ConfigureAwait(false);
        }
    }

    /// <summary>One probe round: the calls a client without a token still gets through, and the calls that failed with other than 403.</summary>
    private static async Task<(List<string> Open, List<string> Unclear)> ProbeRoundAsync(Role role)
    {
        var open = new List<string>();
        var unclear = new List<string>();
        var client = NewClient(role, JanitorUser + "-probe", withSecret: false);
        try
        {
            var publish = await Retry.Transient(
                    () => client.Publish()
                        .Channel(Resources.JanitorProbeChannel)
                        .Message("janitor probe")
                        .ShouldStore(false)
                        .ExecuteAsync(),
                    "janitor probe publish")
                .ConfigureAwait(false);
            Classify("publish", publish.Status, open, unclear);

            var read = await Retry.Transient(
                    () => client.FetchHistory().Channels(new[] { Resources.JanitorProbeChannel }).ExecuteAsync(),
                    "janitor probe read")
                .ConfigureAwait(false);
            Classify("read", read.Status, open, unclear);
        }
        finally
        {
            client.Destroy();
        }

        return (open, unclear);
    }

    private static void Classify(string label, PNStatus status, List<string> open, List<string> unclear)
    {
        if (!status.Error)
        {
            open.Add(label);
        }
        else if (status.StatusCode != 403)
        {
            unclear.Add($"{label} {status.StatusCode}");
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

    private static IReadOnlyList<string> PlainNames(IEnumerable<string> names)
    {
        return names.Where(name => !name.Contains('*')).ToList();
    }

    private static string RoleName(Role role) => role.ToString().ToLowerInvariant();

    private static void Say(string line)
    {
        try
        {
            TestContext.Progress.WriteLine(Redact.Text(line));
        }
        catch (Exception)
        {
            // Reporting must never fail the janitor.
        }
    }

    /// <summary>Counts the calls, removals and failures of one role.</summary>
    private sealed class Report
    {
        private readonly Role role;

        public Report(Role role)
        {
            this.role = role;
        }

        public int Calls { get; private set; }

        public int Removals { get; private set; }

        public int Failures { get; private set; }

        /// <summary>
        /// Runs a call with transient retries. Returns the result when the call succeeded, otherwise null. A 404 is
        /// returned as null without a failure, because the object is already gone.
        /// </summary>
        public async Task<PNResult<T>?> CallAsync<T>(string label, Func<Task<PNResult<T>>> call)
        {
            Calls++;
            PNResult<T> result;
            try
            {
                result = await Retry.Transient(call, label).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Failed(label, ex.Message);
                return null;
            }

            if (!result.Status.Error)
            {
                return result;
            }

            if (!IsGone(result.Status))
            {
                var information = result.Status.ErrorData?.Information ?? string.Empty;
                Failed(label, $"{result.Status.Category} status {result.Status.StatusCode} {information}");
            }

            return null;
        }

        /// <summary>
        /// True when the object is already gone: a 404, or the DataSync "Entity not found" answer, which arrives as
        /// HTTP 500 with the error code DS-0100.
        /// </summary>
        private static bool IsGone(PNStatus status)
        {
            if (status.StatusCode == 404)
            {
                return true;
            }

            var information = status.ErrorData?.Information ?? string.Empty;
            return information.Contains("DS-0100", StringComparison.Ordinal)
                && information.Contains("not found", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Runs a step that is not one PNResult call. A thrown exception is a failure.</summary>
        public async Task RunAsync(string label, Func<Task> step)
        {
            Calls++;
            try
            {
                await step().ConfigureAwait(false);
                Removals++;
            }
            catch (Exception ex)
            {
                Failed(label, ex.Message);
            }
        }

        public void Removed(int count)
        {
            Removals += count;
        }

        public void Failed(string label, string message)
        {
            Failures++;
            var oneLine = Redact.Text(message).Replace('\r', ' ').Replace('\n', ' ');
            Say($"janitor: FAILED {label}: {oneLine}");
        }

        public string Summary()
        {
            return $"janitor: {RoleName(role)} calls {Calls}, removed {Removals}, failures {Failures}";
        }
    }
}
