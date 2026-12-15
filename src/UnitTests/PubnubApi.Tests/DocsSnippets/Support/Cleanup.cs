using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;

namespace PubnubApi.DocsSnippets.Support;

/// <summary>
/// Cleanup steps a test registers while it runs. They run newest first in the test teardown,
/// before the clients are destroyed. A 404 is silent, other failures print one line and never fail the test.
/// </summary>
public static class Cleanup
{
    private static readonly object gate = new object();
    private static readonly List<Step> steps = new List<Step>();

    /// <summary>Registers a cleanup that returns the status of its call.</summary>
    public static void AfterTest(string label, Func<Task<PNStatus?>> run)
    {
        lock (gate)
        {
            steps.Add(new Step(label, run));
        }
    }

    /// <summary>Registers a cleanup that only needs to complete.</summary>
    public static void AfterTest(string label, Func<Task> run)
    {
        AfterTest(label, async () =>
        {
            await run().ConfigureAwait(false);
            return (PNStatus?)null;
        });
    }

    internal static async Task RunAllAsync()
    {
        List<Step> batch;
        lock (gate)
        {
            batch = new List<Step>(steps);
            steps.Clear();
        }

        for (var i = batch.Count - 1; i >= 0; i--)
        {
            var step = batch[i];
            try
            {
                var status = await step.Run().ConfigureAwait(false);
                if (status != null && status.Error && status.StatusCode != 404)
                {
                    Report(step.Label, status.ErrorData?.Information ?? $"status {status.StatusCode}");
                }
            }
            catch (Exception ex)
            {
                Report(step.Label, ex.Message);
            }
        }
    }

    private static void Report(string label, string message)
    {
        try
        {
            var oneLine = Redact.Text(message).Replace('\r', ' ').Replace('\n', ' ');
            TestContext.Progress.WriteLine($"cleanup failed: {label}: {oneLine}");
        }
        catch (Exception)
        {
            // Reporting must never fail a test or a teardown.
        }
    }

    private sealed record Step(string Label, Func<Task<PNStatus?>> Run);
}
