// snippet.using
using PubnubApi;

// snippet.end
using System;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NUnit.Framework;
using PubnubApi.DocsSnippets.Support;

namespace PubnubApi.DocsSnippets.Live.Logging;

/// <summary>
/// Live tests of the logging docs samples (src/PubnubApi.Snippets/Logging/LoggingSample.cs). The text between a start marker
/// and its end marker is the published sample. The arrangement is above it and the assertions below it. The sample uses
/// placeholder keys, so the tests that need a working subscription or request build a copy with the live open keys.
/// </summary>
public class LoggingDocsTests : DocsSnippetTest
{
    private static readonly TimeSpan RecordTimeout = TimeSpan.FromSeconds(15);

    // snippet.custom_logger
    // A custom logger that logs information on console.
    // Use can implement logger that can log information using log4Net or file etc.
    public class PubnubConsoleLogger : IPubnubLogger
    {
        public void Trace(string traceLog) =>
            Console.WriteLine($"[{DateTime.Now.ToString(CultureInfo.InvariantCulture)}] [TRACE] {traceLog}");

        public void Debug(string debugLog) =>
            Console.WriteLine($"[{DateTime.Now.ToString(CultureInfo.InvariantCulture)}] [DEBUG] {debugLog}");

        public void Info(string infoLog) =>
            Console.WriteLine($"[{DateTime.Now.ToString(CultureInfo.InvariantCulture)}] [INFO] {infoLog}");

        public void Warn(string warningLog) => 
            Console.WriteLine($"[{DateTime.Now.ToString(CultureInfo.InvariantCulture)}] [WARN] {warningLog}");

        public void Error(string errorLog) => 
            Console.WriteLine($"[{DateTime.Now.ToString(CultureInfo.InvariantCulture)}] [ERROR] {errorLog}");
    }
    // snippet.end
// lint: used-by CustomLogger

    /// <summary>The sample's logger writes one line per level, in the documented format, to Console.Out.</summary>
    [Test]
    public void CustomLogger()
    {
        using var capture = ConsoleCapture.Start();
        var logger = new PubnubConsoleLogger();
        logger.Trace("docs probe trace");
        logger.Debug("docs probe debug");
        logger.Info("docs probe info");
        logger.Warn("docs probe warn");
        logger.Error("docs probe error");

        var format = new Regex(@"^\[[^\]]+\] \[(TRACE|DEBUG|INFO|WARN|ERROR)\] docs probe (\w+)$");
        var lines = capture.Lines.ToList();
        Assert.That(lines.Count, Is.EqualTo(5), "the logger did not write one line per level");
        foreach (var line in lines)
        {
            var match = format.Match(line);
            Assert.That(match.Success, Is.True, "a logger line does not have the documented format");
        }
    }

    /// <summary>
    /// The sample attaches the custom logger, then removes it, and never makes a request. The live copy attaches the
    /// logger to a client with the live keys and debug logging, makes a request, removes the logger and makes a second
    /// request. The console shows SDK lines from the logger only between the two steps.
    /// </summary>
    [Test]
    public async Task EnableLogging()
    {
        // snippet.enable_logging
        var pubnubConfiguration = new PNConfiguration(new UserId("uniqueUserId"))
        {
            SubscribeKey = "[yourSubscribeKey]",
            PublishKey = "[yourPublishKey]",
            LogLevel = PubnubLogLevel.Debug,
        };
        var pubnub = new Pubnub(pubnubConfiguration);

        var customLogger = new PubnubConsoleLogger();
        pubnub.SetLogger(customLogger);

        // To remove the custom logger. Use RemoveLogger().
        pubnub.RemoveLogger(customLogger);
        // snippet.end

        // The sample's configuration carries the documented placeholders and debug logging. The client makes no request
        // in the sample, so nothing more is observable here, and the live copy below proves that the logger works.
        Assert.That(pubnubConfiguration.LogLevel, Is.EqualTo(PubnubLogLevel.Debug),
            "the documented log level is not debug");
        Assert.That(pubnubConfiguration.UserId.ToString(), Is.EqualTo("uniqueUserId"),
            "the documented user id is not uniqueUserId");
        DocsClients.Track(pubnub);

        using var capture = ConsoleCapture.Start();
        var live = DocsClients.Recording(Role.Open, "uniqueUserId",
            config => config.LogLevel = PubnubLogLevel.Debug);
        var liveLogger = new PubnubConsoleLogger();
        live.SetLogger(liveLogger);
        var first = await live.Time().ExecuteAsync().ConfigureAwait(false);
        Assertions.NoError(first.Status, "time with the live open keys and the logger attached");
        var attached = capture.Lines.ToList();
        Assert.That(attached.Any(line => line.Contains("[DEBUG]", StringComparison.Ordinal)), Is.True,
            "the attached logger wrote no debug line for the request");

        live.RemoveLogger(liveLogger);
        var mark = capture.Lines.Count;
        var second = await live.Time().ExecuteAsync().ConfigureAwait(false);
        Assertions.NoError(second.Status, "time with the live open keys after the logger was removed");
        await Wait.SleepToProveAbsence(TimeSpan.FromSeconds(1)).ConfigureAwait(false);
        Assert.That(capture.Lines.Skip(mark).Any(line => line.Contains("[DEBUG]", StringComparison.Ordinal)), Is.False,
            "the logger still wrote debug lines after RemoveLogger");
    }
}
