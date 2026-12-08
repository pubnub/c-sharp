// snippet.using
using PubnubApi;

// snippet.end
using System.Text.Json;
using NUnit.Framework;
using PubnubApi.DocsSnippets.Support;

namespace PubnubApi.DocsSnippets.Live.AccessManager;

/// <summary>
/// Live tests of the Access Manager token samples (src/PubnubApi.Snippets/AccessManager/AccessManagerSample.cs) on the
/// Access Manager keyset. The static pubnub field is the recording server client, which holds the secret key that grants
/// and revokes need. Every token a test grants is revoked, by the sample's own call or by the test's cleanup.
/// </summary>
public class AccessManagerDocsTests : DocsSnippetTest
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

        // Pinned, docs finding 9: the documented client has no secret key. GrantToken throws MissingMemberException
        // before it sends a request, because the Access Manager grant needs the secret key
        // (src/Api/PubnubApi/EndPoint/Access/GrantTokenOperation.cs:198).
        Assert.ThrowsAsync<MissingMemberException>(() => pubnub.GrantToken().TTL(1).ExecuteAsync());

        // The live copy: the same user id with the secret key of the Access Manager keyset. Only the keys differ.
        var live = DocsClients.Server(Role.Pam, pnConfiguration.UserId.ToString());
        var granted = await live.GrantToken()
            .TTL(1)
            .AuthorizedUuid(Resources.SampleUser)
            .Resources(new PNTokenResources
            {
                Channels = new Dictionary<string, PNTokenAuthValues>
                {
                    { Resources.Ch3, new PNTokenAuthValues { Read = true } },
                },
            })
            .ExecuteAsync()
            .ConfigureAwait(false);
        Assertions.NoError(granted.Status, "grant the token with the live secret key");
        var token = granted.Result?.Token;
        RevokeAfter(live, "revoke the pubnub_init token", token);
        Assert.That(string.IsNullOrEmpty(token), Is.False, "the grant with the live secret key returned no token");
    }

    [Test]
    public async Task BasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.basic_usage
        try
        {
            //Perform token granting operation
            PNResult<PNAccessManagerTokenResult> grantTokenResponse = await pubnub.GrantToken()
                .TTL(15)
                .AuthorizedUuid("my-authorized-uuid")
                .Resources(new PNTokenResources
                {
                    Channels = new Dictionary<string, PNTokenAuthValues>
                    {
                        { "my-channel", new PNTokenAuthValues { Read = true, Write = true } }
                    }
                })
                .ExecuteAsync();

            //Parse operation response
            PNAccessManagerTokenResult grantTokenResult = grantTokenResponse.Result;
            PNStatus grantTokenStatus = grantTokenResponse.Status;

            if (!grantTokenStatus.Error && grantTokenResult != null)
            {
                Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(grantTokenResult));
            }
            else
            {
                Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(grantTokenStatus));
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request cannot be executed due to error: {ex.Message}");
        }
        // snippet.end

        var token = TokenOfPrintedJson(capture);
        RevokeAfter(pubnub, "revoke the basic usage token", token);
        var grantCall = await recorder
            .WaitFor(PNOperationType.PNAccessManagerGrantToken, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(grantCall, "basic_usage grant");
        Assertions.NoErrorPrinted(capture, "Request cannot be executed");
        Assert.That(string.IsNullOrEmpty(token), Is.False, "basic_usage printed no token");
    }

    [Test]
    public async Task GrantTokenComplex()
    {
        using var capture = ConsoleCapture.Start();
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.grant_token_complex
        PNResult<PNAccessManagerTokenResult> grantTokenResponse = await pubnub.GrantToken()
            .TTL(15)
            .AuthorizedUuid("my-authorized-uuid")
            .Resources(new PNTokenResources()
            {
                Channels = new Dictionary<string, PNTokenAuthValues>() {
                    { "channel-a", new PNTokenAuthValues() { Read = true } },
                    { "channel-b", new PNTokenAuthValues() { Read = true, Write = true } },
                    { "channel-c", new PNTokenAuthValues() { Read = true, Write = true } },
                    { "channel-d", new PNTokenAuthValues() { Read = true, Write = true } }},
                ChannelGroups = new Dictionary<string, PNTokenAuthValues>() { 
                    { "channel-group-b", new PNTokenAuthValues() { Read = true } } },
                Uuids = new Dictionary<string, PNTokenAuthValues>() { 
                    { "uuid-c", new PNTokenAuthValues() { Get = true } },
                    { "uuid-d", new PNTokenAuthValues() { Get = true, Update = true } }}
            })
            .ExecuteAsync();
        PNAccessManagerTokenResult grantTokenResult = grantTokenResponse.Result;
        PNStatus grantTokenStatus = grantTokenResponse.Status;
        if (!grantTokenStatus.Error && grantTokenResult != null)
        {
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(grantTokenResult));
        }
        else
        {
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(grantTokenStatus));
        }
        // snippet.end

        var token = TokenOfPrintedJson(capture);
        RevokeAfter(pubnub, "revoke the complex grant token", token);
        var grantCall = await recorder
            .WaitFor(PNOperationType.PNAccessManagerGrantToken, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(grantCall, "grant_token_complex grant");
        Assertions.NoErrorPrinted(capture, "Request cannot be executed");
        Assert.That(string.IsNullOrEmpty(token), Is.False, "grant_token_complex printed no token");
    }

    [Test]
    public async Task GrantTokenRegex()
    {
        using var capture = ConsoleCapture.Start();
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.grant_token_regex
        PNResult<PNAccessManagerTokenResult> grantTokenResponse = await pubnub.GrantToken()
            .TTL(15)
            .AuthorizedUuid("my-authorized-uuid")
            .Patterns(new PNTokenPatterns()
            {
                Channels = new Dictionary<string, PNTokenAuthValues>() {
                    { "channel-[A-Za-z0-9]", new PNTokenAuthValues() { Read = true } }}
            })
            .ExecuteAsync();
        PNAccessManagerTokenResult grantTokenResult = grantTokenResponse.Result;
        PNStatus grantTokenStatus = grantTokenResponse.Status;
        if (!grantTokenStatus.Error && grantTokenResult != null)
        {
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(grantTokenResult));
        }
        else
        {
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(grantTokenStatus));
        }
        // snippet.end

        var token = TokenOfPrintedJson(capture);
        RevokeAfter(pubnub, "revoke the regex grant token", token);
        var grantCall = await recorder
            .WaitFor(PNOperationType.PNAccessManagerGrantToken, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(grantCall, "grant_token_regex grant");
        Assertions.NoErrorPrinted(capture, "Request cannot be executed");
        Assert.That(string.IsNullOrEmpty(token), Is.False, "grant_token_regex printed no token");
    }

    [Test]
    public async Task GrantTokenComplexWithRegex()
    {
        using var capture = ConsoleCapture.Start();
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.grant_token_complex_with_regex
        PNResult<PNAccessManagerTokenResult> grantTokenResponse = await pubnub.GrantToken()
            .TTL(15)
            .AuthorizedUuid("my-authorized-uuid")
            .Resources(new PNTokenResources()
            {
                Channels = new Dictionary<string, PNTokenAuthValues>() {
                    { "channel-a", new PNTokenAuthValues() { Read = true } },
                    { "channel-b", new PNTokenAuthValues() { Read = true, Write = true } },
                    { "channel-c", new PNTokenAuthValues() { Read = true, Write = true } },
                    { "channel-d", new PNTokenAuthValues() { Read = true, Write = true } }},
                ChannelGroups = new Dictionary<string, PNTokenAuthValues>() {
                    { "channel-group-b", new PNTokenAuthValues() { Read = true } } },
                Uuids = new Dictionary<string, PNTokenAuthValues>() {
                    { "uuid-c", new PNTokenAuthValues() { Get = true } },
                    { "uuid-d", new PNTokenAuthValues() { Get = true, Update = true } }}
            })
            .Patterns(new PNTokenPatterns()
            {
                Channels = new Dictionary<string, PNTokenAuthValues>() {
                    { "channel-[A-Za-z0-9]", new PNTokenAuthValues() { Read = true } }}
            })
            .ExecuteAsync();
        PNAccessManagerTokenResult grantTokenResult = grantTokenResponse.Result;
        PNStatus grantTokenStatus = grantTokenResponse.Status;
        if (!grantTokenStatus.Error && grantTokenResult != null)
        {
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(grantTokenResult));
        }
        else
        {
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(grantTokenStatus));
        }
        // snippet.end

        var token = TokenOfPrintedJson(capture);
        RevokeAfter(pubnub, "revoke the complex regex grant token", token);
        var grantCall = await recorder
            .WaitFor(PNOperationType.PNAccessManagerGrantToken, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(grantCall, "grant_token_complex_with_regex grant");
        Assertions.NoErrorPrinted(capture, "Request cannot be executed");
        Assert.That(string.IsNullOrEmpty(token), Is.False, "grant_token_complex_with_regex printed no token");
    }

    [Test]
    public async Task GrantTokenCategories()
    {
        using var capture = ConsoleCapture.Start();
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.grant_token_categories
        PNResult<PNAccessManagerTokenResult> grantTokenResponse = await pubnub.GrantToken()
            .TTL(15)
            .AuthorizedUuid("my-authorized-uuid")
            .Categories(new PNTokenCategories()
            {
                // allow listing all channel metadata
                Channels = new PNTokenCategoryPermissions() { Get = true },
                // allow listing all uuid metadata
                Uuids = new PNTokenCategoryPermissions() { Get = true }
            })
            .ExecuteAsync();
        PNAccessManagerTokenResult grantTokenResult = grantTokenResponse.Result;
        PNStatus grantTokenStatus = grantTokenResponse.Status;
        if (!grantTokenStatus.Error && grantTokenResult != null)
        {
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(grantTokenResult));
        }
        else
        {
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(grantTokenStatus));
        }
        // snippet.end

        var token = TokenOfPrintedJson(capture);
        RevokeAfter(pubnub, "revoke the categories grant token", token);
        var grantCall = await recorder
            .WaitFor(PNOperationType.PNAccessManagerGrantToken, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(grantCall, "grant_token_categories grant");
        Assertions.NoErrorPrinted(capture, "Request cannot be executed");
        Assert.That(string.IsNullOrEmpty(token), Is.False, "grant_token_categories printed no token");
    }

    [Test]
    public async Task BasicUsageOld()
    {
        using var capture = ConsoleCapture.Start();
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.basic_usage_old
        PNResult<PNAccessManagerTokenResult> grantTokenResponse = await pubnub.GrantToken()
            .TTL(15)
            .AuthorizedUserId("my-authorized-userId")
            .Resources(new PNTokenResources() 
            {
                Spaces = new Dictionary<string, PNTokenAuthValues>() {
                    { "my-space", new PNTokenAuthValues() { Read = true } } } // False to disallow
            }) 
            .ExecuteAsync();
        PNAccessManagerTokenResult grantTokenResult = grantTokenResponse.Result;
        PNStatus grantTokenStatus = grantTokenResponse.Status;
        //PNAccessManagerTokenResult is a parsed and abstracted response from the server
        if (!grantTokenStatus.Error && grantTokenResult != null)
        {
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(grantTokenResult));
        }
        else
        {
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(grantTokenStatus));
        }
        // snippet.end

        var token = TokenOfPrintedJson(capture);
        RevokeAfter(pubnub, "revoke the old basic usage token", token);
        var grantCall = await recorder
            .WaitFor(PNOperationType.PNAccessManagerGrantToken, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(grantCall, "basic_usage_old grant");
        Assertions.NoErrorPrinted(capture, "Request cannot be executed");
        Assert.That(string.IsNullOrEmpty(token), Is.False, "basic_usage_old printed no token");
    }

    [Test]
    public async Task GrantTokenComplexOld()
    {
        using var capture = ConsoleCapture.Start();
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.grant_token_complex_old
        PNResult<PNAccessManagerTokenResult> grantTokenResponse = await pubnub.GrantToken()
            .TTL(15)
            .AuthorizedUserId("my-authorized-userId")
            .Resources(new PNTokenResources()
            {
                Spaces = new Dictionary<string, PNTokenAuthValues>() {
                    { "space-a", new PNTokenAuthValues() { Read = true } },
                    { "space-b", new PNTokenAuthValues() { Read = true, Write = true } },
                    { "space-c", new PNTokenAuthValues() { Read = true, Write = true } },
                    { "space-d", new PNTokenAuthValues() { Read = true, Write = true } }},
                Users = new Dictionary<string, PNTokenAuthValues>() { 
                    { "user-c", new PNTokenAuthValues() { Get = true } },
                    { "user-d", new PNTokenAuthValues() { Get = true, Update = true } }}
            })
            .ExecuteAsync();
        PNAccessManagerTokenResult grantTokenResult = grantTokenResponse.Result;
        PNStatus grantTokenStatus = grantTokenResponse.Status;
        if (!grantTokenStatus.Error && grantTokenResult != null)
        {
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(grantTokenResult));
        }
        else
        {
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(grantTokenStatus));
        }
        // snippet.end

        var token = TokenOfPrintedJson(capture);
        RevokeAfter(pubnub, "revoke the old complex grant token", token);
        var grantCall = await recorder
            .WaitFor(PNOperationType.PNAccessManagerGrantToken, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(grantCall, "grant_token_complex_old grant");
        Assertions.NoErrorPrinted(capture, "Request cannot be executed");
        Assert.That(string.IsNullOrEmpty(token), Is.False, "grant_token_complex_old printed no token");
    }

    [Test]
    public async Task GrantTokenOldRegex()
    {
        using var capture = ConsoleCapture.Start();
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.grant_token_old_regex
        PNResult<PNAccessManagerTokenResult> grantTokenResponse = await pubnub.GrantToken()
            .TTL(15)
            .AuthorizedUserId("my-authorized-userId")
            .Patterns(new PNTokenPatterns()
            {
                Spaces = new Dictionary<string, PNTokenAuthValues>() {
                    { "space-[A-Za-z0-9]", new PNTokenAuthValues() { Read = true } }}
            })
            .ExecuteAsync();
        PNAccessManagerTokenResult grantTokenResult = grantTokenResponse.Result;
        PNStatus grantTokenStatus = grantTokenResponse.Status;
        if (!grantTokenStatus.Error && grantTokenResult != null)
        {
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(grantTokenResult));
        }
        else
        {
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(grantTokenStatus));
        }
        // snippet.end

        var token = TokenOfPrintedJson(capture);
        RevokeAfter(pubnub, "revoke the old regex grant token", token);
        var grantCall = await recorder
            .WaitFor(PNOperationType.PNAccessManagerGrantToken, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(grantCall, "grant_token_old_regex grant");
        Assertions.NoErrorPrinted(capture, "Request cannot be executed");
        Assert.That(string.IsNullOrEmpty(token), Is.False, "grant_token_old_regex printed no token");
    }

    [Test]
    public async Task GrantTokenComplexOldWithRegex()
    {
        using var capture = ConsoleCapture.Start();
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.grant_token_complex_old_with_regex
        PNResult<PNAccessManagerTokenResult> grantTokenResponse = await pubnub.GrantToken()
            .TTL(15)
            .AuthorizedUserId("my-authorized-userId")
            .Resources(new PNTokenResources()
            {
                Spaces = new Dictionary<string, PNTokenAuthValues>() {
                    { "space-a", new PNTokenAuthValues() { Read = true } },
                    { "space-b", new PNTokenAuthValues() { Read = true, Write = true } },
                    { "space-c", new PNTokenAuthValues() { Read = true, Write = true } },
                    { "space-d", new PNTokenAuthValues() { Read = true, Write = true } }},
                Users = new Dictionary<string, PNTokenAuthValues>() {
                    { "user-c", new PNTokenAuthValues() { Get = true } },
                    { "user-d", new PNTokenAuthValues() { Get = true, Update = true } }}
            })
            .Patterns(new PNTokenPatterns()
            {
                Spaces = new Dictionary<string, PNTokenAuthValues>() {
                    { "space-[A-Za-z0-9]", new PNTokenAuthValues() { Read = true } }}
            })
            .ExecuteAsync();
        PNAccessManagerTokenResult grantTokenResult = grantTokenResponse.Result;
        PNStatus grantTokenStatus = grantTokenResponse.Status;
        if (!grantTokenStatus.Error && grantTokenResult != null)
        {
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(grantTokenResult));
        }
        else
        {
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(grantTokenStatus));
        }
        // snippet.end

        var token = TokenOfPrintedJson(capture);
        RevokeAfter(pubnub, "revoke the old complex regex grant token", token);
        var grantCall = await recorder
            .WaitFor(PNOperationType.PNAccessManagerGrantToken, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(grantCall, "grant_token_complex_old_with_regex grant");
        Assertions.NoErrorPrinted(capture, "Request cannot be executed");
        Assert.That(string.IsNullOrEmpty(token), Is.False, "grant_token_complex_old_with_regex printed no token");
    }

    [Test]
    public async Task RevokeToken()
    {
        using var capture = ConsoleCapture.Start();
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.revoke_token
        PNResult<PNAccessManagerRevokeTokenResult> revokeTokenResponse = await pubnub
            .RevokeToken()
            .Token("p0thisAkFl043rhDdHRsCkNDcGF0pERjaGFuoENnctokenVzcqBDc3BjoERtZXRhoENzaWdYIGOAeTyWGJI")
            .ExecuteAsync();
        PNAccessManagerRevokeTokenResult revokeTokenResult = revokeTokenResponse.Result;
        PNStatus revokeTokenStatus = revokeTokenResponse.Status;
        if (!revokeTokenStatus.Error && revokeTokenResult != null)
        {
            Console.WriteLine("Revoke token success");
        }
        else
        {
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(revokeTokenStatus));
        }
        // snippet.end

        // Pinned: the sample's token was never issued, so the server refuses the revoke. The reader sees the error status
        // below and the console prints the status, not the success line.
        var revokeCall = await recorder
            .WaitFor(PNOperationType.PNAccessManagerRevokeToken, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assert.That(revokeTokenStatus.Error, Is.True, "revoke_token of a token that was never issued did not fail");
        Assert.That(revokeCall.StatusCode, Is.EqualTo(400), "revoke_token of a token that was never issued was not 400");
        Assert.That(revokeTokenStatus.Category, Is.EqualTo(PNStatusCategory.PNUnknownCategory),
            "revoke_token of a token that was never issued has another category");
        Assert.That(capture.Lines.Contains("Revoke token success"), Is.False,
            "revoke_token printed the success line for a token that was never issued");

        // The live copy: grant a token with the server client and revoke it with the same call.
        var granted = await Retry.Transient(
            () => pubnub.GrantToken()
                .TTL(1)
                .AuthorizedUuid(Resources.DefaultUser)
                .Resources(new PNTokenResources
                {
                    Channels = new Dictionary<string, PNTokenAuthValues>
                    {
                        { Resources.Ch3, new PNTokenAuthValues { Read = true } },
                    },
                })
                .ExecuteAsync(),
            "grant the token to revoke").ConfigureAwait(false);
        Assertions.NoError(granted.Status, "grant the token to revoke");
        var liveToken = granted.Result?.Token;
        RevokeAfter(pubnub, "revoke the token of the revoke sample", liveToken);
        var liveRevoke = await pubnub
            .RevokeToken()
            .Token(liveToken ?? string.Empty)
            .ExecuteAsync()
            .ConfigureAwait(false);
        Assertions.NoError(liveRevoke.Status, "revoke the granted token");
        Assert.That(liveRevoke.Result, Is.Not.Null, "the revoke of the granted token returned no result");
    }

    [Test]
    public async Task SetToken()
    {
        // The reader's client has no secret key. A request signed with the secret key bypasses Access Manager, so the
        // token is only checked on a client like this one, and the shared field is reassigned to it.
        pubnub = DocsClients.Recording(Role.Pam);
        var recorder = DocsClients.RecorderOf(pubnub);

        // snippet.set_token
        pubnub.SetAuthToken(
            "p0thisAkFl043rhDdHRsCkNyZXisRGNoYW6hanNlY3JldAFDZ3Jwsample3KgQ3NwY6BDcGF0pERjaGFuoENnctokenVzcqBDc3BjoERtZXRhoENzaWdYIGOAeTyWGJI");

        // snippet.end

        // Pinned: the token was never issued, so the service refuses the publish that sends it. The reader sees the
        // status below, not a success.
        var mark = recorder.Mark();
        var publish = await pubnub.Publish()
            .Channel(Resources.MyChannel)
            .Message("refused")
            .ExecuteAsync()
            .ConfigureAwait(false);
        var publishCall = await recorder
            .WaitFor(PNOperationType.PNPublishOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assert.That(publish.Status.Error, Is.True, "a publish with the never issued token was not refused");
        Assert.That(publishCall.StatusCode, Is.EqualTo(403), "a publish with the never issued token was not 403");
        Assert.That(publish.Status.Category, Is.EqualTo(PNStatusCategory.PNAccessDeniedCategory),
            "a publish with the never issued token has another category");

        // The live copy: a token granted for the channel by the server client, set on the client without the secret key.
        // The publish then succeeds, and the token is revoked by the cleanup.
        var server = DocsClients.Server(Role.Pam);
        var granted = await Retry.Transient(
            () => server.GrantToken()
                .TTL(1)
                .AuthorizedUuid(Resources.DefaultUser)
                .Resources(new PNTokenResources
                {
                    Channels = new Dictionary<string, PNTokenAuthValues>
                    {
                        { Resources.MyChannel, new PNTokenAuthValues { Read = true, Write = true } },
                    },
                })
                .ExecuteAsync(),
            "grant the token to publish with").ConfigureAwait(false);
        Assertions.NoError(granted.Status, "grant the token to publish with");
        var liveToken = granted.Result?.Token;
        RevokeAfter(server, "revoke the token of the set token copy", liveToken);
        pubnub.SetAuthToken(liveToken ?? string.Empty);
        var accepted = await pubnub.Publish()
            .Channel(Resources.MyChannel)
            .Message("accepted")
            .ExecuteAsync()
            .ConfigureAwait(false);
        Assertions.NoError(accepted.Status, "publish with the granted token");
        Assertions.Timetoken(accepted.Result.Timetoken, "publish with the granted token");
    }

    [Test]
    public async Task ParseTokenUsage()
    {
        // snippet.parse_token_usage
        var parsedTokenContent =
            pubnub.ParseToken(
                "p0thisAkFl043rhDdHRsCkNyZXisRGNoYW6hanNlY3JldAFDZ3Jwsample3KgQ3NwY6BDcGF0pERjaGFuoENnctokenVzcqBDc3BjoERtZXRhoENzaWdYIGOAeTyWGJI");
        var parsedTokenJson = pubnub.JsonPluggableLibrary.SerializeToJsonString(parsedTokenContent);
        // snippet.end

        // Pinned: the token was never issued and does not decode, so ParseToken returns null and the sample prints null.
        Assert.That(parsedTokenContent, Is.Null, "parse_token_usage of the fixed token did not return null");
        Assert.That(parsedTokenJson, Is.EqualTo("null"), "parse_token_usage did not print null for the fixed token");

        // The live copy: a token granted with the server client, parsed the same way. Its fields are the ones the result
        // below describes.
        var granted = await Retry.Transient(
            () => pubnub.GrantToken()
                .TTL(1)
                .AuthorizedUuid("my-authorized-uuid")
                .Resources(new PNTokenResources
                {
                    Channels = new Dictionary<string, PNTokenAuthValues>
                    {
                        { "my-channel", new PNTokenAuthValues { Read = true, Write = true } },
                    },
                })
                .ExecuteAsync(),
            "grant the token to parse").ConfigureAwait(false);
        Assertions.NoError(granted.Status, "grant the token to parse");
        var liveToken = granted.Result?.Token;
        RevokeAfter(pubnub, "revoke the token to parse", liveToken);
        var live = pubnub.ParseToken(liveToken ?? string.Empty);
        Assert.That(live, Is.Not.Null, "the granted token does not parse");
        Assert.That(live!.Version, Is.EqualTo(2), "the granted token has another version");
        Assert.That(live.TTL, Is.EqualTo(1), "the granted token has another TTL");
        Assert.That(live.AuthorizedUuid, Is.EqualTo("my-authorized-uuid"), "the granted token has another authorized uuid");
        Assert.That(live.Resources.Channels.TryGetValue("my-channel", out var channel) && channel.Read && channel.Write,
            Is.True, "the granted token does not carry the channel permissions");

    }

#if false
// snippet.parse_token_result
        {
           "Version":2,
           "Timestamp":1619718521,
           "TTL":15,
           "AuthorizedUuid":"my_uuid",
           "Resources":{
              "Uuids":{
                "uuid-id":{
                    "Read":true,
                    "Write":true,
                    "Manage":true,
                    "Delete":true,
                    "Get":true,
                    "Update":true,
                    "Join":true
                }
              },
              "Channels":{
                "channel-id":{
                    "Read":true,
                    "Write":true,
                    "Manage":true,
                    "Delete":true,
                    "Get":true,
                    "Update":true,
                    "Join":true
                }
              },
              "ChannelGroups":{
                "group-id":{
                    "Read":true,
                    "Write":true,
                    "Manage":true,
                    "Delete":true,
                    "Get":true,
                    "Update":true,
                    "Join":true
                }
              }
           },
           "Patterns":{
              "Uuids":{
                "uuid-pattern":{
                    "Read":true,
                    "Write":true,
                    "Manage":true,
                    "Delete":true,
                    "Get":true,
                    "Update":true,
                    "Join":true
                }
              },
              "Channels":{
                "channel-pattern":{
                    "Read":true,
                    "Write":true,
                    "Manage":true,
                    "Delete":true,
                    "Get":true,
                    "Update":true,
                    "Join":true
                }
              },
              "ChannelGroups":{
                "group-pattern":{
                    "Read":true,
                    "Write":true,
                    "Manage":true,
                    "Delete":true,
                    "Get":true,
                    "Update":true,
                    "Join":true
                }
              }
           }
        }
// snippet.end
#endif

    [Test]
    public async Task ParseTokenCategories()
    {
        // Pinned, docs finding 15: the fixed token does not decode, so ParseToken returns null, and the sample reads
        // Categories on that null without a check. The sample throws NullReferenceException.
        Assert.That(() =>
        {
            // snippet.parse_token_categories
            var parsedTokenContent =
                pubnub.ParseToken(
                    "p0thisAkFl043rhDdHRsCkNyZXisRGNoYW6hanNlY3JldAFDZ3Jwsample3KgQ3NwY6BDcGF0pERjaGFuoENnctokenVzcqBDc3BjoERtZXRhoENzaWdYIGOAeTyWGJI");

            // category permissions are decoded from the `cat` section of the token
            bool canListAllChannels = parsedTokenContent.Categories?.Channels?.Get ?? false;
            bool canListAllUuids = parsedTokenContent.Categories?.Uuids?.Get ?? false;
            Console.WriteLine($"List all channel metadata: {canListAllChannels}, list all uuid metadata: {canListAllUuids}");
            // snippet.end
        }, Throws.TypeOf<NullReferenceException>(), "parse_token_categories of the fixed token did not throw NullReferenceException");

        // The live copy: a token granted with category permissions, parsed and read the same way.
        var granted = await Retry.Transient(
            () => pubnub.GrantToken()
                .TTL(1)
                .AuthorizedUuid("my-authorized-uuid")
                .Categories(new PNTokenCategories()
                {
                    Channels = new PNTokenCategoryPermissions() { Get = true },
                    Uuids = new PNTokenCategoryPermissions() { Get = true }
                })
                .ExecuteAsync(),
            "grant the token with categories").ConfigureAwait(false);
        Assertions.NoError(granted.Status, "grant the token with categories");
        var liveToken = granted.Result?.Token;
        RevokeAfter(pubnub, "revoke the token with categories", liveToken);
        var parsed = pubnub.ParseToken(liveToken ?? string.Empty);
        Assert.That(parsed, Is.Not.Null, "the token with categories does not parse");
        bool liveListChannels = parsed!.Categories?.Channels?.Get ?? false;
        bool liveListUuids = parsed.Categories?.Uuids?.Get ?? false;
        Assert.That(liveListChannels, Is.True, "the token does not allow listing all channel metadata");
        Assert.That(liveListUuids, Is.True, "the token does not allow listing all uuid metadata");
    }

    /// <summary>
    /// Registers the revoke of a token the test granted, when the token is not empty. The token is never printed.
    /// </summary>
    private static void RevokeAfter(Pubnub server, string label, string? token)
    {
        if (string.IsNullOrEmpty(token))
        {
            return;
        }

        var value = token!;
        Func<Task<PNStatus?>> revoke = () => RevokeAsync(server, value);
        Cleanup.AfterTest(label, revoke);
    }

    private static async Task<PNStatus?> RevokeAsync(Pubnub server, string token)
    {
        var revoked = await server.RevokeToken().Token(token).ExecuteAsync().ConfigureAwait(false);
        return revoked.Status;
    }

    /// <summary>
    /// The token the sample printed as the JSON of its result, read from the capture. The value is never printed.
    /// </summary>
    private static string? TokenOfPrintedJson(ConsoleCapture capture)
    {
        foreach (var line in capture.Lines)
        {
            if (!line.StartsWith("{", StringComparison.Ordinal))
            {
                continue;
            }

            try
            {
                using var document = JsonDocument.Parse(line);
                if (document.RootElement.TryGetProperty("Token", out var token)
                    && token.ValueKind == JsonValueKind.String)
                {
                    return token.GetString();
                }
            }
            catch (JsonException)
            {
                // Not the result line of the sample.
            }
        }

        return null;
    }
}

/// <summary>
/// Live tests of the DataSync token samples (src/PubnubApi.Snippets/AccessManager/AccessManagerSample.cs). The DataSync
/// keyset needs a token for its DataSync objects, and its grants need the secret key of the DataSync keyset.
/// </summary>
public class AccessManagerDataSyncDocsTests : DocsSnippetTest
{
    private static readonly TimeSpan RecordTimeout = TimeSpan.FromSeconds(15);

    private static Pubnub pubnub = null!;

    [SetUp]
    public void SetUp()
    {
        pubnub = DocsClients.Server(Role.DataSync);
    }

    [Test]
    public async Task GrantTokenDatasync()
    {
        using var capture = ConsoleCapture.Start();
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.grant_token_datasync
        try
        {
            PNResult<PNAccessManagerTokenResult> grantResponse = await pubnub.GrantToken()
                .TTL(15)
                .AuthorizedUuid("user-alice")
                .Resources(new PNTokenResources
                {
                    DataSync = new PNDataSyncTokenScopes
                    {
                        Entities = new Dictionary<string, PNTokenAuthValues>
                        {
                            { "product-sneaker-42", new PNTokenAuthValues { Get = true } },
                        },
                    },
                })
                .Patterns(new PNTokenPatterns
                {
                    DataSync = new PNDataSyncTokenScopes
                    {
                        Entities = new Dictionary<string, PNTokenAuthValues>
                        {
                            { "product-.*", new PNTokenAuthValues { Get = true } },
                        },
                    },
                })
                .ExecuteAsync();

            Console.WriteLine(grantResponse.Result.Token);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var token = capture.Lines.LastOrDefault(line => line.Length > 0);
        RevokeAfter(pubnub, "revoke the DataSync token", token);
        var grantCall = await recorder
            .WaitFor(PNOperationType.PNAccessManagerGrantToken, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(grantCall, "grant_token_datasync grant");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(string.IsNullOrEmpty(token), Is.False, "grant_token_datasync printed no token");
    }

    [Test]
    public async Task GrantTokenDatasyncProjection()
    {
        using var capture = ConsoleCapture.Start();
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.grant_token_datasync_projection
        try
        {
            PNResult<PNAccessManagerTokenResult> grantResponse = await pubnub.GrantToken()
                .TTL(15)
                .AuthorizedUuid("user-alice")
                .Resources(new PNTokenResources
                {
                    DataSync = new PNDataSyncTokenScopes
                    {
                        Entities = new Dictionary<string, PNTokenAuthValues>
                        {
                            { "product-sneaker-42", new PNTokenAuthValues { Get = true } },
                        },
                    },
                })
                .Patterns(new PNTokenPatterns
                {
                    DataSync = new PNDataSyncTokenScopes
                    {
                        Entities = new Dictionary<string, PNTokenAuthValues>
                        {
                            { "product-.*", new PNTokenAuthValues { Get = true } },
                        },
                    },
                })
                .DataSyncProjections(new PNDataSyncProjections
                {
                    Resources = new PNDataSyncProjectionScope
                    {
                        Entities = new Dictionary<string, string>
                        {
                            { "product-sneaker-42", "public" },
                        },
                    },
                })
                .ExecuteAsync();

            Console.WriteLine(grantResponse.Result.Token);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request can't be executed due to error: {ex.Message}");
        }
        // snippet.end

        var token = capture.Lines.LastOrDefault(line => line.Length > 0);
        RevokeAfter(pubnub, "revoke the DataSync projection token", token);
        var grantCall = await recorder
            .WaitFor(PNOperationType.PNAccessManagerGrantToken, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(grantCall, "grant_token_datasync_projection grant");
        Assertions.NoErrorPrinted(capture, "Request can't be executed");
        Assert.That(string.IsNullOrEmpty(token), Is.False, "grant_token_datasync_projection printed no token");
    }

    /// <summary>
    /// Registers the revoke of a token the test granted, when the token is not empty. The token is never printed.
    /// </summary>
    private static void RevokeAfter(Pubnub server, string label, string? token)
    {
        if (string.IsNullOrEmpty(token))
        {
            return;
        }

        var value = token!;
        Func<Task<PNStatus?>> revoke = async () =>
        {
            var revoked = await server.RevokeToken().Token(value).ExecuteAsync().ConfigureAwait(false);
            return revoked.Status;
        };
        Cleanup.AfterTest(label, revoke);
    }
}
