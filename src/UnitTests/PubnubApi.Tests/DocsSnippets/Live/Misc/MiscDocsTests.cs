// snippet.using
using PubnubApi;
using PubnubApi.Security.Crypto;
using PubnubApi.Security.Crypto.Cryptors;

// snippet.end
using System.Text.RegularExpressions;
using NUnit.Framework;
using PubnubApi.DocsSnippets.Support;

namespace PubnubApi.DocsSnippets.Live.Misc;

/// <summary>
/// Live tests of the miscellaneous docs samples (src/PubnubApi.Snippets/Misc/MiscSample.cs). The text between a start marker
/// and its end marker is the published sample. The arrangement is above it and the assertions below it. The static pubnub
/// field is the recording client of the open keyset, assigned by each test that uses it outside the markers.
/// The file samples read and write files in the working folder of the test, so the tests create the files they read and
/// delete every file they create.
/// </summary>
public class MiscDocsTests : DocsSnippetTest
{
    private static readonly TimeSpan RecordTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan StatusTimeout = TimeSpan.FromSeconds(15);

    private const string CatPicture = "cat_picture.jpg";
    private const string EncryptedCatPicture = "encrypted_cat_pic.jpg";
    private const string DestinationCatPicture = "destination_cat_pic.jpg";
    private const string CatPicOriginal = "cat_pic_original.jpg";

    private static Pubnub pubnub = null!;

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
    public void DestroyBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        pubnub = DocsClients.Recording(Role.Open);

        // snippet.destroy_basic_usage
        // Destroy PubNub instance to clean up resources
        pubnub.Destroy();

        Console.WriteLine("PubNub instance destroyed successfully.");
        // snippet.end

        // Destroy returns nothing, so the sample shows only that the call returned and printed its line. A request
        // count of the destroyed instance is not observable from the outside.
        Assert.That(capture.Lines.Contains("PubNub instance destroyed successfully."), Is.True,
            "destroy_basic_usage did not print its confirmation line");
    }

    [Test]
    public void EncryptBasicUsage()
    {
        // snippet.encrypt_basic_usage
        string stringToEncrypt = "hello world";
        var crypto = PubnubApi.Security.Crypto.CryptoModule.CreateAesCbcCryptor("test");
        crypto.Encrypt(stringToEncrypt);
        // snippet.end

        // The sample discards the cipher text, so the test encrypts the same string again with the same cryptor and checks
        // that the cipher text decrypts to the input. The cipher key is a documented sample value and is never printed.
        var cipherText = crypto.Encrypt(stringToEncrypt);
        Assert.That(string.IsNullOrEmpty(cipherText), Is.False, "encrypt_basic_usage produced an empty cipher text");
        Assert.That(cipherText == stringToEncrypt, Is.False, "encrypt_basic_usage returned the input unchanged");
        Assert.That(crypto.Decrypt(cipherText), Is.EqualTo(stringToEncrypt),
            "the cipher text of encrypt_basic_usage does not decrypt to its input");
    }

    [Test]
    public void EncryptFileBasicUsage()
    {
        var source = CatPictureBytes();
        WriteFile(CatPicture, source);
        Cleanup.AfterTest("encrypt_file_basic_usage files", () => DeleteFiles(CatPicture, DestinationCatPicture, "round_trip_cat_pic.jpg"));
        DeleteFile(DestinationCatPicture);

        // snippet.encrypt_file_basic_usage
        string source_file = "cat_picture.jpg"; // checks bin folder if no path is provided
        string destination_file = "destination_cat_pic.jpg"; // checks bin folder if no path is provided
        var crypto = PubnubApi.Security.Crypto.CryptoModule.CreateAesCbcCryptor("test");
        crypto.EncryptFile(source_file, destination_file);
        // snippet.end

        Assert.That(File.Exists(DestinationCatPicture), Is.True, "encrypt_file_basic_usage wrote no destination file");
        Assert.That(File.ReadAllBytes(DestinationCatPicture).SequenceEqual(source), Is.False,
            "encrypt_file_basic_usage wrote the picture unencrypted");
        // The sample writes destination_cat_pic.jpg, and decrypt_file_basic_usage reads encrypted_cat_pic.jpg. The name
        // the decrypt sample reads is never written by this sample, so a reader who runs both samples in order gets a
        // missing file. The test pins that the name is absent after this sample ran (docs finding 12).
        Assert.That(File.Exists(EncryptedCatPicture), Is.False,
            "encrypt_file_basic_usage wrote encrypted_cat_pic.jpg, so the names of the two samples now match");
        crypto.DecryptFile(DestinationCatPicture, "round_trip_cat_pic.jpg");
        Assert.That(File.ReadAllBytes("round_trip_cat_pic.jpg").SequenceEqual(source), Is.True,
            "the destination file of encrypt_file_basic_usage does not decrypt to the picture");
    }

    [Test]
    public void EncryptFileBytesBasicUsage()
    {
        var source = CatPictureBytes();
        WriteFile(CatPicture, source);
        Cleanup.AfterTest("encrypt_file_bytes_basic_usage files", () => DeleteFiles(CatPicture, DestinationCatPicture));
        DeleteFile(DestinationCatPicture);

        // snippet.encrypt_file_bytes_basic_usage
        byte[] sourceBytes = System.IO.File.ReadAllBytes("cat_picture.jpg"); // checks bin folder if no path is provided
        var crypto = PubnubApi.Security.Crypto.CryptoModule.CreateAesCbcCryptor("test");
        byte[] outputBytes = crypto.Encrypt(sourceBytes);
        System.IO.File.WriteAllBytes("destination_cat_pic.jpg", outputBytes); // checks bin folder if no path is provided
        // snippet.end

        Assert.That(sourceBytes.SequenceEqual(source), Is.True, "the sample read other bytes than the picture");
        Assert.That(File.ReadAllBytes(DestinationCatPicture).SequenceEqual(outputBytes), Is.True,
            "the destination file does not hold the encrypted bytes the sample returned");
        Assert.That(outputBytes.SequenceEqual(source), Is.False, "encrypt_file_bytes_basic_usage returned the picture unencrypted");
        Assert.That(crypto.Decrypt(outputBytes).SequenceEqual(source), Is.True,
            "the bytes of encrypt_file_bytes_basic_usage do not decrypt to the picture");
    }

    [Test]
    public void DecryptBasicUsage()
    {
        // The sample passes the placeholder text "encryptedString", which is not cipher text, so the decrypt throws. The
        // test pins the exception the reader sees: a PNException with the generic decrypt message of the cryptor.
        var thrown = Assert.Throws<PNException>(() =>
        {
            // snippet.decrypt_basic_usage
        var crypto = PubnubApi.Security.Crypto.CryptoModule.CreateAesCbcCryptor("test");
        crypto.Decrypt("encryptedString");
            // snippet.end
        });
        Assert.That(thrown!.Message, Is.EqualTo("Decrypt Error"),
            "decrypt_basic_usage did not fail with the documented placeholder error");
    }

    [Test]
    public void DecryptFileBasicUsage()
    {
        // The encrypt sample writes destination_cat_pic.jpg. The test writes that file the same way, with the same key, so
        // the decrypt sample reads the file the encrypt sample leaves behind. The sample restores the picture into
        // cat_pic_original.jpg.
        var picture = CatPictureBytes();
        WriteFile(CatPicture, picture);
        DeleteFile(DestinationCatPicture);
        DeleteFile(CatPicOriginal);
        Cleanup.AfterTest("decrypt_file_basic_usage files", () => DeleteFiles(CatPicture, DestinationCatPicture, CatPicOriginal));
        PubnubApi.Security.Crypto.CryptoModule.CreateAesCbcCryptor("test").EncryptFile(CatPicture, DestinationCatPicture);

        // snippet.decrypt_file_basic_usage
        string source_file = "destination_cat_pic.jpg"; // checks bin folder if no path is provided
        string destination_file = "cat_pic_original.jpg"; // checks bin folder if no path is provided
        var crypto = PubnubApi.Security.Crypto.CryptoModule.CreateAesCbcCryptor("test");
        crypto.DecryptFile(source_file, destination_file);
        // snippet.end

        Assert.That(File.ReadAllBytes(DestinationCatPicture).SequenceEqual(picture), Is.False,
            "the file the decrypt sample reads holds the picture unencrypted");
        Assert.That(File.ReadAllBytes(CatPicOriginal).SequenceEqual(picture), Is.True,
            "decrypt_file_basic_usage did not restore the picture from destination_cat_pic.jpg");
    }

    [Test]
    public void DecryptFileBytesBasicUsage()
    {
        // The encrypt sample writes destination_cat_pic.jpg. The test writes that file the same way, with the same key, so
        // the decrypt sample reads the file the encrypt sample leaves behind. The sample restores the picture into
        // cat_pic_original.jpg.
        var picture = CatPictureBytes();
        WriteFile(CatPicture, picture);
        DeleteFile(DestinationCatPicture);
        DeleteFile(CatPicOriginal);
        Cleanup.AfterTest("decrypt_file_bytes_basic_usage files", () => DeleteFiles(CatPicture, DestinationCatPicture, CatPicOriginal));
        PubnubApi.Security.Crypto.CryptoModule.CreateAesCbcCryptor("test").EncryptFile(CatPicture, DestinationCatPicture);

        // snippet.decrypt_file_bytes_basic_usage
        byte[] sourceBytes = System.IO.File.ReadAllBytes("destination_cat_pic.jpg"); // checks bin folder if no path is provided
        var crypto = PubnubApi.Security.Crypto.CryptoModule.CreateAesCbcCryptor("test");
        byte[] outputBytes = crypto.Decrypt(sourceBytes);
        System.IO.File.WriteAllBytes("cat_pic_original.jpg", outputBytes); // checks bin folder if no path is provided
        // snippet.end

        Assert.That(sourceBytes.SequenceEqual(picture), Is.False,
            "the file the decrypt sample reads holds the picture unencrypted");
        Assert.That(File.ReadAllBytes(CatPicOriginal).SequenceEqual(picture), Is.True,
            "decrypt_file_bytes_basic_usage did not restore the picture from destination_cat_pic.jpg");
    }

    [Test]
    public void DecryptLegacyCipherKey()
    {
        pubnub = DocsClients.Recording(Role.Open);
        using var capture = ConsoleCapture.Start();

        // snippet.decrypt_legacy_cipher_key
        // Encrypt with a legacy cipher key, then decrypt with the same key
        string encrypted = pubnub.Encrypt("hello world", "enigma");
        string decrypted = pubnub.Decrypt(encrypted, "enigma");
        Console.WriteLine(decrypted); // hello world
        // snippet.end

        // Offline: no request is sent. The test checks the round trip and the line the sample prints.
        Assert.That(encrypted == "hello world", Is.False, "decrypt_legacy_cipher_key returned the input unencrypted");
        Assert.That(decrypted, Is.EqualTo("hello world"), "decrypt_legacy_cipher_key did not decrypt to the input");
        Assert.That(capture.Lines.Contains("hello world"), Is.True,
            "decrypt_legacy_cipher_key did not print the decrypted text");
    }

    [Test]
    public void EncryptLegacyCipherKeyArgument()
    {
        using var capture = ConsoleCapture.Start();

        // snippet.encrypt_legacy_cipher_key_argument
        PNConfiguration pnConfiguration = new PNConfiguration(new UserId("alice"))
        {
            SubscribeKey = "my_subkey",
            PublishKey = "my_pubkey",
            CryptoModule = new CryptoModule(new AesCbcCryptor("enigma"),
                new List<ICryptor> { new LegacyCryptor("enigma") })
        };
        Pubnub pubnub = new Pubnub(pnConfiguration);

        // Without a key, the configured module encrypts with AES-CBC
        string viaModule = pubnub.Encrypt("hello world");

        // With a key, this call uses the legacy cryptor and ignores the module
        string viaKey = pubnub.Encrypt("hello world", "enigma");

        bool moduleOk = pubnub.Decrypt(viaModule) == "hello world";
        bool keyOk = pubnub.Decrypt(viaKey, "enigma") == "hello world";
        Console.WriteLine($"Module output decrypts: {moduleOk}");
        Console.WriteLine($"Key output decrypts: {keyOk}");
        // snippet.end
        DocsClients.Track(pubnub);

        // Offline: the client only encrypts and decrypts, so no request is sent. Both outputs must decrypt, and the two
        // printed lines must be the ones the sample writes.
        Assert.That(moduleOk, Is.True, "the output of the configured module did not decrypt to the input");
        Assert.That(keyOk, Is.True, "the output of the cipher key argument did not decrypt to the input");
        Assert.That(capture.Lines.Contains("Module output decrypts: True"), Is.True,
            "encrypt_legacy_cipher_key_argument did not print the module line");
        Assert.That(capture.Lines.Contains("Key output decrypts: True"), Is.True,
            "encrypt_legacy_cipher_key_argument did not print the key line");
    }

    [Test]
    public void EncryptFileLegacyCipherKey()
    {
        pubnub = DocsClients.Recording(Role.Open);
        var picture = CatPictureBytes();
        WriteFile(CatPicture, picture);
        DeleteFile("cat_picture.enc");
        DeleteFile("cat_picture_restored.jpg");
        DeleteFile("cat_picture_no_key.jpg");
        Cleanup.AfterTest("encrypt_file_legacy_cipher_key files",
            () => DeleteFiles(CatPicture, "cat_picture.enc", "cat_picture_restored.jpg", "cat_picture_no_key.jpg"));
        using var capture = ConsoleCapture.Start();

        // snippet.encrypt_file_legacy_cipher_key
        // Encrypt a file with a legacy cipher key passed on the call
        pubnub.EncryptFile("cat_picture.jpg", "cat_picture.enc", "enigma");

        // Decrypt it with the same key passed on the call
        pubnub.DecryptFile("cat_picture.enc", "cat_picture_restored.jpg", "enigma");

        // Without a key, and with no configured module, decryption is refused
        try
        {
            pubnub.DecryptFile("cat_picture.enc", "cat_picture_no_key.jpg");
        }
        catch (ArgumentException ex)
        {
            Console.WriteLine(ex.Message); // CryptoModule missing
        }
        // snippet.end
        // lint: no-request the file calls run on local files, and the refused decrypt throws before it writes anything

        // Offline: the restored file must be the picture, and the call without a key must have written nothing.
        Assert.That(File.ReadAllBytes("cat_picture_restored.jpg").SequenceEqual(picture), Is.True,
            "the file restored with the cipher key is not the picture");
        Assert.That(File.Exists("cat_picture_no_key.jpg"), Is.False,
            "the decrypt without a key or module wrote a file");
        Assert.That(capture.Lines.Contains("CryptoModule missing"), Is.True,
            "encrypt_file_legacy_cipher_key did not print the refusal of the decrypt without a key");
    }

    [Test]
    public void EncryptFileErrors()
    {
        pubnub = DocsClients.Recording(Role.Open);
        WriteFile(CatPicture, CatPictureBytes());
        DeleteFile("missing.jpg");
        DeleteFile("out.enc");
        Cleanup.AfterTest("encrypt_file_errors files", () => DeleteFiles(CatPicture, "out.enc"));
        using var capture = ConsoleCapture.Start();

        // snippet.encrypt_file_errors
        // Source file missing (the cipher key overload does not check the configuration first)
        try
        {
            pubnub.EncryptFile("missing.jpg", "out.enc", "enigma");
        }
        catch (ArgumentException ex)
        {
            Console.WriteLine($"Source: {ex.Message}");
        }

        // Destination folder missing
        try
        {
            pubnub.EncryptFile("cat_picture.jpg", "missing-folder/out.enc", "enigma");
        }
        catch (ArgumentException ex)
        {
            Console.WriteLine($"Destination: {ex.Message}");
        }

        // No cipher key and no configured module
        Pubnub bare = new Pubnub(new PNConfiguration(new UserId("alice")) { SubscribeKey = "my_subkey" });
        try
        {
            bare.EncryptFile("cat_picture.jpg", "out.enc");
        }
        catch (MissingMemberException ex)
        {
            Console.WriteLine($"Module: {ex.Message}");
        }
        // snippet.end
        // lint: no-request each refused call throws before it reads a key or sends a request
        DocsClients.Track(bare);

        // Offline: each of the three refusals prints its line, and none of them wrote the output file.
        Assert.That(capture.Lines.Any(line => line.StartsWith("Source: ", StringComparison.Ordinal)), Is.True,
            "encrypt_file_errors did not print the missing source refusal");
        Assert.That(capture.Lines.Any(line => line.StartsWith("Destination: ", StringComparison.Ordinal)), Is.True,
            "encrypt_file_errors did not print the missing destination refusal");
        Assert.That(capture.Lines.Contains("Module: CryptoModule missing"), Is.True,
            "encrypt_file_errors did not print the missing module refusal");
        Assert.That(File.Exists("out.enc"), Is.False, "a refused encrypt wrote the output file");
    }

    [Test]
    public async Task DisconnectBasicUsage()
    {
        pubnub = DocsClients.Recording(Role.Open);
        var watch = await Watch.Start(pubnub, new[] { Resources.MyChannel }).ConfigureAwait(false);
        var disconnected = Statuses.Expect(pubnub,
            status => status.Category == PNStatusCategory.PNDisconnectedCategory, StatusTimeout);

#pragma warning disable CS4014
        // snippet.disconnect_basic_usage
        pubnub.Disconnect<string>();
        // snippet.end
#pragma warning restore CS4014

        var status = await disconnected.ConfigureAwait(false);
        Assert.That(status.Category, Is.EqualTo(PNStatusCategory.PNDisconnectedCategory),
            "disconnect_basic_usage did not report the disconnected status");
        watch.Stop();
    }

    [Test]
    public async Task GetSubscribedChannelGroupsBasicUsage()
    {
        pubnub = DocsClients.Recording(Role.Open);
        // A channel group alone gave no status on a fresh client in a live run, so the watch also subscribes to a channel.
        var watch = await Watch.Start(pubnub, new[] { Resources.MyChannel }, new[] { Resources.ChannelGroup1 })
            .ConfigureAwait(false);

        // snippet.get_subscribed_channel_groups_basic_usage
        List<string> groups = pubnub.GetSubscribedChannelGroups();
        // snippet.end

        Assert.That(groups.Contains(Resources.ChannelGroup1), Is.True,
            "get_subscribed_channel_groups_basic_usage did not list the subscribed channel group");
        watch.Stop();
    }

    [Test]
    public async Task GetSubscribedChannelsBasicUsage()
    {
        pubnub = DocsClients.Recording(Role.Open);
        var watch = await Watch.Start(pubnub, new[] { Resources.MyChannel }).ConfigureAwait(false);

        // snippet.get_subscribed_channels_basic_usage
        List<string> channels = pubnub.GetSubscribedChannels();
        // snippet.end

        Assert.That(channels.Contains(Resources.MyChannel), Is.True,
            "get_subscribed_channels_basic_usage did not list the subscribed channel");
        watch.Stop();
    }

    [Test]
    public async Task ReconnectBasicUsage()
    {
        pubnub = DocsClients.Recording(Role.Open);
        var watch = await Watch.Start(pubnub, new[] { Resources.MyChannel }).ConfigureAwait(false);
        await pubnub.Disconnect<string>().ConfigureAwait(false);
        var connected = Statuses.Connected(pubnub, new[] { Resources.MyChannel }, timeout: StatusTimeout);

#pragma warning disable CS4014
        // snippet.reconnect_basic_usage
        pubnub.Reconnect<string>();
        // snippet.end
#pragma warning restore CS4014

        var status = await connected.ConfigureAwait(false);
        Assert.That(status.Error, Is.False, "reconnect_basic_usage reported an error status");
        Assert.That(Statuses.IsConnectedLike(status), Is.True,
            "reconnect_basic_usage did not reconnect the channel");
        watch.Stop();
    }

    [Test]
    public async Task TimeBasicUsage()
    {
        pubnub = DocsClients.Recording(Role.Open);
        var recorder = DocsClients.RecorderOf(pubnub);
        var mark = recorder.Mark();

        // snippet.time_basic_usage
        pubnub.Time()
            .Execute(new PNTimeResultExt(
                (result, status) => {
                    // handle time result.
                }
            ));
        // snippet.end

        // The sample's callback has an empty body, so the request is the only effect a test can see. The live copy reads
        // the result through the same call shape and checks the timetoken in it.
        var timeCall = await recorder.WaitFor(PNOperationType.PNTimeOperation, RecordTimeout, mark).ConfigureAwait(false);
        Assertions.RecordedOk(timeCall, "time_basic_usage");

        var live = DocsClients.Recording(Role.Open);
        var answer = new TaskCompletionSource<PNTimeResult?>(TaskCreationOptions.RunContinuationsAsynchronously);
        live.Time().Execute(new PNTimeResultExt((result, status) => answer.TrySetResult(status.Error ? null : result)));
        var time = await answer.Task.WaitAsync(RecordTimeout).ConfigureAwait(false);
        Assert.That(time != null, Is.True, "the live time request reported an error status");
        Assertions.Timetoken(time!.Timetoken, "time_basic_usage with the live open keys");
    }

    private static byte[] CatPictureBytes()
    {
        // A fixed pattern stands in for the picture. The samples encrypt any bytes, so the content only has to be the same
        // on both sides of the round trip.
        var bytes = new byte[4096];
        for (var i = 0; i < bytes.Length; i++)
        {
            bytes[i] = (byte)(i * 31 + 7);
        }

        return bytes;
    }

    private static void WriteFile(string name, byte[] bytes) => File.WriteAllBytes(name, bytes);

    private static void DeleteFile(string name)
    {
        if (File.Exists(name))
        {
            File.Delete(name);
        }
    }

    private static Task DeleteFiles(params string[] names)
    {
        foreach (var name in names)
        {
            DeleteFile(name);
        }

        return Task.CompletedTask;
    }
}
