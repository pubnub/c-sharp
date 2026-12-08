// snippet.using
using PubnubApi;

// snippet.end
using System.Globalization;
using NUnit.Framework;
using PubnubApi.DocsSnippets.Support;

namespace PubnubApi.DocsSnippets.Live.DataSync;

/// <summary>
/// Live tests of the pubnub_init region of the DataSync docs samples (src/PubnubApi.Snippets/DataSync/DataSyncSample.cs).
/// The sample's client has no keys of the DataSync keyset, so the region runs on the open role and is the only test of
/// this class on that role.
/// </summary>
public class DataSyncInitDocsTests : DocsSnippetTest
{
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

        // The sample's client uses demo keys. One live call proves the same configuration works with the open keyset.
        var live = DocsClients.Recording(Role.Open, pnConfiguration.UserId.ToString(),
            config => config.Secure = pnConfiguration.Secure);
        var time = await live.Time().ExecuteAsync().ConfigureAwait(false);
        Assertions.NoError(time.Status, "time with the live open keys");
        Assertions.Timetoken(time.Result.Timetoken, "time with the live open keys");
    }
}

/// <summary>
/// Live tests of the DataSync docs samples on the datasync keyset. The keyset has Access Manager on, so each test grants a
/// token to the sample's client with the server client (secret key), for every DataSync object of the samples.
/// Each test first removes the fixed DataSync objects, then creates the ones its sample needs (outside the markers), and
/// removes them again in its cleanup. The janitor removes the same fixed ids at the start and at the end of a run.
/// Samples that create an object with a server-generated id get that id from the printed output, and the test removes it.
/// </summary>
public class DataSyncDocsTests : DocsSnippetTest
{
    private static readonly TimeSpan RecordTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan ReceiveTimeout = TimeSpan.FromSeconds(30);

    private static Pubnub pubnub = null!;
    private static Pubnub server = null!;
    private static string token = string.Empty;

    [SetUp]
    public void SetUp()
    {
        server = DocsClients.Server(Role.DataSync);
        pubnub = DocsClients.Recording(Role.DataSync);
    }

    // Users

    [Test]
    public async Task CreateUserBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.create_user_basic_usage
        try
        {
            PNResult<PNDataSyncUserResult> response = await pubnub.DataSync.CreateUser(new CreateUserParameters
            {
                Id = "user-alice",
                EntityClassVersion = 1,
                Payload = new Dictionary<string, object>
                {
                    { "name", "Alice" },
                    { "type", "shopper" },
                },
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Id);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncCreateUser, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "create_user_basic_usage create");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains(Resources.SneakerUser), Is.True,
            "create_user_basic_usage printed no user id");
        var stored = await ReadUser(Resources.SneakerUser).ConfigureAwait(false);
        Assert.That(stored.Payload?["name"]?.ToString(), Is.EqualTo("Alice"), "the created user has another name");
        Assert.That(stored.Payload?["type"]?.ToString(), Is.EqualTo("shopper"), "the created user has another type");
    }

    [Test]
    public async Task GetUserBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedUser(Resources.SneakerUser, "Alice", "shopper").ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.get_user_basic_usage
        try
        {
            PNResult<PNDataSyncUserResult> response = await pubnub.DataSync.GetUser(new GetUserParameters
            {
                Id = "user-alice",
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Id);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncGetUser, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "get_user_basic_usage get");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains(Resources.SneakerUser), Is.True,
            "get_user_basic_usage printed no user id");
    }

    [Test]
    public async Task GetUsersBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedUser(Resources.SneakerUser, "Alice", "shopper").ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.get_users_basic_usage
        try
        {
            PNResult<PNDataSyncUsersListResult> response = await pubnub.DataSync.GetUsers(new GetUsersParameters
            {
                Limit = 20,
                Sort = "createdAt",
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Data.Count);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncGetUsers, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "get_users_basic_usage list");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        // The keyset holds only the user this test seeded, so the count is one.
        Assert.That(capture.Lines.Contains("1"), Is.True, "get_users_basic_usage did not print a count of 1");
    }

    [Test]
    public async Task SetUserBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedUser(Resources.SneakerUser, "Alice", "shopper").ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.set_user_basic_usage
        try
        {
            // Read the user first, so that the eTag in IfMatch is the one the service stores.
            PNResult<PNDataSyncUserResult> current = await pubnub.DataSync.GetUser(new GetUserParameters
            {
                Id = "user-alice",
            });

            PNResult<PNDataSyncUserResult> response = await pubnub.DataSync.SetUser(new SetUserParameters
            {
                Id = "user-alice",
                EntityClassVersion = 1,
                Payload = new Dictionary<string, object>
                {
                    { "name", "Alice B." },
                    { "type", "shopper" },
                },
                IfMatch = current.Result.ETag,
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Id);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncUpdateUser, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "set_user_basic_usage set");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains(Resources.SneakerUser), Is.True,
            "set_user_basic_usage printed no user id");
        var updated = await ReadUser(Resources.SneakerUser).ConfigureAwait(false);
        Assert.That(updated.Payload?["name"]?.ToString(), Is.EqualTo("Alice B."),
            "the set with the stored eTag did not change the user");
    }

    [Test]
    public async Task UpdateUserBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedUser(Resources.SneakerUser, "Alice", "shopper").ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.update_user_basic_usage
        try
        {
            PNResult<PNDataSyncUserResult> response = await pubnub.DataSync.UpdateUser(new UpdateUserParameters
            {
                Id = "user-alice",
                Operations = new List<JsonPatchOperation>
                {
                    new JsonPatchOperation { Op = JsonPatchOperationType.Replace, Path = "/payload/name", Value = "Alice B." },
                },
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Id);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncPatchUser, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "update_user_basic_usage patch");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains(Resources.SneakerUser), Is.True,
            "update_user_basic_usage printed no user id");
        var stored = await ReadUser(Resources.SneakerUser).ConfigureAwait(false);
        Assert.That(stored.Payload?["name"]?.ToString(), Is.EqualTo("Alice B."), "the patch did not change the name");
    }

    [Test]
    public async Task RemoveUserBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedUser(Resources.SneakerUser, "Alice", "shopper").ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.remove_user_basic_usage
        try
        {
            PNResult<PNDataSyncDeleteUserResult> response = await pubnub.DataSync.DeleteUser(new DeleteUserParameters
            {
                Id = "user-alice",
            });

            Console.WriteLine(response.Status.StatusCode);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncDeleteUser, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "remove_user_basic_usage delete");
        Assert.That(capture.Lines.Contains("200"), Is.True, "remove_user_basic_usage did not print the status code 200");
        var gone = await server.DataSync.GetUser(new GetUserParameters { Id = Resources.SneakerUser }).ConfigureAwait(false);
        Assert.That(gone.Status.Error && IsGone(gone.Status), Is.True, "the user is still there after the remove");
    }

    // Channels

    [Test]
    public async Task CreateChannelBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.create_channel_basic_usage
        try
        {
            PNResult<PNDataSyncChannelResult> response = await pubnub.DataSync.CreateChannel(new CreateChannelParameters
            {
                Id = "channel-summer-sale",
                EntityClassVersion = 1,
                Payload = new Dictionary<string, object>
                {
                    { "name", "Summer Sale" },
                    { "type", "promotion" },
                },
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Id);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncCreateChannel, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "create_channel_basic_usage create");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains(Resources.SummerChannel), Is.True,
            "create_channel_basic_usage printed no channel id");
        var stored = await ReadChannel(Resources.SummerChannel).ConfigureAwait(false);
        Assert.That(stored.Payload?["name"]?.ToString(), Is.EqualTo("Summer Sale"), "the created channel has another name");
        Assert.That(stored.Payload?["type"]?.ToString(), Is.EqualTo("promotion"), "the created channel has another type");
    }

    [Test]
    public async Task GetChannelBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedChannel().ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.get_channel_basic_usage
        try
        {
            PNResult<PNDataSyncChannelResult> response = await pubnub.DataSync.GetChannel(new GetChannelParameters
            {
                Id = "channel-summer-sale",
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Id);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncGetChannel, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "get_channel_basic_usage get");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains(Resources.SummerChannel), Is.True,
            "get_channel_basic_usage printed no channel id");
    }

    [Test]
    public async Task GetChannelsBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedChannel().ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.get_channels_basic_usage
        try
        {
            PNResult<PNDataSyncChannelsListResult> response = await pubnub.DataSync.GetChannels(new GetChannelsParameters
            {
                Limit = 20,
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Data.Count);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncGetChannels, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "get_channels_basic_usage list");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains("1"), Is.True, "get_channels_basic_usage did not print a count of 1");
    }

    [Test]
    public async Task SetChannelBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedChannel().ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.set_channel_basic_usage
        try
        {
            PNResult<PNDataSyncChannelResult> response = await pubnub.DataSync.SetChannel(new SetChannelParameters
            {
                Id = "channel-summer-sale",
                EntityClassVersion = 1,
                Payload = new Dictionary<string, object>
                {
                    { "name", "Summer Sale 2026" },
                    { "type", "promotion" },
                },
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Id);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncUpdateChannel, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "set_channel_basic_usage set");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains(Resources.SummerChannel), Is.True,
            "set_channel_basic_usage printed no channel id");
        var stored = await ReadChannel(Resources.SummerChannel).ConfigureAwait(false);
        Assert.That(stored.Payload?["name"]?.ToString(), Is.EqualTo("Summer Sale 2026"), "the set did not change the name");
    }

    [Test]
    public async Task UpdateChannelBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedChannel().ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.update_channel_basic_usage
        try
        {
            PNResult<PNDataSyncChannelResult> response = await pubnub.DataSync.UpdateChannel(new UpdateChannelParameters
            {
                Id = "channel-summer-sale",
                Operations = new List<JsonPatchOperation>
                {
                    new JsonPatchOperation { Op = JsonPatchOperationType.Replace, Path = "/payload/name", Value = "Summer Sale 2026" },
                },
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Id);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncPatchChannel, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "update_channel_basic_usage patch");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains(Resources.SummerChannel), Is.True,
            "update_channel_basic_usage printed no channel id");
        var stored = await ReadChannel(Resources.SummerChannel).ConfigureAwait(false);
        Assert.That(stored.Payload?["name"]?.ToString(), Is.EqualTo("Summer Sale 2026"), "the patch did not change the name");
    }

    [Test]
    public async Task RemoveChannelBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedChannel().ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.remove_channel_basic_usage
        try
        {
            PNResult<PNDataSyncDeleteChannelResult> response = await pubnub.DataSync.DeleteChannel(new DeleteChannelParameters
            {
                Id = "channel-summer-sale",
            });

            Console.WriteLine(response.Status.StatusCode);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncDeleteChannel, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "remove_channel_basic_usage delete");
        Assert.That(capture.Lines.Contains("200"), Is.True, "remove_channel_basic_usage did not print the status code 200");
        var gone = await server.DataSync.GetChannel(new GetChannelParameters { Id = Resources.SummerChannel }).ConfigureAwait(false);
        Assert.That(gone.Status.Error && IsGone(gone.Status), Is.True, "the channel is still there after the remove");
    }

    // Memberships

    [Test]
    public async Task CreateMembershipBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedUser(Resources.SneakerUser, "Alice", "shopper").ConfigureAwait(false);
        await SeedChannel().ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.create_membership_basic_usage
        try
        {
            PNResult<PNDataSyncMembershipResult> response = await pubnub.DataSync.CreateMembership(new CreateMembershipParameters
            {
                ChannelId = "channel-summer-sale",
                UserId = "user-alice",
                MembershipClassVersion = 1,
                Payload = new Dictionary<string, object>
                {
                    { "role", "viewer" },
                },
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Id);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        // The membership gets a server-generated id, which the sample prints. The test removes it in its cleanup.
        var createdId = capture.Lines.FirstOrDefault() ?? string.Empty;
        if (createdId.Length > 0)
        {
            Cleanup.AfterTest("remove the membership the sample created",
                async () => Reportable(await RemoveMembership(createdId).ConfigureAwait(false)));
        }

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncCreateMembership, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "create_membership_basic_usage create");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(createdId.Length, Is.GreaterThan(0), "create_membership_basic_usage printed no membership id");
        var stored = await ReadMembership(createdId).ConfigureAwait(false);
        Assert.That(stored.Payload?["role"]?.ToString(), Is.EqualTo("viewer"), "the created membership has another role");
    }

    [Test]
    public async Task GetMembershipBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedMembership("viewer").ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.get_membership_basic_usage
        try
        {
            PNResult<PNDataSyncMembershipResult> response = await pubnub.DataSync.GetMembership(new GetMembershipParameters
            {
                Id = "membership-alice-summer-sale",
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Id);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncGetMembership, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "get_membership_basic_usage get");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains(Resources.AliceMembership), Is.True,
            "get_membership_basic_usage printed no membership id");
    }

    [Test]
    public async Task GetMembershipsBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedMembership("viewer").ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.get_memberships_basic_usage
        try
        {
            PNResult<PNDataSyncMembershipsListResult> response = await pubnub.DataSync.GetMemberships(new GetMembershipsParameters
            {
                UserId = "user-alice",
                Limit = 20,
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Data.Count);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncGetMemberships, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "get_memberships_basic_usage list");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains("1"), Is.True, "get_memberships_basic_usage did not print a count of 1");
    }

    [Test]
    public async Task SetMembershipBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedMembership("viewer").ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.set_membership_basic_usage
        try
        {
            PNResult<PNDataSyncMembershipResult> response = await pubnub.DataSync.SetMembership(new SetMembershipParameters
            {
                Id = "membership-alice-summer-sale",
                RelationshipClassVersion = 1,
                Payload = new Dictionary<string, object>
                {
                    { "role", "moderator" },
                },
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Id);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncUpdateMembership, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "set_membership_basic_usage set");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains(Resources.AliceMembership), Is.True,
            "set_membership_basic_usage printed no membership id");
        var stored = await ReadMembership(Resources.AliceMembership).ConfigureAwait(false);
        Assert.That(stored.Payload?["role"]?.ToString(), Is.EqualTo("moderator"), "the set did not change the role");
    }

    [Test]
    public async Task UpdateMembershipBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedMembership("viewer").ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.update_membership_basic_usage
        try
        {
            PNResult<PNDataSyncMembershipResult> response = await pubnub.DataSync.UpdateMembership(new UpdateMembershipParameters
            {
                Id = "membership-alice-summer-sale",
                Operations = new List<JsonPatchOperation>
                {
                    new JsonPatchOperation { Op = JsonPatchOperationType.Replace, Path = "/payload/role", Value = "moderator" },
                },
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Id);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncPatchMembership, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "update_membership_basic_usage patch");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains(Resources.AliceMembership), Is.True,
            "update_membership_basic_usage printed no membership id");
        var stored = await ReadMembership(Resources.AliceMembership).ConfigureAwait(false);
        Assert.That(stored.Payload?["role"]?.ToString(), Is.EqualTo("moderator"), "the patch did not change the role");
    }

    [Test]
    public async Task RemoveMembershipBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedMembership("viewer").ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.remove_membership_basic_usage
        try
        {
            PNResult<PNDataSyncDeleteMembershipResult> response = await pubnub.DataSync.DeleteMembership(new DeleteMembershipParameters
            {
                Id = "membership-alice-summer-sale",
            });

            Console.WriteLine(response.Status.StatusCode);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncDeleteMembership, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "remove_membership_basic_usage delete");
        Assert.That(capture.Lines.Contains("200"), Is.True,
            "remove_membership_basic_usage did not print the status code 200");
        var gone = await server.DataSync.GetMembership(new GetMembershipParameters { Id = Resources.AliceMembership })
            .ConfigureAwait(false);
        Assert.That(gone.Status.Error && IsGone(gone.Status), Is.True, "the membership is still there after the remove");
    }

    // Entities

    [Test]
    public async Task CreateEntityBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.create_entity_basic_usage
        try
        {
            PNResult<PNDataSyncEntityResult> response = await pubnub.DataSync.CreateEntity(new CreateEntityParameters
            {
                Id = "product-sneaker-42",
                EntityClass = "product",
                EntityClassVersion = 1,
                Payload = new Dictionary<string, object>
                {
                    { "name", "Retro Sneaker" },
                    { "price", 89.99 },
                    { "stock", 12 },
                },
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Id);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncCreateEntity, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "create_entity_basic_usage create");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains(Resources.SneakerProduct), Is.True,
            "create_entity_basic_usage printed no entity id");
        var stored = await ReadEntity(Resources.SneakerProduct).ConfigureAwait(false);
        Assert.That(stored.Payload?["name"]?.ToString(), Is.EqualTo("Retro Sneaker"), "the created product has another name");
        Assert.That(Convert.ToDouble(stored.Payload?["price"], CultureInfo.InvariantCulture), Is.EqualTo(89.99),
            "the created product has another price");
    }

    [Test]
    public async Task GetEntityBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedProduct(89.99, 12).ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.get_entity_basic_usage
        try
        {
            PNResult<PNDataSyncEntityResult> response = await pubnub.DataSync.GetEntity(new GetEntityParameters
            {
                Id = "product-sneaker-42",
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Id);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncGetEntity, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "get_entity_basic_usage get");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains(Resources.SneakerProduct), Is.True,
            "get_entity_basic_usage printed no entity id");
    }

    [Test]
    public async Task GetEntitiesBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedProduct(89.99, 12).ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.get_entities_basic_usage
        try
        {
            PNResult<PNDataSyncEntitiesListResult> response = await pubnub.DataSync.GetEntities(new GetEntitiesParameters
            {
                EntityClass = "product",
                Sort = "price:desc",
                Limit = 20,
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Data.Count);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncGetEntities, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "get_entities_basic_usage list");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains("1"), Is.True, "get_entities_basic_usage did not print a count of 1");
    }

    [Test]
    public async Task SetEntityBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedProduct(89.99, 12).ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.set_entity_basic_usage
        try
        {
            PNResult<PNDataSyncEntityResult> response = await pubnub.DataSync.SetEntity(new SetEntityParameters
            {
                Id = "product-sneaker-42",
                EntityClassVersion = 1,
                Payload = new Dictionary<string, object>
                {
                    { "name", "Retro Sneaker" },
                    { "price", 79.99 },
                    { "stock", 8 },
                },
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Id);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncUpdateEntity, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "set_entity_basic_usage set");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains(Resources.SneakerProduct), Is.True,
            "set_entity_basic_usage printed no entity id");
        var stored = await ReadEntity(Resources.SneakerProduct).ConfigureAwait(false);
        Assert.That(Convert.ToDouble(stored.Payload?["price"], CultureInfo.InvariantCulture), Is.EqualTo(79.99),
            "the set did not change the price");
        Assert.That(Convert.ToInt32(stored.Payload?["stock"], CultureInfo.InvariantCulture), Is.EqualTo(8),
            "the set did not change the stock");
    }

    [Test]
    public async Task UpdateEntityBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedProduct(89.99, 12).ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.update_entity_basic_usage
        try
        {
            PNResult<PNDataSyncEntityResult> response = await pubnub.DataSync.UpdateEntity(new UpdateEntityParameters
            {
                Id = "product-sneaker-42",
                Operations = new List<JsonPatchOperation>
                {
                    new JsonPatchOperation { Op = JsonPatchOperationType.Replace, Path = "/payload/price", Value = 79.99 },
                },
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Id);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncPatchEntity, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "update_entity_basic_usage patch");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains(Resources.SneakerProduct), Is.True,
            "update_entity_basic_usage printed no entity id");
        var stored = await ReadEntity(Resources.SneakerProduct).ConfigureAwait(false);
        Assert.That(Convert.ToDouble(stored.Payload?["price"], CultureInfo.InvariantCulture), Is.EqualTo(79.99),
            "the patch did not change the price");
    }

    [Test]
    public async Task RemoveEntityBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedProduct(89.99, 12).ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.remove_entity_basic_usage
        try
        {
            PNResult<PNDataSyncDeleteEntityResult> response = await pubnub.DataSync.DeleteEntity(new DeleteEntityParameters
            {
                Id = "product-sneaker-42",
            });

            Console.WriteLine(response.Status.StatusCode);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncDeleteEntity, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "remove_entity_basic_usage delete");
        Assert.That(capture.Lines.Contains("200"), Is.True, "remove_entity_basic_usage did not print the status code 200");
        var gone = await server.DataSync.GetEntity(new GetEntityParameters { Id = Resources.SneakerProduct }).ConfigureAwait(false);
        Assert.That(gone.Status.Error && IsGone(gone.Status), Is.True, "the product is still there after the remove");
    }

    // Relationships

    [Test]
    public async Task CreateRelationshipBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedUser(Resources.SneakerSeller, "Bob", "seller").ConfigureAwait(false);
        await SeedProduct(89.99, 12).ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.create_relationship_basic_usage
        try
        {
            PNResult<PNDataSyncRelationshipResult> response = await pubnub.DataSync.CreateRelationship(new CreateRelationshipParameters
            {
                EntityAId = "seller-bob",
                EntityBId = "product-sneaker-42",
                RelationshipClass = "ProductOwner",
                RelationshipClassVersion = 1,
                Payload = new Dictionary<string, object>
                {
                    { "since", "2026-07-13" },
                },
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Id);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        // The relationship gets a server-generated id, which the sample prints. The test removes it in its cleanup.
        var createdId = capture.Lines.FirstOrDefault() ?? string.Empty;
        if (createdId.Length > 0)
        {
            Cleanup.AfterTest("remove the relationship the sample created",
                async () => Reportable(await RemoveRelationship(createdId).ConfigureAwait(false)));
        }

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncCreateRelationship, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "create_relationship_basic_usage create");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(createdId.Length, Is.GreaterThan(0), "create_relationship_basic_usage printed no relationship id");
        var stored = await ReadRelationship(createdId).ConfigureAwait(false);
        Assert.That(stored.EntityAId, Is.EqualTo(Resources.SneakerSeller), "the relationship has another entity A");
        Assert.That(stored.EntityBId, Is.EqualTo(Resources.SneakerProduct), "the relationship has another entity B");
    }

    [Test]
    public async Task GetRelationshipBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedOwnership("gold").ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.get_relationship_basic_usage
        try
        {
            PNResult<PNDataSyncRelationshipResult> response = await pubnub.DataSync.GetRelationship(new GetRelationshipParameters
            {
                Id = "rel-bob-owns-sneaker-42",
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Id);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncGetRelationship, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "get_relationship_basic_usage get");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains(Resources.BobRelationship), Is.True,
            "get_relationship_basic_usage printed no relationship id");
    }

    [Test]
    public async Task GetRelationshipsBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedOwnership("gold").ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.get_relationships_basic_usage
        try
        {
            PNResult<PNDataSyncRelationshipsListResult> response = await pubnub.DataSync.GetRelationships(new GetRelationshipsParameters
            {
                RelationshipClass = "ProductOwner",
                EntityAId = "seller-bob",
                Limit = 20,
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Data.Count);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncGetRelationships, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "get_relationships_basic_usage list");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains("1"), Is.True, "get_relationships_basic_usage did not print a count of 1");
    }

    [Test]
    public async Task SetRelationshipBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedOwnership("gold").ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.set_relationship_basic_usage
        try
        {
            PNResult<PNDataSyncRelationshipResult> response = await pubnub.DataSync.SetRelationship(new SetRelationshipParameters
            {
                Id = "rel-bob-owns-sneaker-42",
                RelationshipClassVersion = 1,
                Payload = new Dictionary<string, object>
                {
                    { "since", "2026-07-13" },
                    { "tier", "gold" },
                },
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Id);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncUpdateRelationship, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "set_relationship_basic_usage set");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains(Resources.BobRelationship), Is.True,
            "set_relationship_basic_usage printed no relationship id");
        var stored = await ReadRelationship(Resources.BobRelationship).ConfigureAwait(false);
        Assert.That(stored.Payload?["tier"]?.ToString(), Is.EqualTo("gold"), "the set did not write the tier");
        Assert.That(stored.Payload?["since"]?.ToString(), Is.EqualTo("2026-07-13"), "the set did not write the since date");
    }

    [Test]
    public async Task UpdateRelationshipBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedOwnership("gold").ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.update_relationship_basic_usage
        try
        {
            PNResult<PNDataSyncRelationshipResult> response = await pubnub.DataSync.UpdateRelationship(new UpdateRelationshipParameters
            {
                Id = "rel-bob-owns-sneaker-42",
                Operations = new List<JsonPatchOperation>
                {
                    new JsonPatchOperation { Op = JsonPatchOperationType.Replace, Path = "/payload/tier", Value = "platinum" },
                },
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Id);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncPatchRelationship, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "update_relationship_basic_usage patch");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains(Resources.BobRelationship), Is.True,
            "update_relationship_basic_usage printed no relationship id");
        var stored = await ReadRelationship(Resources.BobRelationship).ConfigureAwait(false);
        Assert.That(stored.Payload?["tier"]?.ToString(), Is.EqualTo("platinum"), "the patch did not change the tier");
    }

    [Test]
    public async Task RemoveRelationshipBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedOwnership("gold").ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.remove_relationship_basic_usage
        try
        {
            PNResult<PNDataSyncDeleteRelationshipResult> response = await pubnub.DataSync.DeleteRelationship(new DeleteRelationshipParameters
            {
                Id = "rel-bob-owns-sneaker-42",
            });

            Console.WriteLine(response.Status.StatusCode);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncDeleteRelationship, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "remove_relationship_basic_usage delete");
        Assert.That(capture.Lines.Contains("200"), Is.True,
            "remove_relationship_basic_usage did not print the status code 200");
        var gone = await server.DataSync.GetRelationship(new GetRelationshipParameters { Id = Resources.BobRelationship })
            .ConfigureAwait(false);
        Assert.That(gone.Status.Error && IsGone(gone.Status), Is.True,
            "the relationship is still there after the remove");
    }

    // Users - other examples

    [Test]
    public async Task GetUsersFilterFast()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedUser(Resources.SneakerUser, "Alice", "shopper").ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.get_users_filter_fast
        try
        {
            PNResult<PNDataSyncUsersListResult> response = await pubnub.DataSync.GetUsers(new GetUsersParameters
            {
                FilterFast = "type == \"shopper\"",
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Data.Count);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncGetUsers, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "get_users_filter_fast list");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains("1"), Is.True, "get_users_filter_fast did not print a count of 1");
    }

    [Test]
    public async Task GetUsersFilter()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedUser(Resources.SneakerUser, "Alice", "shopper").ConfigureAwait(false);
        // The filter index lags behind writes, so the test waits until the seed is listed.
        await Wait.Eventually(
            async () =>
            {
                var listed = await server.DataSync.GetUsers(new GetUsersParameters
                {
                    Filter = "name LIKE \"*Alice*\"",
                }).ConfigureAwait(false);
                return listed.Result?.Data.Count ?? 0;
            },
            count => count >= 1,
            "the filter index shows the seeded user",
            describe: () => "the seeded user " + Resources.SneakerUser + " is missing from the filter answer").ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.get_users_filter
        try
        {
            PNResult<PNDataSyncUsersListResult> response = await pubnub.DataSync.GetUsers(new GetUsersParameters
            {
                Filter = "name LIKE \"*Alice*\"",
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Data.Count);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncGetUsers, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "get_users_filter list");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains("1"), Is.True, "get_users_filter did not print a count of 1");
    }

    [Test]
    public async Task GetUsersPagination()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedUser(Resources.SneakerUser, "Alice", "shopper").ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

#nullable disable
        // snippet.get_users_pagination
        try
        {
            string cursor = null;
            bool hasNext = true;
            int page = 0;

            while (hasNext)
            {
                PNResult<PNDataSyncUsersListResult> response = await pubnub.DataSync.GetUsers(new GetUsersParameters
                {
                    FilterFast = "type == \"shopper\"",
                    Limit = 20,
                    Cursor = cursor,
                });

                if (!response.Status.Error)
                {
                    Console.WriteLine($"Page {++page}: {response.Result.Data.Count}");
                    cursor = response.Result.Meta.NextCursor;
                    hasNext = response.Result.Meta.HasNext;
                }
                else
                {
                    Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
                    hasNext = false;
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end
#nullable restore

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncGetUsers, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "get_users_pagination list");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(PageLines(capture), Is.EqualTo(new[] { "Page 1: 1" }), "get_users_pagination did not print one page of one user");
    }

    // Channels - other examples

    [Test]
    public async Task GetChannelsFilterFast()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedChannel().ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.get_channels_filter_fast
        try
        {
            PNResult<PNDataSyncChannelsListResult> response = await pubnub.DataSync.GetChannels(new GetChannelsParameters
            {
                FilterFast = "type == \"promotion\"",
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Data.Count);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncGetChannels, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "get_channels_filter_fast list");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains("1"), Is.True, "get_channels_filter_fast did not print a count of 1");
    }

    [Test]
    public async Task GetChannelsFilter()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedChannel().ConfigureAwait(false);
        // The filter index lags behind writes, so the test waits until the seed is listed.
        await Wait.Eventually(
            async () =>
            {
                var listed = await server.DataSync.GetChannels(new GetChannelsParameters
                {
                    Filter = "name LIKE \"*Sale*\"",
                }).ConfigureAwait(false);
                return listed.Result?.Data.Count ?? 0;
            },
            count => count >= 1,
            "the filter index shows the seeded channel",
            describe: () => "the seeded channel " + Resources.SummerChannel + " is missing from the filter answer").ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.get_channels_filter
        try
        {
            PNResult<PNDataSyncChannelsListResult> response = await pubnub.DataSync.GetChannels(new GetChannelsParameters
            {
                Filter = "name LIKE \"*Sale*\"",
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Data.Count);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncGetChannels, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "get_channels_filter list");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains("1"), Is.True, "get_channels_filter did not print a count of 1");
    }

    [Test]
    public async Task GetChannelsPagination()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedChannel().ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

#nullable disable
        // snippet.get_channels_pagination
        try
        {
            string cursor = null;
            bool hasNext = true;
            int page = 0;

            while (hasNext)
            {
                PNResult<PNDataSyncChannelsListResult> response = await pubnub.DataSync.GetChannels(new GetChannelsParameters
                {
                    FilterFast = "type == \"promotion\"",
                    Limit = 20,
                    Cursor = cursor,
                });

                if (!response.Status.Error)
                {
                    Console.WriteLine($"Page {++page}: {response.Result.Data.Count}");
                    cursor = response.Result.Meta.NextCursor;
                    hasNext = response.Result.Meta.HasNext;
                }
                else
                {
                    Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
                    hasNext = false;
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end
#nullable restore

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncGetChannels, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "get_channels_pagination list");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(PageLines(capture), Is.EqualTo(new[] { "Page 1: 1" }), "get_channels_pagination did not print one page of one channel");
    }

    // Memberships - other examples

    [Test]
    public async Task GetMembershipsByChannelId()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedMembership("viewer").ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.get_memberships_by_channel_id
        try
        {
            PNResult<PNDataSyncMembershipsListResult> response = await pubnub.DataSync.GetMemberships(new GetMembershipsParameters
            {
                ChannelId = "channel-summer-sale",
                Limit = 20,
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Data.Count);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncGetMemberships, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "get_memberships_by_channel_id list");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains("1"), Is.True, "get_memberships_by_channel_id did not print a count of 1");
    }

    [Test]
    public async Task GetMembershipsFilterFast()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedMembership("viewer", "active").ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.get_memberships_filter_fast
        try
        {
            PNResult<PNDataSyncMembershipsListResult> response = await pubnub.DataSync.GetMemberships(new GetMembershipsParameters
            {
                UserId = "user-alice",
                FilterFast = "status == \"active\"",
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Data.Count);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncGetMemberships, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "get_memberships_filter_fast list");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains("1"), Is.True, "get_memberships_filter_fast did not print a count of 1");
    }

    [Test]
    public async Task GetMembershipsFilter()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedMembership("moderator", "active").ConfigureAwait(false);
        // The filter is answered by an index that can lag behind a write, so the test waits until the same filter, read with
        // the server client, finds the seeded membership before the sample runs.
        await Wait.Eventually(
            async () =>
            {
                var listed = await server.DataSync.GetMemberships(new GetMembershipsParameters
                {
                    ChannelId = Resources.SummerChannel,
                    Filter = "status LIKE \"*act*\"",
                }).ConfigureAwait(false);
                return listed.Result?.Data.Count ?? 0;
            },
            count => count >= 1,
            "the filter index shows the seeded membership",
            describe: () => "the seeded membership " + Resources.AliceMembership + " is missing from the filter answer").ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.get_memberships_filter
        try
        {
            PNResult<PNDataSyncMembershipsListResult> response = await pubnub.DataSync.GetMemberships(new GetMembershipsParameters
            {
                ChannelId = "channel-summer-sale",
                Filter = "status LIKE \"*act*\"",
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Data.Count);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncGetMemberships, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "get_memberships_filter list");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains("1"), Is.True, "get_memberships_filter did not print a count of 1");
    }

    [Test]
    public async Task MembershipsFilterUndeclaredField()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedMembership("moderator", "active").ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.memberships_filter_undeclared_field
        try
        {
            // "role" is a membership payload field that the membership class does not declare
            PNResult<PNDataSyncMembershipsListResult> response = await pubnub.DataSync.GetMemberships(new GetMembershipsParameters
            {
                ChannelId = "channel-summer-sale",
                Filter = "role == \"moderator\""
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Data.Count);
            }
            else
            {
                Console.WriteLine($"Refused: status {response.Status.StatusCode}, {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request cannot be executed due to error: {ex.Message}");
        }
        // snippet.end

        // Pinned refusal, observed live: the membership filter cannot use the payload field role. The service refuses it
        // with DS-1001 (Unknown field: role). It answered the same request with 500 in one run and 400 in two. In the run
        // that failed on the status check, the HTTP status on the wire and the status the SDK printed differed.
        var call = await recorder.WaitFor(PNOperationType.PNDataSyncGetMemberships, RecordTimeout, mark).ConfigureAwait(false);
        Assert.That(call.StatusCode is 400 or 500, Is.True,
            "memberships_filter_undeclared_field: the recorded refusal was neither 400 nor 500 as observed");
        Assert.That(capture.Lines.Any(line => line.StartsWith("Refused: status 400,", StringComparison.Ordinal)
                || line.StartsWith("Refused: status 500,", StringComparison.Ordinal)), Is.True,
            "memberships_filter_undeclared_field printed no refusal line with status 400 or 500");
        Assert.That(string.Join("\n", capture.Lines).Contains("DS-1001"), Is.True,
            "memberships_filter_undeclared_field printed no DS-1001 error");
        Assert.That(string.Join("\n", capture.Lines).Contains("Unknown field: role"), Is.True,
            "memberships_filter_undeclared_field printed no Unknown field: role message");
    }

    [Test]
    public async Task GetMembershipsPagination()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedMembership("viewer").ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

#nullable disable
        // snippet.get_memberships_pagination
        try
        {
            string cursor = null;
            bool hasNext = true;
            int page = 0;

            while (hasNext)
            {
                PNResult<PNDataSyncMembershipsListResult> response = await pubnub.DataSync.GetMemberships(new GetMembershipsParameters
                {
                    UserId = "user-alice",
                    Limit = 20,
                    Cursor = cursor,
                });

                if (!response.Status.Error)
                {
                    Console.WriteLine($"Page {++page}: {response.Result.Data.Count}");
                    cursor = response.Result.Meta.NextCursor;
                    hasNext = response.Result.Meta.HasNext;
                }
                else
                {
                    Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
                    hasNext = false;
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end
#nullable restore

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncGetMemberships, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "get_memberships_pagination list");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(PageLines(capture), Is.EqualTo(new[] { "Page 1: 1" }), "get_memberships_pagination did not print one page of one membership");
    }

    // Entities - other examples

    [Test]
    public async Task GetEntitiesFilterFast()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedProduct(89.99, 12).ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.get_entities_filter_fast
        try
        {
            PNResult<PNDataSyncEntitiesListResult> response = await pubnub.DataSync.GetEntities(new GetEntitiesParameters
            {
                EntityClass = "product",
                FilterFast = "price < 100 && stock > 0",
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Data.Count);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncGetEntities, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "get_entities_filter_fast list");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains("1"), Is.True, "get_entities_filter_fast did not print a count of 1");
    }

    [Test]
    public async Task GetEntitiesFilter()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedProduct(89.99, 12).ConfigureAwait(false);
        // The filter is answered by an index that can lag behind a write. A run once saw the seeded product missing from
        // the filter answer, so the test waits until the same filter, read with the server client, finds the product.
        await Wait.Eventually(
            async () =>
            {
                var listed = await server.DataSync.GetEntities(new GetEntitiesParameters
                {
                    EntityClass = "product",
                    Filter = "name LIKE \"*sneaker*\" && !(status == \"discontinued\")",
                }).ConfigureAwait(false);
                return listed.Result?.Data.Count ?? 0;
            },
            count => count >= 1,
            "the filter index shows the seeded product",
            describe: () => "the seeded product " + Resources.SneakerProduct + " is missing from the filter answer").ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.get_entities_filter
        try
        {
            PNResult<PNDataSyncEntitiesListResult> response = await pubnub.DataSync.GetEntities(new GetEntitiesParameters
            {
                EntityClass = "product",
                Filter = "name LIKE \"*sneaker*\" && !(status == \"discontinued\")",
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Data.Count);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncGetEntities, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "get_entities_filter list");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains("1"), Is.True, "get_entities_filter did not print a count of 1");
    }

    [Test]
    public async Task GetEntitiesPagination()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedProduct(89.99, 12).ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

#nullable disable
        // snippet.get_entities_pagination
        try
        {
            string cursor = null;
            bool hasNext = true;
            int page = 0;

            while (hasNext)
            {
                PNResult<PNDataSyncEntitiesListResult> response = await pubnub.DataSync.GetEntities(new GetEntitiesParameters
                {
                    EntityClass = "product",
                    FilterFast = "price < 100",
                    Limit = 20,
                    Cursor = cursor,
                });

                if (!response.Status.Error)
                {
                    Console.WriteLine($"Page {++page}: {response.Result.Data.Count}");
                    cursor = response.Result.Meta.NextCursor;
                    hasNext = response.Result.Meta.HasNext;
                }
                else
                {
                    Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
                    hasNext = false;
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end
#nullable restore

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncGetEntities, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "get_entities_pagination list");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(PageLines(capture), Is.EqualTo(new[] { "Page 1: 1" }), "get_entities_pagination did not print one page of one product");
    }

    [Test]
    public async Task UpdateEntityMultipleOperations()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedProduct(79.99, 8, withOperationTargets: true).ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.update_entity_multiple_operations
        try
        {
            // Read the product first, so that the eTag in IfMatch is the one the service stores.
            PNResult<PNDataSyncEntityResult> current = await pubnub.DataSync.GetEntity(new GetEntityParameters
            {
                Id = "product-sneaker-42",
            });

            PNResult<PNDataSyncEntityResult> response = await pubnub.DataSync.UpdateEntity(new UpdateEntityParameters
            {
                Id = "product-sneaker-42",
                Operations = new List<JsonPatchOperation>
                {
                new JsonPatchOperation { Op = JsonPatchOperationType.Test, Path = "/payload/stock", Value = 8 },
                new JsonPatchOperation { Op = JsonPatchOperationType.Replace, Path = "/payload/price", Value = 74.99 },
                new JsonPatchOperation { Op = JsonPatchOperationType.Add, Path = "/payload/tags/-", Value = "clearance" },
                new JsonPatchOperation { Op = JsonPatchOperationType.Remove, Path = "/payload/legacy/field" },
                new JsonPatchOperation { Op = JsonPatchOperationType.Move, Path = "/payload/displayName", From = "/payload/legacyName" },
                new JsonPatchOperation { Op = JsonPatchOperationType.Copy, Path = "/payload/previousName", From = "/payload/displayName" },
                },
                IfMatch = current.Result.ETag,
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Id);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncPatchEntity, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "update_entity_multiple_operations patch");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains(Resources.SneakerProduct), Is.True,
            "update_entity_multiple_operations printed no product id");
        var applied = await ReadEntity(Resources.SneakerProduct).ConfigureAwait(false);
        Assert.That(Convert.ToDouble(applied.Payload?["price"], CultureInfo.InvariantCulture), Is.EqualTo(74.99),
            "the replace did not apply");
        Assert.That(applied.Payload?["tags"] is IEnumerable<object> tags && System.Linq.Enumerable.Contains(tags, "clearance"),
            Is.True, "the add did not apply");
        Assert.That(applied.Payload?["legacy"]?.ToString() ?? string.Empty, Does.Not.Contain("field"),
            "the remove did not apply");
        Assert.That(applied.Payload?["displayName"]?.ToString(), Is.EqualTo("Retro Sneaker Classic"),
            "the move did not apply");
        Assert.That(applied.Payload?["previousName"]?.ToString(), Is.EqualTo("Retro Sneaker Classic"),
            "the copy did not apply");
    }

    // Relationships - other examples

    [Test]
    public async Task GetRelationshipsByEntityBId()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedOwnership("gold").ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.get_relationships_by_entity_b_id
        try
        {
            PNResult<PNDataSyncRelationshipsListResult> response = await pubnub.DataSync.GetRelationships(new GetRelationshipsParameters
            {
                RelationshipClass = "ProductOwner",
                EntityBId = "product-sneaker-42",
                Limit = 20,
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Data.Count);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncGetRelationships, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "get_relationships_by_entity_b_id list");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains("1"), Is.True, "get_relationships_by_entity_b_id did not print a count of 1");
    }

    [Test]
    public async Task GetRelationshipsFilterFast()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedOwnership("gold").ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.get_relationships_filter_fast
        try
        {
            PNResult<PNDataSyncRelationshipsListResult> response = await pubnub.DataSync.GetRelationships(new GetRelationshipsParameters
            {
                RelationshipClass = "ProductOwner",
                FilterFast = "tier == \"gold\"",
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Data.Count);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncGetRelationships, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "get_relationships_filter_fast list");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains("1"), Is.True, "get_relationships_filter_fast did not print a count of 1");
    }

    [Test]
    public async Task GetRelationshipsFilter()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedOwnership("gold").ConfigureAwait(false);
        // The filter index lags behind writes, so the test waits until the seed is listed.
        await Wait.Eventually(
            async () =>
            {
                var listed = await server.DataSync.GetRelationships(new GetRelationshipsParameters
                {
                    RelationshipClass = "ProductOwner",
                    Filter = "!(tier == \"platinum\")",
                }).ConfigureAwait(false);
                return listed.Result?.Data.Count ?? 0;
            },
            count => count >= 1,
            "the filter index shows the seeded relationship",
            describe: () => "the seeded relationship " + Resources.BobRelationship + " is missing from the filter answer").ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.get_relationships_filter
        try
        {
            PNResult<PNDataSyncRelationshipsListResult> response = await pubnub.DataSync.GetRelationships(new GetRelationshipsParameters
            {
                RelationshipClass = "ProductOwner",
                Filter = "!(tier == \"platinum\")",
            });

            if (!response.Status.Error)
            {
                Console.WriteLine(response.Result.Data.Count);
            }
            else
            {
                Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncGetRelationships, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "get_relationships_filter list");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains("1"), Is.True, "get_relationships_filter did not print a count of 1");
    }

    [Test]
    public async Task GetRelationshipsPagination()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedOwnership("gold").ConfigureAwait(false);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

#nullable disable
        // snippet.get_relationships_pagination
        try
        {
            string cursor = null;
            bool hasNext = true;
            int page = 0;

            while (hasNext)
            {
                PNResult<PNDataSyncRelationshipsListResult> response = await pubnub.DataSync.GetRelationships(new GetRelationshipsParameters
                {
                    RelationshipClass = "ProductOwner",
                    EntityAId = "seller-bob",
                    Limit = 20,
                    Cursor = cursor,
                });

                if (!response.Status.Error)
                {
                    Console.WriteLine($"Page {++page}: {response.Result.Data.Count}");
                    cursor = response.Result.Meta.NextCursor;
                    hasNext = response.Result.Meta.HasNext;
                }
                else
                {
                    Console.WriteLine($"Request can't be executed due to error: {response.Status.ErrorData.Information}");
                    hasNext = false;
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end
#nullable restore

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncGetRelationships, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "get_relationships_pagination list");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(PageLines(capture), Is.EqualTo(new[] { "Page 1: 1" }), "get_relationships_pagination did not print one page of one relationship");
    }

    // Real-time updates

    [Test]
    public async Task DataSyncEventListener()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedProduct(89.99, 12).ConfigureAwait(false);
        var connected = Statuses.Connected(pubnub, new[] { Resources.SneakerProduct });

        // snippet.data_sync_event_listener
        Channel channel = pubnub.Channel("product-sneaker-42");
        Subscription subscription = channel.Subscription();

        subscription.AddListener(new SubscribeCallbackExt(
            (Pubnub pn, PNDataSyncEventResult dataSyncEvent) =>
            {
                string changedId = dataSyncEvent.EntityData?.Id
                    ?? dataSyncEvent.RelationshipData?.Id
                    ?? dataSyncEvent.Id;
                Console.WriteLine($"{dataSyncEvent.Event} {changedId}");
            },
            (Pubnub pn, PNStatus status) => { }));

        subscription.Subscribe<object>();
        // snippet.end

        var connectedStatus = await connected.ConfigureAwait(false);
        Assert.That(connectedStatus.Error, Is.False, "the product subscription reported an error status");

        // The subscription is active, so a price change of the product reaches the listener, which prints the event.
        await SetProductPrice(999).ConfigureAwait(false);
        await Wait.Eventually(
            () => Task.FromResult(capture.Lines.Contains("update " + Resources.SneakerProduct)),
            found => found,
            "data_sync_event_listener update line",
            timeout: ReceiveTimeout).ConfigureAwait(false);
        Assert.That(capture.Lines.Contains("update " + Resources.SneakerProduct), Is.True,
            "the update event did not print the product id");
    }

    [Test]
    public async Task SubscribeToProjectionChannels()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedProduct(89.99, 12).ConfigureAwait(false);
        var connected = Statuses.Connected(pubnub, new[] { Resources.SneakerProduct, Resources.SneakerAdminProjection });

        // snippet.subscribe_to_projection_channels
        // Base projection: the __default__ view of the payload.
        Subscription baseSubscription = pubnub.Channel("product-sneaker-42").Subscription();

        // admin projection: the admin view of the payload.
        Subscription adminSubscription = pubnub.Channel("__admin__product-sneaker-42").Subscription();

        // Attach a listener to each subscription, then activate both.
        var listener = new SubscribeCallbackExt(
            (Pubnub pn, PNDataSyncEventResult dataSyncEvent) =>
            {
                Console.WriteLine($"{dataSyncEvent.Event} on {dataSyncEvent.Channel}");
            },
            (Pubnub pn, PNStatus status) => { });

        baseSubscription.AddListener(listener);
        adminSubscription.AddListener(listener);

        baseSubscription.Subscribe<object>();
        adminSubscription.Subscribe<object>();
        // snippet.end

        var connectedStatus = await connected.ConfigureAwait(false);
        Assert.That(connectedStatus.Error, Is.False, "the projection subscriptions reported an error status");

        // Both projections receive the update, and the listener prints the channel of each event.
        await SetProductPrice(999).ConfigureAwait(false);
        await Wait.Eventually(
            () => Task.FromResult(capture.Lines.Contains("update on " + Resources.SneakerProduct)),
            found => found,
            "the base projection line",
            timeout: ReceiveTimeout).ConfigureAwait(false);
        await Wait.Eventually(
            () => Task.FromResult(capture.Lines.Contains("update on " + Resources.SneakerAdminProjection)),
            found => found,
            "the admin projection line",
            timeout: ReceiveTimeout).ConfigureAwait(false);
    }

    [Test]
    public async Task AdminProjectionWildcard()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        var connected = Statuses.Connected(pubnub, new[] { Resources.SneakerAdminWildcard });
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.admin_projection_wildcard
        // Register the listener first, then subscribe to admin projections of ids that start with "product."
        pubnub.AddListener(new SubscribeCallbackExt(
            (Pubnub pn, PNDataSyncEventResult dataSyncEvent) =>
            {
                Console.WriteLine($"{dataSyncEvent.Event} {dataSyncEvent.Channel}");
            },
            (Pubnub pn, PNStatus status) => { }));

        pubnub.Subscribe<object>()
            .Channels(new string[] { "__admin__product.*" })
            .Execute();

        // A new entity with a dotted id publishes its admin projection on __admin__product.sneaker.43
        PNResult<PNDataSyncEntityResult> created = await pubnub.DataSync.CreateEntity(new CreateEntityParameters
        {
            Id = "product.sneaker.43",
            EntityClass = "product",
            EntityClassVersion = 1,
            Payload = new Dictionary<string, object> { { "name", "Retro Sneaker" }, { "price", 89.99 } }
        });

        if (created.Status.Error)
        {
            Console.WriteLine($"Request can't be executed due to error: {created.Status.ErrorData.Information}");
        }
        else
        {
            Console.WriteLine($"Created {created.Result.Id}");
        }
        // snippet.end

        var call = await recorder.WaitFor(PNOperationType.PNDataSyncCreateEntity, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(call, "admin_projection_wildcard create");
        Assertions.NoError(created.Status, "admin_projection_wildcard create");
        Assert.That(created.Result.Id, Is.EqualTo(Resources.SneakerWildcardProduct),
            "the created entity has another id");
        var connectedStatus = await connected.ConfigureAwait(false);
        Assert.That(connectedStatus.Error, Is.False,
            "the admin projection wildcard subscription reported an error status");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(capture.Lines.Contains("Created " + Resources.SneakerWildcardProduct), Is.True,
            "the sample printed no created id");

        // The wildcard listener prints the event of the admin projection of the new entity.
        await Wait.Eventually(
            () => Task.FromResult(capture.Lines.Contains("create __admin__" + Resources.SneakerWildcardProduct)),
            found => found,
            "the wildcard listener create line",
            timeout: ReceiveTimeout).ConfigureAwait(false);
    }

    [Test]
    public async Task CombineDatasyncSubscriptions()
    {
        using var capture = ConsoleCapture.Start();
        await Arrange().ConfigureAwait(false);
        await SeedUser(Resources.SneakerUser, "Alice", "shopper").ConfigureAwait(false);
        await SeedProduct(89.99, 12).ConfigureAwait(false);
        var connected = Statuses.Connected(pubnub, new[] { Resources.SneakerUser, Resources.SneakerProduct });

        // snippet.combine_datasync_subscriptions
        // One listener for a user and an entity
        SubscribeCallbackExt listener = new SubscribeCallbackExt(
            (Pubnub pn, PNDataSyncEventResult dataSyncEvent) =>
            {
                Console.WriteLine($"{dataSyncEvent.Event} {dataSyncEvent.Type} on {dataSyncEvent.Channel}");
            },
            (Pubnub pn, PNStatus status) => { });

        Subscription userSubscription = pubnub.Channel("user-alice").Subscription();
        Subscription entitySubscription = pubnub.Channel("product-sneaker-42").Subscription();

        // Combine the two subscriptions into one set, then listen and subscribe on the set
        SubscriptionSet subscriptionSet = userSubscription.Add(entitySubscription);
        subscriptionSet.AddListener(listener);
        subscriptionSet.Subscribe<object>();
        // snippet.end

        var connectedStatus = await connected.ConfigureAwait(false);
        Assert.That(connectedStatus.Error, Is.False, "the combined subscriptions reported an error status");

        // A change to the user and a change to the product both reach the one listener, which prints the channel of each event.
        var userUpdate = await server.DataSync.UpdateUser(new UpdateUserParameters
        {
            Id = Resources.SneakerUser,
            Operations = new List<JsonPatchOperation>
            {
                new JsonPatchOperation { Op = JsonPatchOperationType.Replace, Path = "/payload/name", Value = "Alice B." },
            },
        }).ConfigureAwait(false);
        Assertions.NoError(userUpdate.Status, "update the user of the combined subscription");
        await SetProductPrice(999).ConfigureAwait(false);
        await Wait.Eventually(
            () => Task.FromResult(capture.Lines.Any(line => line.EndsWith(" on " + Resources.SneakerUser, StringComparison.Ordinal))),
            found => found,
            "the user event line",
            timeout: ReceiveTimeout).ConfigureAwait(false);
        await Wait.Eventually(
            () => Task.FromResult(capture.Lines.Any(line => line.EndsWith(" on " + Resources.SneakerProduct, StringComparison.Ordinal))),
            found => found,
            "the product event line",
            timeout: ReceiveTimeout).ConfigureAwait(false);
    }

    // Setup, cleanup and checks outside the samples

    /// <summary>Grants the sample's client a token for the DataSync objects of the samples, then removes the fixed objects.</summary>
    private static async Task Arrange()
    {
        var failed = await RemoveFixedObjectsAsync().ConfigureAwait(false);
        Assert.That(failed == null, Is.True,
            $"remove the DataSync objects before the test failed: {Describe(failed)}");
        Cleanup.AfterTest("remove the DataSync objects of the test", () => RemoveFixedObjectsAsync());
        token = await GrantSampleTokenAsync().ConfigureAwait(false);
        pubnub.SetAuthToken(token);
    }

    private static async Task<string> GrantSampleTokenAsync()
    {
        var resources = new PNTokenResources
        {
            Channels = new Dictionary<string, PNTokenAuthValues>
            {
                { Resources.SneakerProduct, new PNTokenAuthValues { Read = true } },
                { Resources.SneakerAdminProjection, new PNTokenAuthValues { Read = true } },
                { Resources.SneakerUser, new PNTokenAuthValues { Read = true } },
                { Resources.SummerChannel, DataSyncAccess() },
            },
            Users = new Dictionary<string, PNTokenAuthValues>
            {
                { Resources.SneakerUser, DataSyncAccess() },
                { Resources.SneakerSeller, DataSyncAccess() },
            },
            DataSync = new PNDataSyncTokenScopes
            {
                Entities = new Dictionary<string, PNTokenAuthValues> { { Resources.SneakerProduct, DataSyncAccess() }, { Resources.SneakerWildcardProduct, DataSyncAccess() } },
                Relationships = new Dictionary<string, PNTokenAuthValues> { { Resources.BobRelationship, DataSyncAccess() } },
                Memberships = new Dictionary<string, PNTokenAuthValues> { { Resources.AliceMembership, DataSyncAccess() } },
            },
        };
        var patterns = new PNTokenPatterns
        {
            Channels = new Dictionary<string, PNTokenAuthValues>
            {
                { Resources.SneakerAdminWildcard, new PNTokenAuthValues { Read = true } },
            },
        };
        var granted = await Retry.Transient(
            () => server.GrantToken().TTL(15).AuthorizedUuid(Resources.DefaultUser).Resources(resources).Patterns(patterns).ExecuteAsync(),
            "grant the DataSync sample token").ConfigureAwait(false);
        Assertions.NoError(granted.Status, "grant the DataSync sample token");
        return granted.Result.Token;
    }

    private static PNTokenAuthValues DataSyncAccess()
    {
        return new PNTokenAuthValues { Get = true, Create = true, Update = true, Delete = true };
    }

    /// <summary>Removes every fixed DataSync object, relationships first. Returns the first failure that is not "already gone".</summary>
    private static async Task<PNStatus?> RemoveFixedObjectsAsync()
    {
        var removals = new List<PNStatus>
        {
            await RemoveRelationship(Resources.BobRelationship).ConfigureAwait(false),
            await RemoveMembership(Resources.AliceMembership).ConfigureAwait(false),
            await RemoveEntity(Resources.SneakerProduct).ConfigureAwait(false),
            await RemoveEntity(Resources.SneakerWildcardProduct).ConfigureAwait(false),
            await RemoveUser(Resources.SneakerUser).ConfigureAwait(false),
            await RemoveUser(Resources.SneakerSeller).ConfigureAwait(false),
            await RemoveChannel(Resources.SummerChannel).ConfigureAwait(false),
        };
        return removals.Select(Reportable).FirstOrDefault(status => status != null);
    }

    private static async Task SeedUser(string id, string name, string type)
    {
        var created = await Retry.CreateWithRunUniqueId(
            () => server.DataSync.CreateUser(new CreateUserParameters
            {
                Id = id,
                EntityClassVersion = 1,
                Payload = new Dictionary<string, object>
                {
                    { "name", name },
                    { "type", type },
                },
            }),
            () => server.DataSync.GetUser(new GetUserParameters { Id = id }),
            "seed the user " + id).ConfigureAwait(false);
        Assertions.NoError(created.Status, "seed the user " + id);
    }

    private static async Task SeedChannel()
    {
        var created = await Retry.CreateWithRunUniqueId(
            () => server.DataSync.CreateChannel(new CreateChannelParameters
            {
                Id = Resources.SummerChannel,
                EntityClassVersion = 1,
                Payload = new Dictionary<string, object>
                {
                    { "name", "Summer Sale" },
                    { "type", "promotion" },
                },
            }),
            () => server.DataSync.GetChannel(new GetChannelParameters { Id = Resources.SummerChannel }),
            "seed the channel " + Resources.SummerChannel).ConfigureAwait(false);
        Assertions.NoError(created.Status, "seed the channel " + Resources.SummerChannel);
    }

    /// <summary>Seeds the user and the channel of the membership, then the membership with the given role and status.</summary>
    private static async Task SeedMembership(string role, string? status = null)
    {
        await SeedUser(Resources.SneakerUser, "Alice", "shopper").ConfigureAwait(false);
        await SeedChannel().ConfigureAwait(false);
        var created = await Retry.CreateWithRunUniqueId(
            () => server.DataSync.CreateMembership(new CreateMembershipParameters
            {
                Id = Resources.AliceMembership,
                ChannelId = Resources.SummerChannel,
                UserId = Resources.SneakerUser,
                MembershipClassVersion = 1,
                Status = status,
                Payload = new Dictionary<string, object> { { "role", role } },
            }),
            () => server.DataSync.GetMembership(new GetMembershipParameters { Id = Resources.AliceMembership }),
            "seed the membership " + Resources.AliceMembership).ConfigureAwait(false);
        Assertions.NoError(created.Status, "seed the membership " + Resources.AliceMembership);
    }

    private static async Task SeedProduct(object price, int stock, bool withOperationTargets = false)
    {
        var payload = new Dictionary<string, object>
        {
            { "name", "Retro Sneaker" },
            { "price", price },
            { "stock", stock },
        };
        if (withOperationTargets)
        {
            payload["tags"] = new List<string>();
            payload["legacy"] = new Dictionary<string, object> { { "field", "old" } };
            payload["legacyName"] = "Retro Sneaker Classic";
        }

        var created = await Retry.CreateWithRunUniqueId(
            () => server.DataSync.CreateEntity(new CreateEntityParameters
            {
                Id = Resources.SneakerProduct,
                EntityClass = "product",
                EntityClassVersion = 1,
                Payload = payload,
            }),
            () => server.DataSync.GetEntity(new GetEntityParameters { Id = Resources.SneakerProduct }),
            "seed the product " + Resources.SneakerProduct).ConfigureAwait(false);
        Assertions.NoError(created.Status, "seed the product " + Resources.SneakerProduct);
    }

    /// <summary>Seeds the seller user, the product and the ProductOwner relationship between them.</summary>
    private static async Task SeedOwnership(string tier)
    {
        await SeedUser(Resources.SneakerSeller, "Bob", "seller").ConfigureAwait(false);
        await SeedProduct(89.99, 12).ConfigureAwait(false);
        var created = await Retry.CreateWithRunUniqueId(
            () => server.DataSync.CreateRelationship(new CreateRelationshipParameters
            {
                Id = Resources.BobRelationship,
                EntityAId = Resources.SneakerSeller,
                EntityBId = Resources.SneakerProduct,
                RelationshipClass = "ProductOwner",
                RelationshipClassVersion = 1,
                Payload = new Dictionary<string, object>
                {
                    { "since", "2026-07-13" },
                    { "tier", tier },
                },
            }),
            () => server.DataSync.GetRelationship(new GetRelationshipParameters { Id = Resources.BobRelationship }),
            "seed the relationship " + Resources.BobRelationship).ConfigureAwait(false);
        Assertions.NoError(created.Status, "seed the relationship " + Resources.BobRelationship);
    }

    private static async Task SetProductPrice(int price)
    {
        var set = await server.DataSync.SetEntity(new SetEntityParameters
        {
            Id = Resources.SneakerProduct,
            EntityClass = "product",
            EntityClassVersion = 1,
            Payload = new Dictionary<string, object>
            {
                { "name", "Retro Sneaker" },
                { "price", price },
                { "stock", 12 },
            },
        }).ConfigureAwait(false);
        Assertions.NoError(set.Status, "set the product price");
    }

    private static async Task<PNDataSyncUserResult> ReadUser(string id)
    {
        var result = await server.DataSync.GetUser(new GetUserParameters { Id = id }).ConfigureAwait(false);
        Assertions.NoError(result.Status, "read the user " + id);
        return result.Result;
    }

    private static async Task<PNDataSyncChannelResult> ReadChannel(string id)
    {
        var result = await server.DataSync.GetChannel(new GetChannelParameters { Id = id }).ConfigureAwait(false);
        Assertions.NoError(result.Status, "read the channel " + id);
        return result.Result;
    }

    private static async Task<PNDataSyncMembershipResult> ReadMembership(string id)
    {
        var result = await server.DataSync.GetMembership(new GetMembershipParameters { Id = id }).ConfigureAwait(false);
        Assertions.NoError(result.Status, "read the membership " + id);
        return result.Result;
    }

    private static async Task<PNDataSyncEntityResult> ReadEntity(string id)
    {
        var result = await server.DataSync.GetEntity(new GetEntityParameters { Id = id }).ConfigureAwait(false);
        Assertions.NoError(result.Status, "read the entity " + id);
        return result.Result;
    }

    private static async Task<PNDataSyncRelationshipResult> ReadRelationship(string id)
    {
        var result = await server.DataSync.GetRelationship(new GetRelationshipParameters { Id = id }).ConfigureAwait(false);
        Assertions.NoError(result.Status, "read the relationship " + id);
        return result.Result;
    }

    private static Task<PNStatus> RemoveUser(string id)
    {
        return RemoveWith(() => server.DataSync.DeleteUser(new DeleteUserParameters { Id = id }));
    }

    private static Task<PNStatus> RemoveChannel(string id)
    {
        return RemoveWith(() => server.DataSync.DeleteChannel(new DeleteChannelParameters { Id = id }));
    }

    private static Task<PNStatus> RemoveMembership(string id)
    {
        return RemoveWith(() => server.DataSync.DeleteMembership(new DeleteMembershipParameters { Id = id }));
    }

    private static Task<PNStatus> RemoveEntity(string id)
    {
        return RemoveWith(() => server.DataSync.DeleteEntity(new DeleteEntityParameters { Id = id }));
    }

    private static Task<PNStatus> RemoveRelationship(string id)
    {
        return RemoveWith(() => server.DataSync.DeleteRelationship(new DeleteRelationshipParameters { Id = id }));
    }

    /// <summary>
    /// Runs a remove once, and again only for a transient failure, at most three times in all. An object that is already
    /// gone (see IsGone) is not retried, because the service answers a missing DataSync object with HTTP 500.
    /// </summary>
    private static async Task<PNStatus> RemoveWith<T>(Func<Task<PNResult<T>>> remove)
    {
        var result = await remove().ConfigureAwait(false);
        for (var attempt = 1; attempt < 3 && result.Status.Error && !IsGone(result.Status) && Retry.IsTransient(result.Status); attempt++)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(500 * attempt)).ConfigureAwait(false);
            result = await remove().ConfigureAwait(false);
        }

        return result.Status;
    }

    /// <summary>The status to report for a cleanup or a reset: null when the object is removed or was already gone.</summary>
    private static PNStatus? Reportable(PNStatus status)
    {
        if (!status.Error || IsGone(status))
        {
            return null;
        }

        return status;
    }

    /// <summary>True when the object is already gone: a 404, or the DataSync "Entity not found" answer (HTTP 500, DS-0100).</summary>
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

    private static string Describe(PNStatus? status)
    {
        if (status == null)
        {
            return "no status";
        }

        return $"category {status.Category}, status {status.StatusCode}, {Redact.Text(status.ErrorData?.Information)}";
    }

    private static string? FirstLine(ConsoleCapture capture, string prefix)
    {
        return capture.Lines.FirstOrDefault(line => line.StartsWith(prefix, StringComparison.Ordinal));
    }

    private static List<string> PageLines(ConsoleCapture capture)
    {
        return capture.Lines.Where(line => line.StartsWith("Page ", StringComparison.Ordinal)).ToList();
    }
}
