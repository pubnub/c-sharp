// snippet.using
using PubnubApi;

// snippet.end
using System.Text.RegularExpressions;
using NUnit.Framework;
using PubnubApi.DocsSnippets.Support;

namespace PubnubApi.DocsSnippets.Live.Files;

/// <summary>
/// Live tests of the files docs samples (src/PubnubApi.Snippets/Files/FilesSample.cs). The text between a start marker
/// and its end marker is the published sample. The arrangement is above it and the assertions below it. The static
/// pubnub field is the recording client of the open keyset, assigned in SetUp, so the samples send their requests with
/// the live keys.
/// The SendFile sample reads a relative path, so its test writes the fixture bytes at that path in the working
/// directory and removes them afterwards. The other samples use a fixed file id that the server never issues, so each
/// of them is pinned to the refusal its reader gets, and a live copy runs the same call with the id of a file the test
/// uploaded.
/// </summary>
public class FilesDocsTests : DocsSnippetTest
{
    private static readonly TimeSpan RecordTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan ListedTimeout = TimeSpan.FromSeconds(30);

    /// <summary>The file id the samples use. The server issues random ids, so no upload of the tests gets this one.</summary>
    private const string SampleFileId = "d9515cb7-48a7-41a4-9284-f4bf331bc770";

    /// <summary>The relative path the SendFile sample reads.</summary>
    private const string SampleFilePath = "path/to/your/file/cat_picture.jpg";

    /// <summary>The name of the files the tests upload, the name the samples use.</summary>
    private const string SampleFileName = "cat_picture.jpg";

    /// <summary>The bytes of every file the tests upload or place.</summary>
    private static readonly byte[] FixtureBytes = System.Text.Encoding.UTF8.GetBytes("docs snippets file fixture\n");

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
        PNConfiguration pnConfiguration = new PNConfiguration(new UserId("myUniqueUserId"))
        {
            SubscribeKey = "demo",
            PublishKey = "demo",
            Secure = true
        };

        Pubnub pubnub = new Pubnub(pnConfiguration);
        // snippet.end

        Assert.That(pnConfiguration.SubscribeKey, Is.EqualTo("demo"), "the documented subscribe key is not demo");
        Assert.That(pnConfiguration.PublishKey, Is.EqualTo("demo"), "the documented publish key is not demo");
        Assert.That(pnConfiguration.UserId.ToString(), Is.EqualTo(Resources.SampleUser),
            "the documented user id is not the sample user id");
        DocsClients.Track(pubnub);

        // The same user id on the live open keyset. Only the keys differ from the documented client.
        var live = DocsClients.Recording(Role.Open, pnConfiguration.UserId.ToString());
        var time = await live.Time().ExecuteAsync().ConfigureAwait(false);
        Assertions.NoError(time.Status, "time with the live open keys");
        Assertions.Timetoken(time.Result.Timetoken, "time with the live open keys");
    }

    [Test]
    public async Task SendFileBasicUsage()
    {
        using var capture = ConsoleCapture.Start();
        var recorder = DocsClients.RecorderOf(pubnub);
        var observer = DocsClients.Observer(Role.Open);
        PlaceSampleFile();
        var mark = recorder.Mark();

        // snippet.send_file_basic_usage
        try
        {
            PNResult<PNFileUploadResult> fileUploadResponse = await pubnub.SendFile()
                .Channel("my_channel")
                .File("path/to/your/file/cat_picture.jpg")
                .Message("Look at this photo!")
                .CustomMessageType("file-message")
                .ExecuteAsync();

            PNFileUploadResult fileUploadResult = fileUploadResponse.Result;
            PNStatus fileUploadStatus = fileUploadResponse.Status;

            if (!fileUploadStatus.Error && fileUploadResult != null)
            {
                Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(fileUploadResult));
            }
            else
            {
                Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(fileUploadStatus));
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Request cannot be executed due to error: {ex.Message}");
        }
        // snippet.end

        var publishCall = await recorder
            .WaitFor(PNOperationType.PNPublishFileMessageOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(publishCall, "send_file_basic_usage file message");
        Assertions.NoErrorPrinted(capture, "Request cannot be executed");
        var uploadLine = await Wait.Eventually(
            () => Task.FromResult(capture.Lines.FirstOrDefault(line => line.Contains("\"FileId\":", StringComparison.Ordinal))),
            line => line != null,
            "send_file_basic_usage upload line").ConfigureAwait(false);
        var match = Regex.Match(uploadLine!, "\"FileId\":\"([^\"]+)\"");
        Assert.That(match.Success, Is.True, "send_file_basic_usage printed no file id");
        var uploadedId = match.Groups[1].Value;
        Cleanup.AfterTest("delete the file of the send sample", () => DeleteFileAsync(observer, uploadedId, SampleFileName));
        Assert.That(uploadLine!.Contains("\"FileName\":\"" + SampleFileName + "\"", StringComparison.Ordinal), Is.True,
            "send_file_basic_usage printed another file name");
        await WaitListed(observer, uploadedId).ConfigureAwait(false);

        // The stored file holds the bytes the sample read from the path.
        var downloaded = await observer.DownloadFile()
            .Channel(Resources.MyChannel)
            .FileId(uploadedId)
            .FileName(SampleFileName)
            .ExecuteAsync()
            .ConfigureAwait(false);
        Assertions.NoError(downloaded.Status, "download of the file the sample sent");
        Assert.That(downloaded.Result.FileBytes?.SequenceEqual(FixtureBytes) == true, Is.True,
            "the stored file does not hold the bytes the sample read");
    }

    [Test]
    public async Task ListFilesBasicUsage()
    {
        var recorder = DocsClients.RecorderOf(pubnub);
        var observer = DocsClients.Observer(Role.Open);
        var uploadedId = await UploadFixture(observer, SampleFileName).ConfigureAwait(false);
        await WaitListed(observer, uploadedId).ConfigureAwait(false);
        var mark = recorder.Mark();

        // snippet.list_files_basic_usage
        PNResult<PNListFilesResult> listFilesResponse = await pubnub.ListFiles()
            .Channel("my_channel")
            .ExecuteAsync();
        PNListFilesResult listFilesResult = listFilesResponse.Result;
        PNStatus listFilesStatus = listFilesResponse.Status;
        if (!listFilesStatus.Error && listFilesResult != null)
        {
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(listFilesResult));
        }
        else
        {
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(listFilesStatus));
        }
        // snippet.end

        var listCall = await recorder
            .WaitFor(PNOperationType.PNListFilesOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(listCall, "list_files_basic_usage list");
        Assertions.NoError(listFilesResponse.Status, "list_files_basic_usage list");
        Assert.That(listFilesResponse.Result?.FilesList?.Any(file => file.Id == uploadedId) == true, Is.True,
            "the listing of the sample channel does not hold the uploaded file");
    }

    [Test]
    public async Task GetFileUrlBasicUsage()
    {
        var observer = DocsClients.Observer(Role.Open);
        var uploadedId = await UploadFixture(observer, SampleFileName).ConfigureAwait(false);
        using var http = new HttpClient();

        // snippet.get_file_url_basic_usage
        PNResult<PNFileUrlResult> getFileUrlResponse = await pubnub.GetFileUrl()
            .Channel("my_channel")
            .FileId("d9515cb7-48a7-41a4-9284-f4bf331bc770")
            .FileName("cat_picture.jpg")
            .ExecuteAsync();
        PNFileUrlResult getFileUrlResult = getFileUrlResponse.Result;
        PNStatus getFileUrlStatus = getFileUrlResponse.Status;
        if (!getFileUrlStatus.Error && getFileUrlResult != null)
        {
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(getFileUrlResult));
        }
        else
        {
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(getFileUrlStatus));
        }
        // snippet.end

        // The URL is built without a request, so the sample succeeds and hands out a URL for the fixed id. Opening
        // that URL is refused, because no upload has that id.
        Assertions.NoError(getFileUrlResponse.Status, "get_file_url_basic_usage");
        var sampleUrl = getFileUrlResponse.Result?.Url ?? string.Empty;
        Assert.That(sampleUrl.Contains(SampleFileId, StringComparison.Ordinal), Is.True,
            "the URL of the sample does not name the sample file id");
        using (var refused = await http.GetAsync(sampleUrl).ConfigureAwait(false))
        {
            Assert.That((int)refused.StatusCode, Is.EqualTo(404),
                "the URL of the sample file id was not refused with 404");
        }

        // The live copy: the URL of the uploaded file serves the bytes the test uploaded.
        var liveUrl = await observer.GetFileUrl()
            .Channel(Resources.MyChannel)
            .FileId(uploadedId)
            .FileName(SampleFileName)
            .ExecuteAsync()
            .ConfigureAwait(false);
        Assertions.NoError(liveUrl.Status, "file url of the uploaded file");
        using var served = await http.GetAsync(liveUrl.Result.Url).ConfigureAwait(false);
        Assert.That((int)served.StatusCode, Is.EqualTo(200), "the URL of the uploaded file was not served");
        var servedBytes = await served.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
        Assert.That(servedBytes.SequenceEqual(FixtureBytes), Is.True,
            "the URL of the uploaded file does not serve the uploaded bytes");
    }

    [Test]
    public async Task DownloadFileBasicUsage()
    {
        var recorder = DocsClients.RecorderOf(pubnub);
        var observer = DocsClients.Observer(Role.Open);
        var destination = System.IO.Path.Combine(
            System.IO.Path.GetTempPath(), Unique.Name("docs-snippets-download") + ".jpg");
        Cleanup.AfterTest("remove the downloaded test file", () =>
        {
            if (System.IO.File.Exists(destination))
            {
                System.IO.File.Delete(destination);
            }

            return Task.CompletedTask;
        });
        var mark = recorder.Mark();
        // The sample's destination is a parameter of its method. The sample is written in this test's body, so the
        // same name is a local that holds the destination.
        string downloadUrlFileName = destination;

        // snippet.download_file_basic_usage
        PNResult<PNDownloadFileResult> fileDownloadResponse = await pubnub.DownloadFile()
            .Channel("my_channel")
            .FileId("d9515cb7-48a7-41a4-9284-f4bf331bc770")
            .FileName("cat_picture.jpg")
            .ExecuteAsync();
        PNDownloadFileResult fileDownloadResult = fileDownloadResponse.Result;
        PNStatus fileDownloadStatus = fileDownloadResponse.Status;
        if (!fileDownloadStatus.Error && fileDownloadResult != null)
        {
            fileDownloadResult.SaveFileToLocal(downloadUrlFileName); //saves to bin folder if no path is provided
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(fileDownloadResult.FileName));
        }
        else
        {
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(fileDownloadStatus));
        }
        // snippet.end

        // The sample saves the file only when the download succeeds, so the call with the fixed id leaves no file.
        var downloadCall = await recorder
            .WaitFor(PNOperationType.PNDownloadFileOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assert.That(downloadCall.StatusCode, Is.EqualTo(404),
            "the download of the sample file id was not refused with 404");
        Assert.That(System.IO.File.Exists(destination), Is.False, "the sample wrote a file for the fixed id");

        // The live copy downloads the uploaded file with its real id and saves it.
        var uploadedId = await UploadFixture(observer, SampleFileName).ConfigureAwait(false);
        var live = await observer.DownloadFile()
            .Channel(Resources.MyChannel)
            .FileId(uploadedId)
            .FileName(SampleFileName)
            .ExecuteAsync()
            .ConfigureAwait(false);
        Assertions.NoError(live.Status, "download of the uploaded file");
        Assert.That(live.Result.SaveFileToLocal(destination), Is.True, "the downloaded file was not saved");
        Assert.That(System.IO.File.ReadAllBytes(destination).SequenceEqual(FixtureBytes), Is.True,
            "the saved file does not hold the uploaded bytes");
    }

    [Test]
    public async Task DeleteFileBasicUsage()
    {
        var observer = DocsClients.Observer(Role.Open);
        var uploadedId = await UploadFixture(observer, SampleFileName).ConfigureAwait(false);
        await WaitListed(observer, uploadedId).ConfigureAwait(false);

        // snippet.delete_file_basic_usage
        PNResult<PNDeleteFileResult> deleteFileResponse = await pubnub.DeleteFile()
            .Channel("my_channel")
            .FileId("d9515cb7-48a7-41a4-9284-f4bf331bc770")
            .FileName("cat_picture.jpg")
            .ExecuteAsync();
        PNDeleteFileResult deleteFileResult = deleteFileResponse.Result;
        PNStatus deleteFileStatus = deleteFileResponse.Status;
        if (!deleteFileStatus.Error && deleteFileResult != null)
        {
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(deleteFileResult));
        }
        else
        {
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(deleteFileStatus));
        }
        // snippet.end

        // The server answers the delete of an id it never issued with success, and it removes nothing: the uploaded
        // file, which has another id, stays.
        Assertions.NoError(deleteFileResponse.Status, "delete of the sample file id");
        Assert.That(deleteFileResponse.Status.StatusCode, Is.EqualTo(200),
            "the delete of the sample file id did not answer 200");
        var stillListed = await ListedIds(observer).ConfigureAwait(false);
        Assert.That(stillListed.Contains(uploadedId), Is.True, "the refused delete removed the uploaded file");

        // The live copy deletes the uploaded file with its real id.
        var removed = await observer.DeleteFile()
            .Channel(Resources.MyChannel)
            .FileId(uploadedId)
            .FileName(SampleFileName)
            .ExecuteAsync()
            .ConfigureAwait(false);
        Assertions.NoError(removed.Status, "delete of the uploaded file");
        await Wait.Eventually(
            () => ListedIds(observer),
            ids => !ids.Contains(uploadedId),
            "uploaded file removed from the listing",
            timeout: ListedTimeout).ConfigureAwait(false);
    }

    [Test]
    public async Task PublishFileMessageBasicUsage()
    {
        var recorder = DocsClients.RecorderOf(pubnub);
        var observer = DocsClients.Observer(Role.Open);
        var uploadedId = await UploadFixture(observer, SampleFileName).ConfigureAwait(false);
        await WaitListed(observer, uploadedId).ConfigureAwait(false);
        var mark = recorder.Mark();

        // snippet.publish_file_message_basic_usage
        PNResult<PNPublishFileMessageResult> publishFileMsgResponse = await pubnub.PublishFileMessage()
            .Channel("my_channel")
            .FileId("d9515cb7-48a7-41a4-9284-f4bf331bc770")
            .FileName("cat_picture.jpg") //checks the bin folder if no path is provided
            .Message("This is a sample message")
            .CustomMessageType("file-message")
            .ExecuteAsync();
        PNPublishFileMessageResult publishFileMsgResult = publishFileMsgResponse.Result;
        PNStatus publishFileMsgStatus = publishFileMsgResponse.Status;
        if (!publishFileMsgStatus.Error && publishFileMsgResult != null)
        {
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(publishFileMsgResult));
        }
        else
        {
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(publishFileMsgStatus));
        }
        // snippet.end

        var publishCall = await recorder
            .WaitFor(PNOperationType.PNPublishFileMessageOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        // Finding: the server accepts a file message for a file id it never issued. The publish answers HTTP 200 and
        // returns a published message, so the file message is stored and sent to subscribers. The SDK also flags that
        // success as an error (SDK finding 5, PublishFileMessage.cs:198 and StatusBuilder.cs:31), so the sample's error
        // flag is true while the message was published.
        Assert.That(publishFileMsgResponse.Status.Error, Is.True,
            "the publish of the sample file message no longer reports the SDK finding 5 error flag");
        Assert.That(publishFileMsgResponse.Status.Category, Is.EqualTo(PNStatusCategory.PNAcknowledgmentCategory),
            "the publish of the sample file message did not report the acknowledgment category");
        Assert.That(publishFileMsgResponse.Status.StatusCode, Is.EqualTo(200),
            "the publish of the sample file message did not answer 200");
        Assert.That(publishFileMsgResponse.Result, Is.Not.Null,
            "the server did not publish the file message for the sample file id");
        Assertions.Timetoken(publishFileMsgResponse.Result.Timetoken, "publish of the sample file message");
        Assert.That(publishCall.StatusCode, Is.EqualTo(200),
            "the publish of the sample file message was not answered with 200");

        // The live copy publishes a file message for the uploaded file, and a subscriber receives it.
        var watch = await Watch.Start(observer, new[] { Resources.MyChannel }).ConfigureAwait(false);
        try
        {
            var live = await observer.PublishFileMessage()
                .Channel(Resources.MyChannel)
                .FileId(uploadedId)
                .FileName(SampleFileName)
                .Message("This is a sample message")
                .ExecuteAsync()
                .ConfigureAwait(false);
            // SDK finding 5: PublishFileMessage.cs:198 builds the status without setting GotJsonResponse (Publish sets it
            // at PublishOperation.cs:230), so StatusBuilder.cs:31 marks a successful file publish as an error. The pins
            // below assert the error flag and the acknowledgment category, and the published message comes from the result.
            // When the SDK is fixed, the Error assertion fails: flip it to false, and then this is a plain success check.
            Assert.That(live.Status.Error, Is.True, "the file publish no longer reports the SDK finding 5 error flag");
            Assert.That(live.Status.Category, Is.EqualTo(PNStatusCategory.PNAcknowledgmentCategory),
                "the file publish did not report the acknowledgment category");
            Assert.That(live.Result, Is.Not.Null, "the file message of the uploaded file was not published");
            Assertions.Timetoken(live.Result.Timetoken, "publish of the file message of the uploaded file");
            var received = await watch.NextFile(file => file.File?.Id == uploadedId).ConfigureAwait(false);
            Assert.That(received.Channel, Is.EqualTo(Resources.MyChannel),
                "the file message arrived on another channel");
        }
        finally
        {
            watch.Stop();
        }
    }

    [Test]
    public async Task SendFileCustomCipherKey()
    {
        using var capture = ConsoleCapture.Start();
        var recorder = DocsClients.RecorderOf(pubnub);
        var observer = DocsClients.Observer(Role.Open);
        PlaceSampleFile();
        var mark = recorder.Mark();

        // snippet.send_file_custom_cipher_key
        PNResult<PNFileUploadResult> upload = await pubnub.SendFile()
            .Channel("my_channel")
            .File("path/to/your/file/cat_picture.jpg")
            .CipherKey("my-file-cipher-key")
            .Message("Look at this photo!")
            .CustomMessageType("file-message")
            .ExecuteAsync();

        if (upload.Status.Error)
        {
            Console.WriteLine(pubnub.JsonPluggableLibrary.SerializeToJsonString(upload.Status));
        }
        else
        {
            Console.WriteLine($"Uploaded at timetoken {upload.Result.Timetoken}");
        }
        // snippet.end

        var publishCall = await recorder
            .WaitFor(PNOperationType.PNPublishFileMessageOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(publishCall, "send_file_custom_cipher_key file message");
        Assertions.NoError(upload.Status, "send_file_custom_cipher_key upload");
        Assertions.Timetoken(upload.Result.Timetoken, "send_file_custom_cipher_key upload");
        Assert.That(capture.Lines.Contains($"Uploaded at timetoken {upload.Result.Timetoken}"), Is.True,
            "send_file_custom_cipher_key printed no upload line with the timetoken");
        var uploadedId = upload.Result.FileId;
        Cleanup.AfterTest("delete the file of the custom key send sample",
            () => DeleteFileAsync(observer, uploadedId, SampleFileName));
        await WaitListed(observer, uploadedId).ConfigureAwait(false);

        // The stored file is encrypted with the custom key: the key restores the bytes, and no key does not.
        var withKey = await observer.DownloadFile()
            .Channel(Resources.MyChannel)
            .FileId(uploadedId)
            .FileName(SampleFileName)
            .CipherKey("my-file-cipher-key")
            .ExecuteAsync()
            .ConfigureAwait(false);
        Assertions.NoError(withKey.Status, "download of the custom key file with the key");
        Assert.That(withKey.Result.FileBytes?.SequenceEqual(FixtureBytes) == true, Is.True,
            "the custom key does not restore the bytes the sample sent");
        var withoutKey = await observer.DownloadFile()
            .Channel(Resources.MyChannel)
            .FileId(uploadedId)
            .FileName(SampleFileName)
            .ExecuteAsync()
            .ConfigureAwait(false);
        Assert.That(withoutKey.Result?.FileBytes?.SequenceEqual(FixtureBytes) == true, Is.False,
            "the file sent with the custom key downloads without the key");
    }

    [Test]
    public async Task DownloadFileCustomCipherKey()
    {
        using var capture = ConsoleCapture.Start();
        var recorder = DocsClients.RecorderOf(pubnub);
        var observer = DocsClients.Observer(Role.Open);
        var sentFileId = await UploadEncryptedFixture(observer, SampleFileName, "my-file-cipher-key")
            .ConfigureAwait(false);
        await WaitListed(observer, sentFileId).ConfigureAwait(false);
        var restoredPath = System.IO.Path.GetFullPath("cat_picture_restored.jpg");
        Cleanup.AfterTest("remove the restored test file", () =>
        {
            if (System.IO.File.Exists(restoredPath))
            {
                System.IO.File.Delete(restoredPath);
            }

            return Task.CompletedTask;
        });
        var mark = recorder.Mark();

        // snippet.download_file_custom_cipher_key
        // Download with the key the file was sent with
        PNResult<PNDownloadFileResult> withKey = await pubnub.DownloadFile()
            .Channel("my_channel")
            .FileId(sentFileId) // the FileId of the file the send sample uploaded
            .FileName("cat_picture.jpg")
            .CipherKey("my-file-cipher-key")
            .ExecuteAsync();

        if (!withKey.Status.Error)
        {
            withKey.Result.SaveFileToLocal("cat_picture_restored.jpg");
        }

        // Download without the key: the bytes stay encrypted, and no error is returned
        PNResult<PNDownloadFileResult> withoutKey = await pubnub.DownloadFile()
            .Channel("my_channel")
            .FileId(sentFileId) // the FileId of the file the send sample uploaded
            .FileName("cat_picture.jpg")
            .ExecuteAsync();

        Console.WriteLine($"Without key: error {withoutKey.Status.Error}, {withoutKey.Result?.FileBytes?.Length} bytes");
        // snippet.end

        var downloadCall = await recorder
            .WaitFor(PNOperationType.PNDownloadFileOperation, RecordTimeout, mark)
            .ConfigureAwait(false);
        Assertions.RecordedOk(downloadCall, "download_file_custom_cipher_key download");
        Assertions.NoError(withKey.Status, "download_file_custom_cipher_key with the key");
        Assert.That(System.IO.File.ReadAllBytes(restoredPath).SequenceEqual(FixtureBytes), Is.True,
            "the download with the key did not save the bytes the sample sent");
        Assertions.NoError(withoutKey.Status, "download_file_custom_cipher_key without the key");
        Assert.That(withoutKey.Result?.FileBytes?.SequenceEqual(FixtureBytes) == true, Is.False,
            "the download without the key returned the plain bytes");
        Assert.That(capture.Lines.Any(line => line.StartsWith("Without key: error False, ", StringComparison.Ordinal)),
            Is.True, "download_file_custom_cipher_key printed no line for the download without the key");
    }

    /// <summary>
    /// Writes the fixture at the relative path the SendFile sample reads, relative to the working directory. The
    /// directories the test creates are removed after it, deepest first, and only when they are empty.
    /// </summary>
    private static void PlaceSampleFile()
    {
        var full = System.IO.Path.GetFullPath(SampleFilePath);
        var directory = System.IO.Path.GetDirectoryName(full)!;
        var created = new List<string>();
        for (var dir = directory; !System.IO.Directory.Exists(dir); dir = System.IO.Path.GetDirectoryName(dir)!)
        {
            created.Add(dir);
        }

        System.IO.Directory.CreateDirectory(directory);
        System.IO.File.WriteAllBytes(full, FixtureBytes);
        Cleanup.AfterTest("remove the file the send sample reads", () =>
        {
            System.IO.File.Delete(full);
            foreach (var dir in created)
            {
                if (System.IO.Directory.Exists(dir) && !System.IO.Directory.EnumerateFileSystemEntries(dir).Any())
                {
                    System.IO.Directory.Delete(dir);
                }
            }

            return Task.CompletedTask;
        });
    }

    /// <summary>Uploads the fixture to the sample channel with a cipher key, registers the removal of the file, and returns its id.</summary>
    private static async Task<string> UploadEncryptedFixture(Pubnub uploader, string fileName, string cipherKey)
    {
        var uploaded = await uploader.SendFile()
            .Channel(Resources.MyChannel)
            .File(FixtureBytes)
            .FileName(fileName)
            .CipherKey(cipherKey)
            .ExecuteAsync()
            .ConfigureAwait(false);
        Assertions.NoError(uploaded.Status, "upload of " + fileName + " with a cipher key");
        var fileId = uploaded.Result.FileId;
        Cleanup.AfterTest("delete an uploaded encrypted test file", () => DeleteFileAsync(uploader, fileId, fileName));
        return fileId;
    }

    /// <summary>Uploads the fixture to the sample channel, registers the removal of the file, and returns its id.</summary>
    private static async Task<string> UploadFixture(Pubnub uploader, string fileName)
    {
        var uploaded = await uploader.SendFile()
            .Channel(Resources.MyChannel)
            .File(FixtureBytes)
            .FileName(fileName)
            .ExecuteAsync()
            .ConfigureAwait(false);
        Assertions.NoError(uploaded.Status, "upload of " + fileName);
        var fileId = uploaded.Result.FileId;
        Cleanup.AfterTest("delete an uploaded test file", () => DeleteFileAsync(uploader, fileId, fileName));
        return fileId;
    }

    private static async Task<PNStatus?> DeleteFileAsync(Pubnub client, string fileId, string fileName)
    {
        var deleted = await client.DeleteFile()
            .Channel(Resources.MyChannel)
            .FileId(fileId)
            .FileName(fileName)
            .ExecuteAsync()
            .ConfigureAwait(false);
        return deleted.Status;
    }

    /// <summary>The ids of the files the sample channel lists. Throws on a failed listing, for the waits.</summary>
    private static async Task<List<string>> ListedIds(Pubnub reader)
    {
        var listed = await reader.ListFiles()
            .Channel(Resources.MyChannel)
            .ExecuteAsync()
            .ConfigureAwait(false);
        if (listed.Status.Error)
        {
            throw new InvalidOperationException(
                $"list files failed: category {listed.Status.Category}, status {listed.Status.StatusCode}");
        }

        return listed.Result?.FilesList?.Select(file => file.Id).ToList() ?? new List<string>();
    }

    /// <summary>Waits until the sample channel lists the file, so a sample that lists or reads it finds it.</summary>
    private static async Task WaitListed(Pubnub reader, string fileId)
    {
        await Wait.Eventually(
            () => ListedIds(reader),
            ids => ids.Contains(fileId),
            "uploaded file in the listing",
            timeout: ListedTimeout).ConfigureAwait(false);
    }
}
