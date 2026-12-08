// snippet.using
using PubnubApi;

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
        // The sample reads encrypted_cat_pic.jpg, which encrypt_file_basic_usage never writes (docs finding 12). The test
        // pins the missing file the reader gets after the encrypt sample ran. The cryptor checks that the source exists and
        // throws ArgumentException with the message below, so the pin fails if the SDK wording changes.
        DeleteFile(EncryptedCatPicture);
        DeleteFile(CatPicOriginal);
        Cleanup.AfterTest("decrypt_file_basic_usage files", () => DeleteFiles(EncryptedCatPicture, CatPicOriginal, CatPicture, "live_cat_pic_original.jpg"));

        var thrown = Assert.Throws<ArgumentException>(() =>
        {
            // snippet.decrypt_file_basic_usage
        string source_file = "encrypted_cat_pic.jpg"; // checks bin folder if no path is provided
        string destination_file = "cat_pic_original.jpg"; // checks bin folder if no path is provided
        var crypto = PubnubApi.Security.Crypto.CryptoModule.CreateAesCbcCryptor("test");
        crypto.DecryptFile(source_file, destination_file);
            // snippet.end
        });
        Assert.That(thrown!.Message, Is.EqualTo("sourceFile is not valid"),
            "decrypt_file_basic_usage did not fail with the cryptor's missing source file error");

        // A working copy: the encrypted file exists under the name the sample reads, and the same decrypt call restores the
        // picture.
        var source = CatPictureBytes();
        WriteFile(CatPicture, source);
        var liveCrypto = PubnubApi.Security.Crypto.CryptoModule.CreateAesCbcCryptor("test");
        liveCrypto.EncryptFile(CatPicture, EncryptedCatPicture);
        liveCrypto.DecryptFile(EncryptedCatPicture, "live_cat_pic_original.jpg");
        Assert.That(File.ReadAllBytes("live_cat_pic_original.jpg").SequenceEqual(source), Is.True,
            "the working copy of decrypt_file_basic_usage did not restore the picture");
    }

    [Test]
    public void DecryptFileBytesBasicUsage()
    {
        // The sample reads encrypted_cat_pic.jpg, which encrypt_file_bytes_basic_usage never writes either: that sample
        // writes destination_cat_pic.jpg. The test pins the missing file the reader gets (docs finding 12).
        DeleteFile(EncryptedCatPicture);
        DeleteFile(CatPicOriginal);
        Cleanup.AfterTest("decrypt_file_bytes_basic_usage files", () => DeleteFiles(EncryptedCatPicture, CatPicOriginal, CatPicture, "live_cat_pic_bytes.jpg"));

        var thrown = Assert.Throws<FileNotFoundException>(() =>
        {
            // snippet.decrypt_file_bytes_basic_usage
        byte[] sourceBytes = System.IO.File.ReadAllBytes("encrypted_cat_pic.jpg"); // checks bin folder if no path is provided
        var crypto = PubnubApi.Security.Crypto.CryptoModule.CreateAesCbcCryptor("test");
        byte[] outputBytes = crypto.Decrypt(sourceBytes);
        System.IO.File.WriteAllBytes("cat_pic_original.jpg", outputBytes); // checks bin folder if no path is provided
            // snippet.end
        });
        // The runtime reports the full path of the missing file, so the test compares its file name.
        Assert.That(Path.GetFileName(thrown!.FileName), Is.EqualTo(EncryptedCatPicture),
            "decrypt_file_bytes_basic_usage did not fail on the encrypted file it reads");

        // A working copy: the encrypted bytes under the name the sample reads, then the same read, decrypt and write.
        var source = CatPictureBytes();
        WriteFile(CatPicture, source);
        var liveCrypto = PubnubApi.Security.Crypto.CryptoModule.CreateAesCbcCryptor("test");
        File.WriteAllBytes(EncryptedCatPicture, liveCrypto.Encrypt(source));
        byte[] liveBytes = File.ReadAllBytes(EncryptedCatPicture);
        File.WriteAllBytes("live_cat_pic_bytes.jpg", liveCrypto.Decrypt(liveBytes));
        Assert.That(File.ReadAllBytes("live_cat_pic_bytes.jpg").SequenceEqual(source), Is.True,
            "the working copy of decrypt_file_bytes_basic_usage did not restore the picture");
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
