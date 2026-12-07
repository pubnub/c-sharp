using System;
using System.Threading.Tasks;
using NUnit.Framework;
using NUnit.Framework.Interfaces;
using PubnubApi.DocsSnippets.Support;

namespace PubnubApi.DocsSnippets.Live;

/// <summary>Base class of the live docs snippet test classes. Its teardown cleans up after every test.</summary>
public abstract class DocsSnippetTest
{
    /// <summary>
    /// Prints the captured console of a failed test, restores the console, leaves and runs the cleanups,
    /// then destroys the clients. Each step has its own try block, so one failure never skips the next.
    /// </summary>
    [TearDown]
    public async Task DocsSnippetTearDown()
    {
        var failed = TestContext.CurrentContext.Result.Outcome.Status == TestStatus.Failed;
        if (failed)
        {
            try
            {
                var captured = ConsoleCapture.LastCapturedText;
                if (!string.IsNullOrEmpty(captured))
                {
                    TestContext.Progress.WriteLine("captured console of the failed test:");
                    TestContext.Progress.WriteLine(ConsoleCapture.ReportText(captured));
                }
            }
            catch (Exception ex)
            {
                NoteFailure("could not print the captured console", ex);
            }
        }

        try
        {
            ConsoleCapture.RestoreAll();
        }
        catch (Exception ex)
        {
            NoteFailure("could not restore the console", ex);
        }

        try
        {
            await DocsClients.LeaveAllAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            NoteFailure("leaving the clients failed", ex);
        }

        try
        {
            await Cleanup.RunAllAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            NoteFailure("the cleanups failed", ex);
        }

        try
        {
            DocsClients.DestroyAll();
        }
        catch (Exception ex)
        {
            NoteFailure("destroying the clients failed", ex);
        }
    }

    private static void NoteFailure(string what, Exception ex)
    {
        try
        {
            var message = Redact.Text(ex.Message).Replace('\r', ' ').Replace('\n', ' ');
            TestContext.Progress.WriteLine($"docs snippets teardown: {what}: {message}");
        }
        catch (Exception)
        {
            // Reporting must never fail a teardown.
        }
    }
}
