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
    private static readonly TimeSpan EntryTimeout = TimeSpan.FromSeconds(30);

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

    // snippet.logging_multiple_loggers
    // A logger that writes each entry with its label
    public class LabelledLogger : IPubnubLogger
    {
        private readonly string label;

        public LabelledLogger(string label) => this.label = label;
        public void Trace(string logMessage) => Console.WriteLine($"{label} TRACE {logMessage}");
        public void Debug(string logMessage) => Console.WriteLine($"{label} DEBUG {logMessage}");
        public void Info(string logMessage) => Console.WriteLine($"{label} INFO {logMessage}");
        public void Warn(string logMessage) => Console.WriteLine($"{label} WARN {logMessage}");
        public void Error(string logMessage) => Console.WriteLine($"{label} ERROR {logMessage}");
    }

    static async Task MultipleLoggers()
    {
        PNConfiguration pnConfiguration = new PNConfiguration(new UserId("alice"))
        {
            SubscribeKey = "my_subkey",
            PublishKey = "my_pubkey",
            LogLevel = PubnubLogLevel.Debug
        };
        Pubnub pubnub = new Pubnub(pnConfiguration);

        // Each SetLogger call adds a logger. Every entry goes to all of them.
        pubnub.SetLogger(new LabelledLogger("first"));
        pubnub.SetLogger(new LabelledLogger("second"));

        PNResult<PNPublishResult> response = await pubnub.Publish()
            .Channel("my_channel")
            .Message("hello")
            .ExecuteAsync();
    }
    // snippet.end
// lint: used-by LoggingMultipleLoggers

    // snippet.logging_levels
    // A logger that prints the level with each entry
    public class LevelLogger : IPubnubLogger
    {
        public void Trace(string logMessage) => Console.WriteLine("TRACE " + logMessage);
        public void Debug(string logMessage) => Console.WriteLine("DEBUG " + logMessage);
        public void Info(string logMessage) => Console.WriteLine("INFO " + logMessage);
        public void Warn(string logMessage) => Console.WriteLine("WARN " + logMessage);
        public void Error(string logMessage) => Console.WriteLine("ERROR " + logMessage);
    }

    static void LogLevels()
    {
        // Warn keeps Warn and Error entries. Trace, Debug and Info are dropped.
        PNConfiguration pnConfiguration = new PNConfiguration(new UserId("alice"))
        {
            SubscribeKey = "my_subkey",
            PublishKey = "my_pubkey",
            LogLevel = PubnubLogLevel.Warn
        };
        Pubnub pubnub = new Pubnub(pnConfiguration);
        pubnub.SetLogger(new LevelLogger());

        // The default LogLevel is None, so a client that does not set it writes nothing
        Console.WriteLine(new PNConfiguration(new UserId("bob")).LogLevel); // None
    }
    // snippet.end
// lint: used-by LoggingLevels

    /// <summary>
    /// The entries the two labelled loggers wrote, without their labels, in arrival order. A line belongs to a label when it
    /// starts with the label and a space.
    /// </summary>
    private static (List<string> First, List<string> Second) LabelledEntries(IReadOnlyList<string> lines)
    {
        var first = new List<string>();
        var second = new List<string>();
        foreach (var line in lines)
        {
            if (line.StartsWith("first ", StringComparison.Ordinal))
            {
                first.Add(line.Substring("first ".Length));
            }
            else if (line.StartsWith("second ", StringComparison.Ordinal))
            {
                second.Add(line.Substring("second ".Length));
            }
        }

        return (first, second);
    }

    [Test]
    public async Task LoggingMultipleLoggers()
    {
        using var capture = ConsoleCapture.Start();
        await MultipleLoggers().ConfigureAwait(false);

        // The sample's placeholder keys are refused, and both loggers still get every entry, in the same order.
        var sample = await Wait.Eventually(
            () => Task.FromResult(LabelledEntries(capture.Lines)),
            entries => entries.First.Count > 0 && entries.First.SequenceEqual(entries.Second),
            "the same entries for both loggers of the sample",
            timeout: EntryTimeout).ConfigureAwait(false);
        Assert.That(sample.First.Count > 0, Is.True, "the sample's loggers wrote no entry");

        // The live copy: the same two loggers on a client with the live open keys and debug logging, one publish.
        var live = DocsClients.Recording(Role.Open, configure: config => config.LogLevel = PubnubLogLevel.Debug);
        live.SetLogger(new LabelledLogger("first"));
        live.SetLogger(new LabelledLogger("second"));
        var mark = capture.Lines.Count;
        var published = await live.Publish()
            .Channel(Unique.Name("docs-logging-multiple"))
            .ShouldStore(false)
            .Message("hello")
            .ExecuteAsync()
            .ConfigureAwait(false);
        Assertions.NoError(published.Status, "publish with the two loggers attached");
        var entries = await Wait.Eventually(
            () => Task.FromResult(LabelledEntries(capture.Lines.Skip(mark).ToList())),
            found => found.First.Count > 0 && found.First.SequenceEqual(found.Second),
            "the same entries for both loggers of the live client",
            timeout: EntryTimeout).ConfigureAwait(false);
        Assert.That(entries.First.Count > 0, Is.True, "the live loggers wrote no entry for the publish");
    }

    [Test]
    public async Task LoggingLevels()
    {
        using var capture = ConsoleCapture.Start();
        LogLevels();

        // The sample prints the default level, and its client makes no request, so no entry of a lower level is written.
        Assert.That(capture.Lines.Contains("None"), Is.True, "the default log level of a new configuration is not None");
        // Pinned SDK finding: Pubnub.SetLogger (src/Api/PubnubApi/Pubnub.cs:1204) writes the configuration dump with
        // logger.Debug directly, without the level check, so a logger added to a Warn client still gets one DEBUG entry.
        // The pin fails when the SDK is fixed. Trace and Info entries are not written.
        Assert.That(capture.Lines.Count(line => line.StartsWith("TRACE ", StringComparison.Ordinal)
            || line.StartsWith("INFO ", StringComparison.Ordinal)), Is.EqualTo(0),
            "the sample's client wrote a Trace or Info entry at the Warn level");
        var setLoggerDump = capture.Lines.Where(line => line.StartsWith("DEBUG ", StringComparison.Ordinal)).ToList();
        Assert.That(setLoggerDump.Count, Is.EqualTo(1), "the sample wrote a different number of DEBUG entries than the SetLogger dump");
        Assert.That(setLoggerDump[0].StartsWith("DEBUG PubNub Create with configuration", StringComparison.Ordinal), Is.True,
            "the one DEBUG entry is not the SetLogger configuration dump");

        // The live copy at the Warn level: a successful publish writes no Trace, Debug or Info entry.
        var warnLive = DocsClients.Recording(Role.Open, configure: config => config.LogLevel = PubnubLogLevel.Warn);
        warnLive.SetLogger(new LevelLogger());
        var mark = capture.Lines.Count;
        var published = await warnLive.Publish()
            .Channel(Unique.Name("docs-logging-levels"))
            .ShouldStore(false)
            .Message("hello")
            .ExecuteAsync()
            .ConfigureAwait(false);
        Assertions.NoError(published.Status, "publish at the Warn log level");
        await Wait.SleepToProveAbsence(TimeSpan.FromSeconds(1)).ConfigureAwait(false);
        Assert.That(capture.Lines.Skip(mark).Any(IsLowLevelLine), Is.False,
            "a successful publish at the Warn level wrote a Trace, Debug or Info entry");

        // A deliberate failure: the publish key is refused, and the Warn and Error entries are written.
        var refusedLive = DocsClients.Recording(Role.Open, configure: config =>
        {
            config.LogLevel = PubnubLogLevel.Warn;
            config.PublishKey = "invalid-publish-key";
        });
        refusedLive.SetLogger(new LevelLogger());
        var failureMark = capture.Lines.Count;
        var refused = await refusedLive.Publish()
            .Channel(Unique.Name("docs-logging-refused"))
            .ShouldStore(false)
            .Message("hello")
            .ExecuteAsync()
            .ConfigureAwait(false);
        Assert.That(refused.Status.Error, Is.True, "the publish with the invalid key was not refused");
        // Pinned observation, not the draft claim: a refused publish at the Warn level writes no Warn or Error entry in this
        // SDK. The status is the only sign of the refusal. Absence is shown by a fixed wait, which the observation needs.
        await Wait.SleepToProveAbsence(TimeSpan.FromSeconds(3)).ConfigureAwait(false);
        var written = capture.Lines.Skip(failureMark)
            .Count(line => line.StartsWith("WARN ", StringComparison.Ordinal) || line.StartsWith("ERROR ", StringComparison.Ordinal));
        Assert.That(written, Is.EqualTo(0), "the refused publish wrote a Warn or Error entry at the Warn level");
    }

    private static bool IsLowLevelLine(string line)
    {
        return line.StartsWith("TRACE ", StringComparison.Ordinal)
            || line.StartsWith("DEBUG ", StringComparison.Ordinal)
            || line.StartsWith("INFO ", StringComparison.Ordinal);
    }
}
