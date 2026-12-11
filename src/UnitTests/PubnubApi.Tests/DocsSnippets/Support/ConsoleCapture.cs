using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace PubnubApi.DocsSnippets.Support;

/// <summary>
/// Captures Console.Out while a sample runs. Only one capture can be active. Dispose restores the previous writer.
/// </summary>
public sealed class ConsoleCapture : IDisposable
{
    private const int MaxReportLength = 4000;

    private static readonly object activeGate = new object();
    private static ConsoleCapture? active;
    private static string? lastText;

    private readonly object sync = new object();
    private readonly StringBuilder text = new StringBuilder();
    private readonly StringBuilder pending = new StringBuilder();
    private readonly List<string> completeLines = new List<string>();
    private readonly List<LineWaiter> waiters = new List<LineWaiter>();
    private readonly TextWriter previous;
    private readonly CaptureWriter writer;
    private bool disposed;

    private ConsoleCapture(TextWriter previous)
    {
        this.previous = previous;
        writer = new CaptureWriter(this);
    }

    /// <summary>Starts capturing Console.Out. Throws when another capture is still active.</summary>
    public static ConsoleCapture Start()
    {
        lock (activeGate)
        {
            if (active != null)
            {
                throw new InvalidOperationException("a console capture is already active");
            }

            var capture = new ConsoleCapture(Console.Out);
            Console.SetOut(capture.writer);
            active = capture;
            return capture;
        }
    }

    /// <summary>Everything written so far.</summary>
    public string Text
    {
        get
        {
            lock (sync)
            {
                return text.ToString();
            }
        }
    }

    /// <summary>Complete lines written so far.</summary>
    public IReadOnlyList<string> Lines
    {
        get
        {
            lock (sync)
            {
                return new List<string>(completeLines);
            }
        }
    }

    /// <summary>
    /// Completes with the first line, already written or written later, that matches.
    /// On timeout throws TimeoutException with the redacted captured text (the last 4000 characters).
    /// </summary>
    public Task<string> WaitForLine(Func<string, bool> match, TimeSpan timeout)
    {
        var waiter = new LineWaiter(match);
        lock (sync)
        {
            foreach (var line in completeLines)
            {
                if (match(line))
                {
                    waiter.Completion.TrySetResult(line);
                    return waiter.Completion.Task;
                }
            }

            waiters.Add(waiter);
            waiter.Deadline = new CancellationTokenSource(timeout);
            waiter.Deadline.Token.Register(() => Expire(waiter, timeout));
        }

        return waiter.Completion.Task;
    }

    /// <summary>Restores the previous Console.Out writer. Safe to call more than once.</summary>
    public void Dispose()
    {
        lock (activeGate)
        {
            if (disposed)
            {
                return;
            }

            disposed = true;
            lastText = Text;
            Console.SetOut(previous);
            if (ReferenceEquals(active, this))
            {
                active = null;
            }
        }
    }

    /// <summary>Restores the original writer if a capture is still active. Idempotent.</summary>
    internal static void RestoreAll()
    {
        ConsoleCapture? current;
        lock (activeGate)
        {
            current = active;
        }

        current?.Dispose();
    }

    /// <summary>The text of the active capture, or of the most recent one. For failure output.</summary>
    internal static string? LastCapturedText
    {
        get
        {
            lock (activeGate)
            {
                return active != null ? active.Text : lastText;
            }
        }
    }

    /// <summary>Redacts a captured text and keeps its last 4000 characters, for a report.</summary>
    internal static string ReportText(string? captured)
    {
        var redacted = Redact.Text(captured);
        return redacted.Length <= MaxReportLength
            ? redacted
            : redacted.Substring(redacted.Length - MaxReportLength);
    }

    private void Append(string chunk)
    {
        lock (sync)
        {
            foreach (var ch in chunk)
            {
                text.Append(ch);
                if (ch != '\n')
                {
                    pending.Append(ch);
                    continue;
                }

                var line = pending.ToString().TrimEnd('\r');
                pending.Clear();
                completeLines.Add(line);
                NotifyWaiters(line);
            }
        }
    }

    // Caller holds sync.
    private void NotifyWaiters(string line)
    {
        for (var i = waiters.Count - 1; i >= 0; i--)
        {
            var waiter = waiters[i];
            bool matched;
            try
            {
                matched = waiter.Match(line);
            }
            catch (Exception ex)
            {
                waiters.RemoveAt(i);
                waiter.Deadline?.Dispose();
                waiter.Completion.TrySetException(ex);
                continue;
            }

            if (!matched)
            {
                continue;
            }

            waiters.RemoveAt(i);
            waiter.Deadline?.Dispose();
            waiter.Completion.TrySetResult(line);
        }
    }

    private void Expire(LineWaiter waiter, TimeSpan timeout)
    {
        string captured;
        lock (sync)
        {
            if (!waiters.Remove(waiter))
            {
                return;
            }

            captured = text.ToString();
        }

        var message = $"timed out after {timeout.TotalSeconds:0.#} s waiting for a console line. Captured output:\n"
            + ReportText(captured);
        waiter.Completion.TrySetException(new TimeoutException(message));
    }

    private sealed class LineWaiter
    {
        public LineWaiter(Func<string, bool> match)
        {
            Match = match;
            Completion = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        public Func<string, bool> Match { get; }

        public TaskCompletionSource<string> Completion { get; }

        public CancellationTokenSource? Deadline { get; set; }
    }

    private sealed class CaptureWriter : TextWriter
    {
        private readonly ConsoleCapture owner;

        public CaptureWriter(ConsoleCapture owner)
        {
            this.owner = owner;
        }

        public override System.Text.Encoding Encoding => System.Text.Encoding.UTF8;

        public override void Write(char value)
        {
            owner.Append(value.ToString());
        }

        public override void Write(string? value)
        {
            if (!string.IsNullOrEmpty(value))
            {
                owner.Append(value!);
            }
        }

        public override void Write(char[] buffer, int index, int count)
        {
            owner.Append(new string(buffer, index, count));
        }
    }
}
