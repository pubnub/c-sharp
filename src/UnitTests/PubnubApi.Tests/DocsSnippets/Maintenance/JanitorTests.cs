using System;
using System.Threading.Tasks;
using NUnit.Framework;
using PubnubApi.DocsSnippets.Support;

namespace PubnubApi.DocsSnippets.Maintenance;

/// <summary>
/// Runs the janitor alone, as `docs-snippets.sh janitor` does: cleans the listed names on every role with keys, then waits
/// until the secured keysets refuse a client without a token. Not in the Live namespace, so the root setup fixture does not
/// run these tests.
/// </summary>
[TestFixture]
public class JanitorTests
{
    [Test]
    public async Task JanitorCleansTheListedNamesOnEveryRole()
    {
        var roles = Enum.GetValues<Role>();
        await Janitor.RunAsync(roles).ConfigureAwait(false);
        await Janitor.WaitGrantClosedAsync(roles).ConfigureAwait(false);
    }
}
