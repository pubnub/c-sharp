using System;
using System.IO;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading.Tasks;
using NUnit.Framework;

namespace PubnubApi.DocsSnippets.Support;

/// <summary>
/// Retries for setup and cleanup calls, where a transient failure is not what the test checks.
/// Never use them for sample code, for a call whose failure the test asserts, or for a non-idempotent create, except
/// through CreateWithRunUniqueId. A retried write may already have reached the service when its answer was lost.
/// Each retry prints one line through TestContext.Progress. The helpers never throw for an error status.
/// </summary>
public static class Retry
{
    private const int DefaultAttempts = 3;
    private static readonly TimeSpan DefaultBackoff = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// Calls until the result is not transient, or until the attempts run out, and returns the last result.
    /// A transient exception is retried too. A non-transient exception propagates. The backoff doubles after each retry.
    /// </summary>
    /// <param name="call">The call to repeat.</param>
    /// <param name="label">Names the call in the retry lines.</param>
    /// <param name="attempts">Total tries, default 3.</param>
    /// <param name="backoff">Pause before the first retry, default 500 ms.</param>
    public static async Task<PNResult<T>> Transient<T>(
        Func<Task<PNResult<T>>> call,
        string label,
        int attempts = DefaultAttempts,
        TimeSpan? backoff = null)
    {
        ValidateAttempts(attempts);
        var delay = backoff ?? DefaultBackoff;
        for (var attempt = 1; ; attempt++)
        {
            PNResult<T> result;
            try
            {
                result = await call().ConfigureAwait(false);
            }
            catch (Exception ex) when (IsTransient(ex) && attempt < attempts)
            {
                Progress(label, attempt, attempts, "exception " + ex.GetType().Name);
                await Task.Delay(BackoffFor(delay, attempt)).ConfigureAwait(false);
                continue;
            }

            if (IsTransient(result.Status) && attempt < attempts)
            {
                Progress(label, attempt, attempts, Describe(result.Status));
                await Task.Delay(BackoffFor(delay, attempt)).ConfigureAwait(false);
                continue;
            }

            return result;
        }
    }

    /// <summary>
    /// Runs an action until it completes, retrying only transient exceptions. Other exceptions propagate.
    /// </summary>
    /// <param name="action">The action to repeat.</param>
    /// <param name="label">Names the action in the retry lines.</param>
    /// <param name="attempts">Total tries, default 3.</param>
    /// <param name="backoff">Pause before the first retry, default 500 ms.</param>
    public static async Task Transient(
        Func<Task> action,
        string label,
        int attempts = DefaultAttempts,
        TimeSpan? backoff = null)
    {
        ValidateAttempts(attempts);
        var delay = backoff ?? DefaultBackoff;
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await action().ConfigureAwait(false);
                return;
            }
            catch (Exception ex) when (IsTransient(ex) && attempt < attempts)
            {
                Progress(label, attempt, attempts, "exception " + ex.GetType().Name);
                await Task.Delay(BackoffFor(delay, attempt)).ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// True only for an error with HTTP 429 or 5xx, or an error with status code 0 and a network, timeout or unknown category.
    /// Never true for a 4xx status or for a success.
    /// </summary>
    /// <param name="status">The status to classify, may be null.</param>
    public static bool IsTransient(PNStatus? status)
    {
        if (status == null || !status.Error)
        {
            return false;
        }

        if (status.StatusCode == 429 || (status.StatusCode >= 500 && status.StatusCode <= 599))
        {
            return true;
        }

        return status.StatusCode == 0
            && (status.Category == PNStatusCategory.PNNetworkIssuesCategory
                || status.Category == PNStatusCategory.PNTimeoutCategory
                || status.Category == PNStatusCategory.PNUnknownCategory);
    }

    /// <summary>
    /// True for an HTTP request, I/O, socket or timeout exception, and for a task cancellation that no token requested,
    /// also when one of them is an inner exception.
    /// </summary>
    /// <param name="ex">The exception to classify.</param>
    public static bool IsTransient(Exception ex)
    {
        for (var current = ex; current != null; current = current.InnerException)
        {
            switch (current)
            {
                case HttpRequestException:
                case IOException:
                case SocketException:
                case TimeoutException:
                    return true;
                case TaskCanceledException canceled when !canceled.CancellationToken.IsCancellationRequested:
                    return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Creates an object whose id nobody else can hold. A 409 on a retry means the first attempt was stored, so the object
    /// is read back. A 409 on the first attempt is returned as it is. Transient results and exceptions are retried.
    /// </summary>
    /// <param name="create">The create call.</param>
    /// <param name="readBack">Reads the object back, used after a 409 on a retry.</param>
    /// <param name="label">Names the call in the retry lines.</param>
    public static async Task<PNResult<T>> CreateWithRunUniqueId<T>(
        Func<Task<PNResult<T>>> create,
        Func<Task<PNResult<T>>> readBack,
        string label)
    {
        const int attempts = DefaultAttempts;
        var delay = DefaultBackoff;
        for (var attempt = 1; ; attempt++)
        {
            PNResult<T> result;
            try
            {
                result = await create().ConfigureAwait(false);
            }
            catch (Exception ex) when (IsTransient(ex) && attempt < attempts)
            {
                Progress(label, attempt, attempts, "exception " + ex.GetType().Name);
                await Task.Delay(BackoffFor(delay, attempt)).ConfigureAwait(false);
                continue;
            }

            if (attempt > 1 && IsConflict(result.Status))
            {
                return await readBack().ConfigureAwait(false);
            }

            if (IsTransient(result.Status) && attempt < attempts)
            {
                Progress(label, attempt, attempts, Describe(result.Status));
                await Task.Delay(BackoffFor(delay, attempt)).ConfigureAwait(false);
                continue;
            }

            return result;
        }
    }

    private static bool IsConflict(PNStatus? status)
    {
        return status != null && status.Error && status.StatusCode == 409;
    }

    private static string Describe(PNStatus? status)
    {
        return status == null ? "no status" : $"{status.Category} {status.StatusCode}";
    }

    private static TimeSpan BackoffFor(TimeSpan delay, int attempt)
    {
        return TimeSpan.FromTicks(delay.Ticks * (1L << (attempt - 1)));
    }

    private static void ValidateAttempts(int attempts)
    {
        if (attempts < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(attempts), "attempts must be at least 1");
        }
    }

    private static void Progress(string label, int attempt, int attempts, string after)
    {
        try
        {
            TestContext.Progress.WriteLine(
                Redact.Text($"retryTransient: {label}: attempt {attempt} of {attempts} after {after}"));
        }
        catch (Exception)
        {
            // Reporting must never fail a retry.
        }
    }
}
