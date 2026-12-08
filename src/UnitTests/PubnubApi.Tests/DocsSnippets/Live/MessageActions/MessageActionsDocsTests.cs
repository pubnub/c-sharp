// snippet.using
using PubnubApi;

// snippet.end
using NUnit.Framework;
using PubnubApi.DocsSnippets.Support;

namespace PubnubApi.DocsSnippets.Live.MessageActions;

/// <summary>
/// Live tests of the message actions docs samples (src/PubnubApi.Snippets/MessageActions/MessageActionsSample.cs).
/// The text between a start marker and its end marker is the published sample. The arrangement is above it and the
/// assertions below it. The static pubnub field is the recording client of the open keyset, assigned in SetUp, so the
/// samples that use the shared client send their requests with the live keys.
/// </summary>
public class MessageActionsDocsTests : DocsSnippetTest
{
    private static readonly TimeSpan RecordTimeout = TimeSpan.FromSeconds(15);

    private static Pubnub pubnub = null!;

    [SetUp]
    public void SetUp()
    {
        pubnub = DocsClients.Recording(Role.Open);
    }

    [Test]
    public async Task Init()
    {
        // snippet.init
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
    public async Task AddMessageActionBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.add_message_action_basic_usage
        try
        {
            pubnub.AddMessageAction()
                .Channel("my_channel")
                .MessageTimetoken(5610547826969050) // Replace with actual message timetoken
                .Action(new PNMessageAction { Type = "reaction", Value = "smiley_face" })
                .Execute(new PNAddMessageActionResultExt((result, status) =>
                {
                    if (!status.Error && result != null)
                    {
                        Console.WriteLine("Message action added successfully.");
                    }
                    else
                    {
                        Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(status));
                    }
                }));
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request cannot be executed due to error: {ex.Message}");
        }
        // snippet.end

        // Pinned success. The sample's message timetoken is a 16 digit value, not a 17 digit timetoken, and the service
        // still answers 200 and the sample prints success. The action is attached to whatever the value names, so the
        // reader is told it worked. This pins that answer. The published text should use a real timetoken.
        var addCall = await recorder
            .WaitFor(PNOperationType.PNPublishOperation, RecordTimeout, mark,
                call => call.Path.Contains("/message/5610547826969050", StringComparison.Ordinal))
            .ConfigureAwait(false);
        Assertions.RecordedOk(addCall, "add_message_action_basic_usage add with the fixed timetoken");
        Assert.That(addCall.StatusCode, Is.EqualTo(200), "the fixed timetoken was not answered with 200");
        await Wait.Eventually(
            () => Task.FromResult(capture.Lines.Contains("Message action added successfully.")),
            printed => printed,
            "add_message_action_basic_usage success line").ConfigureAwait(false);
        Assert.That(capture.Lines.Any(line => line.StartsWith("{", StringComparison.Ordinal)), Is.False,
            "add_message_action_basic_usage printed an error status for the fixed timetoken");

        // The live copy: a real message and its real timetoken.
        var message = await pubnub.Publish().Channel(Resources.MyChannel).Message("hello")
            .ExecuteAsync().ConfigureAwait(false);
        Assertions.NoError(message.Status, "publish the message for the live copy");
        var added = await pubnub.AddMessageAction()
            .Channel(Resources.MyChannel)
            .MessageTimetoken(message.Result.Timetoken)
            .Action(new PNMessageAction { Type = "reaction", Value = "smiley_face" })
            .ExecuteAsync()
            .ConfigureAwait(false);
        Assertions.NoError(added.Status, "add_message_action_basic_usage live copy");
        Assert.That(added.Result.MessageTimetoken, Is.EqualTo(message.Result.Timetoken),
            "the live copy attached the action to another message");
        Assert.That(added.Result.Action.Value, Is.EqualTo("smiley_face"), "the live copy stored another reaction");
    }

    [Test]
    public async Task RemoveMessageActionBasicUsage()
    {
        // Pins SDK finding 6 (src/Api/PubnubApi/Transport/Middleware.cs:76). This test must flip when the SDK is fixed:
        // then the sample runs without an exception and the assertions here change to the recorded success.
        // Pinned failure. The sample sets Uuid on the operation, and the SDK adds the same "uuid" query key again in
        // PreapareTransportRequest (src/Api/PubnubApi/Transport/Middleware.cs:76), so Execute throws an ArgumentException
        // before any request is sent. Nothing in the sample catches it. The try block only records the exception; the
        // markers and the sample text are unchanged.
        Exception? thrown = null;
        try
        {
        // snippet.remove_message_action_basic_usage
        pubnub.RemoveMessageAction()
            .Channel("my_channel")
            .MessageTimetoken(15701761818730000)
            .ActionTimetoken(15701775691010000)
            .Uuid("mytestuuid")
            .Execute(new PNRemoveMessageActionResultExt((result, status) =>
            {
                //empty result of type PNRemoveMessageActionResult.
            }));
        // snippet.end
        }
        catch (Exception ex)
        {
            thrown = ex;
        }

        Assert.That(thrown, Is.InstanceOf<ArgumentException>(),
            "remove_message_action_basic_usage did not throw the argument exception");
        Assert.That(thrown!.Message, Does.Contain("Key: uuid"),
            "remove_message_action_basic_usage threw for another reason than the duplicate uuid key");

        // The live copy without Uuid: the request uses the client's own user id, which is the author of the action.
        var message = await pubnub.Publish().Channel(Resources.MyChannel).Message("hello")
            .ExecuteAsync().ConfigureAwait(false);
        Assertions.NoError(message.Status, "publish the message for the live copy");
        var added = await pubnub.AddMessageAction()
            .Channel(Resources.MyChannel)
            .MessageTimetoken(message.Result.Timetoken)
            .Action(new PNMessageAction { Type = "reaction", Value = "smiley_face" })
            .ExecuteAsync()
            .ConfigureAwait(false);
        Assertions.NoError(added.Status, "add the action for the live copy");
        var removed = await pubnub.RemoveMessageAction()
            .Channel(Resources.MyChannel)
            .MessageTimetoken(message.Result.Timetoken)
            .ActionTimetoken(added.Result.ActionTimetoken)
            .ExecuteAsync()
            .ConfigureAwait(false);
        Assertions.NoError(removed.Status, "remove_message_action_basic_usage live copy");
        var actions = await Wait.Eventually(
            () => ActionTimetokensAsync(pubnub),
            listed => !listed.Contains(added.Result.ActionTimetoken),
            "the removed action of the live copy").ConfigureAwait(false);
        Assert.That(actions.Contains(added.Result.ActionTimetoken), Is.False,
            "the live copy left the removed action in the message actions");
    }

    [Test]
    public async Task GetMessageActionsBasicUsage()
    {
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.get_message_actions_basic_usage
        pubnub.GetMessageActions()
            .Channel("my_channel")
            .Execute(new PNGetMessageActionsResultExt((result, status) =>
            {
                //result is of type PNGetMessageActionsResult.
            }));
        // snippet.end

        // The callback body is empty, so the list is not observable in the sample. The test proves the request asked the
        // channel of the sample and was answered with 2xx. The live copy below reads the list that the sample would read.
        var getCall = await recorder
            .WaitFor(PNOperationType.PNGetMessageActionsOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(getCall, "get_message_actions_basic_usage get message actions");
        Assert.That(getCall.Path.Contains("/channel/my_channel"), Is.True,
            "get_message_actions_basic_usage did not ask for the channel of the sample");

        var message = await pubnub.Publish().Channel(Resources.MyChannel).Message("hello")
            .ExecuteAsync().ConfigureAwait(false);
        Assertions.NoError(message.Status, "publish the message for the live copy");
        var added = await pubnub.AddMessageAction()
            .Channel(Resources.MyChannel)
            .MessageTimetoken(message.Result.Timetoken)
            .Action(new PNMessageAction { Type = "reaction", Value = "smiley_face" })
            .ExecuteAsync()
            .ConfigureAwait(false);
        Assertions.NoError(added.Status, "add the action for the live copy");
        var listed = await Wait.Eventually(
            () => ActionTimetokensAsync(pubnub),
            actions => actions.Contains(added.Result.ActionTimetoken),
            "the action of the live copy in the message actions").ConfigureAwait(false);
        Assert.That(listed.Contains(added.Result.ActionTimetoken), Is.True,
            "the live copy of get message actions did not list the added action");
    }

    /// <summary>The action timetokens on the sample channel, from a get message actions of the client.</summary>
    private static async Task<long[]> ActionTimetokensAsync(Pubnub client)
    {
        var result = await client.GetMessageActions()
            .Channel(Resources.MyChannel)
            .ExecuteAsync()
            .ConfigureAwait(false);
        if (result.Status.Error)
        {
            throw new InvalidOperationException(
                $"get message actions failed: category {result.Status.Category}, status {result.Status.StatusCode}");
        }

        return result.Result?.MessageActions.Select(item => item.ActionTimetoken).ToArray() ?? Array.Empty<long>();
    }

    private static string? FirstLine(ConsoleCapture capture, string prefix)
    {
        return capture.Lines.FirstOrDefault(line => line.StartsWith(prefix, StringComparison.Ordinal));
    }
}
