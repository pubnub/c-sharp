using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using PubnubApi.DocsSnippets.Support;

namespace PubnubApi.DocsSnippets.Maintenance;

/// <summary>
/// Checks the support code itself: the role report and redaction offline, and one live round trip through the recorder.
/// Not in the Live namespace, so the root setup fixture does not run for these tests.
/// </summary>
[TestFixture]
public class RecorderSmokeTests
{
    private const string SmokeChannel = "docs-snippets-smoke";

    [TearDown]
    public async Task TearDown()
    {
        await DocsClients.LeaveAllAsync().ConfigureAwait(false);
        DocsClients.DestroyAll();
    }

    [Test]
    public void RoleReportNamesNoValues()
    {
        var report = Env.RoleReport();
        var leaked = Env.SecretValues().Any(value => report.Contains(value, StringComparison.Ordinal));
        Assert.That(leaked, Is.False, "role report contains a key value");
    }

    [Test]
    public void RedactMasksEverySecret()
    {
        var leaked = Env.SecretValues()
            .Any(value => Redact.Text("x" + value + "y").Contains(value, StringComparison.Ordinal));
        Assert.That(leaked, Is.False, "redaction left a key value in the text");
    }

    [Test]
    public async Task RecorderRecordsTimeAndPublish()
    {
        var pubnub = DocsClients.Recording(Role.Open);
        var recorder = DocsClients.RecorderOf(pubnub);

        var timeMark = recorder.Mark();
        var time = await pubnub.Time().ExecuteAsync().ConfigureAwait(false);
        Assert.That(time.Status.Error, Is.False, "time call failed");

        var timeCall = await recorder
            .WaitFor(PNOperationType.PNTimeOperation, TimeSpan.FromSeconds(10), timeMark)
            .ConfigureAwait(false);
        Assert.That(timeCall.StatusCode, Is.EqualTo(200), "time call status");
        Assert.That(timeCall.Path, Is.EqualTo("/time/0"), "time call path");

        var publishMark = recorder.Mark();
        var publish = await pubnub.Publish()
            .Channel(SmokeChannel)
            .Message(new { text = "recorder smoke" })
            .ExecuteAsync()
            .ConfigureAwait(false);
        Assert.That(publish.Status.Error, Is.False, "publish failed");
        Assert.That(publish.Result.Timetoken.ToString(CultureInfo.InvariantCulture).Length, Is.EqualTo(17),
            "timetoken is not 17 digits");

        var publishCall = await recorder
            .WaitFor(PNOperationType.PNPublishOperation, TimeSpan.FromSeconds(10), publishMark)
            .ConfigureAwait(false);
        Assert.That(publishCall.StatusCode, Is.EqualTo(200), "publish call status");
        Assert.That(publishCall.Path.StartsWith("/publish/", StringComparison.Ordinal), Is.True,
            "publish call path does not start with /publish/");
        Assert.That(publishCall.Path.Contains(SmokeChannel, StringComparison.Ordinal), Is.True,
            "publish call path does not name the channel");
        var keyInPath = Env.SecretValues().Any(value => publishCall.Path.Contains(value, StringComparison.Ordinal));
        Assert.That(keyInPath, Is.False, "recorded publish path contains a key value");
    }

    [Test]
    public async Task WatchReceivesOwnPublish()
    {
        var observer = DocsClients.Observer(Role.Open);
        var watch = await Watch.Start(observer, new[] { SmokeChannel }).ConfigureAwait(false);
        try
        {
            var publisher = DocsClients.Recording(Role.Open);
            var publish = await publisher.Publish()
                .Channel(SmokeChannel)
                .Message(new { text = "watch smoke" })
                .ExecuteAsync()
                .ConfigureAwait(false);
            Assertions.NoError(publish.Status, "publish");
            var publishTimetoken = publish.Result.Timetoken;
            Assertions.Timetoken(publishTimetoken, "publish");

            var received = await watch.NextMessage(message => message.Timetoken == publishTimetoken)
                .ConfigureAwait(false);
            Assert.That(received.Channel, Is.EqualTo(SmokeChannel), "watch message channel");
            Assert.That(received.Publisher, Is.EqualTo("docs-snippets-user"), "watch message publisher");
        }
        finally
        {
            watch.Stop();
        }
    }
}
