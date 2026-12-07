using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Threading.Tasks;

namespace PubnubApi.DocsSnippets.Support;

/// <summary>
/// Polling waits for the live tests. A probe returns a value, and an accept predicate decides whether that value is the
/// expected one. The waits never take NUnit assertions as their check: a failed assertion inside a callback is recorded on
/// the test even when the exception is caught. The test asserts on the returned value afterwards.
/// Every timeout names the wait and says what the last try saw. All timeout messages go through Redact.Text.
/// </summary>
public static class Wait
{
    /// <summary>Longest wait for a presence read or a presence state change.</summary>
    public static readonly TimeSpan PresenceTimeout = TimeSpan.FromSeconds(45);

    /// <summary>Longest wait for a presence event.</summary>
    public static readonly TimeSpan PresenceEventTimeout = TimeSpan.FromSeconds(30);

    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan DefaultEventuallyInterval = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan DefaultSettledInterval = TimeSpan.FromMilliseconds(750);

    /// <summary>
    /// Calls the probe until accept returns true for its value, then returns that value. A probe that throws counts as a
    /// failed try, and its exception is kept as the inner exception of the timeout. Default timeout 15 s, interval 500 ms.
    /// </summary>
    /// <param name="probe">The read to repeat.</param>
    /// <param name="accept">Returns true for the expected value.</param>
    /// <param name="label">Names the wait in the timeout message.</param>
    /// <param name="timeout">Longest total wait.</param>
    /// <param name="interval">Pause between tries.</param>
    /// <param name="describe">Optional text about what the test expects, added to the timeout message.</param>
    /// <exception cref="TimeoutException">No try was accepted before the timeout.</exception>
    public static async Task<T> Eventually<T>(
        Func<Task<T>> probe,
        Func<T, bool> accept,
        string label,
        TimeSpan? timeout = null,
        TimeSpan? interval = null,
        Func<string>? describe = null)
    {
        var limit = timeout ?? DefaultTimeout;
        var pause = interval ?? DefaultEventuallyInterval;
        var clock = Stopwatch.StartNew();
        Exception? lastError = null;
        string? lastValue = null;
        var lastWasError = false;

        while (true)
        {
            try
            {
                var value = await probe().ConfigureAwait(false);
                if (accept(value))
                {
                    return value;
                }

                lastValue = DescribeValue(value);
                lastWasError = false;
            }
            catch (Exception ex)
            {
                lastError = ex;
                lastWasError = true;
            }

            if (clock.Elapsed >= limit)
            {
                var detail = lastWasError
                    ? "last probe error: " + lastError?.Message
                    : "last value: " + lastValue;
                throw TimedOut("eventually", label, limit, detail, lastError, describe);
            }

            await Task.Delay(pause).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Polls a condition until it returns true. Same rules as the generic overload: a throwing condition counts as a failed try.
    /// </summary>
    /// <param name="condition">Returns true when the expected state holds.</param>
    /// <param name="label">Names the wait in the timeout message.</param>
    /// <param name="timeout">Longest total wait, default 15 s.</param>
    /// <param name="interval">Pause between tries, default 500 ms.</param>
    /// <param name="describe">Optional text about what the test expects, added to the timeout message.</param>
    /// <exception cref="TimeoutException">The condition did not return true before the timeout.</exception>
    public static async Task Eventually(
        Func<Task<bool>> condition,
        string label,
        TimeSpan? timeout = null,
        TimeSpan? interval = null,
        Func<string>? describe = null)
    {
        await Eventually(condition, passed => passed, label, timeout, interval, describe).ConfigureAwait(false);
    }

    /// <summary>
    /// Polls until the accept predicate returns true for <paramref name="consecutive"/> probes in a row, then returns the
    /// value of the last of them. A rejected probe or a throwing probe resets the count. Use it before an exact assertion
    /// on state that replicas may not agree on yet. Defaults: 3 passes, 750 ms apart, 15 s.
    /// </summary>
    /// <param name="probe">The read to repeat.</param>
    /// <param name="accept">Returns true when the value is the expected one.</param>
    /// <param name="label">Names the wait in the timeout message.</param>
    /// <param name="consecutive">Accepted probes needed in a row.</param>
    /// <param name="interval">Pause between tries.</param>
    /// <param name="timeout">Longest total wait.</param>
    /// <param name="describe">Optional text about what the test expects, added to the timeout message.</param>
    /// <exception cref="TimeoutException">Fewer than the required consecutive passes before the timeout.</exception>
    public static async Task<T> Settled<T>(
        Func<Task<T>> probe,
        Func<T, bool> accept,
        string label,
        int consecutive = 3,
        TimeSpan? interval = null,
        TimeSpan? timeout = null,
        Func<string>? describe = null)
    {
        if (consecutive < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(consecutive), "consecutive must be at least 1");
        }

        var limit = timeout ?? DefaultTimeout;
        var pause = interval ?? DefaultSettledInterval;
        var clock = Stopwatch.StartNew();
        var passes = 0;
        Exception? lastError = null;
        string? lastValue = null;
        var lastWasError = false;

        while (true)
        {
            try
            {
                var value = await probe().ConfigureAwait(false);
                lastValue = DescribeValue(value);
                lastWasError = false;
                if (accept(value))
                {
                    passes++;
                    if (passes >= consecutive)
                    {
                        return value;
                    }
                }
                else
                {
                    passes = 0;
                }
            }
            catch (Exception ex)
            {
                passes = 0;
                lastError = ex;
                lastWasError = true;
            }

            if (clock.Elapsed >= limit)
            {
                var detail = $"reached {passes} of {consecutive} consecutive passes, "
                    + (lastWasError ? "last probe error: " + lastError?.Message : "last value: " + lastValue);
                throw TimedOut("settled", label, limit, detail, lastError, describe);
            }

            await Task.Delay(pause).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Waits for a fixed time. Only use it to prove that something did not arrive, or that a call is still pending.
    /// A fixed sleep never proves consistency, so do not use it to wait for a state to appear.
    /// </summary>
    /// <param name="duration">How long to wait.</param>
    public static Task SleepToProveAbsence(TimeSpan duration)
    {
        return Task.Delay(duration);
    }

    private static string DescribeValue<T>(T value)
    {
        return value is null ? "null" : value.ToString() ?? "null";
    }

    private static string DescribeCallback(Func<string>? describe)
    {
        if (describe == null)
        {
            return string.Empty;
        }

        try
        {
            return describe() ?? string.Empty;
        }
        catch (Exception ex)
        {
            return "describe failed: " + ex.Message;
        }
    }

    private static TimeoutException TimedOut(
        string kind,
        string label,
        TimeSpan limit,
        string? detail,
        Exception? inner,
        Func<string>? describe)
    {
        var parts = new List<string>
        {
            $"{kind} ({label}) timed out after {limit.TotalSeconds.ToString("0.#", CultureInfo.InvariantCulture)} s",
        };

        if (!string.IsNullOrEmpty(detail))
        {
            parts.Add(detail!);
        }

        var described = DescribeCallback(describe);
        if (!string.IsNullOrEmpty(described))
        {
            parts.Add(described);
        }

        return new TimeoutException(Redact.Text(string.Join(". ", parts)), inner);
    }
}
