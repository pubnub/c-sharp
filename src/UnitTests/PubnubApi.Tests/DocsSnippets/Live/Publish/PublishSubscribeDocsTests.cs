// snippet.using
using PubnubApi;
using PubnubApi.EndPoint;

// snippet.end
using System.Text.RegularExpressions;
using NUnit.Framework;
using PubnubApi.DocsSnippets.Support;

namespace PubnubApi.DocsSnippets.Live.Publish;

/// <summary>
/// Live tests of the publish and subscribe docs samples (src/PubnubApi.Snippets/Publish/PublishSubscribeSample.cs).
/// The text between a start marker and its end marker is the published sample. The arrangement is above it and the
/// assertions below it. The static pubnub field is the recording client of the open keyset, assigned in SetUp, so the
/// samples that use the shared client send their requests with the live keys.
/// </summary>
public class PublishSubscribeDocsTests : DocsSnippetTest
{
    private static readonly TimeSpan RecordTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan ReceiveTimeout = TimeSpan.FromSeconds(30);

    private static Pubnub pubnub = null!;

    [SetUp]
    public void SetUp()
    {
        pubnub = DocsClients.Recording(Role.Open);
    }

    [Test]
    public async Task PubnubInit()
    {
        // snippet.pubnub_init
        // Configuration
        PNConfiguration pnConfiguration = new PNConfiguration(new UserId("myUniqueUserId"))
        {
            SubscribeKey = "demo",
            PublishKey = "demo",
            Secure = true
        };

        // Initialize PubNub
        Pubnub pubnub = new Pubnub(pnConfiguration);

        // snippet.end
        Assert.That(pnConfiguration.SubscribeKey, Is.EqualTo("demo"), "the documented subscribe key is not demo");
        Assert.That(pnConfiguration.PublishKey, Is.EqualTo("demo"), "the documented publish key is not demo");
        Assert.That(pnConfiguration.Secure, Is.True, "the documented configuration is not secure");
        Assert.That(pnConfiguration.UserId.ToString(), Is.EqualTo(Resources.SampleUser),
            "the documented user id is not the sample user id");
        DocsClients.Track(pubnub);

        // The same user id and security on the live open keyset. Only the keys differ from the documented client.
        var live = DocsClients.Recording(Role.Open, pnConfiguration.UserId.ToString(),
            config => config.Secure = pnConfiguration.Secure);
        var time = await live.Time().ExecuteAsync().ConfigureAwait(false);
        Assertions.NoError(time.Status, "time with the live open keys");
        Assertions.Timetoken(time.Result.Timetoken, "time with the live open keys");
    }

    [Test]
    public async Task PublishBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.publish_basic_usage
        try
        {
            // Publishing a message to a channel
            Dictionary<string, float> position = new Dictionary<string, float>
            {
                { "lat", 32F },
                { "lng", 32F }
            };

            Console.WriteLine("before pub: " + pubnub.JsonPluggableLibrary.SerializeToJsonString(position));

            PNResult<PNPublishResult> publishResponse = await pubnub.Publish()
                .Message(position)
                .Channel("my_channel")
                .CustomMessageType("text-message")
                .ExecuteAsync();

            PNPublishResult publishResult = publishResponse.Result;
            PNStatus status = publishResponse.Status;

            if (!status.Error)
            {
                Console.WriteLine("pub timetoken: " + publishResult.Timetoken.ToString());
                Console.WriteLine("pub status code : " + status.StatusCode.ToString());
            }
            else
            {
                Console.WriteLine("Error occurred: " + pubnub.JsonPluggableLibrary.SerializeToJsonString(status));
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request cannot be executed due to error: {ex.Message}");
        }
        // snippet.end

        var publishCall = await recorder
            .WaitFor(PNOperationType.PNPublishOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(publishCall, "publish_basic_usage publish");
        Assertions.NoErrorPrinted(capture, "Error occurred", "Request cannot be executed");
        Assert.That(capture.Lines.Contains("pub status code : 200"), Is.True,
            "publish_basic_usage printed no success status code line");
        var timetokenLine = FirstLine(capture, "pub timetoken: ");
        Assert.That(timetokenLine != null && Regex.IsMatch(timetokenLine, @"^pub timetoken: \d{17}$"), Is.True,
            "publish_basic_usage printed no 17 digit timetoken line");
    }

    [Test]
    public async Task PublishSynchronous()
    {
        using var capture = ConsoleCapture.Start();
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.publish_synchronous
        //Publishing Dictionary
        Dictionary<string, float> position = new Dictionary<string, float>();
        position.Add("lat", 32F);
        position.Add("lng", 32F);

        Console.WriteLine("before pub: " + pubnub.JsonPluggableLibrary.SerializeToJsonString(position));

        pubnub.Publish()
            .Message(position)
            .Channel("my_channel")
            .CustomMessageType("text-message")
            .Execute(new PNPublishResultExt(
                (result, status) =>
                {
                    Console.WriteLine("pub timetoken: " + result.Timetoken.ToString());
                    Console.WriteLine("pub status code : " + status.StatusCode.ToString());
                }
            ));
        // snippet.end

        var publishCall = await recorder
            .WaitFor(PNOperationType.PNPublishOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(publishCall, "publish_synchronous publish");
        var timetokenLine = await Wait.Eventually(
            () => Task.FromResult(FirstLine(capture, "pub timetoken: ")),
            line => line != null,
            "publish_synchronous timetoken line").ConfigureAwait(false);
        Assert.That(Regex.IsMatch(timetokenLine!, @"^pub timetoken: \d{17}$"), Is.True,
            "publish_synchronous printed no 17 digit timetoken line");
        await Wait.Eventually(
            () => Task.FromResult(capture.Lines.Contains("pub status code : 200")),
            "publish_synchronous status code line").ConfigureAwait(false);
        Assert.That(capture.Lines.Contains("pub status code : 200"), Is.True,
            "publish_synchronous printed no success status code line");
    }

    [Test]
    public async Task PublishWithMetadata()
    {
        var recorder = DocsClients.RecorderOf(pubnub);
        var observer = DocsClients.Observer(Role.Open);
        var before = await observer.Time().ExecuteAsync().ConfigureAwait(false);
        Assertions.NoError(before.Status, "time before the publish with metadata");
        var since = before.Result.Timetoken;
        var mark = recorder.Mark();

        // snippet.publish_with_metadata
        string[] arrayMessage = new string[]
        {
            "hello",
            "there"
        };

        pubnub.Publish()
            .Message(arrayMessage.ToList())
            .Channel("suchChannel")
            .ShouldStore(true)
            .Meta(new Dictionary<string, object>() { { "someKey", "someValue" } })
            .UsePOST(true)
            .CustomMessageType("text-message")
            .Execute(new PNPublishResultExt(
                (result, status) =>
                {
                    // handle publish result, status always present, result if successful
                    // status.Error to see if error happened
                }
            ));
        // snippet.end

        var publishCall = await recorder
            .WaitFor(PNOperationType.PNPublishOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(publishCall, "publish_with_metadata publish");
        Assert.That(publishCall.Method, Is.EqualTo("POST"), "publish_with_metadata was not sent with POST");

        var stored = await Wait.Eventually(
            () => HistorySince(observer, since),
            items => items.Any(item => IsPublishedSample(observer, item)),
            "publish_with_metadata stored message",
            timeout: TimeSpan.FromSeconds(30)).ConfigureAwait(false);
        var sample = stored.First(item => IsPublishedSample(observer, item));
        var meta = sample.Meta ?? new Dictionary<string, object>();
        Assert.That(meta.TryGetValue("someKey", out var someKey) ? someKey?.ToString() : null, Is.EqualTo("someValue"),
            "the stored message does not carry the someKey meta value");
    }

    [Test]
    public async Task PublishStoreForHours()
    {
        // snippet.publish_store_for_hours
        var publishResult = await pubnub.Publish()
            .Channel("coolChannel")
            .Message("test")
            .ShouldStore(true)
            .Ttl(10)
            .ExecuteAsync();
        // snippet.end

        Assertions.NoError(publishResult.Status, "publish_store_for_hours publish");
        Assertions.Timetoken(publishResult.Result.Timetoken, "publish_store_for_hours publish");
    }

#nullable disable
    // snippet.publish_mobile_payload

    public class MobilePayload
    {
        public Dictionary<string, object> pn_apns;
        public Dictionary<string, object> pn_gcm;
        public Dictionary<string, object> full_game;
    }

    public static void PublishMobilePayload()
    {
        Dictionary<string, object> apnsData = new Dictionary<string, object>();
        apnsData.Add("aps", new Dictionary<string, object>()
        {
            { "alert", "Game update 49ers touchdown" },
            { "badge", 2 }
        });
        apnsData.Add("teams", new string[] { "49ers", "raiders" });
        apnsData.Add("score", new int[] { 7, 0 });

        Dictionary<string, object> gcmData = new Dictionary<string, object>();
        gcmData.Add("data", new Dictionary<string, object>()
        {
            {
                "summary", "Game update 49ers touchdown"
            },
            {
                "teams", new string[] { "49ers", "raiders" }
            },
            {
                "score", new int[] { 7, 0 }
            },
            {
                "lastplay", "5yd run up the middle"
            },
        });

        MobilePayload mobilePayload = new MobilePayload();
        mobilePayload.pn_apns = apnsData;
        mobilePayload.pn_gcm = gcmData;
        mobilePayload.full_game = new Dictionary<string, object>()
        {
            { "date", "2014.05.20" },
            { "foobar", "Data that is not pertinent to devices" }
        };

        pubnub.Publish()
            .Message(mobilePayload)
            .Channel("my_channel")
            .ShouldStore(true)
            .CustomMessageType("text-message")
            .Execute(new PNPublishResultExt(
                (result, status) =>
                {
                    // Check whether request successfully completed or not.
                    if (status.Error)
                    {
                        // something bad happened.
                        Console.WriteLine(
                            $"error while publishing: {pubnub.JsonPluggableLibrary.SerializeToJsonString(status)}");
                    }
                    else
                    {
                        Console.WriteLine($"published with timetoken: {result.Timetoken}");
                    }
                }
            ));
    }
    // snippet.end
// lint: used-by MobilePayloadIsPublished
#nullable restore

    [Test]
    public async Task MobilePayloadIsPublished()
    {
        using var capture = ConsoleCapture.Start();
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        PublishMobilePayload();

        var publishCall = await recorder
            .WaitFor(PNOperationType.PNPublishOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(publishCall, "publish_mobile_payload publish");
        await Wait.Eventually(
            () => Task.FromResult(FirstLine(capture, "published with timetoken: ")),
            line => line != null,
            "publish_mobile_payload published line").ConfigureAwait(false);
        Assertions.NoErrorPrinted(capture, "error while publishing");
    }

    [Test]
    public async Task FireBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        var recorder = DocsClients.RecorderOf(pubnub);
        var watch = await Watch.Start(DocsClients.Observer(Role.Open), new[] { Resources.FireChannel })
            .ConfigureAwait(false);
        var mark = recorder.Mark();

        // snippet.fire_basic_usage
        string[] arrMessage = new string[]
        {
            "hello",
            "there"
        };

        pubnub.Fire()
            .Message(arrMessage.ToList())
            .Channel("my-channel")
            .UsePOST(true)
            .Execute(new PNPublishResultExt(
                (result, status) =>
                {
                    if (status.Error)
                    {
                        Console.WriteLine(
                            $"error while publishing: {pubnub.JsonPluggableLibrary.SerializeToJsonString(status)}");
                    }
                    else
                    {
                        Console.WriteLine($"published with timetoken: {result.Timetoken}");
                    }
                }
            ));
        // snippet.end

        var fireCall = await recorder
            .WaitFor(PNOperationType.PNFireOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(fireCall, "fire_basic_usage fire");
        Assert.That(fireCall.Method, Is.EqualTo("POST"), "fire_basic_usage was not sent with POST");
        await Wait.Eventually(
            () => Task.FromResult(FirstLine(capture, "published with timetoken: ")),
            line => line != null,
            "fire_basic_usage published line").ConfigureAwait(false);
        Assertions.NoErrorPrinted(capture, "error while publishing");
        // Fire is not delivered to subscribers: no message reaches the watch in this window.
        var heard = true;
        try
        {
            await watch.NextMessage(message => true, TimeSpan.FromSeconds(5)).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            heard = false;
        }

        Assert.That(heard, Is.False, "the fire reached a subscriber");
        watch.Stop();
    }

    [Test]
    public async Task SignalBasicUsage()
    {
        var recorder = DocsClients.RecorderOf(pubnub);
        var observer = DocsClients.Observer(Role.Open);
        var watch = await Watch.Start(observer, new[] { Resources.SignalChannel }).ConfigureAwait(false);
        var mark = recorder.Mark();

        // snippet.signal_basic_usage
        Dictionary<string, string> myMessage = new Dictionary<string, string>();
        myMessage.Add("msg", "Hello Signals");

        pubnub.Signal()
            .Message(myMessage)
            .Channel("foo")
            .CustomMessageType("text-message")
            .Execute(new PNPublishResultExt((result, status) =>
            {
                if (status.Error)
                {
                    Console.WriteLine(status.ErrorData.Information);
                }
                else
                {
                    Console.WriteLine(result.Timetoken);
                }
            }));
        // snippet.end

        var signalCall = await recorder
            .WaitFor(PNOperationType.PNSignalOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(signalCall, "signal_basic_usage signal");
        var signal = await watch.NextSignal(
            received => received.Channel == Resources.SignalChannel && received.Message is not null)
            .ConfigureAwait(false);
        Assert.That(signal.Channel, Is.EqualTo(Resources.SignalChannel), "the signal arrived on another channel");
        watch.Stop();
    }

    [Test]
    public async Task SubscribeBasicUsage()
    {
        var connected = Statuses.Connected(pubnub, new[] { Resources.MyChannel });

        // snippet.subscribe_basic_usage
        pubnub.Subscribe<string>()
            .Channels(new string[]
            {
                // subscribe to channels
                "my_channel"
            })
            .Execute();
        // snippet.end

        var status = await connected.ConfigureAwait(false);
        Assert.That(status.Error, Is.False, "the sample subscription reported an error status");

        // The sample's client receives messages published by another client on the same channel.
        var watch = await Watch.Start(pubnub, new[] { Resources.MyChannel }).ConfigureAwait(false);
        try
        {
            var publisher = DocsClients.Observer(Role.Open);
            var publish = await publisher.Publish()
                .Channel(Resources.MyChannel)
                .Message(new { text = "subscribe_basic_usage" })
                .ExecuteAsync()
                .ConfigureAwait(false);
            Assertions.NoError(publish.Status, "publish to the subscribed channel");
            var received = await watch.NextMessage(message => message.Timetoken == publish.Result.Timetoken)
                .ConfigureAwait(false);
            Assert.That(received.Channel, Is.EqualTo(Resources.MyChannel), "the received message is on another channel");
        }
        finally
        {
            watch.Stop();
        }
    }

    [Test]
    public async Task SubscribeWithLogging()
    {
        using var debugOutput = DebugOutputListener.Attach();

        // snippet.subscribe_with_logging
        PNConfiguration pnConfiguration = new PNConfiguration(new UserId("myUniqueUserId"))
        {
            // subscribeKey from admin panel
            SubscribeKey = "my_subkey", // required
            // publishKey from admin panel (only required if publishing)
            PublishKey = "my_pubkey",
            // logging level declaration
            LogLevel = PubnubLogLevel.Debug
        };

        Pubnub pubnub = new Pubnub(pnConfiguration);

        pubnub.Subscribe<string>()
            .Channels(new string[]
            {
                // subscribe to channels
                "my_channel"
            })
            .Execute();
        // snippet.end

        // The sample client has no status listener, so the SDK reports only through its debug output. The placeholder
        // keys are rejected: the heartbeat gets HTTP 400, and the client stays in the handshake state.
        // The asserts below pin the SDK's log wording (the PNHeartbeatOperation name, the "Status: 400" text and the
        // /v2/subscribe/ path), so they fail when the SDK changes those log lines.
        DocsClients.Track(pubnub);
        var rejected = await Wait.Eventually(
            () => Task.FromResult(debugOutput.Lines
                .Where(line => line.Contains("PNHeartbeatOperation", StringComparison.Ordinal)
                    && line.Contains("Status: 400", StringComparison.Ordinal))
                .ToList()),
            matches => matches.Count > 0,
            "subscribe_with_logging heartbeat rejection",
            timeout: TimeSpan.FromSeconds(30)).ConfigureAwait(false);
        Assert.That(rejected.Count > 0, Is.True, "the heartbeat rejection was not logged");
        Assert.That(debugOutput.Lines.Any(line => line.Contains("/v2/subscribe/", StringComparison.Ordinal)
                && line.Contains("/my_channel/", StringComparison.Ordinal)), Is.True,
            "the sample did not send its subscribe handshake");
        await Wait.SleepToProveAbsence(TimeSpan.FromSeconds(3)).ConfigureAwait(false);
        // The asserts below pin SDK log wording ("Entering state ..."). They may need updating after an SDK upgrade.
        Assert.That(debugOutput.Lines.Any(line => line.Contains("Entering state ReceivingState", StringComparison.Ordinal)),
            Is.False, "the client with placeholder keys reached the receiving state");
        Assert.That(debugOutput.Lines.Any(line => line.Contains("Entering state HandshakingState", StringComparison.Ordinal)),
            Is.True, "the client with placeholder keys did not enter the handshake state");

        // The same subscribe with the live open keyset and debug logging connects.
        var live = DocsClients.Recording(Role.Open, Resources.SampleUser,
            config => config.LogLevel = PubnubLogLevel.Debug);
        var connected = Statuses.Connected(live, new[] { Resources.MyChannel });
        live.Subscribe<string>()
            .Channels(new string[] { Resources.MyChannel })
            .Execute();
        var liveStatus = await connected.ConfigureAwait(false);
        Assert.That(liveStatus.Error, Is.False, "the live subscription reported an error status");
        Assert.That(Statuses.IsConnectedLike(liveStatus), Is.True,
            "the live subscription did not connect");
    }

    [Test]
    public async Task SubscribeBasicUsageNew()
    {
        var connectedChannel = Statuses.Connected(pubnub, new[] { Resources.ChannelName });
        var connectedSet = Statuses.Connected(pubnub, new[] { Resources.Channel1, Resources.Channel2 },
            new[] { Resources.ChannelGroup1, Resources.ChannelGroup2 });

        // snippet.subscribe_basic_usage_new
        Subscription subscription1 = pubnub.Channel("channelName").Subscription();
        subscription1.Subscribe<object>();

        SubscriptionSet subscriptionSet = pubnub.SubscriptionSet(
            new string[] { "channel1", "channel2" },
            new string[] { "channel_group_1", "channel_group_2" },
            SubscriptionOptions.ReceivePresenceEvents
        );

        subscriptionSet.Subscribe<object>();
        // snippet.end

        Assert.That((await connectedChannel.ConfigureAwait(false)).Error, Is.False,
            "the channelName subscription reported an error status");
        Assert.That((await connectedSet.ConfigureAwait(false)).Error, Is.False,
            "the subscription set reported an error status");
        var channels = pubnub.GetSubscribedChannels();
        Assert.That(channels, Does.Contain(Resources.ChannelName), "channelName is not subscribed");
        Assert.That(channels, Does.Contain(Resources.Channel1), "channel1 is not subscribed");
        Assert.That(channels, Does.Contain(Resources.Channel2), "channel2 is not subscribed");
        var groups = pubnub.GetSubscribedChannelGroups();
        Assert.That(groups, Does.Contain(Resources.ChannelGroup1), "channel_group_1 is not subscribed");
        Assert.That(groups, Does.Contain(Resources.ChannelGroup2), "channel_group_2 is not subscribed");
    }

    [Test]
    public async Task SubscribeMultipleChannels()
    {
        var connected = Statuses.Connected(pubnub, new[] { Resources.MyChannel1, Resources.MyChannel2 });

        // snippet.subscribe_multiple_channels
        pubnub.Subscribe<string>()
            .Channels(new string[]
            {
                // subscribe to channels information
                "my_channel1",
                "my_channel2"
            })
            .Execute();
        // snippet.end

        var status = await connected.ConfigureAwait(false);
        Assert.That(status.Error, Is.False, "the sample subscription reported an error status");
        var channels = pubnub.GetSubscribedChannels();
        Assert.That(channels, Does.Contain(Resources.MyChannel1), "my_channel1 is not subscribed");
        Assert.That(channels, Does.Contain(Resources.MyChannel2), "my_channel2 is not subscribed");
    }

    [Test]
    public async Task SubscribeWithPresence()
    {
        var presence = await Watch.Start(DocsClients.Observer(Role.Open), new[] { Resources.MyChannel },
            withPresence: true).ConfigureAwait(false);

        // snippet.subscribe_with_presence
        pubnub.Subscribe<string>()
            .Channels(new string[]
            {
                // subscribe to channels
                "my_channel"
            })
            .WithPresence() // also subscribe to related presence information
            .Execute();
        // snippet.end

        var join = await presence.NextPresence(
            evt => evt.Event == "join" && evt.Uuid == Resources.DefaultUser)
            .ConfigureAwait(false);
        Assert.That(join.Channel, Is.EqualTo(Resources.MyChannel), "the join event is on another channel");
        presence.Stop();
    }

    [Test]
    public async Task SubscribeWithState()
    {
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.subscribe_with_state
        pubnub.AddListener(new SubscribeCallbackExt(
            (pubnubObj, message) => { },
            (pubnubObj, presence) => { },
            (pubnubObj, status) =>
            {
                if (status.Category == PNStatusCategory.PNConnectedCategory)
                {
                    Dictionary<string, object> data = new Dictionary<string, object>();
                    data.Add("FieldA", "Awesome");
                    data.Add("FieldB", 10);

                    pubnub.SetPresenceState()
                        .Channels(new string[] { "awesomeChannel" })
                        .ChannelGroups(new string[] { "awesomeChannelGroup" })
                        .State(data)
                        .Execute(new PNSetStateResultExt(
                            (r, s) =>
                            {
                                // handle set state response
                            }
                        ));
                }
            }
        ));

        pubnub.Subscribe<string>()
            .Channels(new string[]
            {
                "awesomeChannel"
            })
            .Execute();
        // snippet.end

        var stateCall = await recorder
            .WaitFor(PNOperationType.PNSetStateOperation, ReceiveTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(stateCall, "subscribe_with_state set state");
    }

    [Test]
    public async Task SubscribeChannelGroup()
    {
        await CreateGroupWithChannels(Resources.Cg1, Resources.Ch1, Resources.Ch2).ConfigureAwait(false);
        await CreateGroupWithChannels(Resources.Cg2, Resources.Ch1, Resources.Ch2).ConfigureAwait(false);
        var connected = Statuses.Connected(pubnub, new[] { Resources.Ch1, Resources.Ch2 },
            new[] { Resources.Cg1, Resources.Cg2 });
        DocsClients.UsePresence(Role.Open, new[] { Resources.Ch1, Resources.Ch2 }, new[] { Resources.DefaultUser });

        // snippet.subscribe_channel_group
        pubnub.Subscribe<string>()
            .Channels(new string[]
            {
                // subscribe to channels
                "ch1",
                "ch2"
            })
            .ChannelGroups(new string[]
            {
                // subscribe to channel groups
                "cg1",
                "cg2"
            })
            .WithTimetoken(1337L) // optional, pass a timetoken
            .WithPresence() // also subscribe to related presence information
            .Execute();
        // snippet.end

        var status = await connected.ConfigureAwait(false);
        Assert.That(status.Error, Is.False, "the sample subscription reported an error status");
        Assert.That(pubnub.GetSubscribedChannelGroups(), Does.Contain(Resources.Cg1),
            "cg1 is not subscribed");
        Assert.That(pubnub.GetSubscribedChannelGroups(), Does.Contain(Resources.Cg2),
            "cg2 is not subscribed");
    }

    [Test]
    public async Task SubscribeChannelGroupPresence()
    {
        await CreateGroupWithChannels(Resources.Cg1, Resources.Ch1, Resources.Ch2).ConfigureAwait(false);
        await CreateGroupWithChannels(Resources.Cg2, Resources.Ch1, Resources.Ch2).ConfigureAwait(false);
        var connected = Statuses.Connected(pubnub, Array.Empty<string>(),
            new[] { Resources.Cg1, Resources.Cg2 });
        DocsClients.UsePresence(Role.Open, new[] { Resources.Ch1, Resources.Ch2 }, new[] { Resources.DefaultUser });

        // snippet.subscribe_channel_group_presence
        pubnub.Subscribe<string>()
            .ChannelGroups(new string[]
            {
                // subscribe to channel groups
                "cg1",
                "cg2"
            })
            .WithTimetoken(1337L) // optional, pass a timetoken
            .WithPresence() // also subscribe to related presence information
            .Execute();
        // snippet.end

        var status = await connected.ConfigureAwait(false);
        Assert.That(status.Error, Is.False, "the sample subscription reported an error status");
        Assert.That(pubnub.GetSubscribedChannelGroups(), Does.Contain(Resources.Cg1),
            "cg1 is not subscribed with presence");
    }

#nullable disable
    // snippet.subscribe_custom_type
    public class Phone
    {
        public string Number { get; set; }
        public string Extenion { get; set; }

        [Newtonsoft.Json.JsonConverter(typeof(Newtonsoft.Json.Converters.StringEnumConverter))]
        public PhoneType PhoneType { get; set; }
    }

    public enum PhoneType
    {
        Home,
        Mobile,
        Work
    }

    public static void SubscribeWithCustomType()
    {
        Phone myPhone = new Phone()
        {
            Number = "111-222-2222",
            PhoneType = PhoneType.Mobile,
            Extenion = "11"
        };

        pubnub.Publish()
            .Message(myPhone)
            .Channel("my_channel")
            .ShouldStore(true)
            .Execute(new PNPublishResultExt(
                (result, status) =>
                {
                    // Check whether request successfully completed or not.
                    if (status.Error)
                    {
                        // something bad happened.
                        Console.WriteLine("error happened while publishing: " +
                                          pubnub.JsonPluggableLibrary.SerializeToJsonString(status));
                    }
                    else
                    {
                        Console.WriteLine("publish worked! timetoken: " + result.Timetoken.ToString());
                    }
                }
            ));

        SubscribeCallbackExt objectListenerSubscribeCallack = new SubscribeCallbackExt(
            (pubnubObj, message) =>
            {
                //message.Message gives the Phone object because you subscribed to type Phone during subscribe.
            },
            (pubnubObj, presence) => { },
            (pubnubObj, status) => { });

        pubnub.AddListener(objectListenerSubscribeCallack);
        pubnub.Subscribe<Phone>()
            .Channels(new string[]
            {
                "my_channel" // subscribe to channels
            })
            .Execute();

        //If you are subscribing to multiple message types, then
        SubscribeCallbackExt stringListenerSubscribeCallack = new SubscribeCallbackExt(
            (pubnubObj, message) =>
            {
                //message.Message gives the string object because you subscribed to type "string" during subscribe.
                string phoneStringMessage = message.Message.ToString(); //this is your string message
                //using pluggable JSON library from the Pubnub instance, but you can use any form of JSON deserialization you wish
                var deserializedMessage = pubnub.JsonPluggableLibrary.DeserializeToObject<Phone>(phoneStringMessage);
            },
            (pubnubObj, presence) => { },
            (pubnubObj, status) => { });

        pubnub.AddListener(stringListenerSubscribeCallack);
        pubnub.Subscribe<string>()
            .Channels(new string[]
            {
                "my_channel" // subscribe to channels
            })
            .Execute();
    }
    // snippet.end
// lint: used-by SubscribeWithCustomTypeDelivers
#nullable restore

    [Test]
    public async Task SubscribeWithCustomTypeDelivers()
    {
        using var capture = ConsoleCapture.Start();
        var observer = DocsClients.Observer(Role.Open);
        var watch = await Watch.Start(observer, new[] { Resources.MyChannel }).ConfigureAwait(false);

        SubscribeWithCustomType();

        var printed = await Wait.Eventually(
            () => Task.FromResult(FirstLine(capture, "publish worked! timetoken: ")),
            line => line != null,
            "subscribe_custom_type publish line").ConfigureAwait(false);
        var timetoken = long.Parse(printed!.Substring("publish worked! timetoken: ".Length));
        var received = await watch.NextMessage(message => message.Timetoken == timetoken).ConfigureAwait(false);
        var json = observer.JsonPluggableLibrary.SerializeToJsonString(received.Message);
        var phone = observer.JsonPluggableLibrary.DeserializeToObject<Phone>(json);
        Assert.That(phone.Number, Is.EqualTo("111-222-2222"), "the phone number was not delivered");
        Assert.That(phone.Extenion, Is.EqualTo("11"), "the phone extension was not delivered");
        Assert.That(phone.PhoneType, Is.EqualTo(PhoneType.Mobile), "the phone type was not delivered");
        watch.Stop();
    }

    [Test]
    public async Task CreateSubscriptionSetFromIndividual()
    {
        var connected = Statuses.Connected(pubnub, new[] { Resources.ChannelName },
            new[] { Resources.ChannelGroupName });

        // snippet.create_subscription_set_from_individual
        // Create a subscription from a channel entity
        Subscription subscription1 = pubnub.Channel("channelName").Subscription();

        // Create a subscription from a channel group entity
        Subscription subscription2 = pubnub.ChannelGroup("channelGroupName").Subscription();

        // create a subscription set from individual entities
        SubscriptionSet subscriptionSet = subscription1.Add(subscription2);

        subscriptionSet.Subscribe<object>();
        // snippet.end

        var status = await connected.ConfigureAwait(false);
        Assert.That(status.Error, Is.False, "the sample subscription reported an error status");
        Assert.That(pubnub.GetSubscribedChannels(), Does.Contain(Resources.ChannelName),
            "channelName is not subscribed");
        Assert.That(pubnub.GetSubscribedChannelGroups(), Does.Contain(Resources.ChannelGroupName),
            "channelGroupName is not subscribed");
    }

    [Test]
    public async Task WildcardSubscribe()
    {
        var connected = Statuses.Connected(pubnub, new[] { Resources.WildcardChannel });

        // snippet.wildcard_subscribe
        pubnub.Subscribe<string>()
            .Channels(new string[]
            {
                // subscribe to channels information
                "foo.*"
            })
            .Execute();
        // snippet.end

        var status = await connected.ConfigureAwait(false);
        Assert.That(status.Error, Is.False, "the wildcard subscription reported an error status");

        // Listen only: the sample's own foo.* subscription must deliver the message, so this watch subscribes to nothing.
        var watch = Watch.Listen(pubnub);
        var timetoken = await PublishFrom(DocsClients.Observer(Role.Open), Resources.WildcardMember,
            new { text = "wildcard_subscribe" }).ConfigureAwait(false);

        // The sample subscribes with string, so the wildcard match arrives as PNMessageResult<string>.
        var received = await watch.NextMessageOf<string>(message => message.Timetoken == timetoken)
            .ConfigureAwait(false);
        Assert.That(received.Channel, Is.EqualTo(Resources.WildcardMember), "the wildcard did not match foo.bar");
        Assert.That(received.Subscription, Is.EqualTo(Resources.WildcardChannel),
            "the message did not arrive through the foo.* subscription");
        watch.Stop();
    }

    [Test]
    public async Task UnsubscribeBasicUsage()
    {
        var connected = Statuses.Connected(pubnub, new[] { Resources.MyChannel });
        pubnub.Subscribe<string>().Channels(new[] { Resources.MyChannel }).Execute();
        Assert.That((await connected.ConfigureAwait(false)).Error, Is.False, "the setup subscription failed");

        // snippet.unsubscribe_basic_usage
        pubnub.Unsubscribe<string>()
            .Channels(new string[]
            {
                "my_channel"
            })
            .Execute();
        // snippet.end

        await Wait.Settled(
            () => Task.FromResult(pubnub.GetSubscribedChannels()),
            channels => !channels.Contains(Resources.MyChannel),
            "unsubscribe_basic_usage channel list").ConfigureAwait(false);
    }

    [Test]
    public async Task UnsubscribeMultipleChannels()
    {
        await CreateGroupWithChannels(Resources.Cg1, Resources.Ch1).ConfigureAwait(false);
        await CreateGroupWithChannels(Resources.Cg2, Resources.Ch2).ConfigureAwait(false);
        await CreateGroupWithChannels(Resources.Cg3, Resources.Ch3).ConfigureAwait(false);
        var connected = Statuses.Connected(pubnub, new[] { Resources.Ch1, Resources.Ch2, Resources.Ch3 },
            new[] { Resources.Cg1, Resources.Cg2, Resources.Cg3 });
        pubnub.Subscribe<string>()
            .Channels(new[] { Resources.Ch1, Resources.Ch2, Resources.Ch3 })
            .ChannelGroups(new[] { Resources.Cg1, Resources.Cg2, Resources.Cg3 })
            .Execute();
        Assert.That((await connected.ConfigureAwait(false)).Error, Is.False, "the setup subscription failed");

        // snippet.unsubscribe_multiple_channels
        pubnub.Unsubscribe<string>()
            .Channels(new string[]
            {
                "ch1",
                "ch2",
                "ch3"
            })
            .ChannelGroups(new string[]
            {
                "cg1",
                "cg2",
                "cg3"
            })
            .Execute();
        // snippet.end

        await Wait.Settled(
            () => Task.FromResult(pubnub.GetSubscribedChannels()),
            channels => !channels.Contains(Resources.Ch1) && !channels.Contains(Resources.Ch2)
                && !channels.Contains(Resources.Ch3),
            "unsubscribe_multiple_channels channel list").ConfigureAwait(false);
        await Wait.Settled(
            () => Task.FromResult(pubnub.GetSubscribedChannelGroups()),
            groups => !groups.Contains(Resources.Cg1) && !groups.Contains(Resources.Cg2)
                && !groups.Contains(Resources.Cg3),
            "unsubscribe_multiple_channels group list").ConfigureAwait(false);
    }

    [Test]
    public async Task UnsubscribeChannelGroup()
    {
        await CreateGroupWithChannels(Resources.Cg1, Resources.Ch1).ConfigureAwait(false);
        await CreateGroupWithChannels(Resources.Cg2, Resources.Ch2).ConfigureAwait(false);
        await CreateGroupWithChannels(Resources.Cg3, Resources.Ch3).ConfigureAwait(false);
        var connected = Statuses.Connected(pubnub, Array.Empty<string>(),
            new[] { Resources.Cg1, Resources.Cg2, Resources.Cg3 });
        pubnub.Subscribe<string>().ChannelGroups(new[] { Resources.Cg1, Resources.Cg2, Resources.Cg3 })
            .Execute();
        Assert.That((await connected.ConfigureAwait(false)).Error, Is.False, "the setup subscription failed");

        // snippet.unsubscribe_channel_group
        pubnub.Unsubscribe<string>()
            .ChannelGroups(new string[]
            {
                "cg1",
                "cg2",
                "cg3"
            })
            .Execute();
        // snippet.end

        await Wait.Settled(
            () => Task.FromResult(pubnub.GetSubscribedChannelGroups()),
            groups => !groups.Contains(Resources.Cg1) && !groups.Contains(Resources.Cg2)
                && !groups.Contains(Resources.Cg3),
            "unsubscribe_channel_group group list").ConfigureAwait(false);
    }

    [Test]
    public async Task UnsubscribeAllBasicUsage()
    {
        var connected = Statuses.Connected(pubnub, new[] { Resources.MyChannel });
        pubnub.Subscribe<string>().Channels(new[] { Resources.MyChannel }).Execute();
        Assert.That((await connected.ConfigureAwait(false)).Error, Is.False, "the setup subscription failed");

        // snippet.unsubscribe_all_basic_usage
        pubnub.UnsubscribeAll<string>();
        // snippet.end

        await Wait.Settled(
            () => Task.FromResult(pubnub.GetSubscribedChannels()),
            channels => channels.Count == 0,
            "unsubscribe_all_basic_usage channel list").ConfigureAwait(false);
    }

    [Test]
    public async Task AddListenerBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        var connectedChannel = Statuses.Connected(pubnub, new[] { Resources.ChannelName });
        var connectedFirst = Statuses.Connected(pubnub, new[] { Resources.First });

        // snippet.add_listener_basic_usage
        // Add event-specific listeners
        // Add a listener to receive Message changes
        Subscription subscription1 = pubnub.Channel("channelName").Subscription();

        subscription1.onMessage += (Pubnub pn, PNMessageResult<object> messageEvent) =>
        {
            Console.WriteLine($"Message received {messageEvent.Message}");
        };

        subscription1.Subscribe<object>();


        // Add multiple listeners
        SubscribeCallbackExt eventListener = new SubscribeCallbackExt(
            delegate(Pubnub pn, PNMessageResult<object> messageEvent)
            {
                Console.WriteLine($"received message {messageEvent.Message}");
            },
            delegate(Pubnub pn, PNPresenceEventResult e) { Console.WriteLine("Presence event"); },
            delegate(Pubnub pn, PNSignalResult<object> e) { Console.WriteLine("Signal event"); },
            delegate(Pubnub pn, PNObjectEventResult e) { Console.WriteLine("Object event"); },
            delegate(Pubnub pn, PNMessageActionEventResult e) { Console.WriteLine("Message Action event"); },
            delegate(Pubnub pn, PNFileEventResult e) { Console.WriteLine("File event"); }
        );

        Channel firstChannel = pubnub.Channel("first");
        var subscription = firstChannel.Subscription(SubscriptionOptions.ReceivePresenceEvents);
        subscription.AddListener(eventListener);
        subscription.Subscribe<object>();
        // snippet.end

        var channelStatus = await connectedChannel.ConfigureAwait(false);
        var firstStatus = await connectedFirst.ConfigureAwait(false);
        Assert.That(channelStatus.Error, Is.False, "the channelName subscription reported an error status");
        Assert.That(firstStatus.Error, Is.False, "the first subscription reported an error status");

        var observer = DocsClients.Observer(Role.Open);
        Assertions.NoError((await observer.Publish().Channel(Resources.ChannelName)
            .Message("hello").ExecuteAsync().ConfigureAwait(false)).Status, "publish to channelName");
        Assertions.NoError((await observer.Publish().Channel(Resources.First)
            .Message("there").ExecuteAsync().ConfigureAwait(false)).Status, "publish to first");

        var messageLine = await Wait.Eventually(
            () => Task.FromResult(FirstLine(capture, "Message received ")),
            line => line != null,
            "add_listener_basic_usage message line").ConfigureAwait(false);
        Assert.That(messageLine, Does.Contain("hello"), "the channelName message was not received");
        var firstLine = await Wait.Eventually(
            () => Task.FromResult(FirstLine(capture, "received message ")),
            line => line != null,
            "add_listener_basic_usage first line").ConfigureAwait(false);
        Assert.That(firstLine, Does.Contain("there"), "the first message was not received");
    }

    [Test]
    public async Task AddListenersBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        var connectedChannel = Statuses.Connected(pubnub, new[] { Resources.ChannelName });
        var connectedSet = Statuses.Connected(pubnub, new[] { Resources.Channel1, Resources.Channel2 },
            new[] { Resources.ChannelGroup1, Resources.ChannelGroup2 });

        // snippet.add_listeners_basic_usage
        Subscription subscription1 = pubnub.Channel("channelName").Subscription();

        SubscriptionSet subscriptionSet = pubnub.SubscriptionSet(
            new string[] { "channel1", "channel2" },
            new string[] { "channel_group_1", "channel_group_2" },
            SubscriptionOptions.ReceivePresenceEvents
        );

        SubscribeCallbackExt eventListener = new SubscribeCallbackExt(
            delegate(Pubnub pn, PNMessageResult<object> messageEvent)
            {
                Console.WriteLine($"received message {messageEvent.Message}");
            },
            delegate(Pubnub pn, PNPresenceEventResult e) { Console.WriteLine("Presence event"); },
            delegate(Pubnub pn, PNStatus s) { Console.WriteLine("Status event"); }
        );

        subscription1.AddListener(eventListener);
        subscriptionSet.onSignal += (Pubnub pn, PNSignalResult<object> signalEvent) =>
        {
            Console.WriteLine($"Message received {signalEvent.Message}");
        };

        subscription1.Subscribe<object>();
        subscriptionSet.Subscribe<object>();
        // snippet.end

        var channelStatus = await connectedChannel.ConfigureAwait(false);
        var setStatus = await connectedSet.ConfigureAwait(false);
        Assert.That(channelStatus.Error, Is.False, "the channelName subscription reported an error status");
        Assert.That(setStatus.Error, Is.False, "the subscription set reported an error status");

        var observer = DocsClients.Observer(Role.Open);
        Assertions.NoError((await observer.Publish().Channel(Resources.ChannelName)
            .Message("hello").ExecuteAsync().ConfigureAwait(false)).Status, "publish to channelName");
        Assertions.NoError((await observer.Signal().Channel(Resources.Channel1)
            .Message("hello signal").ExecuteAsync().ConfigureAwait(false)).Status, "signal to channel1");

        var messageLine = await Wait.Eventually(
            () => Task.FromResult(FirstLine(capture, "received message ")),
            line => line != null,
            "add_listeners_basic_usage message line").ConfigureAwait(false);
        Assert.That(messageLine, Does.Contain("hello"), "the channelName message was not received");
        var signalLine = await Wait.Eventually(
            () => Task.FromResult(FirstLine(capture, "Message received ")),
            line => line != null,
            "add_listeners_basic_usage signal line").ConfigureAwait(false);
        Assert.That(signalLine, Does.Contain("hello signal"), "the signal was not received by the subscription set");
    }

    [Test]
    public async Task AddListenerMethod1()
    {
        using var capture = ConsoleCapture.Start();

        // snippet.add_listener_method1
        // Adding listener.
        pubnub.AddListener(new SubscribeCallbackExt(
            delegate(Pubnub pnObj, PNMessageResult<object> pubMsg)
            {
                Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(pubMsg));
                var channelName = pubMsg.Channel;
                var channelGroupName = pubMsg.Subscription;
                var pubTT = pubMsg.Timetoken;
                var msg = pubMsg.Message;
                var publisher = pubMsg.Publisher;
            },
            delegate(Pubnub pnObj, PNPresenceEventResult presenceEvnt)
            {
                Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(presenceEvnt));
                var action = presenceEvnt.Event; // Can be join, leave, state-change or timeout
                var channelName = presenceEvnt.Channel; // The channel for which the message belongs
                var occupancy = presenceEvnt.Occupancy; // No. of users connected with the channel
                var state = presenceEvnt.State; // User State
                var channelGroupName =
                    presenceEvnt.Subscription; //  The channel group or wildcard subscription match (if exists)
                var publishTime = presenceEvnt.Timestamp; // Publish timetoken
                var timetoken = presenceEvnt.Timetoken; // Current timetoken
                var uuid = presenceEvnt.Uuid; // UUIDs of users who are connected with the channel
            },
            delegate(Pubnub pnObj, PNSignalResult<object> signalMsg)
            {
                Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(signalMsg));
                var channelName = signalMsg.Channel; // The channel for which the signal belongs
                var channelGroupName =
                    signalMsg.Subscription; // The channel group or wildcard subscription match (if exists)
                var pubTT = signalMsg.Timetoken; // Publish timetoken
                var msg = signalMsg.Message; // The Payload
                var publisher = signalMsg.Publisher; //The Publisher
            },
            delegate(Pubnub pnObj, PNObjectEventResult objectEventObj)
            {
                var channelName = objectEventObj.Channel; // Channel
                var channelMetadata = objectEventObj.ChannelMetadata; //Channel Metadata
                var uidMetadata = objectEventObj.UuidMetadata; // UUID metadata
                var evnt = objectEventObj.Event; // Event
                var type = objectEventObj.Type; // Event type
                if (objectEventObj.Type == "uuid")
                {
                    /* got uuid metadata related event. */
                }
                else if (objectEventObj.Type == "channel")
                {
                    /* got channel metadata related event. */
                }
                else if (objectEventObj.Type == "membership")
                {
                    /* got membership related event. */
                }

                Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(objectEventObj));
            },
            delegate(Pubnub pnObj, PNMessageActionEventResult msgActionEvent)
            {
                //handle message action
                var channelName = msgActionEvent.Channel; // The channel for which the message belongs
                var msgEvent = msgActionEvent.Action; // message action added or removed
                var msgActionType = msgActionEvent.Event; // message action type
                var messageTimetoken = msgActionEvent.MessageTimetoken; // The timetoken of the original message
                var actionTimetoken = msgActionEvent.ActionTimetoken; //The timetoken of the message action
            },
            delegate(Pubnub pnObj, PNFileEventResult fileEvent)
            {
                //handle file message event
                var channelName = fileEvent.Channel;
                var chanelGroupName = fileEvent.Subscription;
                var fieldId = (fileEvent.File != null) ? fileEvent.File.Id : null;
                var fileName = (fileEvent.File != null) ? fileEvent.File.Name : null;
                var fileUrl = (fileEvent.File != null) ? fileEvent.File.Url : null;
                var fileMessage = fileEvent.Message;
                var filePublisher = fileEvent.Publisher;
                var filePubTT = fileEvent.Timetoken;
            },
            delegate(Pubnub pnObj, PNStatus pnStatus)
            {
                Console.WriteLine("{0} {1} {2}", pnStatus.Operation, pnStatus.Category, pnStatus.StatusCode);
                var affectedChannelGroups =
                    pnStatus.AffectedChannelGroups; // The channel groups affected in the operation, of type array.
                var affectedChannels =
                    pnStatus.AffectedChannels; // The channels affected in the operation, of type array.
                var category = pnStatus.Category; //Returns PNConnectedCategory
                var operation = pnStatus.Operation; //Returns PNSubscribeOperation
            }
        ));
        
        //Add listener to receive Signal messages
        SubscribeCallbackExt signalSubscribeCallback = new SubscribeCallbackExt(
            delegate (Pubnub pubnubObj, PNSignalResult<object> message) {
                // Handle new signal message stored in message.Message
            },
            delegate (Pubnub pubnubObj, PNStatus status)
            {
                // the status object returned is always related to subscribe but could contain
                // information about subscribe, heartbeat, or errors
            }
        );
        pubnub.AddListener(signalSubscribeCallback);
        
        //Add listener to receive Events
        SubscribeCallbackExt eventListener = new SubscribeCallbackExt(
            delegate (Pubnub pnObj, PNObjectEventResult objectEvent)
            {
                string channelMetadataId = objectEvent.Channel; // The channel
                string uuidMetadataId = objectEvent.UuidMetadata.Uuid; // The UUID
                string objEvent = objectEvent.Event; // The event name that occurred
                string eventType = objectEvent.Type; // The event type that occurred
                PNUuidMetadataResult uuidMetadata = objectEvent.UuidMetadata; // UuidMetadata
                PNChannelMetadataResult channelMetadata = objectEvent.ChannelMetadata; // ChannelMetadata
            },
            delegate (Pubnub pnObj, PNStatus status)
            {

            }
        );
        pubnub.AddListener(eventListener);
        // snippet.end

        var connected = Statuses.Connected(pubnub, new[] { Resources.MyChannel });
        pubnub.Subscribe<string>().Channels(new[] { Resources.MyChannel }).Execute();
        Assert.That((await connected.ConfigureAwait(false)).Error, Is.False, "the subscription reported an error status");

        await PublishFrom(DocsClients.Observer(Role.Open), Resources.MyChannel, "add_listener_method1")
            .ConfigureAwait(false);
        var line = await Wait.Eventually(
            () => Task.FromResult(capture.Lines.FirstOrDefault(
                text => text.Contains("add_listener_method1", StringComparison.Ordinal))),
            text => text != null,
            "add_listener_method1 message line").ConfigureAwait(false);
        Assert.That(line, Is.Not.Null, "the message was not printed by the listener");
    }

    // snippet.add_listener_method2
    public class DevSubscribeCallback : SubscribeCallback
    {
        public override void Message<T>(Pubnub pubnub, PNMessageResult<T> message)
        {
            // Handle new message stored in message.Message
        }

        public override void Presence(Pubnub pubnub, PNPresenceEventResult presence)
        {
            // handle incoming presence data
        }

        public override void Signal<T>(Pubnub pubnub, PNSignalResult<T> signal)
        {
            // Handle new signal message stored in signal.Message
        }

        public override void Status(Pubnub pubnub, PNStatus status)
        {
            // the status object returned is always related to subscribe but could contain
            // information about subscribe, heartbeat, or errors
            // use the PNOperationType to switch on different options
            switch (status.Operation)
            {
                // let's combine unsubscribe and subscribe handling for ease of use
                case PNOperationType.PNSubscribeOperation:
                case PNOperationType.PNUnsubscribeOperation:
                    // note: subscribe statuses never have traditional
                    // errors, they just have categories to represent the
                    // different issues or successes that occur as part of subscribe
                    switch (status.Category)
                    {
                        case PNStatusCategory.PNConnectedCategory:
                            // this is expected for a subscribe, this means there is no error or issue whatsoever
                            break;
                        case PNStatusCategory.PNReconnectedCategory:
                            // this usually occurs if subscribe temporarily fails but reconnects. This means
                            // there was an error but there is no longer any issue
                            break;
                        case PNStatusCategory.PNDisconnectedCategory:
                            // this is the expected category for an unsubscribe. This means there
                            // was no error in unsubscribing from everything
                            break;
                        case PNStatusCategory.PNUnexpectedDisconnectCategory:
                            // this is usually an issue with the internet connection, this is an error, handle appropriately
                            break;
                        case PNStatusCategory.PNAccessDeniedCategory:
                            // this means that Access Manager does allow this client to subscribe to this
                            // channel and channel group configuration. This is another explicit error
                            break;
                        default:
                            // More errors can be directly specified by creating explicit cases for other
                            // error categories of `PNStatusCategory` such as `PNTimeoutCategory` or `PNMalformedFilterExpressionCategory` or `PNDecryptionErrorCategory`
                            break;
                    }

                    break;
                case PNOperationType.PNHeartbeatOperation:
                    // heartbeat operations can in fact have errors, so it is important to check first for an error.
                    if (status.Error)
                    {
                        // There was an error with the heartbeat operation, handle here
                    }
                    else
                    {
                        // heartbeat operation was successful
                    }

                    break;
                default:
                    // Encountered unknown status type
                    break;
            }
        }

        public override void ObjectEvent(Pubnub pubnub, PNObjectEventResult objectEvent)
        {
            // handle incoming user, space and membership event data
        }

        public override void MessageAction(Pubnub pubnub, PNMessageActionEventResult messageAction)
        {
            // handle incoming message action events
        }

        public override void File(Pubnub pubnub, PNFileEventResult fileEvent)
        {
            // handle incoming file messages
        }
    }

    public static void AddListenerMethod2()
    {
        // Usage of the above listener
        DevSubscribeCallback regularListener = new DevSubscribeCallback();
        pubnub.AddListener(regularListener);
    }
    // snippet.end
// lint: used-by DevSubscribeCallbackIsRegistered

    [Test]
    public async Task DevSubscribeCallbackIsRegistered()
    {
        AddListenerMethod2();
        var connected = Statuses.Connected(pubnub, new[] { Resources.MyChannel });
        pubnub.Subscribe<string>().Channels(new[] { Resources.MyChannel }).Execute();
        var status = await connected.ConfigureAwait(false);
        Assert.That(status.Error, Is.False, "the subscription with the registered callback reported an error status");
        Assert.That(pubnub.GetSubscribedChannels(), Does.Contain(Resources.MyChannel),
            "my_channel is not subscribed with the registered callback");
    }

    [Test]
    public async Task RemoveListener()
    {
        using var capture = ConsoleCapture.Start();

        // snippet.remove_listener
        SubscribeCallbackExt listenerSubscribeCallback = new SubscribeCallbackExt(
            (pubnubObj, message) => { Console.WriteLine("Message received: " + message.Message); },
            (pubnubObj, presence) => { },
            (pubnubObj, status) => { });

        pubnub.AddListener(listenerSubscribeCallback);

        // some time later
        pubnub.RemoveListener(listenerSubscribeCallback);
        // snippet.end

        // The removed handler prints a line for every message it gets, so a message that arrives after the removal
        // must print nothing. The watch is the subscription that receives the message, and it has its own listener.
        var watch = await Watch.Start(pubnub, new[] { Resources.MyChannel }).ConfigureAwait(false);
        var marker = Unique.Name("after-removal");
        var published = await DocsClients.Observer(Role.Open).Publish()
            .Channel(Resources.MyChannel)
            .Message(marker)
            .ExecuteAsync()
            .ConfigureAwait(false);
        Assertions.NoError(published.Status, "publish after the listener was removed");
        var received = await watch.NextMessage(message => message.Message?.ToString() == marker).ConfigureAwait(false);
        watch.Stop();
        Assert.That(received.Message?.ToString(), Is.EqualTo(marker), "the watch did not receive the message");
        Assert.That(capture.Lines.Any(line => line.Contains(marker, StringComparison.Ordinal)), Is.False,
            "the removed listener printed the message after the removal");
    }

    [Test]
    public async Task AddConnectionStatusListener()
    {
        using var capture = ConsoleCapture.Start();

        // snippet.add_connection_status_listener
        SubscribeCallbackExt eventListener = new SubscribeCallbackExt(
            delegate(Pubnub pn, PNStatus e) { Console.WriteLine("Status event"); }
        );

        pubnub.AddListener(eventListener);
        // snippet.end

        var connected = Statuses.Connected(pubnub, new[] { Resources.MyChannel });
        pubnub.Subscribe<string>().Channels(new[] { Resources.MyChannel }).Execute();
        Assert.That((await connected.ConfigureAwait(false)).Error, Is.False, "the subscription reported an error status");
        var statusLine = await Wait.Eventually(
            () => Task.FromResult(FirstLine(capture, "Status event")),
            line => line != null,
            "add_connection_status_listener status line").ConfigureAwait(false);
        Assert.That(statusLine, Is.EqualTo("Status event"), "the status listener did not print");
    }

    [Test]
    public async Task UnsubscribeNewBasicUsage()
    {
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.unsubscribe_new_basic_usage
        Subscription subscription1 = pubnub.Channel("channelName").Subscription();

        SubscriptionSet subscriptionSet = pubnub.SubscriptionSet(
            new string[] { "channel1", "channel2" },
            new string[] { "channel_group_1", "channel_group_2" },
            SubscriptionOptions.ReceivePresenceEvents
        );

        subscription1.Subscribe<object>();
        subscriptionSet.Subscribe<object>();

        subscription1.Unsubscribe<object>();
        subscriptionSet.Unsubscribe<object>();
        // snippet.end

        // The recorder shows the subscribe and the leave of the sample. The handshake of the subscription set carries its
        // channel groups in the query string, so its path shows no channel names. Its leave does name the channels.
        var subscribed = await recorder.WaitFor(PNOperationType.PNSubscribeOperation, RecordTimeout, mark,
            call => call.Path.Contains(Resources.ChannelName, StringComparison.Ordinal)).ConfigureAwait(false);
        Assert.That(subscribed.Path, Does.Contain(Resources.ChannelName), "the subscribe did not name channelName");
        var subscribedSet = await recorder.WaitFor(PNOperationType.PNSubscribeOperation, RecordTimeout, mark,
            call => !call.Path.Contains(Resources.ChannelName, StringComparison.Ordinal)).ConfigureAwait(false);
        Assert.That(subscribedSet.Method, Is.EqualTo("GET"), "the subscription set handshake was not recorded");
        var left = await recorder.WaitFor(PNOperationType.Leave, RecordTimeout, mark,
            call => call.Path.Contains(Resources.ChannelName, StringComparison.Ordinal)).ConfigureAwait(false);
        Assert.That(left.Path, Does.Contain(Resources.ChannelName), "the leave did not name channelName");
        var leftSet = await recorder.WaitFor(PNOperationType.Leave, RecordTimeout, mark,
            call => call.Path.Contains(Resources.Channel1, StringComparison.Ordinal)).ConfigureAwait(false);
        Assert.That(leftSet.Path, Does.Contain(Resources.Channel1), "the leave of the subscription set did not name channel1");

        await Wait.Settled(
            () => Task.FromResult(pubnub.GetSubscribedChannels()),
            channels => !channels.Contains(Resources.ChannelName) && !channels.Contains(Resources.Channel1)
                && !channels.Contains(Resources.Channel2),
            "unsubscribe_new_basic_usage channel list").ConfigureAwait(false);
        await Wait.Settled(
            () => Task.FromResult(pubnub.GetSubscribedChannelGroups()),
            groups => !groups.Contains(Resources.ChannelGroup1) && !groups.Contains(Resources.ChannelGroup2),
            "unsubscribe_new_basic_usage group list").ConfigureAwait(false);
    }

    [Test]
    public async Task UnsubscribeAllNewBasicUsage()
    {
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.unsubscribe_all_new_basic_usage
        Subscription subscription1 = pubnub.Channel("channelName").Subscription();

        SubscriptionSet subscriptionSet = pubnub.SubscriptionSet(
            new string[] { "channel1", "channel2" },
            new string[] { "channel_group_1", "channel_group_2" },
            SubscriptionOptions.ReceivePresenceEvents
        );

        subscription1.Subscribe<object>();
        subscriptionSet.Subscribe<object>();

        pubnub.UnsubscribeAll<object>();
        // snippet.end

        // The recorder shows the subscribe and the leave of the sample. The handshake of the subscription set carries its
        // channel groups in the query string, so its path shows no channel names. Its leave does name the channels.
        var subscribed = await recorder.WaitFor(PNOperationType.PNSubscribeOperation, RecordTimeout, mark,
            call => call.Path.Contains(Resources.ChannelName, StringComparison.Ordinal)).ConfigureAwait(false);
        Assert.That(subscribed.Path, Does.Contain(Resources.ChannelName), "the subscribe did not name channelName");
        var subscribedSet = await recorder.WaitFor(PNOperationType.PNSubscribeOperation, RecordTimeout, mark,
            call => !call.Path.Contains(Resources.ChannelName, StringComparison.Ordinal)).ConfigureAwait(false);
        Assert.That(subscribedSet.Method, Is.EqualTo("GET"), "the subscription set handshake was not recorded");
        var left = await recorder.WaitFor(PNOperationType.Leave, RecordTimeout, mark,
            call => call.Path.Contains(Resources.ChannelName, StringComparison.Ordinal)).ConfigureAwait(false);
        Assert.That(left.Path, Does.Contain(Resources.ChannelName), "the leave did not name channelName");
        var leftSet = await recorder.WaitFor(PNOperationType.Leave, RecordTimeout, mark,
            call => call.Path.Contains(Resources.Channel1, StringComparison.Ordinal)).ConfigureAwait(false);
        Assert.That(leftSet.Path, Does.Contain(Resources.Channel1), "the leave of the subscription set did not name channel1");

        await Wait.Settled(
            () => Task.FromResult(pubnub.GetSubscribedChannels()),
            channels => channels.Count == 0,
            "unsubscribe_all_new_basic_usage channel list").ConfigureAwait(false);
    }

    [Test]
    public async Task CreateChannel()
    {
        var connected = Statuses.Connected(pubnub, new[] { Resources.ChannelName });

        // snippet.create_channel
        var channel = pubnub.Channel("channelName");
        
        SubscribeCallbackExt channelListener = new SubscribeCallbackExt(
            (pubnubObj, message) => { /*Message handling here*/ },
            (pubnubObj, presence) => { /*Presence handling here*/ },
            (pubnubObj, status) => { /*Status handling here*/  });
        
        channel.Subscription().AddListener(channelListener);
        channel.Subscription().Subscribe<object>();
        // snippet.end

        var status = await connected.ConfigureAwait(false);
        Assert.That(status.Error, Is.False, "the channelName subscription reported an error status");
        var watch = await Watch.Start(pubnub, new[] { Resources.ChannelName }).ConfigureAwait(false);
        var timetoken = await PublishFrom(DocsClients.Observer(Role.Open), Resources.ChannelName,
            new { text = "create_channel" }).ConfigureAwait(false);
        var received = await watch.NextMessage(message => message.Timetoken == timetoken).ConfigureAwait(false);
        Assert.That(received.Channel, Is.EqualTo(Resources.ChannelName), "the message is on another channel");
        watch.Stop();
    }

    [Test]
    public async Task CreateChannelGroup()
    {
        await CreateGroupWithChannels(Resources.ChannelGroupName, Resources.ChannelGroupMember).ConfigureAwait(false);
        var connected = Statuses.Connected(pubnub, Array.Empty<string>(), new[] { Resources.ChannelGroupName });

        // snippet.create_channel_group
        var channelGroup = pubnub.ChannelGroup("channelGroupName");
        
        SubscribeCallbackExt channelGroupListener = new SubscribeCallbackExt(
            (pubnubObj, message) => { /*Message handling here*/ },
            (pubnubObj, presence) => { /*Presence handling here*/ },
            (pubnubObj, status) => { /*Status handling here*/  });
        
        channelGroup.Subscription().AddListener(channelGroupListener);
        channelGroup.Subscription().Subscribe<object>();
        // snippet.end

        var status = await connected.ConfigureAwait(false);
        Assert.That(status.Error, Is.False, "the channel group subscription reported an error status");
        var watch = await Watch.Start(pubnub, Array.Empty<string>(), new[] { Resources.ChannelGroupName })
            .ConfigureAwait(false);
        var timetoken = await PublishFrom(DocsClients.Observer(Role.Open), Resources.ChannelGroupMember,
            new { text = "create_channel_group" }).ConfigureAwait(false);
        var received = await watch.NextMessage(message => message.Timetoken == timetoken).ConfigureAwait(false);
        Assert.That(received.Channel, Is.EqualTo(Resources.ChannelGroupMember), "the group did not deliver the member message");
        watch.Stop();
    }

    [Test]
    public async Task CreateChannelMetadata()
    {
        var connected = Statuses.Connected(pubnub, new[] { Resources.ChannelMetadataId });

        // snippet.create_channel_metadata
        var channelMetadata = pubnub.ChannelMetadata("channelMetadata");
        
        SubscribeCallbackExt channelMetadataListener = new SubscribeCallbackExt(
            (pubnubObj, message) => { /*Message handling here*/ },
            (pubnubObj, presence) => { /*Presence handling here*/ },
            (pubnubObj, status) => { /*Status handling here*/  });
        
        channelMetadata.Subscription().AddListener(channelMetadataListener);
        channelMetadata.Subscription().Subscribe<object>();
        // snippet.end

        var status = await connected.ConfigureAwait(false);
        Assert.That(status.Error, Is.False, "the channel metadata subscription reported an error status");
        var admin = DocsClients.Observer(Role.Open);
        Cleanup.AfterTest("remove the channel metadata", () => RemoveChannelMetadataAsync(admin));
        var watch = await Watch.Start(pubnub, new[] { Resources.ChannelMetadataId }).ConfigureAwait(false);
        var write = await admin.SetChannelMetadata().Channel(Resources.ChannelMetadataId)
            .Name("docs snippets channel").ExecuteAsync().ConfigureAwait(false);
        Assertions.NoError(write.Status, "set the channel metadata");
        var change = await watch.NextObjectEvent(
            evt => evt.Type == "channel" && evt.Channel == Resources.ChannelMetadataId).ConfigureAwait(false);
        Assert.That(change.Event, Is.EqualTo("set"), "the channel metadata change was not an update");
        watch.Stop();
    }

    [Test]
    public async Task CreateUserMetadata()
    {
        var connected = Statuses.Connected(pubnub, new[] { Resources.UserMetadataId });

        // snippet.create_user_metadata
        var userMetadata = pubnub.UserMetadata("userMetadata");
        
        SubscribeCallbackExt userMetadataListener = new SubscribeCallbackExt(
            (pubnubObj, message) => { /*Message handling here*/ },
            (pubnubObj, presence) => { /*Presence handling here*/ },
            (pubnubObj, status) => { /*Status handling here*/  });
        
        userMetadata.Subscription().AddListener(userMetadataListener);
        userMetadata.Subscription().Subscribe<object>();
        // snippet.end

        var status = await connected.ConfigureAwait(false);
        Assert.That(status.Error, Is.False, "the user metadata subscription reported an error status");
        var admin = DocsClients.Observer(Role.Open);
        Cleanup.AfterTest("remove the user metadata", () => RemoveUserMetadataAsync(admin));
        var watch = await Watch.Start(pubnub, new[] { Resources.UserMetadataId }).ConfigureAwait(false);
        var write = await admin.SetUuidMetadata().Uuid(Resources.UserMetadataId)
            .Name("docs snippets user").ExecuteAsync().ConfigureAwait(false);
        Assertions.NoError(write.Status, "set the user metadata");
        var change = await watch.NextObjectEvent(
            evt => evt.Type == "uuid" && evt.Channel == Resources.UserMetadataId).ConfigureAwait(false);
        Assert.That(change.Event, Is.EqualTo("set"), "the user metadata change was not an update");
        watch.Stop();
    }

    private static string? FirstLine(ConsoleCapture capture, string prefix)
    {
        return capture.Lines.FirstOrDefault(line => line.StartsWith(prefix, StringComparison.Ordinal));
    }

    /// <summary>Publishes a message from a client and returns the timetoken the server assigned.</summary>
    private static async Task<long> PublishFrom(Pubnub publisher, string channel, object message)
    {
        var publish = await publisher.Publish().Channel(channel).Message(message).ExecuteAsync().ConfigureAwait(false);
        Assertions.NoError(publish.Status, "publish to " + channel);
        return publish.Result.Timetoken;
    }

    /// <summary>Creates a channel group with the given channels, and registers its removal for the end of the test.</summary>
    private static async Task CreateGroupWithChannels(string group, params string[] channels)
    {
        var admin = DocsClients.Observer(Role.Open);
        var added = await Retry.Transient(
            () => admin.AddChannelsToChannelGroup().ChannelGroup(group).Channels(channels).ExecuteAsync(),
            "add channels to " + group).ConfigureAwait(false);
        Assertions.NoError(added.Status, "create channel group " + group);
        Func<Task<PNStatus?>> remove = () => DeleteGroupAsync(admin, group);
        Cleanup.AfterTest("delete channel group " + group, remove);
    }

    private static async Task<PNStatus?> DeleteGroupAsync(Pubnub admin, string group)
    {
        var deleted = await admin.DeleteChannelGroup().ChannelGroup(group).ExecuteAsync().ConfigureAwait(false);
        return deleted.Status;
    }

    private static async Task<PNStatus?> RemoveChannelMetadataAsync(Pubnub admin)
    {
        var removed = await admin.RemoveChannelMetadata().Channel(Resources.ChannelMetadataId)
            .ExecuteAsync().ConfigureAwait(false);
        return removed.Status;
    }

    private static async Task<PNStatus?> RemoveUserMetadataAsync(Pubnub admin)
    {
        var removed = await admin.RemoveUuidMetadata().Uuid(Resources.UserMetadataId)
            .ExecuteAsync().ConfigureAwait(false);
        return removed.Status;
    }

    [Test]
    public async Task MobilePushApns2CollapseExpiration()
    {
        var observer = DocsClients.Observer(Role.Open);
        var watch = await Watch.Start(observer, new[] { Resources.MyChannel }).ConfigureAwait(false);

        // snippet.mobile_push_apns2_collapse_expiration
        MobilePushHelper pushHelper = new MobilePushHelper()
            .PushTypeSupport(new PNPushType[] { PNPushType.APNS2, PNPushType.FCM })
            .Title("Game update")
            .Body("49ers touchdown")
            .Apns2Data(new List<Apns2Data>
            {
                new Apns2Data
                {
                    collapseId = "game-49ers",
                    expiration = "2026-12-31T23:59:59Z",
                    authMethod = APNS2AuthMethod.TOKEN,
                    targets = new List<PushTarget>
                    {
                        new PushTarget { topic = "com.example.app", environment = PubnubApi.Environment.Production }
                    }
                }
            });

        PNResult<PNPublishResult> response = await pubnub.Publish()
            .Channel("my_channel")
            .Message(pushHelper.GetPayload())
            .ExecuteAsync();

        if (response.Status.Error)
        {
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(response.Status));
        }
        else
        {
            Console.WriteLine($"Published with timetoken {response.Result.Timetoken}");
        }
        // snippet.end

        Assertions.NoError(response.Status, "mobile_push_apns2_collapse_expiration publish");
        Assertions.Timetoken(response.Result.Timetoken, "mobile_push_apns2_collapse_expiration publish");
        var received = await watch.NextMessage(
                message => observer.JsonPluggableLibrary.SerializeToJsonString(message.Message)
                    .Contains("game-49ers", StringComparison.Ordinal))
            .ConfigureAwait(false);
        watch.Stop();
        var json = observer.JsonPluggableLibrary.SerializeToJsonString(received.Message);
        Assert.That(json.Contains("\"pn_push\"", StringComparison.Ordinal), Is.True,
            "the subscriber received no pn_push list in the APNs payload");
        Assert.That(json.Contains("\"collapseId\":\"game-49ers\"", StringComparison.Ordinal), Is.True,
            "the subscriber received another collapse id");
        Assert.That(json.Contains("\"expiration\":\"2026-12-31T23:59:59Z\"", StringComparison.Ordinal), Is.True,
            "the subscriber received another expiration");
    }

    [Test]
    public async Task MessageTooLargeStatus()
    {
        using var capture = ConsoleCapture.Start();

        // snippet.message_too_large_status
        // About 40 KB of text: above the publish limit, below the SDK's 2 MiB local check
        string largeMessage = new string('x', 40 * 1024);

        PNResult<PNPublishResult> post = await pubnub.Publish()
            .Channel("my_channel")
            .Message(largeMessage)
            .UsePOST(true)
            .ExecuteAsync();

        PNResult<PNPublishResult> get = await pubnub.Publish()
            .Channel("my_channel")
            .Message(largeMessage)
            .UsePOST(false)
            .ExecuteAsync();

        Console.WriteLine($"POST: status {post.Status.StatusCode}, category {post.Status.Category}");
        Console.WriteLine($"GET: status {get.Status.StatusCode}, category {get.Status.Category}");
        // snippet.end

        // Pinned behavior, observed live: the service answers both the 40 KiB POST and the 40 KiB GET with HTTP 400, not
        // the 413 and 414 the draft expected. Both print the unknown category, which the SDK gives a 400 without a known
        // category. The draft's status codes are wrong for this keyset (see the report).
        Assert.That(post.Status.Error, Is.True, "the oversized POST publish was not refused");
        Assert.That(post.Status.StatusCode, Is.EqualTo(400), "the oversized POST publish was not answered with 400");
        Assert.That(get.Status.Error, Is.True, "the oversized GET publish was not refused");
        Assert.That(get.Status.StatusCode, Is.EqualTo(400), "the oversized GET publish was not answered with 400");
        Assert.That(capture.Lines, Does.Contain("POST: status 400, category PNUnknownCategory"),
            "the sample printed no POST line for the 400");
        Assert.That(capture.Lines, Does.Contain("GET: status 400, category PNUnknownCategory"),
            "the sample printed no GET line for the 400");
    }

    [Test]
    public async Task SubscriptionSetFromTwoSets()
    {
        using var capture = ConsoleCapture.Start();
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // Pinned failure, observed live: on a client that has never subscribed, GetSubscribedChannels throws a
        // NullReferenceException (src/Api/PubnubApi/Pubnub.cs:695, the event engine exists after the first subscribe). The
        // sample's last line is that call, so the region throws after the two local lines print. The exception is recorded
        // here and the live copy below shows the call after a subscription.
        Exception? thrown = null;
        try
        {
        // snippet.subscription_set_from_two_sets
        SubscriptionSet first = pubnub.SubscriptionSet(new string[] { "channel-a" });
        SubscriptionSet second = pubnub.SubscriptionSet(new string[] { "channel-b" });

        // Adding and removing sets only changes the local channel lists
        first.Add(second);
        Console.WriteLine($"After add: {string.Join(", ", first.ChannelNames)}");

        first.Remove(second);
        Console.WriteLine($"After remove: {string.Join(", ", first.ChannelNames)}");

        // Nothing is subscribed by these calls
        Console.WriteLine($"Subscribed channels: {pubnub.GetSubscribedChannels().Count}");
        // snippet.end
        }
        catch (Exception ex)
        {
            thrown = ex;
        }

        Assert.That(thrown, Is.InstanceOf<NullReferenceException>(),
            "subscription_set_from_two_sets did not throw the NullReferenceException of GetSubscribedChannels");
        Assert.That(capture.Lines, Does.Contain("After add: channel-a, channel-b"),
            "the add did not merge the channel of the second set");
        Assert.That(capture.Lines, Does.Contain("After remove: channel-a"),
            "the remove did not take the channel of the second set away");
        Assert.That(capture.Lines.Any(line => line.StartsWith("Subscribed channels: ", StringComparison.Ordinal)), Is.False,
            "the count line printed although GetSubscribedChannels should throw on a fresh client");
        Assert.That(recorder.Calls.Skip(mark).Any(), Is.False, "the local calls sent a request");

        // The live copy: after a subscription the call no longer throws. Observed live: it returns an empty list although
        // the client is subscribed to channel1 (the Watch reaches connected), so the list is pinned as observed and flagged
        // as an SDK finding in the report rather than asserted as the channel list.
        var watch = await Watch.Start(pubnub, new[] { Resources.Channel1 }).ConfigureAwait(false);
        var subscribed = pubnub.GetSubscribedChannels();
        watch.Stop();
        Assert.That(subscribed, Is.Empty,
            "GetSubscribedChannels returned channels after a subscription; the pinned empty list needs review");
    }

    /// <summary>The messages of the sample channel with a timetoken after the given one. The channel is cleaned before each run.</summary>
    private static async Task<List<PNHistoryItemResult>> HistorySince(Pubnub client, long since)
    {
        var history = await client.FetchHistory()
            .Channels(new[] { Resources.SuchChannel })
            .IncludeMeta(true)
            .ExecuteAsync()
            .ConfigureAwait(false);
        if (history.Status.Error)
        {
            throw new InvalidOperationException(
                $"fetch history failed: category {history.Status.Category}, status {history.Status.StatusCode}");
        }

        var messages = history.Result?.Messages;
        if (messages == null || !messages.TryGetValue(Resources.SuchChannel, out var items))
        {
            return new List<PNHistoryItemResult>();
        }

        return items.Where(item => item.Timetoken > since).ToList();
    }

    private static bool IsPublishedSample(Pubnub client, PNHistoryItemResult item)
    {
        var entry = client.JsonPluggableLibrary.SerializeToJsonString(item.Entry);
        return entry.Contains("hello", StringComparison.Ordinal) && entry.Contains("there", StringComparison.Ordinal);
    }
}

/// <summary>
/// Live tests of the DataSync docs samples. The keyset of the DataSync role requires a token (Access Manager is on),
/// so the setup grants one for the product channel with the server client and gives it to the sample's client. The
/// server client writes the product and removes it again in the test's cleanup.
/// </summary>
public class PublishSubscribeDataSyncDocsTests : DocsSnippetTest
{
    private static readonly TimeSpan ReceiveTimeout = TimeSpan.FromSeconds(30);

    private static Pubnub pubnub = null!;
    private static Pubnub server = null!;
    private static string token = string.Empty;

    [SetUp]
    public async Task SetUp()
    {
        server = DocsClients.Server(Role.DataSync);
        token = await GrantSneakerToken(server).ConfigureAwait(false);
        pubnub = DocsClients.Recording(Role.DataSync);
        pubnub.SetAuthToken(token);
        await CreateSneaker().ConfigureAwait(false);
    }

    [Test]
    public async Task AddDataSyncListener()
    {
        var connected = Statuses.Connected(pubnub, new[] { Resources.SneakerProduct });

        // snippet.add_datasync_listener
        // Using SubscribeCallbackExt
        Subscription subscription = pubnub.Channel("product-sneaker-42").Subscription();

        var listener = new SubscribeCallbackExt(
            (Pubnub pn, PNDataSyncEventResult dataSyncEvent) => { /* handle event */ },
            (Pubnub pn, PNStatus status) => { /* handle status */ });

        subscription.AddListener(listener);
        // snippet.end

        subscription.Subscribe<object>();
        var status = await connected.ConfigureAwait(false);
        Assert.That(status.Error, Is.False, "the product subscription reported an error status");
        Assert.That(pubnub.GetSubscribedChannels(), Does.Contain(Resources.SneakerProduct),
            "the product channel is not subscribed");
    }

    [Test]
    public async Task HandleDataSyncEvent()
    {
        using var capture = ConsoleCapture.Start();
        var connected = Statuses.Connected(pubnub, new[] { Resources.SneakerProduct });

#nullable disable
        // snippet.handle_datasync_event
        // Subscribe to the object's id channel and attach the listener
        const string objectId = "product-sneaker-42";
        Channel channel = pubnub.Channel(objectId);
        Subscription subscription = channel.Subscription();

        var listener = new SubscribeCallbackExt(
            (Pubnub pn, PNDataSyncEventResult dataSyncEvent) =>
            {
                // This channel can also receive relationship events and events about
                // connected entities. Only handle events for the observed product.
                string changedId = dataSyncEvent.Event == "delete"
                    ? dataSyncEvent.Id
                    : dataSyncEvent.EntityData?.Id;

                if (dataSyncEvent.Type != "entity" || changedId != objectId)
                {
                    return;
                }

                switch (dataSyncEvent.Event)
                {
                    case "create":
                        Console.WriteLine("Product created: " + changedId);
                        break;
                    case "update":
                        Dictionary<string, object> payload = dataSyncEvent.EntityData?.Payload;
                        if (payload != null && payload.TryGetValue("price", out object price))
                        {
                            Console.WriteLine("New price: " + price);
                        }
                        break;
                    case "delete":
                        Console.WriteLine("Product deleted: " + changedId);
                        break;
                }
            },
            (Pubnub pn, PNStatus status) => { /* handle status */ });

        subscription.AddListener(listener);
        subscription.Subscribe<object>();
        // snippet.end
#nullable restore

        var status = await connected.ConfigureAwait(false);
        Assert.That(status.Error, Is.False, "the product subscription reported an error status");

        await SetSneakerPrice(999).ConfigureAwait(false);
        // The baseline update of the setup (price 100) can arrive late, so the test waits for the update it made.
        var priceLine = await Wait.Eventually(
            () => Task.FromResult(capture.Lines.Contains("New price: 999")),
            found => found,
            "handle_datasync_event price line",
            timeout: ReceiveTimeout).ConfigureAwait(false);
        Assert.That(priceLine, Is.True, "the update did not print the new price");

        var deleteStatus = await DeleteSneakerAsync(server).ConfigureAwait(false);
        Assertions.NoError(deleteStatus, "delete the sneaker product");
        var deletedLine = await Wait.Eventually(
            () => Task.FromResult(FirstLine(capture, "Product deleted: ")),
            line => line != null,
            "handle_datasync_event delete line",
            timeout: ReceiveTimeout).ConfigureAwait(false);
        Assert.That(deletedLine, Is.EqualTo("Product deleted: " + Resources.SneakerProduct),
            "the delete did not print the product id");
    }

    [Test]
    public async Task DataSyncLocalCopySync()
    {
        using var capture = ConsoleCapture.Start();
        var observer = DocsClients.Observer(Role.DataSync, Resources.DefaultUser);
        observer.SetAuthToken(token);
        var watch = await Watch.Start(observer, new[] { Resources.SneakerProduct }).ConfigureAwait(false);

#nullable disable
        // snippet.datasync_local_copy_sync
        PNDataSyncEntityResult localCopy = null;

        async void RefreshLocalCopy()
        {
            PNResult<PNDataSyncEntityResult> response = await pubnub.DataSync.GetEntity(new GetEntityParameters
            {
                Id = "product-sneaker-42",
            });

            if (!response.Status.Error)
            {
                localCopy = response.Result;
            }
            else
            {
                Console.WriteLine("refresh failed: " + response.Status.ErrorData?.Information);
            }
        }

        void ApplyEvent(PNDataSyncEventResult dataSyncEvent)
        {
            const string objectId = "product-sneaker-42";

            // This channel can also receive relationship events and events about
            // connected entities. Only apply events for the fetched entity.
            // `Product` is a class of your own, so its events report Type "entity".
            // A built-in user, channel, or membership reports "user", "channel", or "membership".
            if (dataSyncEvent.Type != "entity")
            {
                return;
            }

            if (dataSyncEvent.Event == "delete")
            {
                if (dataSyncEvent.Id != objectId)
                {
                    return;
                }

                localCopy = null;
                return;
            }

            PNDataSyncEntityResult changedEntity = dataSyncEvent.EntityData;
            if (changedEntity == null || changedEntity.Id != objectId)
            {
                return;
            }

            // Skip events that are older than what you already have.
            if (localCopy != null && string.CompareOrdinal(changedEntity.UpdatedAt, localCopy.UpdatedAt) <= 0)
            {
                return;
            }

            localCopy = changedEntity;
        }
        // snippet.end
#nullable restore

        // A refresh the service refuses prints the failure line and leaves the local copy empty. The token is replaced
        // for this refresh only, and the granted token is set again before the refresh that succeeds.
        pubnub.SetAuthToken("not-a-granted-token");
        RefreshLocalCopy();
        var failure = await Wait.Eventually(
            () => Task.FromResult(FirstLine(capture, "refresh failed: ")),
            line => line != null,
            "datasync_local_copy_sync refresh failure line",
            timeout: ReceiveTimeout).ConfigureAwait(false);
        Assert.That(failure, Does.StartWith("refresh failed: "), "the refused refresh printed no failure line");
        Assert.That(localCopy, Is.Null, "the refused refresh changed the local copy");
        pubnub.SetAuthToken(token);

        RefreshLocalCopy();
        var initial = await Wait.Eventually(
            () => Task.FromResult(localCopy),
            copy => copy != null,
            "the local copy after the first refresh",
            timeout: ReceiveTimeout).ConfigureAwait(false);
        Assert.That(initial?.Id, Is.EqualTo(Resources.SneakerProduct), "the local copy is another product");
        Assert.That(initial?.Payload?["price"]?.ToString(), Is.EqualTo("100"), "the local copy has another price");

        await SetSneakerPrice(555).ConfigureAwait(false);
        // The baseline update of the setup (price 100) can arrive late, so the test waits for the update it made.
        var change = await watch.NextDataSyncEvent(
            evt => evt.Type == "entity" && evt.Event == "update" && evt.EntityData?.Id == Resources.SneakerProduct
                && evt.EntityData?.Payload?["price"]?.ToString() == "555")
            .ConfigureAwait(false);
        ApplyEvent(change);
        Assert.That(localCopy?.Payload?["price"]?.ToString(), Is.EqualTo("555"),
            "the update event did not reach the local copy");
        watch.Stop();
    }

    private static async Task<string> GrantSneakerToken(Pubnub grantor)
    {
        // The channel grant lets the client subscribe to the product. The DataSync entity grant lets it read the product.
        var resources = new PNTokenResources
        {
            Channels = new Dictionary<string, PNTokenAuthValues>
            {
                { Resources.SneakerProduct, new PNTokenAuthValues { Read = true, Write = true } },
            },
            DataSync = new PNDataSyncTokenScopes
            {
                Entities = new Dictionary<string, PNTokenAuthValues>
                {
                    { Resources.SneakerProduct, new PNTokenAuthValues { Get = true } },
                },
                Relationships = new Dictionary<string, PNTokenAuthValues>(),
                Memberships = new Dictionary<string, PNTokenAuthValues>(),
            },
        };
        var granted = await Retry.Transient(
            () => grantor.GrantToken().TTL(15).AuthorizedUuid(Resources.DefaultUser).Resources(resources).ExecuteAsync(),
            "grant the sneaker token").ConfigureAwait(false);
        Assertions.NoError(granted.Status, "grant the sneaker token");
        return granted.Result.Token;
    }

    /// <summary>Creates the product, or reads it back when an earlier attempt already created it, and sets its baseline.</summary>
    private static async Task CreateSneaker()
    {
        var created = await Retry.CreateWithRunUniqueId(
            () => server.DataSync.CreateEntity(new CreateEntityParameters
            {
                Id = Resources.SneakerProduct,
                EntityClass = "product",
                EntityClassVersion = 1,
                Payload = SneakerPayload(100),
            }),
            () => server.DataSync.GetEntity(new GetEntityParameters { Id = Resources.SneakerProduct }),
            "create the sneaker product").ConfigureAwait(false);
        Assertions.NoError(created.Status, "create the sneaker product");
        Func<Task<PNStatus?>> remove = () => DeleteSneakerAsync(server);
        Cleanup.AfterTest("delete the sneaker product", remove);
        await SetSneakerPrice(100).ConfigureAwait(false);
    }

    private static async Task SetSneakerPrice(int price)
    {
        var set = await server.DataSync.SetEntity(new SetEntityParameters
        {
            Id = Resources.SneakerProduct,
            EntityClass = "product",
            EntityClassVersion = 1,
            Payload = SneakerPayload(price),
        }).ConfigureAwait(false);
        Assertions.NoError(set.Status, "set the sneaker price");
    }

    private static async Task<PNStatus?> DeleteSneakerAsync(Pubnub admin)
    {
        var deleted = await admin.DataSync.DeleteEntity(new DeleteEntityParameters { Id = Resources.SneakerProduct })
            .ConfigureAwait(false);
        return deleted.Status;
    }

    private static Dictionary<string, object> SneakerPayload(int price)
    {
        return new Dictionary<string, object>
        {
            { "name", "Sneaker" },
            { "price", price },
            { "stock", 3 },
        };
    }

    private static string? FirstLine(ConsoleCapture capture, string prefix)
    {
        return capture.Lines.FirstOrDefault(line => line.StartsWith(prefix, StringComparison.Ordinal));
    }
}

/// <summary>
/// Live tests of the publish error sample. The Pam keyset has Access Manager on, so the access denied step needs a token
/// that grants the sample channel and not the secure channel. The server client grants that token. The sample's client
/// has no secret key, the client a reader has, so the service's answer is the one a reader gets.
/// </summary>
public class PublishSubscribeAccessDocsTests : DocsSnippetTest
{
    private static readonly TimeSpan RecordTimeout = TimeSpan.FromSeconds(15);

    private static Pubnub pubnub = null!;

    [SetUp]
    public async Task SetUp()
    {
        var server = DocsClients.Server(Role.Pam);
        var resources = new PNTokenResources
        {
            Channels = new Dictionary<string, PNTokenAuthValues>
            {
                { Resources.MyChannel, new PNTokenAuthValues { Read = true, Write = true } },
            },
        };
        var granted = await Retry.Transient(
            () => server.GrantToken().TTL(15).AuthorizedUuid(Resources.DefaultUser).Resources(resources).ExecuteAsync(),
            "grant the publish error token").ConfigureAwait(false);
        Assertions.NoError(granted.Status, "grant the publish error token");
        pubnub = DocsClients.Recording(Role.Pam);
        pubnub.SetAuthToken(granted.Result.Token);
    }

    [Test]
    public async Task PublishHandleErrors()
    {
        using var capture = ConsoleCapture.Start();
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.publish_handle_errors
        static void LogPublishResult(PNResult<PNPublishResult> response)
        {
            PNStatus status = response.Status;
            if (!status.Error)
            {
                Console.WriteLine($"Success: timetoken {response.Result.Timetoken}, status {status.StatusCode}");
            }
            else if (status.Category == PNStatusCategory.PNAccessDeniedCategory)
            {
                Console.WriteLine($"Access denied ({status.StatusCode}): {status.ErrorData.Information}");
            }
            else if (status.Category == PNStatusCategory.PNNetworkIssuesCategory)
            {
                Console.WriteLine($"Network failure: {status.ErrorData.Information}");
            }
            else
            {
                Console.WriteLine($"Error ({status.Category}): {status.ErrorData?.Information}");
            }
        }

        // Success on an open channel
        LogPublishResult(await pubnub.Publish().Channel("my_channel").Message("hello").ExecuteAsync());

        // Access denied on a secured channel (Access Manager keyset only)
        LogPublishResult(await pubnub.Publish().Channel("secure-channel").Message("hello").ExecuteAsync());

        // Validation: an empty channel name returns an error status
        LogPublishResult(await pubnub.Publish().Channel("").Message("hello").ExecuteAsync());
        // snippet.end

        // The network failure row. A listener that is stopped at once leaves a port that refuses connections, and a client
        // with that origin gets the network failure. The sample's function prints the row, so the sample text is unchanged.
        var probe = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        probe.Start();
        var refusedPort = ((System.Net.IPEndPoint)probe.LocalEndpoint).Port;
        probe.Stop();
        var unreachable = DocsClients.Recording(Role.Pam, Resources.DefaultUser, config =>
        {
            config.Secure = false;
            config.Origin = "127.0.0.1:" + refusedPort;
        });
        LogPublishResult(await unreachable.Publish().Channel(Resources.MyChannel).Message("hello")
            .ExecuteAsync().ConfigureAwait(false));

        var secureCall = await recorder
            .WaitFor(PNOperationType.PNPublishOperation, RecordTimeout, mark,
                call => call.Path.Contains("/secure-channel/", StringComparison.Ordinal))
            .ConfigureAwait(false);
        Assert.That(secureCall.StatusCode, Is.EqualTo(403),
            "the publish to the secure channel with the sample token was not refused with 403");
        Assert.That(capture.Lines, Has.Count.EqualTo(4), "publish_handle_errors did not print four lines");
        Assert.That(Regex.IsMatch(capture.Lines[0], @"^Success: timetoken \d{17}, status 200$"), Is.True,
            "publish_handle_errors printed no success line for the granted channel");
        Assert.That(capture.Lines[1].StartsWith("Access denied (403): ", StringComparison.Ordinal), Is.True,
            "publish_handle_errors printed no access denied line for the secure channel");
        Assert.That(capture.Lines[2].StartsWith("Error (", StringComparison.Ordinal), Is.True,
            "publish_handle_errors printed no error line for the empty channel");
        // Pinned behavior, observed live: the refused connection is reported as PNUnknownCategory, not as the network
        // issues category, so the sample's network branch does not run and the line takes the generic error form. The
        // message names the refused connection (SDK finding in the report).
        Assert.That(capture.Lines[3].StartsWith("Error (PNUnknownCategory): ", StringComparison.Ordinal), Is.True,
            "publish_handle_errors printed no PNUnknownCategory line for the refused origin");
        Assert.That(capture.Lines[3], Does.Contain("Connection refused"),
            "the refused origin line does not name the refused connection");
    }
}
