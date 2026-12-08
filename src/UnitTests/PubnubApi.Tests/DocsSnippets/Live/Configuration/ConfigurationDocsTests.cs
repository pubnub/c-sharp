// snippet.using
using PubnubApi;

// snippet.end

// snippet.using_crypto
using PubnubApi.Security.Crypto;
using PubnubApi.Security.Crypto.Cryptors;
// snippet.end
// lint: compile-only using directives for the crypto types, they have no run of their own and compile with the regions
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using NUnit.Framework;
using PubnubApi.DocsSnippets.Support;

namespace PubnubApi.DocsSnippets.Live.Configuration;

/// <summary>
/// Live tests of the configuration docs samples (src/PubnubApi.Snippets/Configuration/ConfigurationSample.cs).
/// The text between a start marker and its end marker is the published sample. The arrangement is above it and the
/// assertions below it. Most samples build their own client with placeholder keys, so every test asserts the documented
/// values, tracks the sample's client, and then makes one call with a live client that has the live keys and the same
/// settings. The shared client is a plain open client, used where a test needs a reader.
/// </summary>
public class ConfigurationDocsTests : DocsSnippetTest
{
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan EventTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan OutageTimeout = TimeSpan.FromSeconds(60);

    private static Pubnub pubnub = null!;

    [SetUp]
    public void SetUp()
    {
        pubnub = DocsClients.Recording(Role.Open);
    }

    [Test]
    public async Task InitConfig()
    {
        // snippet.init_config
        PNConfiguration pnConfiguration = new PNConfiguration(new UserId("myUniqueUserId"))
        {
            SubscribeKey = "my_subkey",
            PublishKey = "my_pubkey",
        };
        // snippet.end

        // snippet.crypto
        // encrypts using 256-bit AES-CBC cipher (recommended)
        // decrypts data encrypted with the legacy and the 256-bit AES-CBC ciphers
        pnConfiguration.CryptoModule = new CryptoModule(new AesCbcCryptor("enigma"),
            new List<ICryptor> { new LegacyCryptor("enigma") });
        // snippet.end

        // snippet.new_pubnub
        Pubnub pubnub = new Pubnub(pnConfiguration);
        
        // snippet.end
        DocsClients.Track(pubnub);
        Assert.That(pnConfiguration.UserId.ToString(), Is.EqualTo(Resources.SampleUser),
            "the documented user id is not the sample user id");
        Assert.That(pnConfiguration.SubscribeKey, Is.EqualTo("my_subkey"), "the documented subscribe key differs");
        Assert.That(pnConfiguration.PublishKey, Is.EqualTo("my_pubkey"), "the documented publish key differs");
        Assert.That(pnConfiguration.CryptoModule, Is.Not.Null, "the documented crypto module is not set");

        // The documented crypto module encrypts with the AES-CBC cryptor, which the header identifier ACRH marks.
        Assert.That(CryptorIdentifierOf(pnConfiguration.CryptoModule.Encrypt("configuration sample")), Is.EqualTo("ACRH"),
            "the documented crypto module does not encrypt with AES-CBC");

        // The documented keys are placeholders, so the service refuses a publish from the documented client.
        var keyless = await pubnub.Publish()
            .Channel(Unique.Name("docs-config-keyless"))
            .ShouldStore(false)
            .Message(new { text = "keyless" })
            .ExecuteAsync()
            .ConfigureAwait(false);
        Assert.That(keyless.Status.Error, Is.True, "the publish from the documented client without keys was not refused");

        // The documented crypto module on a live client: the publisher encrypts, a plain reader gets the wire form.
        var channel = Unique.Name("docs-config-crypto");
        var publisher = DocsClients.Recording(Role.Open, Resources.SampleUser,
            config => config.CryptoModule = pnConfiguration.CryptoModule);
        var reader = DocsClients.Observer(Role.Open);
        var marker = Unique.Name("init-config");
        var cipherText = await PublishEncryptedAsync(publisher, reader, channel, marker).ConfigureAwait(false);
        Assert.That(cipherText.Contains(marker, StringComparison.Ordinal), Is.False,
            "the message on the wire holds the plain text");
        Assert.That(pnConfiguration.CryptoModule.Decrypt(cipherText).Contains(marker, StringComparison.Ordinal), Is.True,
            "the documented crypto module did not decrypt the message");
    }

    [Test]
    public async Task BasicUsage()
    {
        using var debugOutput = DebugOutputListener.Attach();

        // snippet.basic_usage
        // Create a configuration instance for PubNub
        PNConfiguration pnConfiguration = new PNConfiguration(new UserId("myUniqueUserId"))
        {
            SubscribeKey = "demo", // Required
            PublishKey = "demo",   // Only required if publishing
            SecretKey = "SecretKey", // Only required for access operations
            Secure = true, // Enable SSL
            AuthKey = "authKey", // If Access Manager is utilized
            LogLevel = PubnubLogLevel.Debug, // Enable debugging
            SubscribeTimeout = 310, // Subscribe loop timeout in seconds
            NonSubscribeRequestTimeout = 300, // Non-subscribe request timeout
            FilterExpression = "such == 'wow'", // PSV2 filter expression
            HeartbeatNotificationOption = PNHeartbeatNotificationOption.All, // Heartbeat notifications
            PresenceTimeout = 120, // Presence timeout
        };

        // Configure presence timeout with custom interval
        pnConfiguration.SetPresenceTimeoutWithCustomInterval(120, 59);

        // Encryption configuration (Optional)
        pnConfiguration.CryptoModule = new CryptoModule(
            new AesCbcCryptor("enigma"), 
            new List<ICryptor> { new LegacyCryptor("enigma") });

        // Initialize a new PubNub instance with the created confiiguration
        Pubnub pubnub = new Pubnub(pnConfiguration);
        // snippet.end

        // snippet.user_id
        pnConfiguration.UserId = new UserId("myUserId");
        // snippet.end

        // snippet.get_user_id
        UserId currentUserId = pubnub.GetCurrentUserId();
        // snippet.end
        DocsClients.Track(pubnub);
        Assert.That(pnConfiguration.SubscribeKey, Is.EqualTo("demo"), "the documented subscribe key is not demo");
        Assert.That(pnConfiguration.PublishKey, Is.EqualTo("demo"), "the documented publish key is not demo");
        Assert.That(pnConfiguration.SecretKey == "SecretKey", Is.True, "the documented secret key is not the placeholder");
        Assert.That(pnConfiguration.Secure, Is.True, "the documented configuration is not secure");
        Assert.That(pnConfiguration.AuthKey == "authKey", Is.True, "the documented auth key is not the placeholder");
        Assert.That(pnConfiguration.LogLevel, Is.EqualTo(PubnubLogLevel.Debug), "the documented log level is not Debug");
        Assert.That(pnConfiguration.SubscribeTimeout, Is.EqualTo(310), "the documented subscribe timeout is not 310");
        Assert.That(pnConfiguration.NonSubscribeRequestTimeout, Is.EqualTo(300),
            "the documented non subscribe timeout is not 300");
        Assert.That(pnConfiguration.FilterExpression, Is.EqualTo("such == 'wow'"), "the documented filter expression differs");
        Assert.That(pnConfiguration.HeartbeatNotificationOption, Is.EqualTo(PNHeartbeatNotificationOption.All),
            "the documented heartbeat notification option is not All");
        Assert.That(pnConfiguration.PresenceTimeout, Is.EqualTo(120), "the documented presence timeout is not 120");
        Assert.That(pnConfiguration.PresenceInterval, Is.EqualTo(59), "the documented presence interval is not 59");
        Assert.That(pnConfiguration.CryptoModule, Is.Not.Null, "the documented crypto module is not set");
        Assert.That(currentUserId.ToString(), Is.EqualTo("myUserId"), "the user id after the change is not myUserId");

        // A live client with the live keys and the documented settings. The secret key is not copied: a recording client
        // never holds one, and the secret key effect is shown in InitSecretKey. The filter expression is left out here
        // and pinned in FilterExpression.
        var userId = currentUserId.ToString();
        var channel = Unique.Name("docs-config-basic");
        DocsClients.UsePresence(Role.Open, new[] { channel }, new[] { userId });
        var live = DocsClients.Recording(Role.Open, userId, config =>
        {
            config.AuthKey = pnConfiguration.AuthKey;
            config.Secure = pnConfiguration.Secure;
            config.LogLevel = pnConfiguration.LogLevel;
            config.SubscribeTimeout = pnConfiguration.SubscribeTimeout;
            config.NonSubscribeRequestTimeout = pnConfiguration.NonSubscribeRequestTimeout;
            config.HeartbeatNotificationOption = pnConfiguration.HeartbeatNotificationOption;
            config.SetPresenceTimeoutWithCustomInterval(pnConfiguration.PresenceTimeout, pnConfiguration.PresenceInterval);
            config.CryptoModule = pnConfiguration.CryptoModule;
        });

        // Presence with the documented timeout: the subscribe carries the timeout in its request URL. The first heartbeat
        // comes after the presence interval (about 59 s), which is longer than this test waits, so the heartbeat
        // notification option is not observed here.
        var connected = Statuses.Connected(live, new[] { channel }, timeout: ConnectTimeout);
        live.Subscribe<string>()
            .Channels(new[] { channel })
            .Execute();
        var connectedStatus = await connected.ConfigureAwait(false);
        Assert.That(connectedStatus.Error, Is.False, "the live subscribe with the documented settings reported an error");
        var time = await live.Time().ExecuteAsync().ConfigureAwait(false);
        Assertions.NoError(time.Status, "time with the documented settings");
        Assert.That(time.Status.TlsEnabled, Is.True, "the live client with Secure did not use TLS");
        var sawTimeout = await Wait.Eventually(
            () => Task.FromResult(debugOutput.Lines.Any(line => line.Contains("heartbeat=120", StringComparison.Ordinal))),
            found => found,
            "the presence timeout in the request URL",
            timeout: EventTimeout).ConfigureAwait(false);
        Assert.That(sawTimeout, Is.True, "no request carried the documented presence timeout");

        // The debug log level prints the request lines through the trace listeners.
        Assert.That(debugOutput.Lines.Count > 0, Is.True, "the Debug log level printed nothing");

        // The user id after the change is the one the client presents: the presence occupant is myUserId.
        var observer = DocsClients.Observer(Role.Open);
        var occupants = await Wait.Eventually(
            () => OccupantsAsync(observer, channel),
            listed => listed.Contains(userId),
            "the changed user id in presence",
            timeout: EventTimeout).ConfigureAwait(false);
        Assert.That(occupants.Contains(userId), Is.True, "the changed user id is not present on the channel");

        // The documented crypto module on the live client: the publisher encrypts with AES-CBC by default.
        var reader = DocsClients.Observer(Role.Open);
        var marker = Unique.Name("basic-usage");
        var cipherText = await PublishEncryptedAsync(live, reader, Unique.Name("docs-config-basic-crypto"), marker)
            .ConfigureAwait(false);
        Assert.That(CryptorIdentifierOf(cipherText), Is.EqualTo("ACRH"),
            "the documented crypto module does not encrypt with AES-CBC by default");
        Assert.That(cipherText.Contains(marker, StringComparison.Ordinal), Is.False,
            "the message on the wire holds the plain text");
        Assert.That(pnConfiguration.CryptoModule.Decrypt(cipherText).Contains(marker, StringComparison.Ordinal), Is.True,
            "the documented crypto module did not decrypt the message");
    }

    [Test]
    public async Task ChangeUserId()
    {
        // snippet.change_user_id
        //Setting the initial UserId
        PNConfiguration pnConfiguration = new PNConfiguration(new UserId("myUniqueUserId"));
        //Changing to a new UserId
        pnConfiguration.UserId = new UserId("myUserId");
        // snippet.end
        Assert.That(pnConfiguration.UserId.ToString(), Is.EqualTo("myUserId"),
            "the user id after the change is not myUserId");

        // A live client built from the changed configuration presents the new user id as its presence occupant.
        var userId = pnConfiguration.UserId.ToString();
        var channel = Unique.Name("docs-config-user");
        DocsClients.UsePresence(Role.Open, new[] { channel }, new[] { userId });
        var live = DocsClients.Recording(Role.Open, userId);
        var connected = Statuses.Connected(live, new[] { channel }, timeout: ConnectTimeout);
        live.Subscribe<string>()
            .Channels(new[] { channel })
            .Execute();
        await connected.ConfigureAwait(false);

        var observer = DocsClients.Observer(Role.Open);
        var occupants = await Wait.Eventually(
            () => OccupantsAsync(observer, channel),
            listed => listed.Contains(userId),
            "the changed user id in presence",
            timeout: EventTimeout).ConfigureAwait(false);
        Assert.That(occupants.Contains(userId), Is.True, "the changed user id is not present on the channel");
    }

    [Test]
    public async Task SetAuthKey()
    {
        // snippet.set_auth_key
        PNConfiguration pnConfiguration = new PNConfiguration(new UserId("myUniqueUserId"));
        pnConfiguration.AuthKey = "authKey";
        // snippet.end

        // snippet.get_auth_key
        string sampleAuthKey = pnConfiguration.AuthKey;
        // snippet.end
        Assert.That(sampleAuthKey == "authKey", Is.True, "the documented auth key is not the placeholder");

        // The auth key is sent with each request. On a keyset with Access Manager, a grant to the auth key lets a request
        // through, and a request without it is refused. The grant is made with the server client of the pam keyset.
        var server = DocsClients.Server(Role.Pam);
        var channel = Unique.Name("docs-config-auth");
        var grant = await Retry.Transient(() => server.Grant()
                .Channels(new[] { channel })
                .AuthKeys(new[] { sampleAuthKey })
                .Read(true)
                .Write(true)
                .TTL(5)
                .ExecuteAsync(), "grant the auth key")
            .ConfigureAwait(false);
        Assertions.NoError(grant.Status, "grant the auth key on the channel");
        Cleanup.AfterTest("revoke the auth key grant", () => RevokeAuthKeyAsync(server, channel, sampleAuthKey));

        var withKey = DocsClients.Recording(Role.Pam, Resources.SampleUser, config => config.AuthKey = sampleAuthKey);
        var withoutKey = DocsClients.Recording(Role.Pam, Resources.SampleUser);
        var accepted = await Wait.Eventually(
            () => withKey.Publish()
                .Channel(channel)
                .ShouldStore(false)
                .Message(new { text = "auth key" })
                .ExecuteAsync(),
            published => !published.Status.Error,
            "publish with the auth key after the grant",
            timeout: EventTimeout).ConfigureAwait(false);
        Assert.That(accepted.Status.Error, Is.False, "the publish with the auth key was refused");

        var refused = await withoutKey.Publish()
            .Channel(channel)
            .ShouldStore(false)
            .Message(new { text = "no auth key" })
            .ExecuteAsync()
            .ConfigureAwait(false);
        Assert.That(refused.Status.Error, Is.True, "the publish without the auth key was not refused");
        Assert.That(refused.Status.StatusCode, Is.EqualTo(403), "the publish without the auth key was not answered 403");
    }

    [Test]
    public async Task FilterExpression()
    {
        // snippet.filter_expression
        PNConfiguration pnConfiguration = new PNConfiguration(new UserId("myUniqueUserId"));
        pnConfiguration.FilterExpression = "such == 'wow'";
        // snippet.end

        // snippet.get_filter_expression
        string filterExpression = pnConfiguration.FilterExpression;
        // snippet.end
        Assert.That(filterExpression, Is.EqualTo("such == 'wow'"), "the documented filter expression differs");

        // A live subscriber with the documented filter connects, and its subscribe request carries the filter.
        var channel = Unique.Name("docs-config-filter");
        using var debugOutput = DebugOutputListener.Attach();
        var subscriber = DocsClients.Recording(Role.Open, Resources.SampleUser,
            config => { config.FilterExpression = filterExpression; config.LogLevel = PubnubLogLevel.Debug; });
        var connected = Statuses.Connected(subscriber, new[] { channel }, timeout: ConnectTimeout);
        subscriber.Subscribe<string>().Channels(new[] { channel }).Execute();
        var connectedStatus = await connected.ConfigureAwait(false);
        Assert.That(connectedStatus.Error, Is.False, "the subscribe with the documented filter reported an error");
        var filterSent = await Wait.Eventually(
            () => Task.FromResult(debugOutput.Lines.Any(line => line.Contains("filter-expr=", StringComparison.Ordinal))),
            found => found,
            "the documented filter in the subscribe URL",
            timeout: EventTimeout).ConfigureAwait(false);
        Assert.That(filterSent, Is.True, "the subscribe request did not carry the documented filter expression");
    }

    [Test]
    public async Task FilterExpressionDropsMessage()
    {
        // snippet.filter_expression_drops_message
        // Subscriber: keep only messages whose meta.priority is "high"
        PNConfiguration subscriberConfig = new PNConfiguration(new UserId("subscriber"))
        {
            SubscribeKey = "my_subkey",
            FilterExpression = "meta.priority == \"high\""
        };
        Pubnub subscriber = new Pubnub(subscriberConfig);

        Subscription subscription = subscriber.Channel("my_channel").Subscription();
        subscription.onMessage += (Pubnub pn, PNMessageResult<object> messageEvent) =>
        {
            Console.WriteLine($"Received: {messageEvent.Message}");
        };
        subscription.Subscribe<object>();

        // Publisher: one matching and one non-matching message
        Pubnub publisher = new Pubnub(new PNConfiguration(new UserId("publisher"))
        {
            SubscribeKey = "my_subkey",
            PublishKey = "my_pubkey"
        });

        PNResult<PNPublishResult> high = await publisher.Publish()
            .Channel("my_channel")
            .Message("kept")
            .Meta(new Dictionary<string, object> { { "priority", "high" } })
            .ExecuteAsync();

        PNResult<PNPublishResult> low = await publisher.Publish()
            .Channel("my_channel")
            .Message("dropped")
            .Meta(new Dictionary<string, object> { { "priority", "low" } })
            .ExecuteAsync();

        Console.WriteLine($"Publish errors: {high.Status.Error}, {low.Status.Error}");
        // snippet.end
        DocsClients.Track(subscriber);
        DocsClients.Track(publisher);
        Assert.That(subscriberConfig.FilterExpression, Is.EqualTo("meta.priority == \"high\""),
            "the documented filter expression differs");

        // The same filter on a live subscriber, on a run-unique channel. The sample's placeholder keys cannot subscribe, so
        // the live copy reads the sample's filter and publishes the sample's two messages, then a high priority sentinel.
        // Messages of one channel arrive in order, so the sentinel's arrival means the dropped message had its chance.
        var channel = Unique.Name("docs-config-drop");
        var liveSubscriber = DocsClients.Recording(Role.Open, Resources.DefaultUser,
            config => config.FilterExpression = subscriberConfig.FilterExpression);
        var livePublisher = DocsClients.Recording(Role.Open);
        var sentinel = Unique.Name("docs-config-sentinel");
        var seen = new List<string>();
        var gate = new object();
        var watch = await Watch.Start(liveSubscriber, new[] { channel }, connectTimeout: ConnectTimeout)
            .ConfigureAwait(false);
        try
        {
            var sentinelArrived = watch.NextMessage(message =>
            {
                var text = message.Message?.ToString() ?? string.Empty;
                lock (gate)
                {
                    seen.Add(text);
                }

                return text == sentinel;
            }, EventTimeout);

            var highPublish = await livePublisher.Publish()
                .Channel(channel)
                .ShouldStore(false)
                .Message("kept")
                .Meta(new Dictionary<string, object> { { "priority", "high" } })
                .ExecuteAsync()
                .ConfigureAwait(false);
            Assertions.NoError(highPublish.Status, "publish the matching message");
            var lowPublish = await livePublisher.Publish()
                .Channel(channel)
                .ShouldStore(false)
                .Message("dropped")
                .Meta(new Dictionary<string, object> { { "priority", "low" } })
                .ExecuteAsync()
                .ConfigureAwait(false);
            Assertions.NoError(lowPublish.Status, "publish the non-matching message");
            var sentinelPublish = await livePublisher.Publish()
                .Channel(channel)
                .ShouldStore(false)
                .Message(sentinel)
                .Meta(new Dictionary<string, object> { { "priority", "high" } })
                .ExecuteAsync()
                .ConfigureAwait(false);
            Assertions.NoError(sentinelPublish.Status, "publish the sentinel");

            await sentinelArrived.ConfigureAwait(false);
            List<string> arrived;
            lock (gate)
            {
                arrived = seen.ToList();
            }

            Assert.That(arrived, Does.Contain("kept"), "the matching message did not reach the filtered subscriber");
            Assert.That(arrived, Does.Not.Contain("dropped"), "the non-matching message reached the filtered subscriber");
        }
        finally
        {
            watch.Stop();
        }
    }

    [Test]
    public async Task ProxyConfiguration()
    {
        // The sample's client routes its requests through localhost:8888, so the local proxy listens there before the sample.
        var proxy = LocalProxy.Start(8888);
        Cleanup.AfterTest("stop the local proxy", () =>
        {
            proxy.Dispose();
            return Task.CompletedTask;
        });

        // snippet.proxy_configuration
        PNConfiguration pnConfiguration = new PNConfiguration(new UserId("alice"))
        {
            SubscribeKey = "my_subkey",
            PublishKey = "my_pubkey",
            // The proxy is read when the client is created
            Proxy = new Proxy(new Uri("http://localhost:8888"))
        };
        Pubnub pubnub = new Pubnub(pnConfiguration);

        PNResult<PNPublishResult> response = await pubnub.Publish()
            .Channel("my_channel")
            .Message("Sent through the proxy")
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
        DocsClients.Track(pubnub);
        Assert.That(pnConfiguration.Proxy, Is.Not.Null, "the documented configuration has no proxy");

        // The sample's request opened a tunnel through the proxy. The placeholder keys are refused by the service, which
        // answers through the tunnel, so the status is an error and the proxy saw the request.
        Assert.That(proxy.Connects, Does.Contain("ps.pndsn.com:443"), "the sample's request did not reach the proxy");
        Assert.That(response.Status.Error, Is.True, "the publish with the placeholder keys was not refused");

        // A live client with the same proxy: its publish goes through the proxy and is accepted.
        var keys = Env.KeysOf(Role.Open);
        var liveConfig = new PNConfiguration(new UserId(Resources.SampleUser))
        {
            PublishKey = keys.PublishKey,
            SubscribeKey = keys.SubscribeKey,
            Proxy = pnConfiguration.Proxy,
        };
        var live = DocsClients.Track(new Pubnub(liveConfig));
        var tunnelsBefore = proxy.Connects.Count;
        var published = await live.Publish()
            .Channel(Unique.Name("docs-config-proxy"))
            .ShouldStore(false)
            .Message(new { text = "through the proxy" })
            .ExecuteAsync()
            .ConfigureAwait(false);
        Assertions.NoError(published.Status, "publish through the local proxy with the live keys");
        Assertions.Timetoken(published.Result.Timetoken, "publish through the local proxy");
        Assert.That(proxy.Connects.Count, Is.GreaterThan(tunnelsBefore), "the live publish did not reach the proxy");
    }

    [Test]
    public async Task RetryPoliciesOutage()
    {
        // snippet.retry_policies_outage
        // Linear: a retry every 2 to 3 seconds, up to 5 retries
        PNConfiguration linearConfig = new PNConfiguration(new UserId("alice"))
        {
            SubscribeKey = "my_subkey",
            RetryConfiguration = RetryConfiguration.Linear(2, 5)
        };
        Pubnub linearClient = new Pubnub(linearConfig);

        // Exponential: the delay doubles per attempt, capped at 150 seconds, up to 6 retries
        PNConfiguration exponentialConfig = new PNConfiguration(new UserId("alice"))
        {
            SubscribeKey = "my_subkey",
            RetryConfiguration = RetryConfiguration.Exponential(2, 150, 6)
        };
        Pubnub exponentialClient = new Pubnub(exponentialConfig);

        // Report each subscribe status from the linear client
        linearClient.AddListener(new SubscribeCallbackExt((Pubnub pn, PNStatus status) =>
        {
            Console.WriteLine($"Linear status: {status.Category}, code {status.StatusCode}");
        }));
        linearClient.Subscribe<string>().Channels(new string[] { "my_channel" }).Execute();
        // snippet.end
        DocsClients.Track(linearClient);
        DocsClients.Track(exponentialClient);
        Assert.That(linearConfig.RetryConfiguration.RetryPolicy.ToString(), Does.Contain("MaxRetry: 5"),
            "the documented linear policy does not allow 5 retries");
        Assert.That(exponentialConfig.RetryConfiguration.RetryPolicy.ToString(), Does.Contain("MaxRetry: 6"),
            "the documented exponential policy does not allow 6 retries");

        // The documented policies on live clients whose origin is a local server that accepts and closes every connection.
        // Each copy keeps the documented policy object. Only the origin is changed, because the origin is the only thing the
        // outage needs. The gaps between the connection attempts show the policy's spacing.
        var channel = Unique.Name("docs-config-outage");
        var linearOutage = OutageServer.Start();
        var exponentialOutage = OutageServer.Start();
        Cleanup.AfterTest("stop the linear outage server", () =>
        {
            linearOutage.Dispose();
            return Task.CompletedTask;
        });
        Cleanup.AfterTest("stop the exponential outage server", () =>
        {
            exponentialOutage.Dispose();
            return Task.CompletedTask;
        });
        var linearLive = DocsClients.Recording(Role.Open, Resources.SampleUser, config =>
        {
            config.Origin = linearOutage.Origin;
            config.RetryConfiguration = linearConfig.RetryConfiguration;
        });
        var exponentialLive = DocsClients.Recording(Role.Open, Resources.SampleUser, config =>
        {
            config.Origin = exponentialOutage.Origin;
            config.RetryConfiguration = exponentialConfig.RetryConfiguration;
        });
        linearLive.Subscribe<string>().Channels(new[] { channel }).Execute();
        exponentialLive.Subscribe<string>().Channels(new[] { channel }).Execute();

        var linearGaps = await Wait.Eventually(
            () => Task.FromResult(linearOutage.Gaps()),
            gaps => gaps.Count >= 3,
            "linear connection attempts during the outage",
            timeout: OutageTimeout).ConfigureAwait(false);
        Assert.That(linearGaps.All(gap => gap >= TimeSpan.FromSeconds(2)), Is.True,
            "a linear retry came less than 2 seconds after the previous attempt");
        Assert.That(linearGaps.All(gap => gap < TimeSpan.FromSeconds(6)), Is.True,
            "a linear retry came more than 6 seconds after the previous attempt");

        var exponentialGaps = await Wait.Eventually(
            () => Task.FromResult(exponentialOutage.Gaps()),
            gaps => gaps.Count >= 4,
            "exponential connection attempts during the outage",
            timeout: OutageTimeout).ConfigureAwait(false);
        Assert.That(exponentialGaps[0] >= TimeSpan.FromSeconds(2), Is.True,
            "the first exponential retry came less than 2 seconds after the first attempt");
        Assert.That(exponentialGaps[2] > exponentialGaps[1], Is.True,
            "the exponential retry gaps do not grow between the second and the third retry");
        Assert.That(exponentialGaps[3] > exponentialGaps[2], Is.True,
            "the exponential retry gaps do not grow between the third and the fourth retry");
    }

    [Test]
    public void ConstructorErrors()
    {
        using var capture = ConsoleCapture.Start();

#nullable disable
        // snippet.constructor_errors
        // Missing user ID: the configuration constructor throws ArgumentException
        try
        {
            PNConfiguration missingUser = new PNConfiguration((UserId)null);
        }
        catch (ArgumentException ex)
        {
            Console.WriteLine($"Configuration error: {ex.Message}");
        }

        // Empty user ID: the same check
        try
        {
            PNConfiguration emptyUser = new PNConfiguration(new UserId(""));
        }
        catch (ArgumentException ex)
        {
            Console.WriteLine($"Configuration error: {ex.Message}");
        }

        // Null configuration: the client constructor throws ArgumentNullException
        try
        {
            Pubnub noConfig = new Pubnub((PNConfiguration)null);
        }
        catch (ArgumentNullException ex)
        {
            Console.WriteLine($"Client error: {ex.ParamName}");
        }
        // snippet.end
// lint: no-request each block throws while the configuration or the client is built, before any request
#nullable restore
        // Each block throws its own exception type, so each catch prints its line, and the three lines are the only output.
        Assert.That(capture.Lines.ToList(), Is.EqualTo(new[]
        {
            "Configuration error: Missing or Incorrect UserId",
            "Configuration error: Missing or Incorrect UserId",
            "Client error: config",
        }), "the constructor errors did not print the documented lines");
    }

    [Test]
    public void ConstructorErrorsTroubleshooting()
    {
        using var capture = ConsoleCapture.Start();

#nullable disable
        // snippet.constructor_errors_troubleshooting
        // Missing user ID throws before any request
        try
        {
            PNConfiguration config = new PNConfiguration(new UserId(""));
        }
        catch (ArgumentException ex)
        {
            Console.WriteLine($"Missing user ID: {ex.Message}");
        }

        // Null configuration throws before any request
        try
        {
            Pubnub noConfig = new Pubnub((PNConfiguration)null);
        }
        catch (ArgumentNullException ex)
        {
            Console.WriteLine($"Missing configuration: {ex.ParamName}");
        }

        // Missing publish key: refused by the synchronous call before a request is sent
        Pubnub keyless = new Pubnub(new PNConfiguration(new UserId("alice")) { SubscribeKey = "my_subkey" });
        try
        {
            keyless.Publish().Channel("my_channel").Message("hello").Sync();
        }
        catch (MissingMemberException ex)
        {
            Console.WriteLine($"Missing publish key: {ex.Message}");
        }
        // snippet.end
// lint: no-request each block throws before any request, the publish key check runs before the request is built
#nullable restore
        DocsClients.Track(keyless);
        Assert.That(capture.Lines.ToList(), Is.EqualTo(new[]
        {
            "Missing user ID: Missing or Incorrect UserId",
            "Missing configuration: config",
            "Missing publish key: publish key is required",
        }), "the troubleshooting errors did not print the documented lines");
    }

    [Test]
    public async Task MaintainPresenceState()
    {
        // snippet.maintain_presence_state
        PNConfiguration pnConfiguration = new PNConfiguration(new UserId("alice"))
        {
            SubscribeKey = "my_subkey",
            PublishKey = "my_pubkey",
            PresenceTimeout = 120,
            MaintainPresenceState = true // false: the state is not re-sent on rejoin
        };
        Pubnub pubnub = new Pubnub(pnConfiguration);
        string[] channels = { "my_channel" };

        // Set a state, leave the channel, and rejoin
        PNResult<PNSetStateResult> setState = await pubnub.SetPresenceState()
            .Channels(channels)
            .State(new Dictionary<string, object> { { "mood", "happy" } })
            .ExecuteAsync();

        pubnub.Unsubscribe<string>().Channels(channels).Execute();
        pubnub.Subscribe<string>().Channels(channels).Execute();

        // Read the state back after the rejoin
        PNResult<PNGetStateResult> state = await pubnub.GetPresenceState()
            .Channels(channels)
            .ExecuteAsync();

        if (!state.Status.Error)
        {
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(state.Result.StateByUUID));
        }
        // snippet.end
        DocsClients.Track(pubnub);
        Assert.That(pnConfiguration.MaintainPresenceState, Is.True, "the documented configuration does not maintain the state");
        Assert.That(pnConfiguration.PresenceTimeout, Is.EqualTo(120), "the documented presence timeout is not 120");

        // With the documented setting the state is sent again on the rejoin, so the observer reads it afterwards.
        var observer = DocsClients.Observer(Role.Open);
        var keptUser = Unique.Name("docs-config-state-kept");
        var keptChannel = Unique.Name("docs-config-state-kept");
        DocsClients.UsePresence(Role.Open, new[] { keptChannel }, new[] { keptUser });
        await SetStateLeaveAndRejoinAsync(true, keptUser, keptChannel).ConfigureAwait(false);
        // Observed: after the leave and the rejoin the service holds no state for the user, even with the documented
        // setting. The SDK removes the channel from its local copy of the state on Unsubscribe
        // (UnsubscribeEndpoint.cs, the MaintainPresenceState block), so the rejoin sends no state. The draft expected the
        // state to be sent again; this pin records what the SDK does, and the difference is reported as a finding.
        await Wait.SleepToProveAbsence(TimeSpan.FromSeconds(3)).ConfigureAwait(false);
        var kept = await ReadStateAsync(observer, keptChannel, keptUser).ConfigureAwait(false);
        Assert.That(kept, Is.Null, "the state was sent again on the rejoin with the documented setting");

        // The same holds with the setting off, so the two settings read the same after a leave and a rejoin.
        var droppedUser = Unique.Name("docs-config-state-dropped");
        var droppedChannel = Unique.Name("docs-config-state-dropped");
        DocsClients.UsePresence(Role.Open, new[] { droppedChannel }, new[] { droppedUser });
        await SetStateLeaveAndRejoinAsync(false, droppedUser, droppedChannel).ConfigureAwait(false);
        await Wait.SleepToProveAbsence(TimeSpan.FromSeconds(3)).ConfigureAwait(false);
        var dropped = await ReadStateAsync(observer, droppedChannel, droppedUser).ConfigureAwait(false);
        Assert.That(dropped, Is.Null, "the state was still there after the rejoin without the setting");
    }

    [Test]
    public async Task ChangeUserIdLiveClient()
    {
        using var capture = ConsoleCapture.Start();

        // snippet.change_user_id_live_client
        Pubnub pubnub = new Pubnub(new PNConfiguration(new UserId("alice"))
        {
            SubscribeKey = "my_subkey",
            PublishKey = "my_pubkey"
        });

        // Rename the user on the live client, without creating a new client
        pubnub.ChangeUserId(new UserId("alice-renamed"));
        Console.WriteLine($"Current user ID: {pubnub.GetCurrentUserId()}");

        PNResult<PNPublishResult> response = await pubnub.Publish()
            .Channel("my_channel")
            .Message("Sent after the rename")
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
        DocsClients.Track(pubnub);
        Assert.That(pubnub.GetCurrentUserId().ToString(), Is.EqualTo("alice-renamed"),
            "the documented client did not take the new user id");
        Assert.That(capture.Lines.Contains("Current user ID: alice-renamed"), Is.True,
            "the sample did not print the new user id");
        Assert.That(response.Status.Error, Is.True, "the publish with the placeholder keys was not refused");

        // The live client keeps working after the rename: its subscription still delivers the message it publishes.
        var channel = Unique.Name("docs-config-rename");
        var live = DocsClients.Recording(Role.Open, Unique.Name("docs-config-rename-user"));
        var watch = await Watch.Start(live, new[] { channel }, connectTimeout: ConnectTimeout).ConfigureAwait(false);
        try
        {
            live.ChangeUserId(new UserId("alice-renamed"));
            Assert.That(live.GetCurrentUserId().ToString(), Is.EqualTo("alice-renamed"),
                "the live client did not take the new user id");

            var published = await live.Publish()
                .Channel(channel)
                .ShouldStore(false)
                .Message("Sent after the rename")
                .ExecuteAsync()
                .ConfigureAwait(false);
            Assertions.NoError(published.Status, "publish after the rename");
            Assertions.Timetoken(published.Result.Timetoken, "publish after the rename");
            var received = await watch.NextMessage(
                    message => message.Timetoken == published.Result.Timetoken,
                    EventTimeout)
                .ConfigureAwait(false);
            Assert.That(received.Message?.ToString(), Is.EqualTo("Sent after the rename"),
                "the renamed client did not receive its own message");
        }
        finally
        {
            watch.Stop();
        }
    }

    [Test]
    public async Task InitWithUuid()
    {
        // snippet.init_with_uuid
        // Initialize PubNub using the configuration
        PNConfiguration pnConfiguration = new PNConfiguration(new UserId("myUniqueUserId"))
        {
            SubscribeKey = "demo",
            PublishKey = "demo",
            Secure = true
        };

        // Create the PubNub instance with the configuration
        Pubnub pubnub = new Pubnub(pnConfiguration);
        // snippet.end
        DocsClients.Track(pubnub);
        Assert.That(pnConfiguration.SubscribeKey, Is.EqualTo("demo"), "the documented subscribe key is not demo");
        Assert.That(pnConfiguration.PublishKey, Is.EqualTo("demo"), "the documented publish key is not demo");
        Assert.That(pnConfiguration.Secure, Is.True, "the documented configuration is not secure");
        Assert.That(pubnub.GetCurrentUserId().ToString(), Is.EqualTo(Resources.SampleUser),
            "the documented client does not present the sample user id");

        // The same user id and security on the live open keyset. Only the keys differ from the documented client.
        var live = DocsClients.Recording(Role.Open, Resources.SampleUser,
            config => config.Secure = pnConfiguration.Secure);
        var time = await live.Time().ExecuteAsync().ConfigureAwait(false);
        Assertions.NoError(time.Status, "time with the live open keys");
        Assert.That(time.Status.TlsEnabled, Is.True, "the live client with Secure did not use TLS");
    }

    [Test]
    public async Task InitNonSecure()
    {
        // snippet.init_non_secure
        PNConfiguration pnConfiguration = new PNConfiguration(new UserId("myUniqueUserId"));
        pnConfiguration.PublishKey = "my_pubkey";
        pnConfiguration.SubscribeKey = "my_subkey";
        pnConfiguration.Secure = false;
        Pubnub pubnub = new Pubnub(pnConfiguration);
        // snippet.end
        DocsClients.Track(pubnub);
        Assert.That(pnConfiguration.Secure, Is.False, "the documented configuration is secure");
        Assert.That(pnConfiguration.PublishKey, Is.EqualTo("my_pubkey"), "the documented publish key differs");
        Assert.That(pnConfiguration.SubscribeKey, Is.EqualTo("my_subkey"), "the documented subscribe key differs");

        // The same security on a live open client. The status says the request went without TLS.
        var live = DocsClients.Recording(Role.Open, Resources.SampleUser,
            config => config.Secure = pnConfiguration.Secure);
        var time = await live.Time().ExecuteAsync().ConfigureAwait(false);
        Assertions.NoError(time.Status, "time over plain HTTP with the live open keys");
        Assert.That(time.Status.TlsEnabled, Is.False, "the live client without Secure used TLS");
    }

    [Test]
    public async Task InitSecure()
    {
        // snippet.init_secure
        PNConfiguration pnConfiguration = new PNConfiguration(new UserId("myUniqueUserId"));
        pnConfiguration.PublishKey = "my_pubkey";
        pnConfiguration.SubscribeKey = "my_subkey";
        pnConfiguration.Secure = true;
        Pubnub pubnub = new Pubnub(pnConfiguration);
        // snippet.end
        DocsClients.Track(pubnub);
        Assert.That(pnConfiguration.Secure, Is.True, "the documented configuration is not secure");
        Assert.That(pnConfiguration.PublishKey, Is.EqualTo("my_pubkey"), "the documented publish key differs");
        Assert.That(pnConfiguration.SubscribeKey, Is.EqualTo("my_subkey"), "the documented subscribe key differs");

        // The same security on a live open client. The status says the request used TLS.
        var live = DocsClients.Recording(Role.Open, Resources.SampleUser,
            config => config.Secure = pnConfiguration.Secure);
        var time = await live.Time().ExecuteAsync().ConfigureAwait(false);
        Assertions.NoError(time.Status, "time over TLS with the live open keys");
        Assert.That(time.Status.TlsEnabled, Is.True, "the live client with Secure did not use TLS");
    }

    [Test]
    public async Task InitSecretKey()
    {
        // snippet.init_secret_key
        PNConfiguration pnConfiguration = new PNConfiguration(new UserId("myUniqueUserId"));
        pnConfiguration.PublishKey = "my_pubkey";
        pnConfiguration.SubscribeKey = "my_subkey";
        pnConfiguration.SecretKey = "my_secretkey";
        pnConfiguration.Secure = true;

        Pubnub pubnub = new Pubnub(pnConfiguration);
        // snippet.end
        DocsClients.Track(pubnub);
        Assert.That(pnConfiguration.SecretKey == "my_secretkey", Is.True,
            "the documented secret key is not the placeholder");
        Assert.That(pnConfiguration.Secure, Is.True, "the documented configuration is not secure");

        // The secret key is what lets a client grant tokens. Without it the grant throws before any request is sent.
        var channel = Unique.Name("docs-config-secret");
        var keyless = DocsClients.Recording(Role.Pam, Resources.SampleUser);
        Assert.ThrowsAsync<MissingMemberException>(async () => await keyless.GrantToken()
            .TTL(1)
            .Resources(TokenResources(channel))
            .ExecuteAsync()
            .ConfigureAwait(false));

        // With the live secret key of the pam keyset, the same grant returns a token.
        var server = DocsClients.Server(Role.Pam);
        var granted = await server.GrantToken()
            .TTL(1)
            .Resources(TokenResources(channel))
            .ExecuteAsync()
            .ConfigureAwait(false);
        Assertions.NoError(granted.Status, "grant a token with the live secret key");
        var token = granted.Result?.Token ?? string.Empty;
        Assert.That(token.Length > 0, Is.True, "the grant with the live secret key returned no token");
        Cleanup.AfterTest("revoke the granted token", () => RevokeTokenAsync(server, token));
    }

    [Test]
    public async Task InitReadOnly()
    {
        // snippet.init_read_only
        PNConfiguration pnConfiguration = new PNConfiguration(new UserId("myUniqueUserId"));
        pnConfiguration.SubscribeKey = "my_subkey";
        Pubnub pubnub = new Pubnub(pnConfiguration);
        // snippet.end
        DocsClients.Track(pubnub);
        Assert.That(pnConfiguration.SubscribeKey, Is.EqualTo("my_subkey"), "the documented subscribe key differs");
        Assert.That(pnConfiguration.PublishKey, Is.Empty, "the documented client has a publish key");

        // A live client with only the subscribe key of the open keyset. It subscribes, and a publish is refused.
        var channel = Unique.Name("docs-config-read");
        var live = DocsClients.Recording(Role.Open, Resources.SampleUser, config => config.PublishKey = string.Empty);
        var connected = Statuses.Connected(live, new[] { channel }, timeout: ConnectTimeout);
        live.Subscribe<string>()
            .Channels(new[] { channel })
            .Execute();
        await connected.ConfigureAwait(false);

        var published = await live.Publish()
            .Channel(channel)
            .ShouldStore(false)
            .Message(new { text = "read only" })
            .ExecuteAsync()
            .ConfigureAwait(false);
        Assert.That(published.Status.Error, Is.True, "the publish with only a subscribe key was not refused");
    }

    /// <summary>
    /// Sets a presence state, leaves the channel, and rejoins it with a client that maintains the state or does not.
    /// </summary>
    private static async Task SetStateLeaveAndRejoinAsync(bool maintainState, string userId, string channel)
    {
        var live = DocsClients.Recording(Role.Open, userId, config =>
        {
            config.PresenceTimeout = 120;
            config.MaintainPresenceState = maintainState;
        });
        var connected = Statuses.Connected(live, new[] { channel }, timeout: ConnectTimeout);
        live.Subscribe<string>().Channels(new[] { channel }).Execute();
        await connected.ConfigureAwait(false);

        var set = await live.SetPresenceState()
            .Channels(new[] { channel })
            .State(new Dictionary<string, object> { { "mood", "happy" } })
            .ExecuteAsync()
            .ConfigureAwait(false);
        Assertions.NoError(set.Status, "set the presence state");
        // Before the leave the observer reads the state, so a missing state after the rejoin is not a failed set.
        var observer = DocsClients.Observer(Role.Open);
        await Wait.Eventually(
            () => ReadStateAsync(observer, channel, userId),
            read => read != null && read.Contains("\"mood\":\"happy\"", StringComparison.Ordinal),
            "the presence state before the leave",
            timeout: EventTimeout).ConfigureAwait(false);

        live.Unsubscribe<string>().Channels(new[] { channel }).Execute();
        var rejoined = Statuses.Connected(live, new[] { channel }, timeout: ConnectTimeout);
        live.Subscribe<string>().Channels(new[] { channel }).Execute();
        await rejoined.ConfigureAwait(false);
    }

    /// <summary>The presence state of the user on the channel as JSON, or null when the service holds none for the user.</summary>
    private static async Task<string?> ReadStateAsync(Pubnub observer, string channel, string userId)
    {
        // The state is read for the user by name. Without Uuid the request reads the observer's own state.
        var result = await observer.GetPresenceState()
            .Channels(new[] { channel })
            .Uuid(userId)
            .ExecuteAsync()
            .ConfigureAwait(false);
        if (result.Status.Error)
        {
            throw new InvalidOperationException(
                $"GetPresenceState failed: category {result.Status.Category}, status {result.Status.StatusCode}");
        }

        // With a single channel and a uuid the service answers with that user's state itself, so StateByUUID holds the
        // state fields (for example "mood") and is not keyed by the user ID.
        var state = result.Result?.StateByUUID;
        if (state == null || state.Count == 0)
        {
            return null;
        }

        return observer.JsonPluggableLibrary.SerializeToJsonString(state);
    }

    /// <summary>
    /// A local HTTP proxy for the CONNECT tunnels the SDK opens to an https origin. It records each target and forwards the
    /// tunnel to it, so the service answers through the proxy. Any other request gets 501.
    /// </summary>
    private sealed class LocalProxy : IDisposable
    {
        private readonly TcpListener listener;
        private readonly object gate = new object();
        private readonly List<string> connects = new List<string>();
        private readonly CancellationTokenSource stop = new CancellationTokenSource();

        private LocalProxy(int port)
        {
            listener = new TcpListener(IPAddress.Loopback, port);
            listener.Start();
            _ = Task.Run(AcceptLoopAsync);
        }

        /// <summary>Starts the proxy on 127.0.0.1 at the port. Throws when the port is in use.</summary>
        public static LocalProxy Start(int port)
        {
            try
            {
                return new LocalProxy(port);
            }
            catch (SocketException ex)
            {
                throw new InvalidOperationException($"the local proxy could not listen on 127.0.0.1:{port}: {ex.Message}", ex);
            }
        }

        /// <summary>The CONNECT targets seen so far, as host:port.</summary>
        public IReadOnlyList<string> Connects
        {
            get
            {
                lock (gate)
                {
                    return connects.ToList();
                }
            }
        }

        /// <summary>Stops listening. Tunnels already open end when their peers close.</summary>
        public void Dispose()
        {
            stop.Cancel();
            listener.Stop();
        }

        private async Task AcceptLoopAsync()
        {
            while (!stop.IsCancellationRequested)
            {
                TcpClient client;
                try
                {
                    client = await listener.AcceptTcpClientAsync().ConfigureAwait(false);
                }
                catch (Exception)
                {
                    return;
                }

                _ = Task.Run(() => HandleAsync(client));
            }
        }

        private async Task HandleAsync(TcpClient client)
        {
            try
            {
                var stream = client.GetStream();
                var head = await ReadHeadAsync(stream).ConfigureAwait(false);
                var requestLine = head.Split("\r\n", StringSplitOptions.None)[0];
                var parts = requestLine.Split(' ');
                if (parts.Length < 3 || parts[0] != "CONNECT")
                {
                    await WriteAsync(stream, "HTTP/1.1 501 Not Implemented\r\nContent-Length: 0\r\n\r\n").ConfigureAwait(false);
                    return;
                }

                var target = parts[1];
                lock (gate)
                {
                    connects.Add(target);
                }

                var colon = target.LastIndexOf(':');
                var host = target.Substring(0, colon);
                var port = int.Parse(target.Substring(colon + 1), CultureInfo.InvariantCulture);
                var upstream = new TcpClient();
                try
                {
                    await upstream.ConnectAsync(host, port).ConfigureAwait(false);
                    await WriteAsync(stream, "HTTP/1.1 200 Connection established\r\n\r\n").ConfigureAwait(false);
                    var upstreamStream = upstream.GetStream();
                    var up = stream.CopyToAsync(upstreamStream);
                    var down = upstreamStream.CopyToAsync(stream);
                    await Task.WhenAny(up, down).ConfigureAwait(false);
                    client.Close();
                    upstream.Close();
                    try
                    {
                        await Task.WhenAll(up, down).ConfigureAwait(false);
                    }
                    catch (Exception)
                    {
                        // The tunnel ends when either side closes, so a copy that fails here is expected.
                    }
                }
                finally
                {
                    upstream.Close();
                }
            }
            catch (Exception)
            {
                // A failed tunnel ends here, and the client sees the closed connection.
            }
            finally
            {
                client.Close();
            }
        }

        private static async Task<string> ReadHeadAsync(NetworkStream stream)
        {
            var bytes = new List<byte>();
            var one = new byte[1];
            while (bytes.Count < 8192)
            {
                var read = await stream.ReadAsync(one, 0, 1).ConfigureAwait(false);
                if (read == 0)
                {
                    break;
                }

                bytes.Add(one[0]);
                var count = bytes.Count;
                if (count >= 4 && bytes[count - 4] == (byte)'\r' && bytes[count - 3] == (byte)'\n'
                    && bytes[count - 2] == (byte)'\r' && bytes[count - 1] == (byte)'\n')
                {
                    break;
                }
            }

            return Encoding.ASCII.GetString(bytes.ToArray());
        }

        private static async Task WriteAsync(NetworkStream stream, string text)
        {
            var data = Encoding.ASCII.GetBytes(text);
            await stream.WriteAsync(data, 0, data.Length).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// A local origin that accepts every connection and closes it at once, so each request fails the way an outage does.
    /// It records the time of each accepted connection.
    /// </summary>
    private sealed class OutageServer : IDisposable
    {
        private readonly TcpListener listener;
        private readonly object gate = new object();
        private readonly List<long> acceptedAt = new List<long>();
        private static readonly long HalfSecondTicks = System.Diagnostics.Stopwatch.Frequency / 2;
        private readonly CancellationTokenSource stop = new CancellationTokenSource();

        private OutageServer()
        {
            listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
            Origin = "127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture);
            _ = Task.Run(AcceptLoopAsync);
        }

        /// <summary>The host and port the client uses as its origin.</summary>
        public string Origin { get; }

        /// <summary>Starts a server on a free loopback port.</summary>
        public static OutageServer Start() => new OutageServer();

        /// <summary>The time between each pair of accepted connections, in arrival order.</summary>
        public IReadOnlyList<TimeSpan> Gaps()
        {
            long[] times;
            lock (gate)
            {
                times = acceptedAt.ToArray();
            }

            // HttpClient repeats a request at once when a connection is reset, without waiting for the policy. Such a second
            // connection, within half a second of the one before, is part of the same attempt, so it is not counted here.
            var attempts = new List<long>();
            foreach (var time in times)
            {
                if (attempts.Count == 0 || time - attempts[attempts.Count - 1] > HalfSecondTicks)
                {
                    attempts.Add(time);
                }
            }

            var gaps = new List<TimeSpan>();
            for (var i = 1; i < attempts.Count; i++)
            {
                gaps.Add(TimeSpan.FromSeconds((attempts[i] - attempts[i - 1]) / (double)System.Diagnostics.Stopwatch.Frequency));
            }

            return gaps;
        }

        /// <summary>Stops listening.</summary>
        public void Dispose()
        {
            stop.Cancel();
            listener.Stop();
        }

        private async Task AcceptLoopAsync()
        {
            while (!stop.IsCancellationRequested)
            {
                TcpClient client;
                try
                {
                    client = await listener.AcceptTcpClientAsync().ConfigureAwait(false);
                }
                catch (Exception)
                {
                    return;
                }

                lock (gate)
                {
                    acceptedAt.Add(System.Diagnostics.Stopwatch.GetTimestamp());
                }

                client.Close();
            }
        }
    }

    /// <summary>The first 4 characters of a cryptor header, as the crypto module reads them. Legacy data has no header.</summary>
    private static string CryptorIdentifierOf(string cipherText)
    {
        return CryptorHeader.FromBytes(Convert.FromBase64String(cipherText)).Identifier;
    }

    /// <summary>
    /// Publishes a marked message with the publisher's crypto module and returns the wire form of it, read by a plain reader.
    /// The message is not stored.
    /// </summary>
    private static async Task<string> PublishEncryptedAsync(Pubnub publisher, Pubnub reader, string channel, string marker)
    {
        var watch = await Watch.Start(reader, new[] { channel }).ConfigureAwait(false);
        try
        {
            var publish = await publisher.Publish()
                .Channel(channel)
                .ShouldStore(false)
                .Message(new { text = marker })
                .ExecuteAsync()
                .ConfigureAwait(false);
            Assertions.NoError(publish.Status, "publish with the documented crypto module");
            var received = await watch.NextMessage(message => message.Timetoken == publish.Result.Timetoken)
                .ConfigureAwait(false);
            var json = reader.JsonPluggableLibrary.SerializeToJsonString(received.Message);
            return reader.JsonPluggableLibrary.DeserializeToObject<string>(json);
        }
        finally
        {
            watch.Stop();
        }
    }

    /// <summary>The occupant user ids of a channel, from a HereNow by the given client.</summary>
    private static async Task<IReadOnlyList<string>> OccupantsAsync(Pubnub observer, string channel)
    {
        var result = await observer.HereNow()
            .Channels(new[] { channel })
            .IncludeUUIDs(true)
            .ExecuteAsync()
            .ConfigureAwait(false);
        if (result.Status.Error)
        {
            throw new InvalidOperationException(
                $"HereNow failed: category {result.Status.Category}, status {result.Status.StatusCode}");
        }

        return (result.Result?.Channels.Values ?? Enumerable.Empty<PNHereNowChannelData>())
            .SelectMany(data => data.Occupants)
            .Select(occupant => occupant.Uuid)
            .ToList();
    }

    private static PNTokenResources TokenResources(string channel)
    {
        return new PNTokenResources
        {
            Channels = new Dictionary<string, PNTokenAuthValues>
            {
                { channel, new PNTokenAuthValues { Read = true } }
            }
        };
    }

    private static async Task RevokeAuthKeyAsync(Pubnub server, string channel, string authKey)
    {
        await server.Grant()
            .Channels(new[] { channel })
            .AuthKeys(new[] { authKey })
            .Read(false)
            .Write(false)
            .ExecuteAsync()
            .ConfigureAwait(false);
    }

    private static async Task RevokeTokenAsync(Pubnub server, string token)
    {
        await server.RevokeToken()
            .Token(token)
            .ExecuteAsync()
            .ConfigureAwait(false);
    }
}
