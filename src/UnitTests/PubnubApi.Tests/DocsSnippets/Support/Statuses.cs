using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

namespace PubnubApi.DocsSnippets.Support;

/// <summary>
/// Status waits. Expect registers its listener when it is called, before any subscribe the sample makes itself, because
/// events are not replayed. Every timeout message lists the statuses seen since that registration.
/// </summary>
public static class Statuses
{
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(15);

    /// <summary>
    /// Registers a status listener now and completes on the first status that matches. Call it before the action that
    /// produces the status, for example a sample that subscribes by itself.
    /// </summary>
    /// <param name="client">The client whose statuses are watched.</param>
    /// <param name="match">Returns true for the expected status.</param>
    /// <param name="timeout">Longest wait for a matching status.</param>
    /// <exception cref="TimeoutException">No matching status arrived before the timeout.</exception>
    public static async Task<PNStatus> Expect(Pubnub client, Func<PNStatus, bool> match, TimeSpan timeout)
    {
        var expectation = new Expectation(match);
        client.AddListener(expectation);
        return await expectation.AwaitAsync(timeout).ConfigureAwait(false);
    }

    /// <summary>
    /// Expects a connected, subscription changed or reconnected status that covers every given channel and channel group.
    /// The listener is registered when this method is called, so call it before subscribing.
    /// </summary>
    /// <param name="client">The client that subscribes.</param>
    /// <param name="channels">Channels the status must cover.</param>
    /// <param name="channelGroups">Channel groups the status must cover.</param>
    /// <param name="timeout">Longest wait, default 15 s.</param>
    /// <exception cref="TimeoutException">No covering status arrived before the timeout.</exception>
    public static Task<PNStatus> Connected(
        Pubnub client,
        IEnumerable<string> channels,
        IEnumerable<string>? channelGroups = null,
        TimeSpan? timeout = null)
    {
        var names = channels.ToArray();
        var groups = channelGroups?.ToArray() ?? Array.Empty<string>();
        return Expect(
            client,
            status => IsConnectedLike(status)
                && Covers(status.AffectedChannels, names)
                && Covers(status.AffectedChannelGroups, groups),
            timeout ?? DefaultTimeout);
    }

    /// <summary>True when every wanted name is in the affected names. A null list covers nothing.</summary>
    internal static bool Covers(IEnumerable<string>? affected, IEnumerable<string> wanted)
    {
        var have = new HashSet<string>(affected ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
        return wanted.All(have.Contains);
    }

    /// <summary>True for the connected, subscription changed and reconnected categories.</summary>
    internal static bool IsConnectedLike(PNStatus status)
    {
        return status.Category == PNStatusCategory.PNConnectedCategory
            || status.Category == PNStatusCategory.PNSubscriptionChangedCategory
            || status.Category == PNStatusCategory.PNReconnectedCategory;
    }

    /// <summary>One line: category, operation, status code, affected channels and channel groups. No error text.</summary>
    internal static string Describe(PNStatus status)
    {
        return $"{status.Category} {status.Operation} {(status.Error ? "error" : "ok")} status {status.StatusCode}"
            + $" channels [{NameList(status.AffectedChannels)}] channel groups [{NameList(status.AffectedChannelGroups)}]";
    }

    /// <summary>Comma separated names, empty for a null list.</summary>
    internal static string NameList(IEnumerable<string>? names)
    {
        return string.Join(", ", names ?? Enumerable.Empty<string>());
    }

    private sealed class Expectation : SubscribeCallback
    {
        private readonly object gate = new object();
        private readonly Func<PNStatus, bool> match;
        private readonly List<PNStatus> seen = new List<PNStatus>();
        private bool inert;
        private readonly TaskCompletionSource<PNStatus> completion =
            new TaskCompletionSource<PNStatus>(TaskCreationOptions.RunContinuationsAsynchronously);

        public Expectation(Func<PNStatus, bool> match)
        {
            this.match = match;
        }

        public override void Status(Pubnub pubnub, PNStatus status)
        {
            lock (gate)
            {
                if (inert)
                {
                    return;
                }

                seen.Add(status);
                if (Matches(status))
                {
                    completion.TrySetResult(status);
                }
            }
        }

        public override void Message<T>(Pubnub pubnub, PNMessageResult<T> message)
        {
        }

        public override void Presence(Pubnub pubnub, PNPresenceEventResult presence)
        {
        }

        public override void Signal<T>(Pubnub pubnub, PNSignalResult<T> signal)
        {
        }

        public override void ObjectEvent(Pubnub pubnub, PNObjectEventResult objectEvent)
        {
        }

        public override void MessageAction(Pubnub pubnub, PNMessageActionEventResult messageAction)
        {
        }

        public override void File(Pubnub pubnub, PNFileEventResult fileEvent)
        {
        }

        /// <summary>
        /// Waits for the status or the timeout, then makes the listener inert: it ignores later statuses and stays registered,
        /// because the SDK iterates its listener list while it dispatches (EventEmitter.cs:536). The client is destroyed in teardown.
        /// </summary>
        public async Task<PNStatus> AwaitAsync(TimeSpan timeout)
        {
            await Task.WhenAny(completion.Task, Task.Delay(timeout)).ConfigureAwait(false);
            string seenText;
            lock (gate)
            {
                inert = true;
                seenText = seen.Count == 0 ? "none" : string.Join("; ", seen.Select(Describe));
            }

            if (completion.Task.IsCompleted)
            {
                return await completion.Task.ConfigureAwait(false);
            }

            var seconds = timeout.TotalSeconds.ToString("0.#", CultureInfo.InvariantCulture);
            throw new TimeoutException(Redact.Text(
                $"expect status timed out after {seconds} s. Statuses seen since the registration: {seenText}."));
        }

        private bool Matches(PNStatus status)
        {
            try
            {
                return match(status);
            }
            catch (Exception)
            {
                return false;
            }
        }
    }
}
