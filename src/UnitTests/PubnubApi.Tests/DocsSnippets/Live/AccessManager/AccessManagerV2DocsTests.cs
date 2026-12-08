// snippet.using
using PubnubApi;

// snippet.end
using NUnit.Framework;
using PubnubApi.DocsSnippets.Support;

namespace PubnubApi.DocsSnippets.Live.AccessManager;

/// <summary>
/// Live tests of the legacy v2 grant samples (src/PubnubApi.Snippets/AccessManager/AccessManagerV2Sample.cs) on the
/// Access Manager keyset, with the secret key. Every grant is closed by the test's cleanup: the same scope granted again
/// with every permission off. A grant without channels, or with application level scope, opens the whole keyset until
/// it is closed, so the cleanup of those tests is the one that matters most.
/// </summary>
public class AccessManagerV2DocsTests : DocsSnippetTest
{
    private static readonly TimeSpan RecordTimeout = TimeSpan.FromSeconds(15);

    private static Pubnub pubnub = null!;

    [SetUp]
    public void SetUp()
    {
        pubnub = DocsClients.Server(Role.Pam);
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
        Assert.That(string.IsNullOrEmpty(pnConfiguration.SecretKey), Is.True,
            "the documented configuration has a secret key, so the pin below no longer holds");
        DocsClients.Track(pubnub);

        // Pinned, docs finding 9: the documented client has no secret key. The v2 grant throws MissingMemberException
        // before it sends a request, because the grant needs the secret key (src/Api/PubnubApi/EndPoint/Access/GrantOperation.cs:202).
        Assert.ThrowsAsync<MissingMemberException>(() => pubnub.Grant()
            .Channels(new string[] { Resources.Ch3 })
            .Read(true)
            .TTL(1)
            .ExecuteAsync());

        // The live copy: the same user id with the secret key. A grant on one channel for one auth key, closed right after.
        var live = DocsClients.Server(Role.Pam, pnConfiguration.UserId.ToString());
        var granted = await live.Grant()
            .Channels(new string[] { Resources.Ch3 })
            .AuthKeys(new string[] { "docs-snippets-init-key" })
            .Read(true)
            .TTL(1)
            .ExecuteAsync()
            .ConfigureAwait(false);
        Assertions.NoError(granted.Status, "grant with the live secret key");
        Func<Task<PNStatus?>> close = () => CloseInitAsync(live);
        Cleanup.AfterTest("close the pubnub_init grant", close);
    }

    [Test]
    public async Task Grant()
    {
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();
        var admin = pubnub;

        // snippet.grant
        PNResult<PNAccessManagerGrantResult> grantResponse = await pubnub.Grant()
            .Channels(new string[]{
                //channels to allow grant on
                "ch1",
                "ch2",
                "ch3"
            })
            .ChannelGroups(new string[] {
                // groups to allow grant on
                "cg1",
                "cg2",
                "cg3"
            })
            .AuthKeys(new string[] {
                // the keys we are provisioning
                "key1",
                "key2",
                "key3"
            })
            .Write(true) // allow those keys to write (false by default)
            .Manage(true) // allow those keys to manage channel groups (false by default)
            .Read(true) // allow keys to read the subscribe feed (false by default)
            .Delete(true) // allow those keys to delete the subscribe feed (false by default)
            .TTL(12337) // how long those keys will remain valid (0 for eternity)
            .ExecuteAsync();

        PNAccessManagerGrantResult grantResult = grantResponse.Result;
        PNStatus status = grantResponse.Status;
        //PNAccessManagerGrantResult is a parsed and abstracted response from server
        // snippet.end

        Func<Task<PNStatus?>> close = () => CloseChannelsAndGroupsAsync(admin);
        Cleanup.AfterTest("close the grant of the channels and groups", close);
        var grantCall = await recorder
            .WaitFor(PNOperationType.PNAccessManagerGrant, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(grantCall, "grant");
        Assertions.NoError(status, "grant");
        AssertKeyGranted(grantResult.Channels, Resources.Ch1, "key1");
        AssertKeyGranted(grantResult.Channels, Resources.Ch3, "key3");
        AssertKeyGranted(grantResult.ChannelGroups, Resources.Cg2, "key2");
    }

    [Test]
    public async Task GrantCallback()
    {
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();
        var admin = pubnub;

        // snippet.grant_callback
        pubnub.Grant()
            .Channels(new string[]{
                //channels to allow grant on
                "ch1",
                "ch2",
                "ch3"
            })
            .ChannelGroups(new string[] {
                // groups to allow grant on
                "cg1",
                "cg2",
                "cg3"
            })
            .AuthKeys(new string[] {
                // the keys we are provisioning
                "key1",
                "key2",
                "key3"
            })
            .Write(true) // allow those keys to write (false by default)
            .Manage(true) // allow those keys to manage channel groups (false by default)
            .Read(true) // allow keys to read the subscribe feed (false by default)
            .Delete(true) // allow those keys to delete the subscribe feed (false by default)
            .TTL(12337) // how long those keys will remain valid (0 for eternity)
            .Execute(new PNAccessManagerGrantResultExt(
                (result, status) => {
                    //PNAccessManagerGrantResult is a parsed and abstracted response from server
                }
            ));
        // snippet.end

        Func<Task<PNStatus?>> close = () => CloseChannelsAndGroupsAsync(admin);
        Cleanup.AfterTest("close the callback grant of the channels and groups", close);
        // The sample's callback has an empty body, so nothing the callback receives can be checked. The test proves that the
        // server accepted the grant, which is what the callback reports through its status.
        var grantCall = await recorder
            .WaitFor(PNOperationType.PNAccessManagerGrant, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(grantCall, "grant_callback");
    }

    [Test]
    public async Task GrantTtl()
    {
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();
        var admin = pubnub;

        // snippet.grant_ttl
        PNResult<PNAccessManagerGrantResult> grantResponse = await pubnub.Grant()
            .Channels(new string[] {
                "my_channel"
            })
            .Write(false)
            .Read(true)
            .Delete(false)
            .AuthKeys(new string[] {
                "my_ro_authkey"
            })
            .TTL(5)
            .ExecuteAsync();

        PNAccessManagerGrantResult grantResult = grantResponse.Result;
        PNStatus status = grantResponse.Status;
        //PNAccessManagerGrantResult is a parsed and abstracted response from server
        // snippet.end

        Func<Task<PNStatus?>> close = () => CloseReadOnlyAsync(admin);
        Cleanup.AfterTest("close the read only grant of the channel", close);
        var grantCall = await recorder
            .WaitFor(PNOperationType.PNAccessManagerGrant, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(grantCall, "grant_ttl");
        Assertions.NoError(status, "grant_ttl");
        AssertKeyGranted(grantResult.Channels, Resources.MyChannel, "my_ro_authkey", read: true, write: false);
    }

    [Test]
    public async Task GrantPresence()
    {
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();
        var admin = pubnub;

        // snippet.grant_presence
        PNResult<PNAccessManagerGrantResult> grantResponse = await pubnub.Grant()
            .Channels(new string[] {
                "my_channel-pnpres"
            })
            .Write(true)
            .Read(true)
            .Delete(true)
            .ExecuteAsync();

        PNAccessManagerGrantResult grantResult = grantResponse.Result;
        PNStatus status = grantResponse.Status;
        //PNAccessManagerGrantResult is a parsed and abstracted response from server
        // snippet.end

        Func<Task<PNStatus?>> close = () => ClosePresenceAsync(admin);
        Cleanup.AfterTest("close the grant of the presence channel", close);
        var grantCall = await recorder
            .WaitFor(PNOperationType.PNAccessManagerGrant, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(grantCall, "grant_presence");
        Assertions.NoError(status, "grant_presence");
        // A grant without auth keys is answered at the level of the channel, so the result carries its level.
        Assert.That(grantResult.Level, Is.EqualTo("channel"), "the presence channel grant was answered with another level");
    }

    [Test]
    public async Task GrantGroup()
    {
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();
        var admin = pubnub;

        // snippet.grant_group
        PNResult<PNAccessManagerGrantResult> grantResponse = await pubnub.Grant()
            .ChannelGroups(new string[] {
                "cg1",
                "cg2",
                "cg3"
            })
            .AuthKeys(new string[] {
                "key1",
                "key2",
                "key3"
            })
            .Write(true)
            .Manage(true)
            .Read(true)
            .Delete(true)
            .TTL(12337)
            .ExecuteAsync();

        PNAccessManagerGrantResult grantResult = grantResponse.Result;
        PNStatus status = grantResponse.Status;
        //PNAccessManagerGrantResult is a parsed and abstracted response from server
        // snippet.end

        Func<Task<PNStatus?>> close = () => CloseGroupsAsync(admin);
        Cleanup.AfterTest("close the grant of the channel groups", close);
        var grantCall = await recorder
            .WaitFor(PNOperationType.PNAccessManagerGrant, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(grantCall, "grant_group");
        Assertions.NoError(status, "grant_group");
        AssertKeyGranted(grantResult.ChannelGroups, Resources.Cg1, "key1");
        AssertKeyGranted(grantResult.ChannelGroups, Resources.Cg3, "key3");
    }

    [Test]
    public async Task GrantAuthKey()
    {
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();
        var admin = pubnub;

        // snippet.grant_auth_key
        PNResult<PNAccessManagerGrantResult> grantResponse = await pubnub.Grant()
            .Uuids(new string[] {
                "my_uuid"
            })
            .Get(true)
            .Update(true)
            .Delete(true)
            .AuthKeys(new string[] {
                "my_ro_authkey"
            })
            .TTL(1440)
            .ExecuteAsync();

        PNAccessManagerGrantResult grantResult = grantResponse.Result;
        PNStatus status = grantResponse.Status;
        //PNAccessManagerGrantResult is a parsed and abstracted response from server
        // snippet.end

        Func<Task<PNStatus?>> close = () => CloseUuidAsync(admin);
        Cleanup.AfterTest("close the grant of the uuid", close);
        var grantCall = await recorder
            .WaitFor(PNOperationType.PNAccessManagerGrant, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(grantCall, "grant_auth_key");
        Assertions.NoError(status, "grant_auth_key");
        Assert.That(grantResult.Level, Is.Not.Empty, "the grant result has no level");
    }

    [Test]
    public async Task GrantAppLevel()
    {
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();
        var admin = pubnub;

        // snippet.grant_app_level
        PNResult<PNAccessManagerGrantResult> grantResponse = await pubnub.Grant()
            .Write(true)
            .Read(true)
            .Delete(true)
            .ExecuteAsync();

        PNAccessManagerGrantResult grantResult = grantResponse.Result;
        PNStatus status = grantResponse.Status;
        //PNAccessManagerGrantResult is a parsed and abstracted response from server
        // snippet.end

        // Application level scope opens every channel of the keyset, so it is closed first, before anything else in teardown.
        Func<Task<PNStatus?>> close = () => CloseAppLevelAsync(admin);
        Cleanup.AfterTest("close the application level grant", close);
        var grantCall = await recorder
            .WaitFor(PNOperationType.PNAccessManagerGrant, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(grantCall, "grant_app_level");
        Assertions.NoError(status, "grant_app_level");
        Assert.That(grantResult.Level, Is.Not.Empty, "the application level grant has no level");
    }

    [Test]
    public async Task GrantChannelLevel()
    {
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();
        var admin = pubnub;

        // snippet.grant_channel_level
        PNResult<PNAccessManagerGrantResult> grantResponse = await pubnub.Grant()
            .Channels(new string[] {
                "my_channel"
            })
            .Write(true)
            .Read(true)
            .Delete(true)
            .ExecuteAsync();

        PNAccessManagerGrantResult grantResult = grantResponse.Result;
        PNStatus status = grantResponse.Status;
        //PNAccessManagerGrantResult is a parsed and abstracted response from server
        // snippet.end

        Func<Task<PNStatus?>> close = () => CloseChannelLevelAsync(admin);
        Cleanup.AfterTest("close the channel level grant", close);
        var grantCall = await recorder
            .WaitFor(PNOperationType.PNAccessManagerGrant, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(grantCall, "grant_channel_level");
        Assertions.NoError(status, "grant_channel_level");
        // A grant without auth keys is answered at the level of the channel, so the result carries its level.
        Assert.That(grantResult.Level, Is.EqualTo("channel"), "the channel level grant was answered with another level");
    }

    [Test]
    public async Task GrantUserLevel()
    {
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();
        var admin = pubnub;

        // snippet.grant_user_level
        PNResult<PNAccessManagerGrantResult> grantResponse = await pubnub.Grant()
            .Channels(new string[] {
                "my_channel"
            })
            .Write(true)
            .Read(true)
            .Delete(true)
            .AuthKeys(new string[]{
                "my_authkey"
            })
            .TTL(5)
            .ExecuteAsync();

        PNAccessManagerGrantResult grantResult = grantResponse.Result;
        PNStatus status = grantResponse.Status;
        //PNAccessManagerGrantResult is a parsed and abstracted response from server
        // snippet.end

        Func<Task<PNStatus?>> close = () => CloseUserLevelAsync(admin);
        Cleanup.AfterTest("close the grant of the auth key on the channel", close);
        var grantCall = await recorder
            .WaitFor(PNOperationType.PNAccessManagerGrant, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(grantCall, "grant_user_level");
        Assertions.NoError(status, "grant_user_level");
        AssertKeyGranted(grantResult.Channels, Resources.MyChannel, "my_authkey", read: true, write: true);
    }

    [Test]
    public async Task GrantCategories()
    {
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();
        var admin = pubnub;

        // snippet.grant_categories
        PNResult<PNAccessManagerGrantResult> grantResponse = await pubnub.Grant()
            .Categories(new PNGrantCategory[] {
                // allow listing all channel and uuid metadata
                PNGrantCategory.Channels,
                PNGrantCategory.Uuids
            })
            .Get(true) // the only permission allowed for categories
            .AuthKeys(new string[] {
                "my_authkey" // required for categories
            })
            .TTL(1440)
            .ExecuteAsync();

        PNAccessManagerGrantResult grantResult = grantResponse.Result;
        PNStatus status = grantResponse.Status;
        //PNAccessManagerGrantResult.Categories holds the granted categories per auth key

        //Revoke by granting the same categories again with Get(false)
        PNResult<PNAccessManagerGrantResult> revokeResponse = await pubnub.Grant()
            .Categories(new PNGrantCategory[] {
                PNGrantCategory.Channels,
                PNGrantCategory.Uuids
            })
            .Get(false)
            .AuthKeys(new string[] {
                "my_authkey"
            })
            .ExecuteAsync();
        // snippet.end

        Func<Task<PNStatus?>> close = () => CloseCategoriesAsync(admin);
        Cleanup.AfterTest("close the categories grant of the auth key", close);
        var grantCalls = recorder.Calls
            .Where(call => call.Index >= mark && call.Operation == PNOperationType.PNAccessManagerGrant)
            .ToList();
        Assert.That(grantCalls.Count, Is.EqualTo(2), "grant_categories did not send the grant and the revoke");
        foreach (var call in grantCalls)
        {
            Assertions.RecordedOk(call, "grant_categories grant or revoke");
        }

        Assertions.NoError(status, "grant_categories grant");
        Assertions.NoError(revokeResponse.Status, "grant_categories revoke");
    }

    /// <summary>
    /// Asserts that the auth key of a scope holds the permissions the sample granted. The check reads the result of the
    /// grant, so a missing scope or key fails with the names of the scope and key.
    /// </summary>
    private static void AssertKeyGranted(
        Dictionary<string, Dictionary<string, PNAccessManagerKeyData>>? scopes,
        string scope,
        string authKey,
        bool read = true,
        bool write = true)
    {
        var data = scopes != null && scopes.TryGetValue(scope, out var keys) && keys.TryGetValue(authKey, out var found)
            ? found
            : null;
        Assert.That(data, Is.Not.Null, $"the grant result has no entry for the scope {scope} and the auth key {authKey}");
        Assert.That(data!.ReadEnabled, Is.EqualTo(read), $"read of the scope {scope} is not as granted");
        Assert.That(data.WriteEnabled, Is.EqualTo(write), $"write of the scope {scope} is not as granted");
    }

    private static async Task<PNStatus?> CloseInitAsync(Pubnub server)
    {
        var closed = await server.Grant().Channels(new string[] { Resources.Ch3 })
            .AuthKeys(new string[] { "docs-snippets-init-key" })
            .Read(false)
            .TTL(1)
            .ExecuteAsync()
            .ConfigureAwait(false);
        return closed.Status;
    }

    private static async Task<PNStatus?> CloseChannelsAndGroupsAsync(Pubnub server)
    {
        var closed = await server.Grant()
            .Channels(new string[] { Resources.Ch1, Resources.Ch2, Resources.Ch3 })
            .ChannelGroups(new string[] { Resources.Cg1, Resources.Cg2, Resources.Cg3 })
            .AuthKeys(new string[] { "key1", "key2", "key3" })
            .Write(false)
            .Manage(false)
            .Read(false)
            .Delete(false)
            .TTL(1)
            .ExecuteAsync()
            .ConfigureAwait(false);
        return closed.Status;
    }

    private static async Task<PNStatus?> CloseReadOnlyAsync(Pubnub server)
    {
        var closed = await server.Grant()
            .Channels(new string[] { Resources.MyChannel })
            .AuthKeys(new string[] { "my_ro_authkey" })
            .Read(false)
            .Write(false)
            .Manage(false)
            .Delete(false)
            .TTL(1)
            .ExecuteAsync()
            .ConfigureAwait(false);
        return closed.Status;
    }

    private static async Task<PNStatus?> ClosePresenceAsync(Pubnub server)
    {
        var closed = await server.Grant()
            .Channels(new string[] { Resources.MyChannelPresence })
            .Write(false)
            .Read(false)
            .Manage(false)
            .Delete(false)
            .TTL(1)
            .ExecuteAsync()
            .ConfigureAwait(false);
        return closed.Status;
    }

    private static async Task<PNStatus?> CloseGroupsAsync(Pubnub server)
    {
        var closed = await server.Grant()
            .ChannelGroups(new string[] { Resources.Cg1, Resources.Cg2, Resources.Cg3 })
            .AuthKeys(new string[] { "key1", "key2", "key3" })
            .Write(false)
            .Manage(false)
            .Read(false)
            .Delete(false)
            .TTL(1)
            .ExecuteAsync()
            .ConfigureAwait(false);
        return closed.Status;
    }

    private static async Task<PNStatus?> CloseUuidAsync(Pubnub server)
    {
        var closed = await server.Grant()
            .Uuids(new string[] { Resources.MyUuid })
            .AuthKeys(new string[] { "my_ro_authkey" })
            .Get(false)
            .Update(false)
            .Delete(false)
            .TTL(1)
            .ExecuteAsync()
            .ConfigureAwait(false);
        return closed.Status;
    }

    private static async Task<PNStatus?> CloseAppLevelAsync(Pubnub server)
    {
        var closed = await server.Grant()
            .Write(false)
            .Read(false)
            .Delete(false)
            .TTL(1)
            .ExecuteAsync()
            .ConfigureAwait(false);
        return closed.Status;
    }

    private static async Task<PNStatus?> CloseChannelLevelAsync(Pubnub server)
    {
        var closed = await server.Grant()
            .Channels(new string[] { Resources.MyChannel })
            .Write(false)
            .Read(false)
            .Delete(false)
            .TTL(1)
            .ExecuteAsync()
            .ConfigureAwait(false);
        return closed.Status;
    }

    private static async Task<PNStatus?> CloseUserLevelAsync(Pubnub server)
    {
        var closed = await server.Grant()
            .Channels(new string[] { Resources.MyChannel })
            .AuthKeys(new string[] { "my_authkey" })
            .Write(false)
            .Read(false)
            .Delete(false)
            .TTL(1)
            .ExecuteAsync()
            .ConfigureAwait(false);
        return closed.Status;
    }

    private static async Task<PNStatus?> CloseCategoriesAsync(Pubnub server)
    {
        var closed = await server.Grant()
            .Categories(new PNGrantCategory[] { PNGrantCategory.Channels, PNGrantCategory.Uuids })
            .AuthKeys(new string[] { "my_authkey" })
            .Get(false)
            .TTL(1)
            .ExecuteAsync()
            .ConfigureAwait(false);
        return closed.Status;
    }
}
