using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace PubnubApi.DocsSnippets.Support;

/// <summary>
/// Wraps the HTTP service that Pubnub builds by default and records every request with its outcome.
/// Responses and exceptions pass through unchanged.
/// </summary>
public sealed class RecordingHttpClientService : IHttpClientService
{
    private readonly object gate = new object();
    private readonly IHttpClientService inner;
    private readonly List<RecordedCall> calls = new List<RecordedCall>();
    private readonly List<Waiter> waiters = new List<Waiter>();

    /// <summary>Builds the inner service exactly as Pubnub does by default.</summary>
    public RecordingHttpClientService(PNConfiguration config)
    {
        inner = new HttpClientService(proxy: config.Proxy, enableHttp2: config.EnableHttp2);
    }

    /// <summary>Snapshot of every recorded call, oldest first.</summary>
    public IReadOnlyList<RecordedCall> Calls
    {
        get
        {
            lock (gate)
            {
                return calls.ToList();
            }
        }
    }

    /// <summary>Number of calls recorded so far. Pass it as sinceMark to WaitFor to ignore earlier calls.</summary>
    public int Mark()
    {
        lock (gate)
        {
            return calls.Count;
        }
    }

    /// <summary>
    /// Completes with the first call of the operation, at or after sinceMark, that matches.
    /// Calls already recorded count. Throws TimeoutException listing the calls seen since sinceMark.
    /// </summary>
    public Task<RecordedCall> WaitFor(PNOperationType operation, TimeSpan timeout, int sinceMark = 0, Func<RecordedCall, bool>? match = null)
    {
        var waiter = new Waiter(operation, sinceMark, match);
        lock (gate)
        {
            foreach (var call in calls)
            {
                if (waiter.Accepts(call))
                {
                    waiter.Finish(call);
                    return waiter.Completion.Task;
                }
            }

            waiters.Add(waiter);
            waiter.Deadline = new CancellationTokenSource(timeout);
            waiter.Deadline.Token.Register(() => Expire(waiter, timeout));
        }

        return waiter.Completion.Task;
    }

    /// <inheritdoc />
    public async Task<TransportResponse> DeleteRequest(TransportRequest transportRequest)
    {
        return await RecordAsync(transportRequest, "DELETE", inner.DeleteRequest).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<TransportResponse> GetRequest(TransportRequest transportRequest)
    {
        return await RecordAsync(transportRequest, "GET", inner.GetRequest).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<TransportResponse> PostRequest(TransportRequest transportRequest)
    {
        return await RecordAsync(transportRequest, "POST", inner.PostRequest).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<TransportResponse> PatchRequest(TransportRequest transportRequest)
    {
        return await RecordAsync(transportRequest, "PATCH", inner.PatchRequest).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<TransportResponse> PutRequest(TransportRequest transportRequest)
    {
        return await RecordAsync(transportRequest, "PUT", inner.PutRequest).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public void SetLogger(PubnubLogModule logger)
    {
        inner.SetLogger(logger);
    }

    private async Task<TransportResponse> RecordAsync(
        TransportRequest request,
        string verb,
        Func<TransportRequest, Task<TransportResponse>> send)
    {
        TransportResponse response;
        try
        {
            response = await send(request).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            Record(request, verb, 0, Redact.Text(ex.Message), false, false);
            throw;
        }

        Record(
            request,
            verb,
            response.StatusCode,
            response.Error == null ? null : Redact.Text(response.Error.Message),
            response.IsTimeOut,
            response.IsCancelled);
        return response;
    }

    private void Record(TransportRequest request, string verb, int statusCode, string? error, bool timedOut, bool cancelled)
    {
        lock (gate)
        {
            var method = string.IsNullOrEmpty(request.RequestType) ? verb : request.RequestType;
            var call = new RecordedCall(
                calls.Count,
                request.OperationType,
                method,
                PathOf(request.RequestUrl),
                statusCode,
                error,
                timedOut,
                cancelled,
                DateTimeOffset.UtcNow);
            calls.Add(call);
            NotifyWaiters(call);
        }
    }

    // Caller holds gate.
    private void NotifyWaiters(RecordedCall call)
    {
        for (var i = waiters.Count - 1; i >= 0; i--)
        {
            var waiter = waiters[i];
            if (!waiter.Accepts(call))
            {
                continue;
            }

            waiters.RemoveAt(i);
            waiter.Finish(call);
        }
    }

    private void Expire(Waiter waiter, TimeSpan timeout)
    {
        string message;
        lock (gate)
        {
            if (!waiters.Remove(waiter))
            {
                return;
            }

            var builder = new StringBuilder();
            builder.Append($"timed out after {timeout.TotalSeconds:0.#} s waiting for {waiter.Operation}.");
            var since = calls.Skip(waiter.SinceMark).ToList();
            if (since.Count == 0)
            {
                builder.Append(" No calls were recorded since call ").Append(waiter.SinceMark).Append('.');
            }
            else
            {
                builder.Append(" Calls since call ").Append(waiter.SinceMark).Append(':');
                foreach (var call in since)
                {
                    builder.Append($"\n  {call.Operation} {call.Method} {call.Path} status {call.StatusCode}");
                }
            }

            message = Redact.Text(builder.ToString());
        }

        waiter.Completion.TrySetException(new TimeoutException(message));
    }

    private static string PathOf(string? url)
    {
        if (string.IsNullOrEmpty(url))
        {
            return string.Empty;
        }

        string path;
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            path = uri.AbsolutePath;
        }
        else
        {
            var cut = url!.IndexOf('?');
            path = cut >= 0 ? url.Substring(0, cut) : url;
        }

        return Redact.Text(path);
    }

    private sealed class Waiter
    {
        public Waiter(PNOperationType operation, int sinceMark, Func<RecordedCall, bool>? match)
        {
            Operation = operation;
            SinceMark = sinceMark;
            Match = match;
            Completion = new TaskCompletionSource<RecordedCall>(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        public PNOperationType Operation { get; }

        public int SinceMark { get; }

        public Func<RecordedCall, bool>? Match { get; }

        public TaskCompletionSource<RecordedCall> Completion { get; }

        public CancellationTokenSource? Deadline { get; set; }

        public bool Accepts(RecordedCall call)
        {
            if (call.Index < SinceMark || call.Operation != Operation)
            {
                return false;
            }

            if (Match == null)
            {
                return true;
            }

            try
            {
                return Match(call);
            }
            catch (Exception)
            {
                // A failing matcher counts as no match, the wait then times out with the recorded calls.
                return false;
            }
        }

        public void Finish(RecordedCall call)
        {
            Completion.TrySetResult(call);
            Deadline?.Dispose();
        }
    }
}
