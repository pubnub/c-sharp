// snippet.using
using PubnubApi;

// snippet.end
using NUnit.Framework;
using PubnubApi.DocsSnippets.Support;

namespace PubnubApi.DocsSnippets.Live.ChannelGroup;

/// <summary>
/// Live tests of the channel group docs samples (src/PubnubApi.Snippets/ChannelGroup/ChannelGroupsSample.cs).
/// The text between a start marker and its end marker is the published sample. The arrangement is above it and the
/// assertions below it. The static pubnub field is the recording client of the open keyset, assigned in SetUp, so the
/// samples that use the shared client send their requests with the live keys.
/// </summary>
public class ChannelGroupsDocsTests : DocsSnippetTest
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
        //Create configuration
        PNConfiguration pnConfiguration = new PNConfiguration(new UserId("myUniqueUserId"))
        {
            SubscribeKey = "demo",
            PublishKey = "demo"
        };
        //Create a new PubNub instance
        Pubnub pubnub = new Pubnub(pnConfiguration);
        
        // snippet.end
        Assert.That(pnConfiguration.SubscribeKey, Is.EqualTo("demo"), "the documented subscribe key is not demo");
        Assert.That(pnConfiguration.PublishKey, Is.EqualTo("demo"), "the documented publish key is not demo");
        Assert.That(pnConfiguration.UserId.ToString(), Is.EqualTo(Resources.SampleUser),
            "the documented user id is not the sample user id");
        DocsClients.Track(pubnub);

        // The same user id on the live open keyset. Only the keys differ from the documented client.
        var live = DocsClients.Recording(Role.Open, pnConfiguration.UserId.ToString());
        var time = await live.Time().ExecuteAsync().ConfigureAwait(false);
        Assertions.NoError(time.Status, "time with the live open keys");
        Assertions.Timetoken(time.Result.Timetoken, "time with the live open keys");
    }

    [Test]
    public async Task AddToGroup()
    {
        using var capture = ConsoleCapture.Start();
        var recorder = DocsClients.RecorderOf(pubnub);
        var reader = DocsClients.Observer(Role.Open);
        var mark = recorder.Mark();
        DeleteGroupAfterTest(Resources.MyChannelGroup);

        // snippet.add_to_group
        try
        {
            PNResult<PNChannelGroupsAddChannelResult> cgAddChResponse = await pubnub.AddChannelsToChannelGroup()
                .ChannelGroup("myChannelGroup")
                .Channels(new string[] { "channel1", "channel2", "channel3" })
                .ExecuteAsync();

            PNChannelGroupsAddChannelResult cgAddChResult = cgAddChResponse.Result;
            PNStatus cgAddChStatus = cgAddChResponse.Status;

            if (!cgAddChStatus.Error && cgAddChResult != null)
            {
                Console.WriteLine("Channels successfully added to the channel group.");
            }
            else
            {
                Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(cgAddChStatus));
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request cannot be executed due to error: {ex.Message}");
        }
        // snippet.end

        var addCall = await recorder
            .WaitFor(PNOperationType.PNAddChannelsToGroupOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(addCall, "add_to_group add channels");
        Assertions.NoErrorPrinted(capture, "Request cannot be executed", "error");
        Assert.That(capture.Lines.Contains("Channels successfully added to the channel group."), Is.True,
            "add_to_group printed no success line");
        var channels = await Wait.Eventually(
            () => ChannelsOfGroupAsync(reader, Resources.MyChannelGroup),
            listed => listed.Contains(Resources.Channel1) && listed.Contains(Resources.Channel2)
                && listed.Contains(Resources.Channel3),
            "add_to_group channels of the group").ConfigureAwait(false);
        Assert.That(channels, Is.EquivalentTo(new[] { Resources.Channel1, Resources.Channel2, Resources.Channel3 }),
            "add_to_group left channels in the group that the sample did not add");
    }

    [Test]
    public async Task List()
    {
        var reader = DocsClients.Observer(Role.Open);
        await CreateGroupAsync(Resources.Cg1, Resources.Ch1, Resources.Ch2).ConfigureAwait(false);

        // snippet.list
        PNResult<PNChannelGroupsAllChannelsResult> cgListChResponse = await pubnub.ListChannelsForChannelGroup()
            .ChannelGroup("cg1")
            .ExecuteAsync();
        // snippet.end

        Assertions.NoError(cgListChResponse.Status, "list channel group cg1");
        Assert.That(cgListChResponse.Result.Channels, Is.EquivalentTo(new[] { Resources.Ch1, Resources.Ch2 }),
            "list did not return the channels that were added to cg1");
        Assert.That(await ChannelsOfGroupAsync(reader, Resources.Cg1).ConfigureAwait(false),
            Is.EquivalentTo(new[] { Resources.Ch1, Resources.Ch2 }),
            "the channel group cg1 changed while the sample listed it");
    }

    [Test]
    public async Task Remove()
    {
        var recorder = DocsClients.RecorderOf(pubnub);
        var reader = DocsClients.Observer(Role.Open);
        await CreateGroupAsync(Resources.Family, Resources.Son, Resources.Daughter).ConfigureAwait(false);
        var mark = recorder.Mark();

        // snippet.remove
        PNResult<PNChannelGroupsRemoveChannelResult> rmChFromCgResponse = await pubnub.RemoveChannelsFromChannelGroup()
            .ChannelGroup("family")
            .Channels(new string[] {
                "son"
            })
            .ExecuteAsync();
        // snippet.end

        var removeCall = await recorder
            .WaitFor(PNOperationType.PNRemoveChannelsFromGroupOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(removeCall, "remove channel son from family");
        Assertions.NoError(rmChFromCgResponse.Status, "remove channel son from family");
        var channels = await Wait.Eventually(
            () => ChannelsOfGroupAsync(reader, Resources.Family),
            listed => !listed.Contains(Resources.Son),
            "remove the channel son from family").ConfigureAwait(false);
        Assert.That(channels, Is.EquivalentTo(new[] { Resources.Daughter }),
            "remove left a channel in family that the sample did not remove, or removed the wrong channel");
    }

    [Test]
    public async Task Delete()
    {
        var recorder = DocsClients.RecorderOf(pubnub);
        var reader = DocsClients.Observer(Role.Open);
        await CreateGroupAsync(Resources.Family, Resources.Son).ConfigureAwait(false);
        var mark = recorder.Mark();

        // snippet.delete
        PNResult<PNChannelGroupsDeleteGroupResult> delCgResponse = await pubnub.DeleteChannelGroup()
            .ChannelGroup("family")
            .ExecuteAsync();
        // snippet.end

        var deleteCall = await recorder
            .WaitFor(PNOperationType.PNRemoveGroupOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(deleteCall, "delete channel group family");
        Assertions.NoError(delCgResponse.Status, "delete channel group family");
        var channels = await Wait.Eventually(
            () => ChannelsOfGroupAsync(reader, Resources.Family),
            listed => listed.Length == 0,
            "delete channel group family").ConfigureAwait(false);
        Assert.That(channels, Is.Empty, "the channel group family still lists channels after the delete");
    }

    /// <summary>Creates a channel group with the given channels, and deletes it at the end of the test.</summary>
    private static async Task CreateGroupAsync(string group, params string[] channels)
    {
        var admin = DocsClients.Observer(Role.Open);
        var added = await Retry.Transient(
            () => admin.AddChannelsToChannelGroup().ChannelGroup(group).Channels(channels).ExecuteAsync(),
            "add channels to " + group).ConfigureAwait(false);
        Assertions.NoError(added.Status, "create channel group " + group);
        DeleteGroupAfterTest(group, admin);
    }

    /// <summary>Registers the deletion of a channel group for the end of the test. A missing group is not an error.</summary>
    private static void DeleteGroupAfterTest(string group, Pubnub? admin = null)
    {
        var client = admin ?? DocsClients.Observer(Role.Open);
        Func<Task<PNStatus?>> remove = async () =>
        {
            var deleted = await client.DeleteChannelGroup().ChannelGroup(group).ExecuteAsync().ConfigureAwait(false);
            return deleted.Status;
        };
        Cleanup.AfterTest("delete channel group " + group, remove);
    }

    /// <summary>The channels of a channel group. Throws when the request fails.</summary>
    private static async Task<string[]> ChannelsOfGroupAsync(Pubnub reader, string group)
    {
        var result = await reader.ListChannelsForChannelGroup()
            .ChannelGroup(group)
            .ExecuteAsync()
            .ConfigureAwait(false);
        if (result.Status.Error)
        {
            throw new InvalidOperationException(
                $"list channels of the group failed: category {result.Status.Category}, status {result.Status.StatusCode}");
        }

        return result.Result?.Channels?.ToArray() ?? Array.Empty<string>();
    }
}
