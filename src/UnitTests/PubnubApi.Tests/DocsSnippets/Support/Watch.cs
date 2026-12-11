using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;

namespace PubnubApi.DocsSnippets.Support;

/// <summary>
/// A subscription the test watches. It subscribes, records every event with its arrival time, and offers typed waits
/// that complete with the first matching event, one already recorded or one that arrives later. Events are not replayed,
/// so start the watch before the action that produces the events. Call Stop when the test is done.
/// </summary>
public sealed class Watch
{
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(15);

    private readonly object gate = new object();
    private readonly Pubnub client;
    private readonly string[] channels;
    private readonly string[] channelGroups;
    private readonly List<Observed> observed = new List<Observed>();
    private readonly List<Waiter> waiters = new List<Waiter>();
    private bool stopped;

    private Watch(Pubnub client, string[] channels, string[] channelGroups)
    {
        this.client = client;
        this.channels = channels;
        this.channelGroups = channelGroups;
    }

    /// <summary>
    /// Registers a listener, subscribes to the channels and channel groups, and waits for a connected, subscription changed
    /// or reconnected status that covers every requested name. A failed start stops the watch and rethrows.
    /// </summary>
    /// <param name="client">The client that subscribes. Its listener list receives the watch.</param>
    /// <param name="channels">Channels to subscribe to.</param>
    /// <param name="channelGroups">Channel groups to subscribe to.</param>
    /// <param name="withPresence">Subscribes with presence events.</param>
    /// <param name="connectTimeout">Longest wait for the connected status, default 15 s.</param>
    /// <exception cref="TimeoutException">No covering status arrived before the timeout.</exception>
    public static async Task<Watch> Start(
        Pubnub client,
        IEnumerable<string> channels,
        IEnumerable<string>? channelGroups = null,
        bool withPresence = false,
        TimeSpan? connectTimeout = null)
    {
        var channelNames = channels.ToArray();
        var groupNames = channelGroups?.ToArray() ?? Array.Empty<string>();
        if (channelNames.Length == 0 && groupNames.Length == 0)
        {
            throw new ArgumentException("a watch needs at least one channel or channel group", nameof(channels));
        }

        var watch = new Watch(client, channelNames, groupNames);
        client.AddListener(new WatchListener(watch));
        try
        {
            ISubscribeOperation<object> subscribe = client.Subscribe<object>().Channels(channelNames);
            if (groupNames.Length > 0)
            {
                subscribe = subscribe.ChannelGroups(groupNames);
            }

            if (withPresence)
            {
                subscribe = subscribe.WithPresence();
            }

            subscribe.Execute();

            // The event engine builds these statuses from the subscribed names, so the coverage check applies:
            // src/Api/PubnubApi/EventEngine/Subscribe/States/HandshakingState.cs:57 (connected) and
            // ReceivingState.cs:38 (subscription changed) pass this.Channels and this.ChannelGroups.
            await watch.NextAsync(
                    "status",
                    "connected status",
                    candidate => candidate is PNStatus status
                        && Statuses.IsConnectedLike(status)
                        && Statuses.Covers(status.AffectedChannels, channelNames)
                        && Statuses.Covers(status.AffectedChannelGroups, groupNames),
                    connectTimeout ?? DefaultTimeout)
                .ConfigureAwait(false);
            return watch;
        }
        catch (Exception)
        {
            watch.Stop();
            throw;
        }
    }

    /// <summary>
    /// Registers a listener only. It subscribes to nothing, so the events are the ones the sample's own subscription
    /// produces. Stop does not unsubscribe anything for a watch made this way.
    /// </summary>
    /// <param name="client">The client whose events are watched. Its listener list receives the watch.</param>
    public static Watch Listen(Pubnub client)
    {
        var watch = new Watch(client, Array.Empty<string>(), Array.Empty<string>());
        client.AddListener(new WatchListener(watch));
        return watch;
    }

    /// <summary>Completes with the first message, recorded or later, that matches.</summary>
    /// <param name="match">Returns true for the wanted message.</param>
    /// <param name="timeout">Longest wait, default 15 s.</param>
    /// <exception cref="TimeoutException">No matching message arrived before the timeout.</exception>
    public Task<PNMessageResult<object>> NextMessage(Func<PNMessageResult<object>, bool> match, TimeSpan? timeout = null)
    {
        return NextTyped("message", "message", match, timeout ?? DefaultTimeout);
    }

    /// <summary>
    /// Completes with the first message of the given payload type, recorded or later, that matches. The SDK delivers a
    /// message as PNMessageResult of the type its subscription was made with, so a wildcard subscription made with
    /// string delivers a PNMessageResult of string even when the watch subscribes to another channel.
    /// </summary>
    /// <typeparam name="T">The payload type the message is delivered with.</typeparam>
    /// <param name="match">Returns true for the wanted message.</param>
    /// <param name="timeout">Longest wait, default 15 s.</param>
    /// <exception cref="TimeoutException">No matching message arrived before the timeout.</exception>
    public Task<PNMessageResult<T>> NextMessageOf<T>(Func<PNMessageResult<T>, bool> match, TimeSpan? timeout = null)
    {
        return NextTyped("message", "message", match, timeout ?? DefaultTimeout);
    }

    /// <summary>Completes with the first presence event, recorded or later, that matches.</summary>
    /// <param name="match">Returns true for the wanted event.</param>
    /// <param name="timeout">Longest wait, default 30 s.</param>
    /// <exception cref="TimeoutException">No matching event arrived before the timeout.</exception>
    public Task<PNPresenceEventResult> NextPresence(Func<PNPresenceEventResult, bool> match, TimeSpan? timeout = null)
    {
        return NextTyped("presence", "presence event", match, timeout ?? Wait.PresenceEventTimeout);
    }

    /// <summary>Completes with the first signal, recorded or later, that matches.</summary>
    /// <param name="match">Returns true for the wanted signal.</param>
    /// <param name="timeout">Longest wait, default 15 s.</param>
    /// <exception cref="TimeoutException">No matching signal arrived before the timeout.</exception>
    public Task<PNSignalResult<object>> NextSignal(Func<PNSignalResult<object>, bool> match, TimeSpan? timeout = null)
    {
        return NextTyped("signal", "signal", match, timeout ?? DefaultTimeout);
    }

    /// <summary>Completes with the first App Context object event, recorded or later, that matches.</summary>
    /// <param name="match">Returns true for the wanted event.</param>
    /// <param name="timeout">Longest wait, default 15 s.</param>
    /// <exception cref="TimeoutException">No matching event arrived before the timeout.</exception>
    public Task<PNObjectEventResult> NextObjectEvent(Func<PNObjectEventResult, bool> match, TimeSpan? timeout = null)
    {
        return NextTyped("object event", "object event", match, timeout ?? DefaultTimeout);
    }

    /// <summary>Completes with the first message action event, recorded or later, that matches.</summary>
    /// <param name="match">Returns true for the wanted event.</param>
    /// <param name="timeout">Longest wait, default 15 s.</param>
    /// <exception cref="TimeoutException">No matching event arrived before the timeout.</exception>
    public Task<PNMessageActionEventResult> NextMessageAction(
        Func<PNMessageActionEventResult, bool> match,
        TimeSpan? timeout = null)
    {
        return NextTyped("message action", "message action event", match, timeout ?? DefaultTimeout);
    }

    /// <summary>Completes with the first file event, recorded or later, that matches.</summary>
    /// <param name="match">Returns true for the wanted event.</param>
    /// <param name="timeout">Longest wait, default 15 s.</param>
    /// <exception cref="TimeoutException">No matching event arrived before the timeout.</exception>
    public Task<PNFileEventResult> NextFile(Func<PNFileEventResult, bool> match, TimeSpan? timeout = null)
    {
        return NextTyped("file", "file event", match, timeout ?? DefaultTimeout);
    }

    /// <summary>Completes with the first status, recorded or later, that matches.</summary>
    /// <param name="match">Returns true for the wanted status.</param>
    /// <param name="timeout">Longest wait, default 15 s.</param>
    /// <exception cref="TimeoutException">No matching status arrived before the timeout.</exception>
    public Task<PNStatus> NextStatus(Func<PNStatus, bool> match, TimeSpan? timeout = null)
    {
        return NextTyped("status", "status", match, timeout ?? DefaultTimeout);
    }

    /// <summary>Completes with the first DataSync event, recorded or later, that matches.</summary>
    /// <param name="match">Returns true for the wanted event.</param>
    /// <param name="timeout">Longest wait, default 15 s.</param>
    /// <exception cref="TimeoutException">No matching event arrived before the timeout.</exception>
    public Task<PNDataSyncEventResult> NextDataSyncEvent(
        Func<PNDataSyncEventResult, bool> match,
        TimeSpan? timeout = null)
    {
        return NextTyped("datasync event", "DataSync event", match, timeout ?? DefaultTimeout);
    }

    /// <summary>
    /// Unsubscribes this watch's channels and channel groups and makes the watch inert: later events are ignored and no
    /// new wait can complete. The listener stays registered on the client, because the SDK iterates its listener list
    /// while it dispatches events, and removing a listener from that list races with the dispatch
    /// (src/Api/PubnubApi/EventEngine/Common/EventEmitter.cs:536). The client is destroyed in teardown.
    /// Calling it again does nothing.
    /// </summary>
    public void Stop()
    {
        lock (gate)
        {
            if (stopped)
            {
                return;
            }

            stopped = true;
        }

        if (channels.Length == 0 && channelGroups.Length == 0)
        {
            return;
        }

        try
        {
            client.Unsubscribe<object>().Channels(channels).ChannelGroups(channelGroups).Execute();
        }
        catch (Exception ex)
        {
            Note("unsubscribe failed", ex);
        }
    }

    internal void Record(string kind, string? channel, object? payload)
    {
        if (payload is null)
        {
            return;
        }

        var completed = new List<Waiter>();
        lock (gate)
        {
            if (stopped)
            {
                return;
            }

            observed.Add(new Observed(DateTimeOffset.UtcNow, kind, channel, payload));
            for (var i = waiters.Count - 1; i >= 0; i--)
            {
                var waiter = waiters[i];
                if (waiter.Kind == kind && Matches(waiter.Match, payload))
                {
                    completed.Add(waiter);
                    waiters.RemoveAt(i);
                }
            }
        }

        foreach (var waiter in completed)
        {
            waiter.Completion.TrySetResult(payload);
        }
    }

    private static bool Matches(Func<object, bool> match, object value)
    {
        try
        {
            return match(value);
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static void Note(string what, Exception ex)
    {
        try
        {
            TestContext.Progress.WriteLine($"watch: {what}: {Redact.Text(ex.Message)}");
        }
        catch (Exception)
        {
            // Reporting must never fail a test.
        }
    }

    private async Task<T> NextTyped<T>(string recordKind, string what, Func<T, bool> match, TimeSpan limit)
        where T : class
    {
        var found = await NextAsync(
                recordKind,
                what,
                candidate => candidate is T typed && match(typed),
                limit)
            .ConfigureAwait(false);
        return (T)found;
    }

    private async Task<object> NextAsync(string recordKind, string what, Func<object, bool> match, TimeSpan limit)
    {
        Waiter waiter;
        lock (gate)
        {
            foreach (var item in observed)
            {
                if (item.Kind == recordKind && item.Event != null && Matches(match, item.Event))
                {
                    return item.Event;
                }
            }

            waiter = new Waiter(recordKind, match);
            waiters.Add(waiter);
        }

        var finished = await Task.WhenAny(waiter.Completion.Task, Task.Delay(limit)).ConfigureAwait(false);
        if (finished != waiter.Completion.Task)
        {
            lock (gate)
            {
                if (waiters.Remove(waiter))
                {
                    throw new TimeoutException(TimeoutMessage(what, limit));
                }
            }
        }

        return await waiter.Completion.Task.ConfigureAwait(false);
    }

    // Caller holds gate.
    private string TimeoutMessage(string what, TimeSpan limit)
    {
        var statuses = observed
            .Where(item => item.Event is PNStatus)
            .Select(item => Statuses.Describe((PNStatus)item.Event!))
            .ToList();
        var counts = observed
            .Where(item => !(item.Event is PNStatus))
            .GroupBy(item => (Kind: item.Kind, Channel: item.Channel ?? "no channel"))
            .OrderBy(group => group.Key.Kind, StringComparer.Ordinal)
            .ThenBy(group => group.Key.Channel, StringComparer.Ordinal)
            .Select(group => $"{group.Key.Kind} on {group.Key.Channel} x{group.Count()}")
            .ToList();
        var seconds = limit.TotalSeconds.ToString("0.#", CultureInfo.InvariantCulture);
        var text = $"watch: timed out after {seconds} s waiting for a {what}. "
            + $"Statuses seen: {(statuses.Count == 0 ? "none" : string.Join("; ", statuses))}. "
            + $"Events seen by kind and channel: {(counts.Count == 0 ? "none" : string.Join("; ", counts))}. "
            + $"Subscribed to channels [{Statuses.NameList(channels)}] and channel groups [{Statuses.NameList(channelGroups)}].";
        return Redact.Text(text);
    }

    private sealed record Observed(DateTimeOffset At, string Kind, string? Channel, object? Event);

    private sealed class Waiter
    {
        public Waiter(string kind, Func<object, bool> match)
        {
            Kind = kind;
            Match = match;
            Completion = new TaskCompletionSource<object>(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        public string Kind { get; }

        public Func<object, bool> Match { get; }

        public TaskCompletionSource<object> Completion { get; }
    }

    private sealed class WatchListener : SubscribeCallback
    {
        private readonly Watch owner;

        public WatchListener(Watch owner)
        {
            this.owner = owner;
        }

        public override void Status(Pubnub pubnub, PNStatus status)
        {
            owner.Record("status", null, status);
        }

        public override void Message<T>(Pubnub pubnub, PNMessageResult<T> message)
        {
            owner.Record("message", message?.Channel, message);
        }

        public override void Presence(Pubnub pubnub, PNPresenceEventResult presence)
        {
            owner.Record("presence", presence?.Channel, presence);
        }

        public override void Signal<T>(Pubnub pubnub, PNSignalResult<T> signal)
        {
            owner.Record("signal", signal?.Channel, signal);
        }

        public override void ObjectEvent(Pubnub pubnub, PNObjectEventResult objectEvent)
        {
            owner.Record("object event", objectEvent?.Channel, objectEvent);
        }

        public override void DataSyncEvent(Pubnub pubnub, PNDataSyncEventResult dataSyncEvent)
        {
            owner.Record("datasync event", dataSyncEvent?.Channel, dataSyncEvent);
        }

        public override void MessageAction(Pubnub pubnub, PNMessageActionEventResult messageAction)
        {
            owner.Record("message action", messageAction?.Channel, messageAction);
        }

        public override void File(Pubnub pubnub, PNFileEventResult fileEvent)
        {
            owner.Record("file", fileEvent?.Channel, fileEvent);
        }
    }
}
