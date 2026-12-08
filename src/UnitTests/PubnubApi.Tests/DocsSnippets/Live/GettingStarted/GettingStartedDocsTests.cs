using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PubnubApi.DocsSnippets.Support;

namespace PubnubApi.DocsSnippets.Live.GettingStarted;

/// <summary>
/// Live test of the getting started docs sample (GettingStartedSample.cs in this folder, the byte-identical copy of
/// src/PubnubApi.Snippets/GettingStarted/GettingStartedSample.cs). The page embeds the whole file, so the test runs the
/// sample's Main in process on the demo keyset, which the sample itself uses. The sample's client is private to the
/// sample, so the test finds it through the sample's private static field and tracks it for teardown.
/// </summary>
public class GettingStartedDocsTests : DocsSnippetTest
{
    private static readonly Regex PublishedTimetoken = new Regex(@"^Message Published! Timetoken: (\d+)$");

    [Test]
    public async Task GettingStartedSampleMain()
    {
        // Main ends with Console.ReadKey(). A test host has its input redirected, so ReadKey throws
        // InvalidOperationException before the sample's own cleanup (UnsubscribeAll and Destroy) can run. The check comes
        // first, so a host with a console fails here instead of waiting for a key press.
        Assert.That(Console.IsInputRedirected, Is.True,
            "the test host has a console input, so the sample would wait for a key press");

        using var capture = ConsoleCapture.Start();
        InvalidOperationException? exit = null;
        try
        {
            await PubNubGetStarted.Program.Main(Array.Empty<string>()).ConfigureAwait(false);
        }
        catch (InvalidOperationException ex)
        {
            exit = ex;
        }

        Assert.That(exit != null, Is.True, "Main did not stop with an InvalidOperationException at the key press");
        Assert.That(exit!.StackTrace?.Contains("ReadKey", StringComparison.Ordinal) == true, Is.True,
            "the exception of Main did not come from Console.ReadKey");

        // The sample's client. Teardown leaves its channels and destroys it, the same two calls the sample's cleanup makes.
        var field = typeof(PubNubGetStarted.Program).GetField("pubnub", BindingFlags.NonPublic | BindingFlags.Static);
        Assert.That(field, Is.Not.Null, "the sample has no private static pubnub field");
        var sampleClient = field!.GetValue(null) as Pubnub;
        Assert.That(sampleClient, Is.Not.Null, "the sample did not create its client before the key press");
        DocsClients.Track(sampleClient!);

        var lines = capture.Lines.ToList();
        var expectedInOrder = new[]
        {
            "PubNub Initialized!",
            "PubNub Listeners Set Up.",
            "Subscribed to channel: my_channel",
            "Press any key to exit...",
        };
        var positions = expectedInOrder.Select(text => lines.FindIndex(line => line.Contains(text, StringComparison.Ordinal)))
            .ToList();
        for (var i = 0; i < expectedInOrder.Length; i++)
        {
            Assert.That(positions[i] >= 0, Is.True, $"the sample did not print '{expectedInOrder[i]}'");
        }

        Assert.That(positions.SequenceEqual(positions.OrderBy(position => position)), Is.True,
            "the sample printed its lines in another order");

        // The publish reached the demo keyset: the sample prints the timetoken the service assigned to the message.
        var published = lines.Select(line => PublishedTimetoken.Match(line)).FirstOrDefault(match => match.Success);
        Assert.That(published != null && published.Success, Is.True,
            "the sample did not print a published timetoken, so the publish did not succeed");
        Assertions.Timetoken(long.Parse(published!.Groups[1].Value, CultureInfo.InvariantCulture),
            "the publish of the getting started sample");
        Assertions.NoErrorPrinted(capture, "Publish Error", "Exception during publish", "PubNub Status Error");
    }
}
