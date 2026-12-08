// snippet.using
using PubnubApi;

// snippet.end
using NUnit.Framework;
using PubnubApi.DocsSnippets.Support;

namespace PubnubApi.DocsSnippets.Live.Push;

/// <summary>
/// Live tests of the mobile push docs samples (src/PubnubApi.Snippets/Push/PushSample.cs).
/// The text between a start marker and its end marker is the published sample. The arrangement is above it and the
/// assertions below it. The static pubnub field is the recording client of the open keyset, assigned in SetUp, so the
/// samples that use the shared client send their requests with the live keys. Push is enabled on the open keyset only.
/// The APNs device token of the samples is made up and has the shape of a real token (64 hex characters). The tests
/// remove its APNs registrations themselves, and the janitor cleans the token by its listed name.
/// </summary>
public class PushDocsTests : DocsSnippetTest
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

    // snippet.add_device_to_channel_basic_usage
    public class PushNotificationCallback : PNCallback<PNPushAddChannelResult>
    {
        public override void OnResponse(PNPushAddChannelResult result, PNStatus status)
        {
            if (!status.Error && result != null)
            {
                Console.WriteLine("Push notifications added to channels successfully.");
            }
            else
            {
                Console.WriteLine("Failed to add push notifications: " + pubnub.JsonPluggableLibrary.SerializeToJsonString(status));
            }
        }
    }
    
    public static void AddDeviceToChannelBasicUsage()
    {
        // Configuration
        PNConfiguration pnConfiguration = new PNConfiguration(new UserId("myUniqueUserId"))
        {
            SubscribeKey = "demo",
            PublishKey = "demo",
            Secure = true
        };

        // Initialize PubNub
        Pubnub pubnub = new Pubnub(pnConfiguration);
        
        try
        {
            // For FCM
            pubnub.AddPushNotificationsOnChannels()
                .PushType(PNPushType.FCM)
                .Channels(new string[] { "ch1", "ch2", "ch3" })
                .DeviceId("googleDevice")
                .Execute(new PushNotificationCallback());
        }
        catch (Exception ex)
        {
            Console.WriteLine($"FCM operation failed due to error: {ex.Message}");
        }

        try
        {
            // For APNS2
            pubnub.AddPushNotificationsOnChannels()
                .PushType(PNPushType.APNS2)
                .Channels(new string[] { "ch1", "ch2", "ch3" })
                .DeviceId("22715d97d7e63e44253a85ae35f3c102ad78f37732e782a59e4b18ef3232ce2a")
                .Topic("myapptopic")
                .Environment(PushEnvironment.Development)
                .Execute(new PushNotificationCallback());
        }
        catch (Exception ex)
        {
            Console.WriteLine($"APNS2 operation failed due to error: {ex.Message}");
        }
    }
    // snippet.end
// lint: used-by AddDeviceToChannelRuns

    [Test]
    public async Task AddDeviceToChannelRuns()
    {
        // Pins SDK finding 7 (src/Api/PubnubApi/EndPoint/Push/AddPushChannelOperation.cs:197-199): the refused push add is
        // reported as success. This test must flip when the SDK is fixed: then the copy's status reports the error.
        // The sample's requests go to the demo keyset, which accepts them: both callbacks print the success line. The
        // requests are not recorded, so the same two calls are made by a recorded copy with the demo keys, and the copy's
        // answers are asserted. The failure branch, which reads the static pubnub field the sample never assigns, is not
        // reached while the demo keyset accepts the calls.
        using var capture = ConsoleCapture.Start();

        AddDeviceToChannelBasicUsage();

        await Wait.Eventually(
            () => Task.FromResult(capture.Lines.Count(line =>
                line == "Push notifications added to channels successfully.")),
            count => count >= 2,
            "add_device_to_channel_basic_usage success lines").ConfigureAwait(false);
        Assert.That(capture.Lines.Any(line => line.StartsWith("Failed to add push notifications", StringComparison.Ordinal)),
            Is.False, "add_device_to_channel_basic_usage printed a failure line");
        Assert.That(capture.Lines.Any(line => line.Contains("operation failed due to error", StringComparison.Ordinal)),
            Is.False, "add_device_to_channel_basic_usage printed a catch message");

        var demo = DocsClients.RecordingWithKeys("demo", "demo", "myUniqueUserId");
        var demoRecorder = DocsClients.RecorderOf(demo);
        var fcmMark = demoRecorder.Mark();
        var fcmAdded = await demo.AddPushNotificationsOnChannels()
            .PushType(PNPushType.FCM)
            .Channels(new[] { Resources.Ch1, Resources.Ch2, Resources.Ch3 })
            .DeviceId(Resources.GoogleDevice)
            .ExecuteAsync()
            .ConfigureAwait(false);
        var fcmCall = await demoRecorder
            .WaitFor(PNOperationType.PushRegister, RecordTimeout, fcmMark)
            .ConfigureAwait(false);
        Assert.That(fcmCall.StatusCode, Is.EqualTo(403),
            "the FCM copy with the demo keys was not refused with 403, the sample prints success for it anyway");
        // Pinned SDK behavior: the service answers 403, the SDK reports the request as successful (AddPushChannelOperation.cs:199).
        Assert.That(fcmAdded.Status.Error, Is.False,
            "the FCM copy with the demo keys reports an error for the refused request, the SDK behavior changed");
        var apnsMark = demoRecorder.Mark();
        var apnsAdded = await demo.AddPushNotificationsOnChannels()
            .PushType(PNPushType.APNS2)
            .Channels(new[] { Resources.Ch1, Resources.Ch2, Resources.Ch3 })
            .DeviceId(Resources.AppleDeviceToken)
            .Topic(Resources.PushTopic)
            .Environment(PushEnvironment.Development)
            .ExecuteAsync()
            .ConfigureAwait(false);
        var apnsCall = await demoRecorder
            .WaitFor(PNOperationType.PushRegister, RecordTimeout, apnsMark)
            .ConfigureAwait(false);
        Assert.That(apnsCall.StatusCode, Is.EqualTo(403),
            "the APNS2 copy with the demo keys was not refused with 403, the sample prints success for it anyway");
        // Pinned SDK behavior: the service answers 403, the SDK reports the request as successful (AddPushChannelOperation.cs:199).
        Assert.That(apnsAdded.Status.Error, Is.False,
            "the APNS2 copy with the demo keys reports an error for the refused request, the SDK behavior changed");

        // The same call on the live open keyset works. Its registration is removed after the test.
        var live = DocsClients.Recording(Role.Open);
        RemoveFcmAfterTest(Resources.GoogleDevice);
        var added = await live.AddPushNotificationsOnChannels()
            .PushType(PNPushType.FCM)
            .Channels(new[] { Resources.Ch1, Resources.Ch2, Resources.Ch3 })
            .DeviceId(Resources.GoogleDevice)
            .ExecuteAsync()
            .ConfigureAwait(false);
        Assertions.NoError(added.Status, "the FCM add on the live open keyset");
        var listed = await Wait.Eventually(
            () => ChannelsOfDeviceAsync(live, PNPushType.FCM, Resources.GoogleDevice, apns: false),
            channels => channels.Contains(Resources.Ch1) && channels.Contains(Resources.Ch2)
                && channels.Contains(Resources.Ch3),
            "the FCM device after the live add").ConfigureAwait(false);
        Assert.That(listed, Is.EquivalentTo(new[] { Resources.Ch1, Resources.Ch2, Resources.Ch3 }),
            "the live FCM add listed channels the copy did not add");
    }

    [Test]
    public async Task ListChannelsForDeviceBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        await AddLiveAsync(PNPushType.FCM, Resources.GoogleDevice, Resources.Ch1, Resources.Ch2, Resources.Ch3)
            .ConfigureAwait(false);
        await AddLiveAsync(PNPushType.APNS2, Resources.AppleDeviceToken, Resources.Ch1, Resources.Ch2, Resources.Ch3)
            .ConfigureAwait(false);

        // snippet.list_channels_for_device_basic_usage
        // for FCM/GCM
        pubnub.AuditPushChannelProvisions()
            .DeviceId("googleDevice")
            .PushType(PNPushType.FCM)
            .Execute(new PNPushListProvisionsResultExt((r, s) =>
            {
                Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(r));
            }));

        // for APNS2
        pubnub.AuditPushChannelProvisions()
            .DeviceId("22715d97d7e63e44253a85ae35f3c102ad78f37732e782a59e4b18ef3232ce2a")
            .PushType(PNPushType.APNS2)
            .Topic("myapptopic")
            .Environment(PushEnvironment.Development)
            .Execute(new PNPushListProvisionsResultExt((r, s) =>
            {
                Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(r));
            }));
        // snippet.end

        await Wait.Eventually(
            () => Task.FromResult(capture.Lines.Count(line => line.StartsWith("{\"Channels\":", StringComparison.Ordinal))),
            count => count >= 2,
            "list_channels_for_device_basic_usage printed lines").ConfigureAwait(false);
        // The FCM device and the APNs device, which has a token shape now, both list the three channels.
        Assert.That(capture.Lines.Count(line => line.Contains("\"ch1\"") && line.Contains("\"ch3\"")), Is.EqualTo(2),
            "list_channels_for_device_basic_usage printed no listing of the devices with their channels");
        Assert.That(capture.Lines.Count(line => line == "{\"Channels\":[]}"), Is.EqualTo(0),
            "list_channels_for_device_basic_usage printed an empty listing");
        Assertions.NoErrorPrinted(capture, "error");
    }

    [Test]
    public async Task RemoveDeviceFromChannelBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        var reader = DocsClients.Observer(Role.Open);
        await AddLiveAsync(PNPushType.FCM, Resources.GoogleDevice, Resources.Ch1, Resources.Ch2, Resources.Ch3)
            .ConfigureAwait(false);
        await AddLiveAsync(PNPushType.APNS2, Resources.AppleDeviceToken, Resources.Ch1, Resources.Ch2, Resources.Ch3)
            .ConfigureAwait(false);

        // snippet.remove_device_from_channel_basic_usage
        // for FCM/GCM
        pubnub.RemovePushNotificationsFromChannels()
            .DeviceId("googleDevice")
            .Channels(new string[] {
                "ch1",
                "ch2",
                "ch3"
            })
            .PushType(PNPushType.FCM)
            .Execute(new PNPushRemoveChannelResultExt((r, s) =>
            {
                Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(r));
            }));

        // for APNS2
        pubnub.RemovePushNotificationsFromChannels()
            .DeviceId("22715d97d7e63e44253a85ae35f3c102ad78f37732e782a59e4b18ef3232ce2a")
            .Channels(new string[] {
                "ch1",
                "ch2",
                "ch3"
            })
            .PushType(PNPushType.APNS2)
            .Topic("myapptopic")
            .Environment(PushEnvironment.Development)
            .Execute(new PNPushRemoveChannelResultExt((r, s) =>
            {
                Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(r));
            }));
        // snippet.end

        var fcmChannels = await Wait.Eventually(
            () => ChannelsOfDeviceAsync(reader, PNPushType.FCM, Resources.GoogleDevice, apns: false),
            channels => !channels.Contains(Resources.Ch1) && !channels.Contains(Resources.Ch2)
                && !channels.Contains(Resources.Ch3),
            "remove_device_from_channel_basic_usage FCM device").ConfigureAwait(false);
        Assert.That(fcmChannels, Is.Empty, "the FCM device still lists channels after the remove");
        var apnsChannels = await Wait.Eventually(
            () => ChannelsOfDeviceAsync(reader, PNPushType.APNS2, Resources.AppleDeviceToken, apns: true),
            channels => !channels.Contains(Resources.Ch1) && !channels.Contains(Resources.Ch2)
                && !channels.Contains(Resources.Ch3),
            "remove_device_from_channel_basic_usage APNs device").ConfigureAwait(false);
        Assert.That(apnsChannels, Is.Empty, "the APNs device still lists channels after the remove");
        await Wait.Eventually(
            () => Task.FromResult(capture.Lines.Count),
            count => count >= 2,
            "remove_device_from_channel_basic_usage printed lines").ConfigureAwait(false);
        Assertions.NoErrorPrinted(capture, "error");
    }

    [Test]
    public async Task RemoveAllPushNotificationsBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        var reader = DocsClients.Observer(Role.Open);
        await AddLiveAsync(PNPushType.FCM, Resources.GoogleDevice, Resources.Ch1, Resources.Ch2, Resources.Ch3)
            .ConfigureAwait(false);
        await AddLiveAsync(PNPushType.APNS2, Resources.AppleDeviceToken, Resources.Ch1, Resources.Ch2, Resources.Ch3)
            .ConfigureAwait(false);

        // snippet.remove_all_push_notifications_basic_usage
        // for FCM/GCM
        pubnub.RemoveAllPushNotificationsFromDeviceWithPushToken()
            .DeviceId("googleDevice")
            .PushType(PNPushType.FCM)
            .Execute(new PNPushRemoveAllChannelsResultExt((r, s) => {
                Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(r));
            }));

        // for APNS2
        pubnub.RemoveAllPushNotificationsFromDeviceWithPushToken()
            .DeviceId("22715d97d7e63e44253a85ae35f3c102ad78f37732e782a59e4b18ef3232ce2a")
            .PushType(PNPushType.APNS2)
            .Topic("myapptopic")
            .Environment(PushEnvironment.Development)
            .Execute(new PNPushRemoveAllChannelsResultExt((r, s) => {
                Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(r));
            }));
        // snippet.end

        var fcmChannels = await Wait.Eventually(
            () => ChannelsOfDeviceAsync(reader, PNPushType.FCM, Resources.GoogleDevice, apns: false),
            channels => channels.Length == 0,
            "remove_all_push_notifications_basic_usage FCM device").ConfigureAwait(false);
        Assert.That(fcmChannels, Is.Empty, "the FCM device still lists channels after remove all");
        var apnsChannels = await Wait.Eventually(
            () => ChannelsOfDeviceAsync(reader, PNPushType.APNS2, Resources.AppleDeviceToken, apns: true),
            channels => channels.Length == 0,
            "remove_all_push_notifications_basic_usage APNs device").ConfigureAwait(false);
        Assert.That(apnsChannels, Is.Empty, "the APNs device still lists channels after remove all");
        await Wait.Eventually(
            () => Task.FromResult(capture.Lines.Count),
            count => count >= 2,
            "remove_all_push_notifications_basic_usage printed lines").ConfigureAwait(false);
        Assertions.NoErrorPrinted(capture, "error");
    }

    /// <summary>
    /// Adds channels to a device on the live open keyset, with the device registrations removed at the end of the test.
    /// Only the test's own arrangement uses it; the samples make their own calls.
    /// </summary>
    private static async Task AddLiveAsync(PNPushType type, string device, params string[] channels)
    {
        var client = pubnub;
        var added = type == PNPushType.APNS2
            ? await client.AddPushNotificationsOnChannels()
                .PushType(type)
                .Channels(channels)
                .DeviceId(device)
                .Topic(Resources.PushTopic)
                .Environment(PushEnvironment.Development)
                .ExecuteAsync()
                .ConfigureAwait(false)
            : await client.AddPushNotificationsOnChannels()
                .PushType(type)
                .Channels(channels)
                .DeviceId(device)
                .ExecuteAsync()
                .ConfigureAwait(false);
        Assertions.NoError(added.Status, "arrange the push registration of " + device);
        if (type == PNPushType.FCM)
        {
            // The service keeps the FCM registration of the sample's device. For the APNs device id, which is not a token,
            // the add reports no error but the registration is never listed, so it is not checked here.
            await Wait.Eventually(
                () => ChannelsOfDeviceAsync(client, type, device, apns: false),
                listed => channels.All(listed.Contains),
                "the push registration of " + device + " is listed").ConfigureAwait(false);
        }
        if (type == PNPushType.APNS2)
        {
            RemoveApnsAfterTest(device);
        }
        else
        {
            RemoveFcmAfterTest(device);
        }
    }

    /// <summary>Removes the FCM registrations of a device at the end of the test. The janitor also removes listed devices.</summary>
    private static void RemoveFcmAfterTest(string device)
    {
        var admin = DocsClients.Observer(Role.Open);
        Func<Task<PNStatus?>> remove = async () =>
        {
            var removed = await admin.RemoveAllPushNotificationsFromDeviceWithPushToken()
                .PushType(PNPushType.FCM)
                .DeviceId(device)
                .ExecuteAsync()
                .ConfigureAwait(false);
            return removed.Status;
        };
        Cleanup.AfterTest("remove the FCM registrations of " + device, remove);
    }

    /// <summary>Removes the APNs2 registrations of a device in the development environment at the end of the test.</summary>
    private static void RemoveApnsAfterTest(string device)
    {
        var admin = DocsClients.Observer(Role.Open);
        Func<Task<PNStatus?>> remove = async () =>
        {
            var removed = await admin.RemoveAllPushNotificationsFromDeviceWithPushToken()
                .PushType(PNPushType.APNS2)
                .DeviceId(device)
                .Topic(Resources.PushTopic)
                .Environment(PushEnvironment.Development)
                .ExecuteAsync()
                .ConfigureAwait(false);
            return removed.Status;
        };
        Cleanup.AfterTest("remove the APNs2 registrations of " + device, remove);
    }

    /// <summary>The channels a device is registered on. Throws when the request fails.</summary>
    private static async Task<string[]> ChannelsOfDeviceAsync(Pubnub reader, PNPushType type, string device, bool apns)
    {
        var request = reader.AuditPushChannelProvisions()
            .DeviceId(device)
            .PushType(type);
        if (apns)
        {
            request = request.Topic(Resources.PushTopic).Environment(PushEnvironment.Development);
        }

        var result = await request.ExecuteAsync().ConfigureAwait(false);
        if (result.Status.Error)
        {
            throw new InvalidOperationException(
                $"audit push channels failed: category {result.Status.Category}, status {result.Status.StatusCode}");
        }

        return result.Result?.Channels.ToArray() ?? Array.Empty<string>();
    }
}
