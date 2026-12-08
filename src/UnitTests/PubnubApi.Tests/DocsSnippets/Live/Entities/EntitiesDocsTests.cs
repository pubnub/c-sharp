// snippet.using
using PubnubApi;

// snippet.end
using System.Text.Json;
using NUnit.Framework;
using PubnubApi.DocsSnippets.Support;

namespace PubnubApi.DocsSnippets.Live.Entities;

/// <summary>
/// Live tests of the App Context docs samples (src/PubnubApi.Snippets/Entities/EntitiesSample.cs): user and channel
/// metadata, memberships and channel members. The text between a start marker and its end marker is the published
/// sample. The arrangement is above it and the assertions below it. The static pubnub field is the recording client of
/// the open keyset, assigned in SetUp, so the samples that use the shared client send their requests with the live keys.
/// The admin field is an observer of the same keyset. It only arranges data and reads it back, and no sample uses it.
/// </summary>
public class EntitiesDocsTests : DocsSnippetTest
{
    private static readonly TimeSpan RecordTimeout = TimeSpan.FromSeconds(15);

    private static Pubnub pubnub = null!;

    // Never assigned, as in the sample. The set_uuid_metadata_basic_usage sample reads config.Uuid from it (docs finding 4).
    private static PNConfiguration config = null!;

    private static Pubnub admin = null!;

    [SetUp]
    public void SetUp()
    {
        pubnub = DocsClients.Recording(Role.Open);
        admin = DocsClients.Observer(Role.Open);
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
            options => options.Secure = pnConfiguration.Secure);
        var time = await live.Time().ExecuteAsync().ConfigureAwait(false);
        Assertions.NoError(time.Status, "time with the live open keys");
        Assertions.Timetoken(time.Result.Timetoken, "time with the live open keys");
    }

    [Test]
    public async Task GetAllUuidMetadataBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        await SeedUuidAsync(Resources.DefaultUser, "Default user").ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.get_all_uuid_metadata_basic_usage
        try
        {
            PNResult<PNGetAllUuidMetadataResult> getAllUuidMetadataResponse = await pubnub.GetAllUuidMetadata()
                .IncludeCustom(true)
                .IncludeCount(true)
                .ExecuteAsync();
            
            PNGetAllUuidMetadataResult getAllUuidMetadataResult = getAllUuidMetadataResponse.Result;
            PNStatus status = getAllUuidMetadataResponse.Status;

            if (!status.Error && getAllUuidMetadataResult != null)
            {
                Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(getAllUuidMetadataResult));
            }
            else
            {
                Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(status));
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request cannot be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder
            .WaitFor(PNOperationType.PNGetAllUuidMetadataOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(call, "get_all_uuid_metadata_basic_usage");
        Assertions.NoErrorPrinted(capture, "Request cannot be executed");
        var listed = FirstLine(capture, "{");
        Assert.That(listed, Is.Not.Null, "get_all_uuid_metadata_basic_usage printed no JSON result");
        Assert.That(listed!.Contains("\"Uuids\""), Is.True, "get_all_uuid_metadata_basic_usage printed no Uuids list");
    }

    [Test]
    public async Task GetUuidMetadataBasicUsage()
    {
        await SeedUuidAsync(Resources.DefaultUser, "Default user").ConfigureAwait(false);
        await SeedUuidAsync(Resources.SampleMyUuid, "Sample user").ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.get_uuid_metadata_basic_usage
        // Get Metadata for UUID set in the pubnub instance
        PNResult<PNGetUuidMetadataResult> getUuidSetMetadataResponse = await pubnub.GetUuidMetadata()
            .ExecuteAsync();
        PNGetUuidMetadataResult getUuidSetMetadataResult = getUuidSetMetadataResponse.Result;
        PNStatus uuidSetStatus = getUuidSetMetadataResponse.Status;

        // Get Metadata for a specific UUID
        PNResult<PNGetUuidMetadataResult> getSpecificUuidMetadataResponse = await pubnub.GetUuidMetadata()
            .Uuid("my-uuid")
            .ExecuteAsync();
        PNGetUuidMetadataResult getSpecificUuidMetadataResult = getSpecificUuidMetadataResponse.Result;
        PNStatus specificUuidStatus = getSpecificUuidMetadataResponse.Status;
        // snippet.end

        var reads = CallsSince(recorder, mark, PNOperationType.PNGetUuidMetadataOperation);
        Assert.That(reads.Count, Is.EqualTo(2), "get_uuid_metadata_basic_usage did not make two reads");
        Assertions.RecordedOk(reads[0], "get_uuid_metadata_basic_usage read of the client user");
        Assertions.RecordedOk(reads[1], "get_uuid_metadata_basic_usage read of my-uuid");
        Assertions.NoError(getUuidSetMetadataResponse.Status, "get_uuid_metadata_basic_usage client user");
        Assert.That(getUuidSetMetadataResult.Uuid, Is.EqualTo(Resources.DefaultUser),
            "the client user read is not the client user");
        Assert.That(getUuidSetMetadataResult.Name, Is.EqualTo("Default user"),
            "the client user read has no seeded name");
        Assertions.NoError(getSpecificUuidMetadataResponse.Status, "get_uuid_metadata_basic_usage my-uuid");
        Assert.That(getSpecificUuidMetadataResult.Uuid, Is.EqualTo(Resources.SampleMyUuid),
            "the my-uuid read is not my-uuid");
        Assert.That(getSpecificUuidMetadataResult.Name, Is.EqualTo("Sample user"),
            "the my-uuid read has no seeded name");
    }

#pragma warning disable CS0618
    [Test]
    public async Task SetUuidMetadataBasicUsage()
    {
        // Pinned failure, docs finding 4 (docs-findings-while-writing-tests.md): the sample reads config.Uuid from the
        // static config field, which no sample assigns, so the sample throws before it sends a request. The test leaves
        // config unassigned, catches the exception, and asserts its type and that no SetUuidMetadata request was recorded.
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();
        Exception? thrown = null;
        try
        {
        // snippet.set_uuid_metadata_basic_usage
        // Set Metadata for UUID set in the pubnub instance
        PNResult<PNSetUuidMetadataResult> setUuidMetadataResponse = await pubnub.SetUuidMetadata()
            .Uuid(config.Uuid)
            .Name("John Doe")
            .Email("john.doe@user.com")
            .ExecuteAsync();
        PNSetUuidMetadataResult setUuidMetadataResult = setUuidMetadataResponse.Result;
        PNStatus status = setUuidMetadataResponse.Status;
        // snippet.end
        }
        catch (Exception ex)
        {
            thrown = ex;
        }

        Assert.That(thrown, Is.Not.Null, "set_uuid_metadata_basic_usage did not throw with the unassigned config");
        Assert.That(thrown, Is.TypeOf<NullReferenceException>(),
            "set_uuid_metadata_basic_usage did not throw NullReferenceException (docs finding 4)");
        Assert.That(CallsSince(recorder, mark, PNOperationType.PNSetUuidMetadataOperation).Count, Is.EqualTo(0),
            "the failing sample still sent a SetUuidMetadata request");

        // Live copy: the same write with a user id the test can name, so the metadata is stored and reads back.
        RemoveUuidAfterTest(Resources.SampleMyUuid);
        var liveRecorder = DocsClients.RecorderOf(pubnub);
        var liveMark = liveRecorder.Mark();
        var live = await pubnub.SetUuidMetadata()
            .Uuid(Resources.SampleMyUuid)
            .Name("John Doe")
            .Email("john.doe@user.com")
            .ExecuteAsync()
            .ConfigureAwait(false);
        Assertions.NoError(live.Status, "set the uuid metadata with a user id");
        var liveCall = await liveRecorder
            .WaitFor(PNOperationType.PNSetUuidMetadataOperation, RecordTimeout, liveMark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(liveCall, "the live copy of set_uuid_metadata_basic_usage");
        var stored = await Wait.Eventually(
                () => ReadUuidAsync(Resources.SampleMyUuid),
                read => !read.Status.Error && read.Result?.Email == "john.doe@user.com",
                "set uuid metadata read back")
            .ConfigureAwait(false);
        Assert.That(stored.Result.Name, Is.EqualTo("John Doe"), "the stored uuid metadata has another name");
    }
#pragma warning restore CS0618

    [Test]
    public async Task RemoveUuidMetadataBasicUsage()
    {
        await SeedUuidAsync(Resources.DefaultUser, "Default user").ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.remove_uuid_metadata_basic_usage
        // Remove Metadata for UUID set in the pubnub instance
        PNResult<PNRemoveUuidMetadataResult> removeUuidMetadataResponse = await pubnub.RemoveUuidMetadata()
            .ExecuteAsync();
        PNRemoveUuidMetadataResult removeUuidMetadataResult = removeUuidMetadataResponse.Result;
        PNStatus status = removeUuidMetadataResponse.Status;
        // snippet.end

        // Observed: the SDK tags this DELETE /uuids/<user> request PNRemoveMembershipsOperation, not
        // PNDeleteUuidMetadataOperation (src/Api/PubnubApi/EndPoint/Objects/RemoveUuidMetadataOperation.cs:152). The test
        // matches the recorded DELETE on the user path with that tag.
        var call = await recorder
            .WaitFor(PNOperationType.PNRemoveMembershipsOperation, RecordTimeout, mark,
                recorded => recorded.Method == "DELETE" && recorded.Path.EndsWith("/uuids/" + Resources.DefaultUser,
                    StringComparison.Ordinal))
            .ConfigureAwait(false);
        Assertions.RecordedOk(call, "remove_uuid_metadata_basic_usage");
        Assertions.NoError(removeUuidMetadataResponse.Status, "remove_uuid_metadata_basic_usage");
        var gone = await Wait.Eventually(
                () => ReadUuidAsync(Resources.DefaultUser),
                read => read.Status.Error && read.Status.StatusCode == 404,
                "removed uuid metadata")
            .ConfigureAwait(false);
        Assert.That(gone.Status.StatusCode, Is.EqualTo(404), "the removed uuid metadata is still readable");
    }

    [Test]
    public async Task GetAllChannelMetadataBasicUsage()
    {
        await SeedChannelAsync(Resources.SampleMyChannel, "Sample channel").ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.get_all_channel_metadata_basic_usage
        PNResult<PNGetAllChannelMetadataResult> getAllChannelMetadataResponse = await pubnub.GetAllChannelMetadata()
            .IncludeCount(true)
            .IncludeCustom(true)
            .ExecuteAsync();

        PNGetAllChannelMetadataResult getAllChannelMetadataResult = getAllChannelMetadataResponse.Result;
        PNStatus status2 = getAllChannelMetadataResponse.Status;
        // snippet.end

        var call = await recorder
            .WaitFor(PNOperationType.PNGetAllChannelMetadataOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(call, "get_all_channel_metadata_basic_usage");
        Assertions.NoError(getAllChannelMetadataResponse.Status, "get_all_channel_metadata_basic_usage");
        Assert.That(getAllChannelMetadataResult.Channels.Any(item => item.Channel == Resources.SampleMyChannel),
            Is.True, "the channel list does not hold the seeded channel");
        Assert.That(getAllChannelMetadataResult.TotalCount, Is.GreaterThanOrEqualTo(getAllChannelMetadataResult.Channels.Count),
            "the total count is smaller than the listed channels");
    }

    [Test]
    public async Task GetChannelMetadataBasicUsage()
    {
        await SeedChannelAsync(Resources.SampleMyChannel, "Sample channel").ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.get_channel_metadata_basic_usage
        // Get Metadata for a specific channel
        PNResult<PNGetChannelMetadataResult> getChannelMetadataResponse = await pubnub.GetChannelMetadata()
            .Channel("my-channel")
            .IncludeCustom(true)
            .ExecuteAsync();

        PNGetChannelMetadataResult getChannelMetadataResult = getChannelMetadataResponse.Result;
        PNStatus status = getChannelMetadataResponse.Status;
        // snippet.end

        var call = await recorder
            .WaitFor(PNOperationType.PNGetChannelMetadataOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(call, "get_channel_metadata_basic_usage");
        Assertions.NoError(getChannelMetadataResponse.Status, "get_channel_metadata_basic_usage");
        Assert.That(getChannelMetadataResult.Channel, Is.EqualTo(Resources.SampleMyChannel),
            "the channel read is not my-channel");
        Assert.That(getChannelMetadataResult.Name, Is.EqualTo("Sample channel"),
            "the channel read has no seeded name");
    }

    [Test]
    public async Task SetChannelMetadataBasicUsage()
    {
        RemoveChannelAfterTest(Resources.SampleMyChannel);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.set_channel_metadata_basic_usage
        // Set Metadata for a specific channel
        PNResult<PNSetChannelMetadataResult> setChannelMetadataResponse = await pubnub.SetChannelMetadata()
            .Channel("my-channel")
            .Name("John Doe")
            .Description("sample description")
            .Custom(new Dictionary<string, object>() { { "color", "blue" } })
            .IncludeCustom(true)
            .ExecuteAsync();

        PNSetChannelMetadataResult setChannelMetadataResult = setChannelMetadataResponse.Result;
        PNStatus status = setChannelMetadataResponse.Status;
        // snippet.end

        var call = await recorder
            .WaitFor(PNOperationType.PNSetChannelMetadataOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(call, "set_channel_metadata_basic_usage");
        Assertions.NoError(setChannelMetadataResponse.Status, "set_channel_metadata_basic_usage");
        var stored = await Wait.Eventually(
                () => ReadChannelAsync(Resources.SampleMyChannel),
                read => !read.Status.Error && read.Result?.Name == "John Doe",
                "set channel metadata read back")
            .ConfigureAwait(false);
        Assert.That(stored.Result.Description, Is.EqualTo("sample description"),
            "the stored channel has another description");
        Assert.That(stored.Result.Custom?["color"]?.ToString(), Is.EqualTo("blue"),
            "the stored channel has another custom color");
    }

    [Test]
    public async Task SetChannelMetadataIterativeUpdate()
    {
        using var capture = ConsoleCapture.Start();
        RemoveChannelAfterTest(Resources.SampleTeamChannel);
        var openRecorder = DocsClients.RecorderOf(admin);
        var mark = openRecorder.Mark();

        // snippet.set_channel_metadata_iterative_update
        PNConfiguration config = new PNConfiguration(new UserId("example"))
        {
            PublishKey = "demo",
            SubscribeKey = "demo",
        };
        Pubnub pubnub = new Pubnub(config);
        string channel = "team.red";
        string name = "Red Team";
        string description = "The channel for Red team.";
        var customField = new Dictionary<string, object>()
        {
            { "visible", "team" },
        };
        PNResult<PNSetChannelMetadataResult> setChannelMetadataResponse = await pubnub.SetChannelMetadata()
            .Channel(channel)
            .Name(name)
            .Description(description)
            .Custom(customField)
            .ExecuteAsync();
        Console.WriteLine("The channel has been created with name and description.\n");

        // Fetch current object with custom fields
        PNResult<PNGetChannelMetadataResult> currentObjectResponse = await pubnub.GetChannelMetadata()
            .Channel(channel)
            .IncludeCustom(true)
            .ExecuteAsync();
        var currentObject = currentObjectResponse.Result;

        // Initialize the custom field dictionary
        Dictionary<string, object> custom = currentObject?.Custom ?? new Dictionary<string, object>();


        // Add or update the field
        custom["edit"] = "admin";

        // Writing the updated object back to the server
        try
        {
            setChannelMetadataResponse = await pubnub.SetChannelMetadata()
                .Channel(channel)
                .Custom(custom)
                .Name(currentObject?.Name)
                .Description(currentObject?.Description)
                .ExecuteAsync();
            Console.WriteLine($"Object has been updated.\n {setChannelMetadataResponse.Result}");
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex.Message);
        }
        // snippet.end

        // The sample's own client is not recorded: it uses the public demo keyset, and this test holds it for the teardown.
        // Side effect accepted: the sample writes team.red on the public demo keyset. The janitor cannot clean that keyset,
        // and this test adds no cleanup there.
        DocsClients.Track(pubnub);

        // What the reader sees from the sample's own client: the console lines it prints. The update line is printed only
        // after the update call returns, so the catch branch (which prints the exception message) did not run.
        Assert.That(FirstLine(capture, "The channel has been created with name and description.") != null, Is.True,
            "the sample did not print the create line");
        Assert.That(FirstLine(capture, "Object has been updated.") != null, Is.True,
            "the sample did not print the update line");
        Assertions.NoErrorPrinted(capture);
        // The locals after the end marker: the last set result is the update, and it holds the name the sample sent.
        Assertions.NoError(setChannelMetadataResponse.Status, "the sample's update of team.red");
        Assert.That(setChannelMetadataResponse.Result?.Name, Is.EqualTo("Red Team"),
            "the sample's update result does not hold the team name");

        // Live copy on the open keyset: the same three steps with the keys the other tests use, recorded, so the test can
        // wait for each request.
        var liveWrite = await admin.SetChannelMetadata()
            .Channel(Resources.SampleTeamChannel)
            .Name("Red Team")
            .Description("The channel for Red team.")
            .Custom(new Dictionary<string, object>() { { "visible", "team" } })
            .ExecuteAsync()
            .ConfigureAwait(false);
        Assertions.NoError(liveWrite.Status, "the live create of the team channel");
        var liveCurrent = await admin.GetChannelMetadata()
            .Channel(Resources.SampleTeamChannel)
            .IncludeCustom(true)
            .ExecuteAsync()
            .ConfigureAwait(false);
        Assertions.NoError(liveCurrent.Status, "the live read of the team channel");
        var liveCustom = liveCurrent.Result.Custom ?? new Dictionary<string, object>();
        liveCustom["edit"] = "admin";
        var liveUpdate = await admin.SetChannelMetadata()
            .Channel(Resources.SampleTeamChannel)
            .Custom(liveCustom)
            .Name(liveCurrent.Result.Name)
            .Description(liveCurrent.Result.Description)
            .ExecuteAsync()
            .ConfigureAwait(false);
        Assertions.NoError(liveUpdate.Status, "the live update of the team channel");
        var liveCall = await openRecorder
            .WaitFor(PNOperationType.PNSetChannelMetadataOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(liveCall, "the live copy of set_channel_metadata_iterative_update");
        var merged = await Wait.Eventually(
                () => ReadChannelAsync(Resources.SampleTeamChannel),
                read => !read.Status.Error && read.Result?.Custom?.ContainsKey("edit") == true,
                "the iterative update read back")
            .ConfigureAwait(false);
        Assert.That(merged.Result.Custom?["visible"]?.ToString(), Is.EqualTo("team"),
            "the iterative update dropped the visible field");
        Assert.That(merged.Result.Custom?["edit"]?.ToString(), Is.EqualTo("admin"),
            "the iterative update did not write the edit field");
    }

    [Test]
    public async Task RemoveChannelMetadataBasicUsage()
    {
        // Finding 13 (docs-findings-while-writing-tests.md): the set sample writes my-channel and this sample removes
        // mychannel. The test seeds both channels, runs the sample, and checks that it removed mychannel and left my-channel.
        await SeedChannelAsync(Resources.SampleMyChannel, "Sample channel").ConfigureAwait(false);
        await SeedChannelAsync(Resources.SampleMyChannelNoDash, "Channel to remove").ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.remove_channel_metadata_basic_usage
        // Delete Metadata for a specific channel
        PNResult<PNRemoveChannelMetadataResult> removeChannelMetadataResponse = await pubnub.RemoveChannelMetadata()
            .Channel("mychannel")
            .ExecuteAsync();

        PNRemoveChannelMetadataResult removeChannelMetadataResult = removeChannelMetadataResponse.Result;
        PNStatus status = removeChannelMetadataResponse.Status;
        // snippet.end

        var call = await recorder
            .WaitFor(PNOperationType.PNDeleteChannelMetadataOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(call, "remove_channel_metadata_basic_usage");
        Assertions.NoError(removeChannelMetadataResponse.Status, "remove_channel_metadata_basic_usage");
        var removed = await Wait.Eventually(
                () => ReadChannelAsync(Resources.SampleMyChannelNoDash),
                read => read.Status.Error && read.Status.StatusCode == 404,
                "removed channel metadata")
            .ConfigureAwait(false);
        Assert.That(removed.Status.StatusCode, Is.EqualTo(404), "the removed channel metadata is still readable");
        var kept = await ReadChannelAsync(Resources.SampleMyChannel).ConfigureAwait(false);
        Assertions.NoError(kept.Status, "read my-channel after the remove sample");
        Assert.That(kept.Result.Name, Is.EqualTo("Sample channel"), "the remove sample changed my-channel");
    }

    [Test]
    public async Task GetMembershipsBasicUsage()
    {
        await SeedMembershipAsync(Resources.SampleMyUuid, Resources.Ch1).ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.get_memberships_basic_usage
        PNResult<PNMembershipsResult> getMembershipsResponse = await pubnub.GetMemberships()
            .Uuid("my-uuid")
            .Include(new PNMembershipField[] { PNMembershipField.CUSTOM, PNMembershipField.CHANNEL, PNMembershipField.CHANNEL_CUSTOM })
            .IncludeCount(true)
            .Page(new PNPageObject() { Next = "", Prev = "" })
            .ExecuteAsync();

        PNMembershipsResult getMembeshipsResult = getMembershipsResponse.Result;
        PNStatus status = getMembershipsResponse.Status;
        // snippet.end

        var call = await recorder
            .WaitFor(PNOperationType.PNGetMembershipsOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(call, "get_memberships_basic_usage");
        Assertions.NoError(getMembershipsResponse.Status, "get_memberships_basic_usage");
        Assert.That(MembershipChannels(getMembeshipsResult).Contains(Resources.Ch1), Is.True,
            "the memberships of my-uuid do not hold the seeded channel");
    }

    [Test]
    public async Task SetMembershipsBasicUsage()
    {
        RemoveMembershipAfterTest(Resources.SampleMyUuid, Resources.SampleMyChannel);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.set_memberships_basic_usage
        List<PNMembership> setMembershipChannelMetadataIdList =
        [
            new PNMembership()
                { Channel = "my-channel", Custom = new Dictionary<string, object>() { { "item", "book" } } }
        ];

        PNResult<PNMembershipsResult> setMembershipsResponse = await pubnub.SetMemberships()
            .Uuid("my-uuid")
            .Channels(setMembershipChannelMetadataIdList)
            .Include(new PNMembershipField[] { PNMembershipField.CUSTOM, PNMembershipField.CHANNEL, PNMembershipField.CHANNEL_CUSTOM })
            .IncludeCount(true)
            .ExecuteAsync();

        PNMembershipsResult setMembershipsResult = setMembershipsResponse.Result;
        PNStatus status = setMembershipsResponse.Status;
        // snippet.end

        var call = await recorder
            .WaitFor(PNOperationType.PNSetMembershipsOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(call, "set_memberships_basic_usage");
        Assertions.NoError(setMembershipsResponse.Status, "set_memberships_basic_usage");
        Assert.That(MembershipChannels(setMembershipsResult).Contains(Resources.SampleMyChannel), Is.True,
            "the set result does not hold my-channel");
        var stored = await Wait.Eventually(
                () => ReadMembershipsAsync(Resources.SampleMyUuid),
                read => MembershipChannels(read.Result).Contains(Resources.SampleMyChannel),
                "set memberships read back")
            .ConfigureAwait(false);
        Assertions.NoError(stored.Status, "read the memberships after the set sample");
    }

    [Test]
    public async Task RemoveMembershipsBasicUsage()
    {
        await SeedMembershipAsync(Resources.SamplePlainUuid, Resources.SampleMyChannel).ConfigureAwait(false);
        await SeedMembershipAsync(Resources.SamplePlainUuid, Resources.SampleYourChannel).ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.remove_memberships_basic_usage
        List<string> removeMembershipList =
        [
            "my-channel",
            "your-channel"
        ];

        PNResult<PNMembershipsResult> removeMembershipsResponse = await pubnub.RemoveMemberships()
            .Uuid("uuid")
            .Channels(removeMembershipList)
            .Include(new PNMembershipField[] { PNMembershipField.CUSTOM, PNMembershipField.CHANNEL, PNMembershipField.CHANNEL_CUSTOM })
            .IncludeCount(true)
            .ExecuteAsync();

        PNMembershipsResult removeMembershipsResult = removeMembershipsResponse.Result;
        PNStatus status2 = removeMembershipsResponse.Status;
        // snippet.end

        var call = await recorder
            .WaitFor(PNOperationType.PNRemoveMembershipsOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(call, "remove_memberships_basic_usage");
        Assertions.NoError(removeMembershipsResponse.Status, "remove_memberships_basic_usage");
        Assert.That(MembershipChannels(removeMembershipsResult).Contains(Resources.SampleMyChannel), Is.False,
            "the remove result still holds my-channel");
        Assert.That(MembershipChannels(removeMembershipsResult).Contains(Resources.SampleYourChannel), Is.False,
            "the remove result still holds your-channel");
        var stored = await Wait.Eventually(
                () => ReadMembershipsAsync(Resources.SamplePlainUuid),
                read => !MembershipChannels(read.Result).Contains(Resources.SampleMyChannel)
                    && !MembershipChannels(read.Result).Contains(Resources.SampleYourChannel),
                "removed memberships read back")
            .ConfigureAwait(false);
        Assertions.NoError(stored.Status, "read the memberships after the remove sample");
    }

    [Test]
    public async Task ManageMembershipsBasicUsage()
    {
        await SeedMembershipAsync(Resources.SampleMyUuid, Resources.SampleCh4).ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.manage_memberships_basic_usage
        List<PNMembership> setMembrshipList =
        [
            new PNMembership() { Channel = "ch1", Custom = new Dictionary<string, object>() { { "say", "hello" } } },
            new PNMembership() { Channel = "ch2", Custom = new Dictionary<string, object>() { { "say", "world" } } },
            new PNMembership() { Channel = "ch3", Custom = new Dictionary<string, object>() { { "say", "bye" } } }
        ];

        List<string> removeMembrshipList =
        [
            "ch4"
        ];

        PNResult<PNMembershipsResult> manageMmbrshipsResponse = await pubnub.ManageMemberships()
            .Uuid("my-uuid")
            .Set(setMembrshipList)
            .Remove(removeMembrshipList)
            .Include(new PNMembershipField[] { PNMembershipField.CUSTOM, PNMembershipField.CHANNEL, PNMembershipField.CHANNEL_CUSTOM })
            .IncludeCount(true)
            .Page(new PNPageObject() { Next = "", Prev = "" })
            .Sort(new List<string>() { "channel.id:asc" })
            .ExecuteAsync();

        PNMembershipsResult manageMmbrshipsResult = manageMmbrshipsResponse.Result;
        PNStatus status = manageMmbrshipsResponse.Status;
        // snippet.end

        var call = await recorder
            .WaitFor(PNOperationType.PNManageMembershipsOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(call, "manage_memberships_basic_usage");
        Assertions.NoError(manageMmbrshipsResponse.Status, "manage_memberships_basic_usage");
        var listed = MembershipChannels(manageMmbrshipsResult);
        Assert.That(listed.Contains(Resources.Ch1) && listed.Contains(Resources.Ch2) && listed.Contains(Resources.Ch3),
            Is.True, "the manage result does not hold the three set channels");
        Assert.That(listed.Contains(Resources.SampleCh4), Is.False, "the manage result still holds the removed channel");
    }

    [Test]
    public async Task GetChannelMembersBasicUsage()
    {
        await SeedChannelMemberAsync(Resources.SampleMyChannel, Resources.SampleMyUuid).ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.get_channel_members_basic_usage
        // Get Members (uuids) for a specific channel
        PNResult<PNChannelMembersResult> getChannelMembersResponse = await pubnub.GetChannelMembers()
            .Channel("my-channel")
            .Include(new PNChannelMemberField[] { PNChannelMemberField.CUSTOM, PNChannelMemberField.UUID, PNChannelMemberField.UUID_CUSTOM })
            .IncludeCount(true)
            .ExecuteAsync();

        PNChannelMembersResult getChannelMembersResult = getChannelMembersResponse.Result;
        PNStatus status2 = getChannelMembersResponse.Status;
        // snippet.end

        var call = await recorder
            .WaitFor(PNOperationType.PNGetChannelMembersOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(call, "get_channel_members_basic_usage");
        Assertions.NoError(getChannelMembersResponse.Status, "get_channel_members_basic_usage");
        Assert.That(MemberUuids(getChannelMembersResult).Contains(Resources.SampleMyUuid), Is.True,
            "the members of my-channel do not hold the seeded user");
    }

    [Test]
    public async Task SetChannelMembersBasicUsage()
    {
        RemoveChannelMemberAfterTest(Resources.SampleMyChannel, Resources.SampleMyUuid);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.set_channel_members_basic_usage
        // Add Members (UUID) for a specific channel
        List<PNChannelMember> setMemberChannelList =
        [
            new PNChannelMember()
                { Uuid = "my-uuid", Custom = new Dictionary<string, object>() { { "planet", "earth" } } }
        ];
        
        PNResult<PNChannelMembersResult> setChannelMembersResponse = await pubnub.SetChannelMembers()
            .Channel("my-channel")
            .Uuids(setMemberChannelList)
            .Include(new PNChannelMemberField[] { PNChannelMemberField.CUSTOM, PNChannelMemberField.UUID, PNChannelMemberField.UUID_CUSTOM })
            .IncludeCount(true)
            .ExecuteAsync();

        PNChannelMembersResult setChannelMembersResult = setChannelMembersResponse.Result;
        PNStatus status2 = setChannelMembersResponse.Status;
        // snippet.end

        var call = await recorder
            .WaitFor(PNOperationType.PNSetChannelMembersOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(call, "set_channel_members_basic_usage");
        Assertions.NoError(setChannelMembersResponse.Status, "set_channel_members_basic_usage");
        Assert.That(MemberUuids(setChannelMembersResult).Contains(Resources.SampleMyUuid), Is.True,
            "the set result does not hold my-uuid");
        var stored = await Wait.Eventually(
                () => ReadChannelMembersAsync(Resources.SampleMyChannel),
                read => MemberUuids(read.Result).Contains(Resources.SampleMyUuid),
                "set channel members read back")
            .ConfigureAwait(false);
        Assertions.NoError(stored.Status, "read the channel members after the set sample");
    }

    [Test]
    public async Task RemoveChannelMembersBasicUsage()
    {
        await SeedChannelMemberAsync(Resources.SampleMyChannel, Resources.SampleMyUuid).ConfigureAwait(false);
        await SeedChannelMemberAsync(Resources.SampleMyChannel, Resources.SampleYourUuid).ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.remove_channel_members_basic_usage
        // Remove Members (UUID) for a specific channel
        List<string> removeChannelMemberList =
        [
            "my-uuid",
            "your-uuid"
        ];

        PNResult<PNChannelMembersResult> removeChannelMembersResponse = await pubnub.RemoveChannelMembers()
            .Channel("my-channel")
            .Uuids(removeChannelMemberList)
            .Include(new PNChannelMemberField[] { PNChannelMemberField.CUSTOM, PNChannelMemberField.UUID, PNChannelMemberField.UUID_CUSTOM })
            .IncludeCount(true)
            .ExecuteAsync();

        PNChannelMembersResult removeChannelMembersResult = removeChannelMembersResponse.Result;
        PNStatus status = removeChannelMembersResponse.Status;
        // snippet.end

        var call = await recorder
            .WaitFor(PNOperationType.PNRemoveChannelMembersOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(call, "remove_channel_members_basic_usage");
        Assertions.NoError(removeChannelMembersResponse.Status, "remove_channel_members_basic_usage");
        Assert.That(MemberUuids(removeChannelMembersResult).Contains(Resources.SampleMyUuid), Is.False,
            "the remove result still holds my-uuid");
        Assert.That(MemberUuids(removeChannelMembersResult).Contains(Resources.SampleYourUuid), Is.False,
            "the remove result still holds your-uuid");
        var stored = await Wait.Eventually(
                () => ReadChannelMembersAsync(Resources.SampleMyChannel),
                read => !MemberUuids(read.Result).Contains(Resources.SampleMyUuid)
                    && !MemberUuids(read.Result).Contains(Resources.SampleYourUuid),
                "removed channel members read back")
            .ConfigureAwait(false);
        Assertions.NoError(stored.Status, "read the channel members after the remove sample");
    }

    /// <summary>Writes the user metadata through the admin client and registers its removal for the teardown.</summary>
    private static async Task SeedUuidAsync(string uuid, string name)
    {
        var write = await Retry.Transient(
                () => admin.SetUuidMetadata().Uuid(uuid).Name(name).ExecuteAsync(),
                "seed uuid metadata")
            .ConfigureAwait(false);
        Assertions.NoError(write.Status, "seed the uuid metadata");
        RemoveUuidAfterTest(uuid);
        await Wait.Eventually(
                () => ReadUuidAsync(uuid),
                read => !read.Status.Error && read.Result?.Name == name,
                "seeded uuid metadata")
            .ConfigureAwait(false);
    }

    private static void RemoveUuidAfterTest(string uuid)
    {
        Cleanup.AfterTest("remove uuid metadata " + uuid, async () =>
            (await admin.RemoveUuidMetadata().Uuid(uuid).ExecuteAsync().ConfigureAwait(false)).Status);
    }

    private static Task<PNResult<PNGetUuidMetadataResult>> ReadUuidAsync(string uuid)
    {
        return admin.GetUuidMetadata().Uuid(uuid).ExecuteAsync();
    }

    /// <summary>Writes the channel metadata through the admin client and registers its removal for the teardown.</summary>
    private static async Task SeedChannelAsync(string channel, string name)
    {
        var write = await Retry.Transient(
                () => admin.SetChannelMetadata().Channel(channel).Name(name).ExecuteAsync(),
                "seed channel metadata")
            .ConfigureAwait(false);
        Assertions.NoError(write.Status, "seed the channel metadata");
        RemoveChannelAfterTest(channel);
        await Wait.Eventually(
                () => ReadChannelAsync(channel),
                read => !read.Status.Error && read.Result?.Name == name,
                "seeded channel metadata")
            .ConfigureAwait(false);
    }

    private static void RemoveChannelAfterTest(string channel)
    {
        Cleanup.AfterTest("remove channel metadata " + channel, async () =>
            (await admin.RemoveChannelMetadata().Channel(channel).ExecuteAsync().ConfigureAwait(false)).Status);
    }

    private static Task<PNResult<PNGetChannelMetadataResult>> ReadChannelAsync(string channel)
    {
        return admin.GetChannelMetadata().Channel(channel).IncludeCustom(true).ExecuteAsync();
    }

    /// <summary>Adds the channel to the user's memberships through the admin client and registers its removal.</summary>
    private static async Task SeedMembershipAsync(string uuid, string channel)
    {
        var write = await Retry.Transient(
                () => admin.SetMemberships().Uuid(uuid)
                    .Channels(new List<PNMembership> { new PNMembership() { Channel = channel } })
                    .ExecuteAsync(),
                "seed memberships")
            .ConfigureAwait(false);
        Assertions.NoError(write.Status, "seed the memberships");
        RemoveMembershipAfterTest(uuid, channel);
        await Wait.Eventually(
                () => ReadMembershipsAsync(uuid),
                read => MembershipChannels(read.Result).Contains(channel),
                "seeded memberships")
            .ConfigureAwait(false);
    }

    private static void RemoveMembershipAfterTest(string uuid, string channel)
    {
        Cleanup.AfterTest("remove membership " + uuid + " " + channel, async () =>
            (await admin.RemoveMemberships().Uuid(uuid)
                .Channels(new List<string> { channel })
                .ExecuteAsync()
                .ConfigureAwait(false)).Status);
    }

    private static Task<PNResult<PNMembershipsResult>> ReadMembershipsAsync(string uuid)
    {
        return admin.GetMemberships().Uuid(uuid)
            .Include(new PNMembershipField[] { PNMembershipField.CHANNEL })
            .ExecuteAsync();
    }

    /// <summary>Adds the user to the channel members through the admin client and registers its removal.</summary>
    private static async Task SeedChannelMemberAsync(string channel, string uuid)
    {
        var write = await Retry.Transient(
                () => admin.SetChannelMembers().Channel(channel)
                    .Uuids(new List<PNChannelMember> { new PNChannelMember() { Uuid = uuid } })
                    .ExecuteAsync(),
                "seed channel members")
            .ConfigureAwait(false);
        Assertions.NoError(write.Status, "seed the channel members");
        RemoveChannelMemberAfterTest(channel, uuid);
        await Wait.Eventually(
                () => ReadChannelMembersAsync(channel),
                read => MemberUuids(read.Result).Contains(uuid),
                "seeded channel members")
            .ConfigureAwait(false);
    }

    private static void RemoveChannelMemberAfterTest(string channel, string uuid)
    {
        Cleanup.AfterTest("remove channel member " + channel + " " + uuid, async () =>
            (await admin.RemoveChannelMembers().Channel(channel)
                .Uuids(new List<string> { uuid })
                .ExecuteAsync()
                .ConfigureAwait(false)).Status);
    }

    private static Task<PNResult<PNChannelMembersResult>> ReadChannelMembersAsync(string channel)
    {
        return admin.GetChannelMembers().Channel(channel)
            .Include(new PNChannelMemberField[] { PNChannelMemberField.UUID })
            .ExecuteAsync();
    }

    private static List<string> MembershipChannels(PNMembershipsResult? result)
    {
        return result?.Memberships?
            .Select(item => item.ChannelMetadata?.Channel ?? string.Empty)
            .ToList() ?? new List<string>();
    }

    private static List<string> MemberUuids(PNChannelMembersResult? result)
    {
        return result?.ChannelMembers?
            .Select(item => item.UuidMetadata?.Uuid ?? string.Empty)
            .ToList() ?? new List<string>();
    }

    private static IReadOnlyList<RecordedCall> CallsSince(RecordingHttpClientService recorder, int mark, PNOperationType operation)
    {
        return recorder.Calls.Where(call => call.Index >= mark && call.Operation == operation).ToList();
    }

    private static string? FirstLine(ConsoleCapture capture, string prefix)
    {
        return capture.Lines.FirstOrDefault(line => line.StartsWith(prefix, StringComparison.Ordinal));
    }
}
