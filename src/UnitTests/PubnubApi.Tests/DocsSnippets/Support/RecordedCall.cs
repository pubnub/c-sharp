namespace PubnubApi.DocsSnippets.Support;

/// <summary>One HTTP request made by a client built by DocsClients, with its outcome.</summary>
/// <param name="Path">The request path without scheme, host and query, passed through Redact.Text.</param>
/// <param name="Error">The redacted transport error message, or null.</param>
public sealed record RecordedCall(
    int Index,
    PNOperationType Operation,
    string Method,
    string Path,
    int StatusCode,
    string? Error,
    bool TimedOut,
    bool Cancelled,
    DateTimeOffset At);
