using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace PubnubApi.DocsSnippets.Support;

/// <summary>
/// Collects the lines the SDK writes through System.Diagnostics.Trace while a test runs. The SDK sends its debug output
/// there, not to Console.Out, so ConsoleCapture does not see it. Attach adds the listener to the trace listeners, and
/// disposing it removes the listener again. Each line is recorded with its text as written, without the line break.
/// </summary>
public sealed class DebugOutputListener : System.Diagnostics.TraceListener
{
    private readonly object gate = new object();
    private readonly List<string> lines = new List<string>();
    private readonly StringBuilder pending = new StringBuilder();

    private DebugOutputListener()
    {
    }

    /// <summary>Adds a listener to the trace listeners. Disposing it removes the listener again.</summary>
    public static DebugOutputListener Attach()
    {
        var listener = new DebugOutputListener();
        System.Diagnostics.Trace.Listeners.Add(listener);
        return listener;
    }

    /// <summary>A copy of the complete lines written so far.</summary>
    public IReadOnlyList<string> Lines
    {
        get
        {
            lock (gate)
            {
                return lines.ToList();
            }
        }
    }

    /// <summary>Holds a partial line until its line break arrives.</summary>
    public override void Write(string? message)
    {
        lock (gate)
        {
            pending.Append(message);
        }
    }

    /// <summary>Completes the pending line with the message and records it.</summary>
    public override void WriteLine(string? message)
    {
        lock (gate)
        {
            pending.Append(message);
            lines.Add(pending.ToString());
            pending.Clear();
        }
    }

    /// <summary>Removes the listener from the trace listeners.</summary>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            System.Diagnostics.Trace.Listeners.Remove(this);
        }

        base.Dispose(disposing);
    }
}
