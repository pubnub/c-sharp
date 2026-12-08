// snippet.using
using PubnubApi;

// snippet.end

// snippet.using_crypto
using PubnubApi.Security.Crypto;
using PubnubApi.Security.Crypto.Cryptors;
// snippet.end
// lint: compile-only using directives for the crypto types, they have no run of their own and compile with the regions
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
        PNConfiguration pnConfiguration = new PNConfiguration(new UserId("myUniqueUserId"));
        // snippet.end

        // snippet.crypto
        // encrypts using 256-bit AES-CBC cipher (recommended)
        // decrypts data encrypted with the legacy and the 256-bit AES-CBC ciphers
        pnConfiguration.CryptoModule = new CryptoModule(new AesCbcCryptor("enigma"),
            new List<ICryptor> { new LegacyCryptor("enigma") });

        // encrypts with 128-bit cipher key entropy (legacy)
        // decrypts data encrypted with the legacy and the 256-bit AES-CBC ciphers
        pnConfiguration.CryptoModule = new CryptoModule(new LegacyCryptor("enigma"),
            new List<ICryptor> { new AesCbcCryptor("enigma") });
        // snippet.end

        // snippet.new_pubnub
        Pubnub pubnub = new Pubnub(pnConfiguration);
        
        // snippet.end
        DocsClients.Track(pubnub);
        Assert.That(pnConfiguration.UserId.ToString(), Is.EqualTo(Resources.SampleUser),
            "the documented user id is not the sample user id");
        Assert.That(pnConfiguration.SubscribeKey, Is.Empty, "the documented client has a subscribe key");
        Assert.That(pnConfiguration.CryptoModule, Is.Not.Null, "the documented crypto module is not set");

        // The second assignment replaces the first, so the crypto module the sample leaves in the configuration encrypts
        // with the legacy cryptor. The comment above the first assignment says AES-CBC is recommended.
        Assert.That(CryptorIdentifierOf(pnConfiguration.CryptoModule.Encrypt("configuration sample")), Is.EqualTo("0000"),
            "the documented crypto module does not encrypt with the legacy cryptor");

        // The documented client has no keys, so its first keyed request fails. The status shows that.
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
            FilterExpression = "such=wow", // PSV2 filter expression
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
        Assert.That(pnConfiguration.FilterExpression, Is.EqualTo("such=wow"), "the documented filter expression differs");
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
        pnConfiguration.FilterExpression = "such=wow";
        // snippet.end

        // snippet.get_filter_expression
        string filterExpression = pnConfiguration.FilterExpression;
        // snippet.end
        Assert.That(filterExpression, Is.EqualTo("such=wow"), "the documented filter expression differs");

        // The documented filter is not valid filter syntax (docs finding row 14). The service answers every subscribe
        // request that carries it with HTTP 400, and the client never reaches a connected state. The same subscribe
        // without the filter connects, so the filter is the cause.
        var channel = Unique.Name("docs-config-filter");
        var subscriber = DocsClients.Recording(Role.Open, Resources.SampleUser,
            config => { config.FilterExpression = filterExpression; config.LogLevel = PubnubLogLevel.Debug; });
        var seen = new StatusCollector();
        subscriber.AddListener(seen);
        using var debugOutput = DebugOutputListener.Attach();
        var recorder = DocsClients.RecorderOf(subscriber);
        var mark = recorder.Mark();
        subscriber.Subscribe<string>().Channels(new[] { channel }).Execute();
        var refused = await recorder.WaitFor(PNOperationType.PNSubscribeOperation, EventTimeout, mark,
            call => call.StatusCode == 400).ConfigureAwait(false);
        Assert.That(refused.StatusCode, Is.EqualTo(400), "the subscribe with the documented filter was not answered 400");
        var filterSent = await Wait.Eventually(
            () => Task.FromResult(debugOutput.Lines.Any(line => line.Contains("filter-expr=such%3Dwow", StringComparison.Ordinal))),
            found => found,
            "the documented filter in the subscribe URL",
            timeout: EventTimeout).ConfigureAwait(false);
        Assert.That(filterSent, Is.True, "the subscribe request did not carry the documented filter expression");
        await Wait.SleepToProveAbsence(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
        Assert.That(seen.Statuses.Any(Statuses.IsConnectedLike), Is.False,
            "the client with the documented filter reached a connected state");

        // The control: the same client without the filter connects.
        var control = DocsClients.Recording(Role.Open, Resources.SampleUser);
        var connected = Statuses.Connected(control, new[] { channel }, timeout: ConnectTimeout);
        control.Subscribe<string>().Channels(new[] { channel }).Execute();
        var connectedStatus = await connected.ConfigureAwait(false);
        Assert.That(connectedStatus.Error, Is.False, "the control subscribe without the filter reported an error");
    }

    /// <summary>Keeps every status the client announces, for the filter observation.</summary>
    private sealed class StatusCollector : SubscribeCallback
    {
        private readonly object gate = new object();
        private readonly List<PNStatus> seen = new List<PNStatus>();

        /// <summary>A copy of the statuses seen so far.</summary>
        public IReadOnlyList<PNStatus> Statuses
        {
            get
            {
                lock (gate)
                {
                    return seen.ToList();
                }
            }
        }

        /// <summary>Records the status.</summary>
        public override void Status(Pubnub pubnub, PNStatus status)
        {
            lock (gate)
            {
                seen.Add(status);
            }
        }

        /// <summary>Not used by the filter observation.</summary>
        public override void Message<T>(Pubnub pubnub, PNMessageResult<T> message)
        {
        }

        /// <summary>Not used by the filter observation.</summary>
        public override void Presence(Pubnub pubnub, PNPresenceEventResult presence)
        {
        }

        /// <summary>Not used by the filter observation.</summary>
        public override void Signal<T>(Pubnub pubnub, PNSignalResult<T> signal)
        {
        }

        /// <summary>Not used by the filter observation.</summary>
        public override void ObjectEvent(Pubnub pubnub, PNObjectEventResult objectEvent)
        {
        }

        /// <summary>Not used by the filter observation.</summary>
        public override void MessageAction(Pubnub pubnub, PNMessageActionEventResult messageAction)
        {
        }

        /// <summary>Not used by the filter observation.</summary>
        public override void File(Pubnub pubnub, PNFileEventResult fileEvent)
        {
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
