using System;
using System.Globalization;
using System.Linq;
using NUnit.Framework;

namespace PubnubApi.DocsSnippets.Support;

/// <summary>
/// Shared checks for the docs snippet tests. Messages name the check and the operation, and carry redacted text only.
/// Call them from the test body, never from inside a wait callback.
/// </summary>
public static class Assertions
{
    private static readonly string[] DefaultErrorMarkers = { "error", "exception", "failed" };

    /// <summary>Asserts that a status is present and has no error. The message carries the category, status code and redacted error text.</summary>
    /// <param name="status">The status to check, may be null.</param>
    /// <param name="what">Names the operation in the message.</param>
    public static void NoError(PNStatus? status, string what)
    {
        Assert.That(status, Is.Not.Null, $"{what}: no status was returned");
        Assert.That(
            status!.Error,
            Is.False,
            $"{what} failed: category {status.Category}, status {status.StatusCode}, {Redact.Text(status.ErrorData?.Information)}");
    }

    /// <summary>Asserts that a timetoken is a 17 digit number, the PubNub format in 100 nanosecond units.</summary>
    /// <param name="timetoken">The timetoken to check.</param>
    /// <param name="what">Names the operation in the message.</param>
    public static void Timetoken(long timetoken, string what)
    {
        var text = timetoken.ToString(CultureInfo.InvariantCulture);
        var seventeenDigits = text.Length == 17 && text.All(ch => ch >= '0' && ch <= '9');
        Assert.That(seventeenDigits, Is.True, $"{what}: timetoken is not a 17 digit number");
    }

    /// <summary>Asserts that a recorded request was answered with 200 to 299, without a transport error and without a timeout.</summary>
    /// <param name="call">The recorded request.</param>
    /// <param name="what">Names the request in the message.</param>
    public static void RecordedOk(RecordedCall call, string what)
    {
        var detail = $"{call.Operation} {call.Method} {call.Path} status {call.StatusCode}";
        var successful = call.StatusCode >= 200 && call.StatusCode <= 299;
        Assert.That(successful, Is.True, $"{what}: the request was not answered with 2xx ({detail})");
        Assert.That(call.Error == null, Is.True, $"{what}: the request had a transport error ({detail}): {Redact.Text(call.Error)}");
        Assert.That(call.TimedOut, Is.False, $"{what}: the request timed out ({detail})");
    }

    /// <summary>
    /// Asserts that no captured console line contains an error marker, compared case-insensitively.
    /// With no markers the defaults are "error", "exception" and "failed".
    /// </summary>
    /// <param name="capture">The console capture of the sample.</param>
    /// <param name="errorMarkers">Text that marks an error line.</param>
    public static void NoErrorPrinted(ConsoleCapture capture, params string[] errorMarkers)
    {
        var markers = errorMarkers.Length == 0 ? DefaultErrorMarkers : errorMarkers;
        foreach (var line in capture.Lines)
        {
            foreach (var marker in markers)
            {
                if (line.Contains(marker, StringComparison.OrdinalIgnoreCase))
                {
                    Assert.Fail($"the console printed a line with the error marker '{marker}': {Redact.Text(line)}");
                }
            }
        }
    }
}
