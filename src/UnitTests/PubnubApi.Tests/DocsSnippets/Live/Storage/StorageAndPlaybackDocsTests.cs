// snippet.using
using PubnubApi;

// snippet.end
using System.Text.RegularExpressions;
using NUnit.Framework;
using PubnubApi.DocsSnippets.Support;

namespace PubnubApi.DocsSnippets.Live.Storage;

/// <summary>
/// Live tests of the message persistence docs samples (src/PubnubApi.Snippets/Storage/StorageAndPlaybackSample.cs).
/// The text between a start marker and its end marker is the published sample. The arrangement is above it and the
/// assertions below it. The static pubnub field is the recording client of the open keyset, assigned in SetUp, so the
/// samples that use the shared client send their requests with the live keys.
/// The samples read fixed channels and fixed timetokens from 2017 to 2019. The tests store their own messages on the
/// channels the samples read, and the delete samples remove only the messages a test stored, because the sample ranges
/// lie in the past and remove nothing.
/// </summary>
public class StorageAndPlaybackDocsTests : DocsSnippetTest
{
    private static readonly TimeSpan RecordTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan StoredTimeout = TimeSpan.FromSeconds(30);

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
    public async Task FetchHistoryBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        var recorder = DocsClients.RecorderOf(pubnub);
        var observer = DocsClients.Observer(Role.Open);
        var stored = await PublishStored(observer, Resources.MyChannel, "fetch_history_basic_usage")
            .ConfigureAwait(false);
        await WaitStored(observer, Resources.MyChannel, stored).ConfigureAwait(false);
        var mark = recorder.Mark();

        // snippet.fetch_history_basic_usage
        try
        {
            // Fetch historical messages
            PNResult<PNFetchHistoryResult> fetchHistoryResponse = await pubnub.FetchHistory()
                .Channels(new string[] { "my_channel" })
                .IncludeMeta(true)
                .IncludeCustomMessageType(true)
                .MaximumPerChannel(25)
                .ExecuteAsync();
            
            PNFetchHistoryResult fetchHistoryResult = fetchHistoryResponse.Result;
            PNStatus status = fetchHistoryResponse.Status;

            if (!status.Error && fetchHistoryResult != null)
            {
                Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(fetchHistoryResult));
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

        var fetchCall = await recorder
            .WaitFor(PNOperationType.PNFetchHistoryOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(fetchCall, "fetch_history_basic_usage fetch");
        Assertions.NoErrorPrinted(capture, "Request cannot be executed");
        Assert.That(capture.Text.Contains(stored.ToString()), Is.True,
            "fetch_history_basic_usage printed no history that holds the stored message");
    }

    [Test]
    public async Task FetchHistorySynchronous()
    {
        var recorder = DocsClients.RecorderOf(pubnub);
        var observer = DocsClients.Observer(Role.Open);
        var stored = await PublishStored(observer, Resources.MyChannel, "fetch_history_synchronous")
            .ConfigureAwait(false);
        await WaitStored(observer, Resources.MyChannel, stored).ConfigureAwait(false);
        var mark = recorder.Mark();

        // snippet.fetch_history_synchronous
        pubnub.FetchHistory()
            .Channels(new string[] { "my_channel" })
            .IncludeMeta(true)
            .MaximumPerChannel(25)
            .Execute(new PNFetchHistoryResultExt((result, status) =>
            {

            }));
        // snippet.end

        var fetchCall = await recorder
            .WaitFor(PNOperationType.PNFetchHistoryOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        // The sample's callback has an empty body, so the request is the only effect a test can see. The status and
        // the path prove that the request went to the channel. The live copy reads the result through the same
        // callback shape and checks the stored message in it.
        Assertions.RecordedOk(fetchCall, "fetch_history_synchronous fetch");
        Assert.That(fetchCall.Path.Contains(Resources.MyChannel, StringComparison.Ordinal), Is.True,
            "fetch_history_synchronous did not fetch the sample channel");

        var answer = new TaskCompletionSource<PNFetchHistoryResult?>(TaskCreationOptions.RunContinuationsAsynchronously);
        observer.FetchHistory()
            .Channels(new string[] { Resources.MyChannel })
            .IncludeMeta(true)
            .MaximumPerChannel(25)
            .Execute(new PNFetchHistoryResultExt((result, status) => answer.TrySetResult(status.Error ? null : result)));
        var fetched = await answer.Task.WaitAsync(RecordTimeout).ConfigureAwait(false);
        Assert.That(fetched != null && fetched.Messages != null
            && fetched.Messages.TryGetValue(Resources.MyChannel, out var items)
            && items.Any(item => item.Timetoken == stored), Is.True,
            "the callback shape of fetch_history_synchronous did not return the stored message");
    }

    [Test]
    public async Task DeleteMessagesBasicUsage()
    {
        var recorder = DocsClients.RecorderOf(pubnub);
        var observer = DocsClients.Observer(Role.Open);
        var stored = await PublishStored(observer, Resources.HistoryChannel, "delete_messages_basic_usage")
            .ConfigureAwait(false);
        await WaitStored(observer, Resources.HistoryChannel, stored).ConfigureAwait(false);
        var mark = recorder.Mark();

        // snippet.delete_messages_basic_usage
        PNResult<PNDeleteMessageResult> delMsgResponse = await pubnub.DeleteMessages()
            .Channel("history_channel")
            .Start(15088506076921021)
            .End(15088532035597390)
            .ExecuteAsync();

        PNDeleteMessageResult delMsgResult = delMsgResponse.Result;
        PNStatus status = delMsgResponse.Status;

        if (status != null && status.Error)
        {
            //Check for any error
            Console.WriteLine(status.ErrorData.Information);
        }
        else if (delMsgResult != null)
        {
            //Expect empty object
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(delMsgResult));
        }
        // snippet.end

        var deleteCall = await recorder
            .WaitFor(PNOperationType.PNDeleteMessageOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(deleteCall, "delete_messages_basic_usage delete");
        Assertions.NoError(delMsgResponse.Status, "delete_messages_basic_usage delete");
        // The sample range lies in 2017, before the stored message, so the stored message stays.
        var kept = await StoredTimetokens(observer, Resources.HistoryChannel).ConfigureAwait(false);
        Assert.That(kept.Contains(stored), Is.True, "the sample range removed the stored message");
        await DeleteStored(observer, Resources.HistoryChannel, stored).ConfigureAwait(false);
    }

    [Test]
    public async Task DeleteMessagesSynchronous()
    {
        using var capture = ConsoleCapture.Start();
        var recorder = DocsClients.RecorderOf(pubnub);
        var observer = DocsClients.Observer(Role.Open);
        var stored = await PublishStored(observer, Resources.HistoryChannel, "delete_messages_synchronous")
            .ConfigureAwait(false);
        await WaitStored(observer, Resources.HistoryChannel, stored).ConfigureAwait(false);
        var mark = recorder.Mark();

        // snippet.delete_messages_synchronous
        pubnub.DeleteMessages()
            .Channel("history_channel")
            .Start(15088506076921021)
            .End(15088532035597390)
            .Execute(new PNDeleteMessageResultExt(
                (result, status) => {
                    if (status != null && status.Error) {
                        //Check for any error
                        Console.WriteLine(status.ErrorData.Information);
                    }
                    else if (result != null) {
                        //Expect empty object
                        Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(result));
                    }
                }
            ));
        // snippet.end

        var deleteCall = await recorder
            .WaitFor(PNOperationType.PNDeleteMessageOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(deleteCall, "delete_messages_synchronous delete");
        // The callback prints the result when the delete succeeds, so the test waits for that line.
        await Wait.Eventually(
            () => Task.FromResult(capture.Lines.Count),
            count => count > 0,
            "delete_messages_synchronous callback line").ConfigureAwait(false);
        Assertions.NoErrorPrinted(capture);
        var kept = await StoredTimetokens(observer, Resources.HistoryChannel).ConfigureAwait(false);
        Assert.That(kept.Contains(stored), Is.True, "the sample range removed the stored message");
        await DeleteStored(observer, Resources.HistoryChannel, stored).ConfigureAwait(false);
    }

    [Test]
    public async Task DeleteSpecificMessage()
    {
        var recorder = DocsClients.RecorderOf(pubnub);
        var observer = DocsClients.Observer(Role.Open);
        var stored = await PublishStored(observer, Resources.HistoryChannel, "delete_specific_message")
            .ConfigureAwait(false);
        await WaitStored(observer, Resources.HistoryChannel, stored).ConfigureAwait(false);
        var mark = recorder.Mark();

        // snippet.delete_specific_message
        PNResult<PNDeleteMessageResult> delMsgResponse = await pubnub.DeleteMessages()
            .Channel("history_channel")
            .Start(15526611838554309)
            .End(15526611838554310)
            .ExecuteAsync();

        PNDeleteMessageResult delMsgResult = delMsgResponse.Result;
        PNStatus status = delMsgResponse.Status;

        if (status != null && status.Error)
        {
            //Check for any error
            Console.WriteLine(status.ErrorData.Information);
        }
        else if (delMsgResult != null)
        {
            //Expect empty object
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(delMsgResult));
        }
        // snippet.end

        var deleteCall = await recorder
            .WaitFor(PNOperationType.PNDeleteMessageOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(deleteCall, "delete_specific_message delete");
        Assertions.NoError(delMsgResponse.Status, "delete_specific_message delete");
        // The sample names the message at 2019 timetoken 15526611838554310, which no test stores, so the stored one stays.
        var kept = await StoredTimetokens(observer, Resources.HistoryChannel).ConfigureAwait(false);
        Assert.That(kept.Contains(stored), Is.True, "the sample range removed the stored message");
        await DeleteStored(observer, Resources.HistoryChannel, stored).ConfigureAwait(false);
    }

    [Test]
    public async Task MessageCountsBasicUsage()
    {
        var recorder = DocsClients.RecorderOf(pubnub);
        var observer = DocsClients.Observer(Role.Open);
        var stored = await PublishStored(observer, Resources.MessageCountChannel, "message_counts_basic_usage")
            .ConfigureAwait(false);
        await WaitCounted(observer, Resources.MessageCountChannel, stored - 1, 1).ConfigureAwait(false);
        var mark = recorder.Mark();

        // snippet.message_counts_basic_usage
        PNResult<PNMessageCountResult> msgCountResponse = await pubnub.MessageCounts()
            .Channels(new string[] { "message_count_channel" })
            .ChannelsTimetoken(new long[] { 15088506076921021 })
            .ExecuteAsync();

        PNMessageCountResult msgCountResult = msgCountResponse.Result;
        PNStatus status = msgCountResponse.Status;

        if (status != null && status.Error)
        {
            //Check for any error
            Console.WriteLine(status.ErrorData.Information);
        }
        else
        {
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(msgCountResult));
        }
        // snippet.end

        var countCall = await recorder
            .WaitFor(PNOperationType.PNMessageCountsOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(countCall, "message_counts_basic_usage count");
        Assertions.NoError(msgCountResponse.Status, "message_counts_basic_usage count");
        // The sample counts from 2017, so the count holds every message of the channel since then.
        Assert.That(msgCountResponse.Result.Channels.TryGetValue(Resources.MessageCountChannel, out var counted)
            && counted >= 1, Is.True, "the sample count of the channel is below the stored message");
        // A count from just before the stored message holds exactly that message.
        var exact = await MessageCountSince(observer, Resources.MessageCountChannel, stored - 1).ConfigureAwait(false);
        Assert.That(exact, Is.EqualTo(1L), "the count since the stored message is not one");
    }

    [Test]
    public async Task MessageCountsSynchronous()
    {
        using var capture = ConsoleCapture.Start();
        var recorder = DocsClients.RecorderOf(pubnub);
        var observer = DocsClients.Observer(Role.Open);
        var stored = await PublishStored(observer, Resources.MessageCountChannel, "message_counts_synchronous")
            .ConfigureAwait(false);
        await WaitCounted(observer, Resources.MessageCountChannel, stored - 1, 1).ConfigureAwait(false);
        var mark = recorder.Mark();

        // snippet.message_counts_synchronous
        pubnub.MessageCounts()
            .Channels(new string[] { "message_count_channel" })
            .ChannelsTimetoken(new long[] { 15088506076921021 })
            .Execute(new PNMessageCountResultExt(
            (result, status) => {
                if (status != null && status.Error)
                {
                    //Check for any error
                    Console.WriteLine(status.ErrorData.Information);
                }
                else
                {
                    Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(result));
                }
            }));
        // snippet.end

        var countCall = await recorder
            .WaitFor(PNOperationType.PNMessageCountsOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(countCall, "message_counts_synchronous count");
        var printed = await Wait.Eventually(
            () => Task.FromResult(capture.Lines.FirstOrDefault(
                line => line.Contains(Resources.MessageCountChannel, StringComparison.Ordinal))),
            line => line != null,
            "message_counts_synchronous count line").ConfigureAwait(false);
        var match = Regex.Match(printed!, "\"" + Resources.MessageCountChannel + "\":(\\d+)");
        Assert.That(match.Success && long.Parse(match.Groups[1].Value) >= 1, Is.True,
            "the printed count of the channel is below the stored message");
        Assertions.NoErrorPrinted(capture);
    }

    [Test]
    public async Task MessageCountsMultipleChannels()
    {
        var recorder = DocsClients.RecorderOf(pubnub);
        var observer = DocsClients.Observer(Role.Open);
        var first = await PublishStored(observer, Resources.MessageCountChannel, "message_counts_multiple_channels")
            .ConfigureAwait(false);
        var second = await PublishStored(observer, Resources.MessageCountChannel2, "message_counts_multiple_channels")
            .ConfigureAwait(false);
        await WaitCounted(observer, Resources.MessageCountChannel, first - 1, 1).ConfigureAwait(false);
        await WaitCounted(observer, Resources.MessageCountChannel2, second - 1, 1).ConfigureAwait(false);
        var mark = recorder.Mark();

        // snippet.message_counts_multiple_channels
        PNResult<PNMessageCountResult> msgCountResponse = await pubnub.MessageCounts()
            .Channels(new string[] { "message_count_channel", "message_count_channel2" })
            .ChannelsTimetoken(new long[] { 15088506076921021, 15088506076921131 })
            .ExecuteAsync();

        PNMessageCountResult msgCountResult = msgCountResponse.Result;
        PNStatus status = msgCountResponse.Status;

        if (status != null && status.Error)
        {
            //Check for any error
            Console.WriteLine(status.ErrorData.Information);
        }
        else
        {
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(msgCountResult));
        }
        // snippet.end

        var countCall = await recorder
            .WaitFor(PNOperationType.PNMessageCountsOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(countCall, "message_counts_multiple_channels count");
        Assertions.NoError(msgCountResponse.Status, "message_counts_multiple_channels count");
        Assert.That(msgCountResponse.Result.Channels.TryGetValue(Resources.MessageCountChannel, out var firstCount)
            && firstCount >= 1, Is.True, "the count of the first channel is below the stored message");
        Assert.That(msgCountResponse.Result.Channels.TryGetValue(Resources.MessageCountChannel2, out var secondCount)
            && secondCount >= 1, Is.True, "the count of the second channel is below the stored message");
    }

    [Test]
    public async Task HistoryBasicUsage()
    {
        var observer = DocsClients.Observer(Role.Open);
        var stored = await PublishStored(observer, Resources.HistoryChannel, "history_basic_usage")
            .ConfigureAwait(false);
        await WaitStored(observer, Resources.HistoryChannel, stored).ConfigureAwait(false);

        // snippet.history_basic_usage
        PNResult<PNHistoryResult> historyResponse = await pubnub.History()
            .Channel("history_channel") // where to fetch history from
            .Count(100) // how many items to fetch
            .ExecuteAsync();
        // snippet.end

        Assertions.NoError(historyResponse.Status, "history_basic_usage history");
        Assert.That(historyResponse.Result?.Messages?.Any(item => EntryHas(observer, item, "history_basic_usage")) == true,
            Is.True, "the history of the sample channel does not hold the stored message");
    }

    [Test]
    public async Task HistorySynchronous()
    {
        var recorder = DocsClients.RecorderOf(pubnub);
        var observer = DocsClients.Observer(Role.Open);
        var stored = await PublishStored(observer, Resources.HistoryChannel, "history_synchronous")
            .ConfigureAwait(false);
        await WaitStored(observer, Resources.HistoryChannel, stored).ConfigureAwait(false);
        var mark = recorder.Mark();

        // snippet.history_synchronous
        pubnub.History()
            .Channel("history_channel") // where to fetch history from
            .Count(100) // how many items to fetch
            .Execute(new PNHistoryResultExt(
                (result, status) => {
                }
            ));
        // snippet.end

        var historyCall = await recorder
            .WaitFor(PNOperationType.PNHistoryOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        // The sample's callback has an empty body. The status and the path prove the request, and the live copy reads
        // the messages through the same callback shape.
        Assertions.RecordedOk(historyCall, "history_synchronous history");
        Assert.That(historyCall.Path.Contains(Resources.HistoryChannel, StringComparison.Ordinal), Is.True,
            "history_synchronous did not read the sample channel");

        var answer = new TaskCompletionSource<PNHistoryResult?>(TaskCreationOptions.RunContinuationsAsynchronously);
        observer.History()
            .Channel(Resources.HistoryChannel)
            .Count(100)
            .Execute(new PNHistoryResultExt((result, status) => answer.TrySetResult(status.Error ? null : result)));
        var read = await answer.Task.WaitAsync(RecordTimeout).ConfigureAwait(false);
        Assert.That(read?.Messages?.Any(item => EntryHas(observer, item, "history_synchronous")) == true, Is.True,
            "the callback shape of history_synchronous did not return the stored message");
    }

    [Test]
    public async Task HistoryReverse()
    {
        var observer = DocsClients.Observer(Role.Open);
        long last = 0;
        for (var i = 0; i < 3; i++)
        {
            last = await PublishStored(observer, Resources.MyChannel, "history_reverse").ConfigureAwait(false);
        }

        await WaitStored(observer, Resources.MyChannel, last).ConfigureAwait(false);

        // snippet.history_reverse
        PNResult<PNHistoryResult> historyResponse = await pubnub.History()
            .Channel("my_channel") // where to fetch history from
            .Count(3) // how many items to fetch
            .Reverse(true) // should go in reverse?
            .ExecuteAsync();
        // snippet.end

        Assertions.NoError(historyResponse.Status, "history_reverse history");
        int count = historyResponse.Result?.Messages?.Count ?? 0;
        Assert.That(count, Is.EqualTo(3), "history_reverse did not return the three messages of Count(3)");
        // Reverse(true) reads oldest first, so the start token of the page is older than its end token.
        long start = historyResponse.Result?.StartTimeToken ?? 0;
        long end = historyResponse.Result?.EndTimeToken ?? 0;
        Assertions.Timetoken(start, "history_reverse start token");
        Assertions.Timetoken(end, "history_reverse end token");
        Assert.That(start, Is.LessThan(end), "history_reverse did not read oldest first");
    }

    [Test]
    public async Task HistoryStartTimetoken()
    {
        var observer = DocsClients.Observer(Role.Open);
        var stored = await PublishStored(observer, Resources.MyChannel, "history_start_timetoken")
            .ConfigureAwait(false);
        await WaitStored(observer, Resources.MyChannel, stored).ConfigureAwait(false);

        // snippet.history_start_timetoken
        PNResult<PNHistoryResult> historyResponse = await pubnub.History()
            .Channel("my_channel") // where to fetch history from
            .Start(13847168620721752L) // first timestamp
            .Reverse(true) // should go in reverse?
            .ExecuteAsync();
        // snippet.end

        Assertions.NoError(historyResponse.Status, "history_start_timetoken history");
        int count = historyResponse.Result?.Messages?.Count ?? 0;
        Assert.That(count >= 1, Is.True, "history_start_timetoken returned no messages after the sample start");
        // The start is exclusive, so every returned message is newer than it.
        long start = historyResponse.Result?.StartTimeToken ?? 0;
        Assert.That(start > 13847168620721752L, Is.True,
            "history_start_timetoken returned a message at or before the sample start");
    }

    [Test]
    public async Task HistoryStartEndTimetoken()
    {
        var observer = DocsClients.Observer(Role.Open);
        var stored = await PublishStored(observer, Resources.MyChannel, "history_start_end_timetoken")
            .ConfigureAwait(false);
        await WaitStored(observer, Resources.MyChannel, stored).ConfigureAwait(false);

        // snippet.history_start_end_timetoken
        PNResult<PNHistoryResult> historyResponse = await pubnub.History()
            .Channel("my_channel") // where to fetch history from
            .Count(100) // how many items to fetch
            .Start(-1) // first timestamp
            .End(13847168819178600L) // last timestamp
            .Reverse(true) // should go in reverse?
            .ExecuteAsync();
        // snippet.end

        Assertions.NoError(historyResponse.Status, "history_start_end_timetoken history");
        // The end of the sample range is in 2018, so no message stored now falls inside it.
        int count = historyResponse.Result?.Messages?.Count ?? 0;
        Assert.That(count, Is.EqualTo(0), "history_start_end_timetoken returned messages from the 2018 range");
    }

    [Test]
    public async Task HistoryIncludeTimetoken()
    {
        var observer = DocsClients.Observer(Role.Open);
        var stored = await PublishStored(observer, Resources.HistoryChannel, "history_include_timetoken")
            .ConfigureAwait(false);
        await WaitStored(observer, Resources.HistoryChannel, stored).ConfigureAwait(false);

        // snippet.history_include_timetoken
        PNResult<PNHistoryResult> historyResponse = await pubnub.History()
            .Channel("history_channel") // where to fetch history from
            .Count(100) // how many items to fetch
            .IncludeTimetoken(true) // include timetoken with each entry
            .ExecuteAsync();
        // snippet.end

        Assertions.NoError(historyResponse.Status, "history_include_timetoken history");
        // The newest message of the channel is the stored one, so Count(100) includes it.
        Assert.That(historyResponse.Result?.Messages?.Any(item => item.Timetoken == stored) == true, Is.True,
            "the history with IncludeTimetoken does not carry the stored message's timetoken");
    }

#nullable disable
    // snippet.history_paging_example
    public class PubnubRecursiveHistoryFetcher {
        private static Pubnub pubnub;

        public abstract class CallbackSkeleton {
            public abstract void HandleResponse(PNHistoryResult result);
        }

        public PubnubRecursiveHistoryFetcher() {
            // NOTICE: for demo/demo pub/sub keys Message Persistence is disabled,
            // so use your pub/sub keys instead
            PNConfiguration pnConfiguration = new PNConfiguration(new UserId("myUniqueUserId"));
            pnConfiguration.SubscribeKey = "demo";
            pubnub = new Pubnub(pnConfiguration);
        }

        static public void Main() {
            PubnubRecursiveHistoryFetcher fetcher = new PubnubRecursiveHistoryFetcher();
            GetAllMessages(new DemoCallbackSkeleton());
        }

        public static void GetAllMessages(CallbackSkeleton callback) {
            GetAllMessages(-1L, callback);
        }

        public static void GetAllMessages(long startTimestamp, CallbackSkeleton callback) {
            CountdownEvent latch = new CountdownEvent(1);

            pubnub.History()
                .Channel("history_channel") // where to fetch history from
                .Count(100) // how many items to fetch
                .Start(startTimestamp) // first timestamp
                .Execute(new DemoHistoryResult(callback));
        }

        public class DemoHistoryResult : PNCallback<PNHistoryResult> {
            CallbackSkeleton internalCallback;
            public DemoHistoryResult(CallbackSkeleton callback) {
                this.internalCallback = callback;
            }
            public override void OnResponse(PNHistoryResult result, PNStatus status) {
                if (!status.Error && result != null && result.Messages != null && result.Messages.Count > 0) {
                    Console.WriteLine(result.Messages.Count);
                    Console.WriteLine("start:" + result.StartTimeToken.ToString());
                    Console.WriteLine("end:" + result.EndTimeToken.ToString());

                    internalCallback.HandleResponse(result);
                    GetAllMessages(result.EndTimeToken, this.internalCallback);
                }
            }
        };

        public class DemoCallbackSkeleton : CallbackSkeleton {
            public override void HandleResponse(PNHistoryResult result) {
                //Handle the result
            }
        }
    }
    // snippet.end
// lint: used-by HistoryPagingExampleOnDemoKeys
#nullable restore

    [Test]
    public async Task HistoryPagingExampleOnDemoKeys()
    {
        using var capture = ConsoleCapture.Start();
        var observer = DocsClients.Observer(Role.Open);
        var stored = new List<long>();
        for (var i = 1; i <= 3; i++)
        {
            stored.Add(await PublishStored(observer, Resources.HistoryChannel, "history_paging_example " + i)
                .ConfigureAwait(false));
        }

        await WaitStored(observer, Resources.HistoryChannel, stored[^1]).ConfigureAwait(false);

        // The sample builds its own client with the demo subscribe key, so the test cannot hand it the live keys. The
        // test cannot reach that client either, so it cannot destroy it. The client makes only history calls and never
        // subscribes or starts a heartbeat, so it leaves no background loop. Its callback prints only the messages it
        // receives, so a demo keyset that returns no messages prints nothing. The absence wait proves that nothing
        // arrives, and the pinned status below names the answer the sample gets.
        PubnubRecursiveHistoryFetcher.Main();
        await Wait.SleepToProveAbsence(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
        Assert.That(capture.Lines.Count, Is.EqualTo(0),
            "history_paging_example printed a line with the demo keys, so the sample reached the history");

        // The first page of the sample on the demo keyset. The read succeeds, and it holds no message, because message
        // persistence is disabled on the demo keyset, so the sample has nothing to print.
        var demo = DocsClients.Track(new Pubnub(new PNConfiguration(new UserId(Resources.SampleUser))
        {
            SubscribeKey = "demo",
            PublishKey = "demo",
        }));
        var refused = await demo.History()
            .Channel(Resources.HistoryChannel)
            .Count(100)
            .Start(-1L)
            .ExecuteAsync()
            .ConfigureAwait(false);
        Assertions.NoError(refused.Status, "the first page with the demo keys");
        Assert.That(refused.Status.StatusCode, Is.EqualTo(200),
            "the first page with the demo keys did not answer 200");
        int demoCount = refused.Result?.Messages?.Count ?? 0;
        Assert.That(demoCount, Is.EqualTo(0), "the first page with the demo keys holds messages");

        // The live copy pages the same way with the live keys, two messages at a time, and reads every stored message.
        var pages = await PageHistory(observer, Resources.HistoryChannel, 2).ConfigureAwait(false);
        var paged = pages.SelectMany(page => page).ToList();

        // Observation only: the per-page timetokens show how the pages meet, so a failing run carries the boundary behavior.
        for (var i = 0; i < pages.Count; i++)
        {
            Console.WriteLine(
                $"history paging page {i + 1} of {pages.Count}: " +
                string.Join(",", pages[i].Select(item => item.Timetoken)));
        }

        // The paging returns every stored message, and nothing else carrying this test's marker.
        foreach (var token in stored)
        {
            Assert.That(paged.Any(item => item.Timetoken == token), Is.True,
                "the paging with the live keys missed a stored message");
        }

        var marked = paged
            .Where(item => item.Entry.Contains("history_paging_example", StringComparison.Ordinal))
            .Select(item => item.Timetoken)
            .Distinct()
            .OrderBy(token => token)
            .ToList();
        Assert.That(marked, Is.EqualTo(stored.OrderBy(token => token).ToList()),
            "the paging returned a message with the marker that the test did not store");

        // The repeats come from the sample paging with EndTimeToken (docs finding 25): legacy History() returns a page
        // oldest first, EndTimeToken is the newest timetoken of that page, and the next call starts there, so each round
        // reads the previous page again minus its newest message. The sample makes no claim about the order of pages.

    }

    /// <summary>Publishes a message that is stored in history and returns the timetoken the server assigned. Setup only.</summary>
    private static async Task<long> PublishStored(Pubnub publisher, string channel, object message)
    {
        var published = await Retry.Transient(
            () => publisher.Publish().Channel(channel).Message(message).ShouldStore(true).ExecuteAsync(),
            "publish to " + channel).ConfigureAwait(false);
        Assertions.NoError(published.Status, "store a message on " + channel);
        Assertions.Timetoken(published.Result.Timetoken, "store a message on " + channel);
        return published.Result.Timetoken;
    }

    /// <summary>The timetokens of the messages a channel holds, newest first. Throws on a failed read, for the waits.</summary>
    private static async Task<List<long>> StoredTimetokens(Pubnub reader, string channel)
    {
        var history = await reader.FetchHistory()
            .Channels(new string[] { channel })
            .MaximumPerChannel(100)
            .ExecuteAsync()
            .ConfigureAwait(false);
        if (history.Status.Error)
        {
            throw new InvalidOperationException(
                $"fetch history failed: category {history.Status.Category}, status {history.Status.StatusCode}");
        }

        if (history.Result?.Messages == null || !history.Result.Messages.TryGetValue(channel, out var items))
        {
            return new List<long>();
        }

        return items.Select(item => item.Timetoken).ToList();
    }

    /// <summary>Waits until the history of a channel lists the stored message, so the sample reads it.</summary>
    private static async Task WaitStored(Pubnub reader, string channel, long timetoken)
    {
        await Wait.Eventually(
            () => StoredTimetokens(reader, channel),
            tokens => tokens.Contains(timetoken),
            "stored message on " + channel,
            timeout: StoredTimeout).ConfigureAwait(false);
    }

    /// <summary>The number of messages a channel holds after a timetoken. Throws on a failed read, for the waits.</summary>
    private static async Task<long> MessageCountSince(Pubnub reader, string channel, long since)
    {
        var counted = await reader.MessageCounts()
            .Channels(new string[] { channel })
            .ChannelsTimetoken(new long[] { since })
            .ExecuteAsync()
            .ConfigureAwait(false);
        if (counted.Status.Error)
        {
            throw new InvalidOperationException(
                $"message counts failed: category {counted.Status.Category}, status {counted.Status.StatusCode}");
        }

        return counted.Result?.Channels != null && counted.Result.Channels.TryGetValue(channel, out var value)
            ? value
            : 0L;
    }

    /// <summary>Waits until the message count of a channel since a timetoken reaches the given number.</summary>
    private static async Task WaitCounted(Pubnub reader, string channel, long since, long atLeast)
    {
        await Wait.Eventually(
            () => MessageCountSince(reader, channel, since),
            count => count >= atLeast,
            "message count of " + channel,
            timeout: StoredTimeout).ConfigureAwait(false);
    }

    /// <summary>Whether the entry of a history item holds the text. Entries are read as JSON, the way the samples print them.</summary>
    private static bool EntryHas(Pubnub reader, PNHistoryItemResult item, string text)
    {
        return reader.JsonPluggableLibrary.SerializeToJsonString(item.Entry).Contains(text, StringComparison.Ordinal);
    }

    /// <summary>
    /// Deletes exactly one stored message with the range form the samples use: the start is the exclusive older bound,
    /// the end the inclusive newer bound. Then waits until the history no longer lists it.
    /// </summary>
    private static async Task DeleteStored(Pubnub client, string channel, long timetoken)
    {
        var deleted = await client.DeleteMessages()
            .Channel(channel)
            .Start(timetoken - 1)
            .End(timetoken)
            .ExecuteAsync()
            .ConfigureAwait(false);
        Assertions.NoError(deleted.Status, "delete the stored message on " + channel);
        await Wait.Eventually(
            () => StoredTimetokens(client, channel),
            tokens => !tokens.Contains(timetoken),
            "stored message removed from " + channel,
            timeout: StoredTimeout).ConfigureAwait(false);
    }

    /// <summary>
    /// Pages through a channel from the newest message to the oldest, the way the paging sample does: each page starts
    /// at the end timetoken of the page before. Returns the timetoken and entry of each message of each non-empty page.
    /// Throws on a failed page.
    /// </summary>
    private static async Task<List<List<(long Timetoken, string Entry)>>> PageHistory(
        Pubnub reader, string channel, int pageSize)
    {
        var read = new List<List<(long Timetoken, string Entry)>>();
        var start = -1L;
        for (var page = 0; page < 100; page++)
        {
            var history = await reader.History()
                .Channel(channel)
                .Count(pageSize)
                .Start(start)
                .IncludeTimetoken(true)
                .ExecuteAsync()
                .ConfigureAwait(false);
            if (history.Status.Error)
            {
                throw new InvalidOperationException(
                    $"history page failed: category {history.Status.Category}, status {history.Status.StatusCode}");
            }

            var items = history.Result?.Messages;
            if (items == null || items.Count == 0)
            {
                return read;
            }

            read.Add(items
                .Select(item => (item.Timetoken, reader.JsonPluggableLibrary.SerializeToJsonString(item.Entry)))
                .ToList());
            start = history.Result!.EndTimeToken;
        }

        throw new InvalidOperationException("the history of the sample channel has more than 100 pages");
    }
}
