// snippet.using
using PubnubApi;

// snippet.end
using NUnit.Framework;
using PubnubApi.DocsSnippets.Support;

namespace PubnubApi.DocsSnippets.Live.Presence;

/// <summary>
/// Live tests of the presence and presence state docs samples (src/PubnubApi.Snippets/Presence/PresenceSample.cs).
/// The text between a start marker and its end marker is the published sample. The arrangement is above it and the
/// assertions below it. The static pubnub field is the recording client of the open keyset, assigned in SetUp, so the
/// samples that use the shared client send their requests with the live keys.
/// </summary>
public class PresenceDocsTests : DocsSnippetTest
{
    private static readonly TimeSpan RecordTimeout = TimeSpan.FromSeconds(15);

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
    public async Task HereNowBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        var recorder = DocsClients.RecorderOf(pubnub);
        var reader = DocsClients.Observer(Role.Open);
        var occupantClient = DocsClients.Observer(Role.Open, Resources.PresenceOccupant);
        var presence = await JoinAsync(occupantClient, Resources.PresenceOccupant, Resources.CoolChannel)
            .ConfigureAwait(false);
        await WaitForOccupantAsync(reader, Resources.CoolChannel, Resources.PresenceOccupant).ConfigureAwait(false);
        var mark = recorder.Mark();

        // snippet.here_now_basic_usage
        try
        {
            PNResult<PNHereNowResult> herenowResponse = await pubnub.HereNow()
                .Channels(new string[] { "coolChannel", "coolChannel2" })
                .IncludeUUIDs(true)
                .ExecuteAsync();

            PNHereNowResult herenowResult = herenowResponse.Result;
            PNStatus status = herenowResponse.Status;

            if (!status.Error && herenowResult != null)
            {
                foreach (KeyValuePair<string, PNHereNowChannelData> channelData in herenowResult.Channels)
                {
                    Console.WriteLine("---");
                    Console.WriteLine("Channel: " + channelData.Value.ChannelName);
                    Console.WriteLine("Occupancy: " + channelData.Value.Occupancy);

                    if (channelData.Value.Occupants != null)
                    {
                        foreach (var occupant in channelData.Value.Occupants)
                        {
                            Console.WriteLine($"UUID: {occupant.Uuid}");
                            Console.WriteLine($"State: {(occupant.State != null ? pubnub.JsonPluggableLibrary.SerializeToJsonString(occupant.State) : "No state")}");
                        }
                    }
                }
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

        var hereNowCall = await recorder
            .WaitFor(PNOperationType.PNHereNowOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(hereNowCall, "here_now_basic_usage here now");
        Assertions.NoErrorPrinted(capture, "Error occurred", "Request cannot be executed");
        Assert.That(capture.Lines.Contains("Channel: " + Resources.CoolChannel), Is.True,
            "here_now_basic_usage printed no line for the channel");
        Assert.That(capture.Lines.Contains("Occupancy: 1"), Is.True,
            "here_now_basic_usage printed no occupancy of 1");
        Assert.That(capture.Lines.Contains("UUID: " + Resources.PresenceOccupant), Is.True,
            "here_now_basic_usage printed no line for the present user");
        Assert.That(capture.Lines.Contains("State: No state"), Is.True,
            "here_now_basic_usage printed a state for a user that set none");
        presence.Stop();
    }

    [Test]
    public async Task HereNowSynchronous()
    {
        // Pinned failure. The sample formats the occupant state with "state:{1}" and one argument, so string.Format
        // throws a FormatException for every occupant, with or without state. The callback runs in a continuation that
        // the SDK does not observe, so nothing is printed and nothing is thrown to the test. The reader sees the lines
        // up to the uuid line and no state line. The exception type is not observable from the test.
        using var capture = ConsoleCapture.Start();
        var recorder = DocsClients.RecorderOf(pubnub);
        var reader = DocsClients.Observer(Role.Open);
        var occupantClient = DocsClients.Observer(Role.Open, Resources.PresenceOccupant);
        var presence = await JoinAsync(occupantClient, Resources.PresenceOccupant, Resources.CoolChannel)
            .ConfigureAwait(false);
        await WaitForOccupantAsync(reader, Resources.CoolChannel, Resources.PresenceOccupant).ConfigureAwait(false);
        var mark = recorder.Mark();

        // snippet.here_now_synchronous
        pubnub.HereNow()
            // tailor the next two lines to example
            .Channels(new string[] {
                "coolChannel",
                "coolChannel2"
                })
            .IncludeUUIDs(true)
            .Execute(new PNHereNowResultEx(
                (result, status) => {
                    if (status.Error) {
                        // handle error
                        return;
                    }

                    if (result.Channels != null && result.Channels.Count > 0) {
                        foreach (KeyValuePair<string, PNHereNowChannelData> kvp in result.Channels) {
                            PNHereNowChannelData channelData = kvp.Value;
                            Console.WriteLine("---");
                            Console.WriteLine("channel:" + channelData.ChannelName);
                            Console.WriteLine("occupancy:" + channelData.Occupancy);
                            Console.WriteLine("Occupants:");
                            if (channelData.Occupants != null && channelData.Occupants.Count > 0) {
                                for (int index = 0; index < channelData.Occupants.Count; index++) {
                                    PNHereNowOccupantData occupant = channelData.Occupants[index];
                                    Console.WriteLine(string.Format("uuid: {0}", occupant.Uuid));
                                    Console.WriteLine(string.Format("state:{1}", (occupant.State != null) ?
                                    pubnub.JsonPluggableLibrary.SerializeToJsonString(occupant.State) : ""));
                                }
                            }
                        }
                    }
                }
            ));
        // snippet.end

        var hereNowCall = await recorder
            .WaitFor(PNOperationType.PNHereNowOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(hereNowCall, "here_now_synchronous here now");
        var uuidLine = await Wait.Eventually(
            () => Task.FromResult(FirstLine(capture, "uuid: ")),
            line => line != null,
            "here_now_synchronous uuid line").ConfigureAwait(false);
        Assert.That(uuidLine, Is.EqualTo("uuid: " + Resources.PresenceOccupant),
            "here_now_synchronous printed no uuid line for the present user");
        Assert.That(capture.Lines.Contains("channel:" + Resources.CoolChannel), Is.True,
            "here_now_synchronous printed no channel line before the failure");
        Assert.That(capture.Lines.Contains("occupancy:1"), Is.True,
            "here_now_synchronous printed no occupancy line before the failure");
        // The callback stops at the format call, so no state line follows the uuid line. The wait only proves that absence.
        await Wait.SleepToProveAbsence(TimeSpan.FromSeconds(3)).ConfigureAwait(false);
        Assert.That(capture.Lines.Any(line => line.StartsWith("state:", StringComparison.Ordinal)), Is.False,
            "here_now_synchronous printed a state line, so the format failure does not happen");
        presence.Stop();
    }

    [Test]
    public async Task HereNowReturningState()
    {
        var recorder = DocsClients.RecorderOf(pubnub);
        var reader = DocsClients.Observer(Role.Open);
        var occupantClient = DocsClients.Observer(Role.Open, Resources.PresenceOccupant);
        var presence = await JoinAsync(occupantClient, Resources.PresenceOccupant, Resources.MyChannel)
            .ConfigureAwait(false);
        await occupantClient.SetPresenceState()
            .Channels(new[] { Resources.MyChannel })
            .State(new Dictionary<string, object> { { "age", 20 } })
            .ExecuteAsync()
            .ConfigureAwait(false);
        await WaitForOccupantStateAsync(reader, Resources.MyChannel, Resources.PresenceOccupant, "\"age\":20")
            .ConfigureAwait(false);
        var mark = recorder.Mark();

        // snippet.here_now_returning_state
        PNResult<PNHereNowResult> herenowResponse = await pubnub.HereNow()
            .Channels(new string[] {
                // who is present on those channels?
                "my_channel"
            })
            .IncludeState(true) // include state with request (false by default)
            .IncludeUUIDs(true) // if false, only shows occupancy count
            .ExecuteAsync();

        PNHereNowResult herenowResult = herenowResponse.Result;
        PNStatus status = herenowResponse.Status;
        //handle it
        // snippet.end

        var hereNowCall = await recorder
            .WaitFor(PNOperationType.PNHereNowOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(hereNowCall, "here_now_returning_state here now");
        Assertions.NoError(status, "here_now_returning_state here now");
        Assert.That(herenowResult.Channels.TryGetValue(Resources.MyChannel, out var channelData), Is.True,
            "here_now_returning_state returned no entry for the channel");
        var occupantData = channelData!.Occupants.FirstOrDefault(item => item.Uuid == Resources.PresenceOccupant);
        Assert.That(occupantData, Is.Not.Null, "here_now_returning_state returned no occupant for the present user");
        var state = pubnub.JsonPluggableLibrary.SerializeToJsonString(occupantData!.State);
        Assert.That(state.Contains("\"age\":20"), Is.True,
            "here_now_returning_state returned no state for the present user");
        presence.Stop();
    }

    [Test]
    public async Task HereNowReturnOccupancyOnly()
    {
        var recorder = DocsClients.RecorderOf(pubnub);
        var reader = DocsClients.Observer(Role.Open);
        var occupantClient = DocsClients.Observer(Role.Open, Resources.PresenceOccupant);
        var presence = await JoinAsync(occupantClient, Resources.PresenceOccupant, Resources.MyChannel)
            .ConfigureAwait(false);
        await WaitForOccupantAsync(reader, Resources.MyChannel, Resources.PresenceOccupant).ConfigureAwait(false);
        var mark = recorder.Mark();

        // snippet.here_now_return_occupancy_only
        PNResult<PNHereNowResult> herenowResponse = await pubnub.HereNow()
            .Channels(new string[] {
                    // who is present on those channels?
                "my_channel"
            })
            .IncludeState(false) // include state with request (false by default)
            .IncludeUUIDs(false) // if false, only shows occupancy count
            .ExecuteAsync();

        PNHereNowResult herenowResult = herenowResponse.Result;
        PNStatus status = herenowResponse.Status;
        //handle it
        // snippet.end

        var hereNowCall = await recorder
            .WaitFor(PNOperationType.PNHereNowOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(hereNowCall, "here_now_return_occupancy_only here now");
        Assertions.NoError(status, "here_now_return_occupancy_only here now");
        Assert.That(herenowResult.Channels.TryGetValue(Resources.MyChannel, out var channelData), Is.True,
            "here_now_return_occupancy_only returned no entry for the channel");
        Assert.That(channelData!.Occupancy, Is.GreaterThanOrEqualTo(1),
            "here_now_return_occupancy_only counted no occupant of the channel");
        Assert.That(channelData!.Occupants, Is.Empty,
            "here_now_return_occupancy_only listed user ids although IncludeUUIDs was false");
        presence.Stop();
    }

    [Test]
    public async Task WhereNowBasicUsage()
    {
        var recorder = DocsClients.RecorderOf(pubnub);
        var reader = DocsClients.Observer(Role.Open);
        var watch = await JoinAsync(pubnub, Resources.DefaultUser, Resources.WhereNowChannel).ConfigureAwait(false);
        await WaitForWhereNowAsync(reader, Resources.DefaultUser, Resources.WhereNowChannel).ConfigureAwait(false);
        var mark = recorder.Mark();

        // snippet.where_now_basic_usage
        PNResult<PNWhereNowResult> wherenowResponse = await pubnub.WhereNow()
            .ExecuteAsync();

        PNWhereNowResult wherenowResult = wherenowResponse.Result;
        PNStatus status = wherenowResponse.Status;
        // returns a pojo with channels
        // channel groups which I am part of.
        // snippet.end

        var whereNowCall = await recorder
            .WaitFor(PNOperationType.PNWhereNowOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(whereNowCall, "where_now_basic_usage where now");
        Assertions.NoError(status, "where_now_basic_usage where now");
        Assert.That(wherenowResult.Channels, Does.Contain(Resources.WhereNowChannel),
            "where_now_basic_usage did not list the channel the client subscribes to");
        watch.Stop();
    }

    [Test]
    public async Task WhereNowSynchronous()
    {
        // The callback body is empty in the sample, so the result is not observable. The test proves that the request
        // was sent for the client's own user id and answered with 2xx. Nothing stronger can be seen without a change
        // to the published text.
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.where_now_synchronous
        pubnub.WhereNow()
            .Execute(new PNWhereNowResultExt(
                (result, status) => {
                    // returns a pojo with channels
                    // channel groups which I am part of.
                }
            ));
        // snippet.end

        var whereNowCall = await recorder
            .WaitFor(PNOperationType.PNWhereNowOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(whereNowCall, "where_now_synchronous where now");
        Assert.That(whereNowCall.Path.Contains("/uuid/" + Resources.DefaultUser), Is.True,
            "where_now_synchronous did not ask for the own user id");
    }

    [Test]
    public async Task WhereNowOtherUuid()
    {
        var recorder = DocsClients.RecorderOf(pubnub);
        var reader = DocsClients.Observer(Role.Open);
        var otherClient = DocsClients.Observer(Role.Open, Resources.SomeOtherUuid);
        var watch = await JoinAsync(otherClient, Resources.SomeOtherUuid, Resources.WhereNowChannel)
            .ConfigureAwait(false);
        await WaitForWhereNowAsync(reader, Resources.SomeOtherUuid, Resources.WhereNowChannel).ConfigureAwait(false);
        var mark = recorder.Mark();

        // snippet.where_now_other_uuid
        PNResult<PNWhereNowResult> wherenowResponse = await pubnub.WhereNow()
            .Uuid("some-other-uuid") // uuid of the user we want to spy on.
            .ExecuteAsync();

        PNWhereNowResult wherenowResult = wherenowResponse.Result;
        PNStatus status = wherenowResponse.Status;
        // returns a pojo with channels
        // channel groups which "some-other-uuid" part of.ere_now_example_1
        // snippet.end

        var whereNowCall = await recorder
            .WaitFor(PNOperationType.PNWhereNowOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(whereNowCall, "where_now_other_uuid where now");
        Assertions.NoError(status, "where_now_other_uuid where now");
        Assert.That(wherenowResult.Channels, Does.Contain(Resources.WhereNowChannel),
            "where_now_other_uuid did not list the channel the other user subscribes to");
        watch.Stop();
    }

    [Test]
    public async Task SetPresenceStateBasicUsage()
    {
        var recorder = DocsClients.RecorderOf(pubnub);
        var reader = DocsClients.Observer(Role.Open);
        var watch = await JoinAsync(pubnub, Resources.DefaultUser, Resources.Ch1, Resources.Ch2, Resources.Ch3)
            .ConfigureAwait(false);
        var mark = recorder.Mark();

        // snippet.set_presence_state_basic_usage
        Dictionary<string, object> myState = new Dictionary<string, object>();
        myState.Add("age", 20);

        PNResult<PNSetStateResult> setstateResponse = await pubnub.SetPresenceState()
            .Channels(new string[] {
                "ch1",
                "ch2",
                "ch3"
            })
            .State(myState)
            .ExecuteAsync();

        PNSetStateResult setstateResult = setstateResponse.Result;
        PNStatus status = setstateResponse.Status;
        // handle set state response
        // snippet.end

        var setStateCall = await recorder
            .WaitFor(PNOperationType.PNSetStateOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(setStateCall, "set_presence_state_basic_usage set state");
        Assertions.NoError(status, "set_presence_state_basic_usage set state");
        await Wait.Eventually(
            () => StateOfAsync(reader, Resources.DefaultUser, Resources.Ch1),
            state => state.Contains("\"age\":20", StringComparison.Ordinal),
            "set_presence_state_basic_usage state of ch1",
            timeout: Wait.PresenceTimeout).ConfigureAwait(false);
        watch.Stop();
    }

    [Test]
    public async Task GetPresenceStateBasicUsage()
    {
        var recorder = DocsClients.RecorderOf(pubnub);
        var reader = DocsClients.Observer(Role.Open);
        var suchClient = DocsClients.Observer(Role.Open, Resources.SuchUuid);
        var watch = await JoinAsync(suchClient, Resources.SuchUuid, Resources.Ch1).ConfigureAwait(false);
        await suchClient.SetPresenceState()
            .Channels(new[] { Resources.Ch1 })
            .State(new Dictionary<string, object> { { "age", 20 } })
            .ExecuteAsync()
            .ConfigureAwait(false);
        await Wait.Eventually(
            () => StateOfAsync(reader, Resources.SuchUuid, Resources.Ch1),
            state => state.Contains("\"age\":20", StringComparison.Ordinal),
            "get_presence_state_basic_usage arranged state of ch1",
            timeout: Wait.PresenceTimeout).ConfigureAwait(false);
        var mark = recorder.Mark();

        // snippet.get_presence_state_basic_usage
        PNResult<PNGetStateResult> getstateResponse = await pubnub.GetPresenceState()
            .Channels(new string[] {
                // channels to fetch state for
                "ch1",
                "ch2",
                "ch3"
            })
            .ChannelGroups(new string[] {
                // channel groups to fetch state for
                "cg1",
                "cg2",
                "cg3"
            })
            .Uuid("suchUUID") // uuid of user to fetch, or for own uuid
            .ExecuteAsync();

        PNGetStateResult getstateResult = getstateResponse.Result;
        PNStatus status = getstateResponse.Status;
        // handle response
        // snippet.end

        var getStateCall = await recorder
            .WaitFor(PNOperationType.PNGetStateOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(getStateCall, "get_presence_state_basic_usage get state");
        Assertions.NoError(status, "get_presence_state_basic_usage get state");
        var returned = pubnub.JsonPluggableLibrary.SerializeToJsonString(getstateResult.StateByUUID);
        Assert.That(returned.Contains("\"age\":20"), Is.True,
            "get_presence_state_basic_usage returned no state for the user on ch1");
        watch.Stop();
    }

    [Test]
    public async Task SetPresenceStateSynchronous()
    {
        var recorder = DocsClients.RecorderOf(pubnub);
        var reader = DocsClients.Observer(Role.Open);
        var watch = await JoinAsync(pubnub, Resources.DefaultUser, Resources.Ch1, Resources.Ch2, Resources.Ch3)
            .ConfigureAwait(false);
        var mark = recorder.Mark();

        // snippet.set_presence_state_synchronous
        Dictionary<string, object> myState = new Dictionary<string, object>();
        myState.Add("age", 20);

        pubnub.SetPresenceState()
            .Channels(new string[] {
                "ch1",
                "ch2",
                "ch3"
            })
            .State(myState)
            .Execute(new PNSetStateResultExt(
                (result, status) => {
                    // handle set state response
                }
            ));
        // snippet.end

        var setStateCall = await recorder
            .WaitFor(PNOperationType.PNSetStateOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(setStateCall, "set_presence_state_synchronous set state");
        await Wait.Eventually(
            () => StateOfAsync(reader, Resources.DefaultUser, Resources.Ch1),
            state => state.Contains("\"age\":20", StringComparison.Ordinal),
            "set_presence_state_synchronous state of ch1",
            timeout: Wait.PresenceTimeout).ConfigureAwait(false);
        watch.Stop();
    }

    [Test]
    public async Task GetPresenceStateSynchronous()
    {
        // The callback body is empty in the sample, so the state it reads is not observable. The test proves that the
        // request was sent for the user id of the sample and answered with 2xx. Nothing stronger can be seen without a
        // change to the published text.
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.get_presence_state_synchronous
        pubnub.GetPresenceState()
            .Channels(new string[] {
                // channels to fetch state for
                "ch1",
                "ch2",
                "ch3"
            })
            .ChannelGroups(new string[] {
                // channel groups to fetch state for
                "cg1",
                "cg2",
                "cg3"
            })
            .Uuid("suchUUID") // uuid of user to fetch, or for own uuid
            .Execute(new PNGetStateResultExt(
                (result, status) => {
                    // handle response
                }
            ));
        // snippet.end

        var getStateCall = await recorder
            .WaitFor(PNOperationType.PNGetStateOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(getStateCall, "get_presence_state_synchronous get state");
        Assert.That(getStateCall.Path.Contains("/uuid/" + Resources.SuchUuid), Is.True,
            "get_presence_state_synchronous did not ask for the user id of the sample");
    }

    [Test]
    public async Task SetPresenceStateForChannelGroups()
    {
        var recorder = DocsClients.RecorderOf(pubnub);
        var reader = DocsClients.Observer(Role.Open);
        DocsClients.UsePresence(Role.Open, new[] { Resources.Ch1, Resources.Ch2, Resources.Ch3 },
            new[] { Resources.DefaultUser });
        var watch = await Watch.Start(pubnub, new[] { Resources.Ch1, Resources.Ch2, Resources.Ch3 },
            new[] { Resources.Cg1, Resources.Cg2, Resources.Cg3 }).ConfigureAwait(false);
        var mark = recorder.Mark();

        // snippet.set_presence_state_for_channel_groups
        Dictionary<string, object> myState = new Dictionary<string, object>();
        myState.Add("age", 20);

        PNResult<PNSetStateResult> setstateResponse = await pubnub.SetPresenceState()
            .ChannelGroups(new string[] {
                // apply on those channel groups
                "cg1",
                "cg2",
                "cg3"
            })
            .Channels(new string[] {
                // apply on those channels
                "ch1",
                "ch2",
                "ch3"
            })
            .State(myState) // the new state
            .ExecuteAsync();

        PNSetStateResult setstateResult = setstateResponse.Result;
        PNStatus status = setstateResponse.Status;
        // on new state for those channels
        // snippet.end

        var setStateCall = await recorder
            .WaitFor(PNOperationType.PNSetStateOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(setStateCall, "set_presence_state_for_channel_groups set state");
        Assertions.NoError(status, "set_presence_state_for_channel_groups set state");
        await Wait.Eventually(
            () => StateOfAsync(reader, Resources.DefaultUser, Resources.Ch1),
            state => state.Contains("\"age\":20", StringComparison.Ordinal),
            "set_presence_state_for_channel_groups state of ch1",
            timeout: Wait.PresenceTimeout).ConfigureAwait(false);
        watch.Stop();
    }

    /// <summary>
    /// Subscribes the client with presence to the channels, registers its leave for the teardown, and waits for the
    /// connected status. The caller stops the returned watch.
    /// </summary>
    private static async Task<Watch> JoinAsync(Pubnub client, string userId, params string[] channels)
    {
        DocsClients.UsePresence(Role.Open, channels, new[] { userId });
        return await Watch.Start(client, channels, withPresence: true).ConfigureAwait(false);
    }

    /// <summary>Waits until a here now of the channel lists the user id as an occupant.</summary>
    private static async Task WaitForOccupantAsync(Pubnub reader, string channel, string userId)
    {
        await Wait.Eventually(
            () => OccupantsAsync(reader, channel, withState: false),
            occupants => occupants.Any(occupant => occupant.Uuid == userId),
            "occupant " + userId + " on " + channel,
            timeout: Wait.PresenceTimeout).ConfigureAwait(false);
    }

    /// <summary>Waits until a here now of the channel, with state, lists the user id with a state that contains the text.</summary>
    private static async Task WaitForOccupantStateAsync(Pubnub reader, string channel, string userId, string text)
    {
        await Wait.Eventually(
            () => OccupantsAsync(reader, channel, withState: true),
            occupants => occupants.Any(occupant => occupant.Uuid == userId
                && reader.JsonPluggableLibrary.SerializeToJsonString(occupant.State).Contains(text, StringComparison.Ordinal)),
            "state of " + userId + " on " + channel,
            timeout: Wait.PresenceTimeout).ConfigureAwait(false);
    }

    /// <summary>Waits until the where now of the user lists the channel.</summary>
    private static async Task WaitForWhereNowAsync(Pubnub reader, string userId, string channel)
    {
        await Wait.Eventually(
            () => WhereNowChannelsAsync(reader, userId),
            channels => channels.Contains(channel),
            "where now of " + userId,
            timeout: Wait.PresenceTimeout).ConfigureAwait(false);
    }

    [Test]
    public async Task HereNowChannelGroup()
    {
        using var capture = ConsoleCapture.Start();

        // Arrangement: the group holds the two channels, and one occupant is present on both. A group here now lists only
        // channels with occupants (observed live: an empty group lists no channel), so the sample has something to report.
        var reader = DocsClients.Observer(Role.Open);
        var groupArranged = await reader.AddChannelsToChannelGroup()
            .ChannelGroup(Resources.HereNowGroup)
            .Channels(new[] { Resources.MyChannel, Resources.HereNowChannel2 })
            .ExecuteAsync()
            .ConfigureAwait(false);
        Assertions.NoError(groupArranged.Status, "arrange the channel group of the here now sample");
        var occupantClient = DocsClients.Observer(Role.Open, Resources.PresenceOccupant);
        var presence = await JoinAsync(occupantClient, Resources.PresenceOccupant,
            Resources.MyChannel, Resources.HereNowChannel2).ConfigureAwait(false);
        await Wait.Eventually(
            async () =>
            {
                var listed = await reader.HereNow()
                    .ChannelGroups(new[] { Resources.HereNowGroup })
                    .ExecuteAsync()
                    .ConfigureAwait(false);
                return listed.Result?.Channels.Values.Count(channel => channel.Occupancy > 0) ?? 0;
            },
            occupied => occupied >= 2,
            "the occupant on both channels of the group",
            timeout: Wait.PresenceTimeout).ConfigureAwait(false);

        // snippet.here_now_channel_group
        // Put two channels in one channel group
        PNResult<PNChannelGroupsAddChannelResult> added = await pubnub.AddChannelsToChannelGroup()
            .ChannelGroup("my_group")
            .Channels(new string[] { "my_channel", "my_channel_2" })
            .ExecuteAsync();

        if (added.Status.Error)
        {
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(added.Status));
        }

        // Presence for the group reports each member channel
        PNResult<PNHereNowResult> response = await pubnub.HereNow()
            .ChannelGroups(new string[] { "my_group" })
            .ExecuteAsync();

        if (!response.Status.Error)
        {
            foreach (KeyValuePair<string, PNHereNowChannelData> channel in response.Result.Channels)
            {
                Console.WriteLine($"{channel.Value.ChannelName}: occupancy {channel.Value.Occupancy}");
            }
        }
        else
        {
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(response.Status));
        }
        // snippet.end

        // The sample has no return on a failed add, so the add is checked here, and the here now result is read after it.
        Assertions.NoError(added.Status, "here_now_channel_group add to the channel group");
        Assertions.NoError(response.Status, "here_now_channel_group here now");
        Assert.That(response.Result.Channels.Keys, Does.Contain(Resources.MyChannel),
            "the here now of the channel group does not report my_channel");
        Assert.That(response.Result.Channels.Keys, Does.Contain(Resources.HereNowChannel2),
            "the here now of the channel group does not report my_channel_2");
        Assert.That(capture.Lines, Does.Contain($"{Resources.MyChannel}: occupancy 1"),
            "here_now_channel_group printed no occupancy line for my_channel");
        Assert.That(capture.Lines, Does.Contain($"{Resources.HereNowChannel2}: occupancy 1"),
            "here_now_channel_group printed no occupancy line for my_channel_2");
        presence.Stop();
    }

    /// <summary>The occupants of one channel of a here now with UUIDs. Throws when the request fails.</summary>
    private static async Task<List<PNHereNowOccupantData>> OccupantsAsync(Pubnub reader, string channel, bool withState)
    {
        var result = await reader.HereNow()
            .Channels(new[] { channel })
            .IncludeUUIDs(true)
            .IncludeState(withState)
            .ExecuteAsync()
            .ConfigureAwait(false);
        if (result.Status.Error)
        {
            throw new InvalidOperationException(
                $"here now failed: category {result.Status.Category}, status {result.Status.StatusCode}");
        }

        if (result.Result == null || !result.Result.Channels.TryGetValue(channel, out var data))
        {
            return new List<PNHereNowOccupantData>();
        }

        return data.Occupants;
    }

    /// <summary>The channels a user is subscribed to. Throws when the request fails.</summary>
    private static async Task<List<string>> WhereNowChannelsAsync(Pubnub reader, string userId)
    {
        var result = await reader.WhereNow().Uuid(userId).ExecuteAsync().ConfigureAwait(false);
        if (result.Status.Error)
        {
            throw new InvalidOperationException(
                $"where now failed: category {result.Status.Category}, status {result.Status.StatusCode}");
        }

        return result.Result?.Channels ?? new List<string>();
    }

    /// <summary>The state of a user on one channel, serialized. Throws when the request fails.</summary>
    private static async Task<string> StateOfAsync(Pubnub reader, string userId, string channel)
    {
        var result = await reader.GetPresenceState()
            .Channels(new[] { channel })
            .Uuid(userId)
            .ExecuteAsync()
            .ConfigureAwait(false);
        if (result.Status.Error)
        {
            throw new InvalidOperationException(
                $"get presence state failed: category {result.Status.Category}, status {result.Status.StatusCode}");
        }

        return reader.JsonPluggableLibrary.SerializeToJsonString(
            result.Result?.StateByUUID ?? new Dictionary<string, object>());
    }

    private static string? FirstLine(ConsoleCapture capture, string prefix)
    {
        return capture.Lines.FirstOrDefault(line => line.StartsWith(prefix, StringComparison.Ordinal));
    }
}
