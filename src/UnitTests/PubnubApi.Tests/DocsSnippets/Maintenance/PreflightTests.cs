using System;
using System.Threading.Tasks;
using NUnit.Framework;
using PubnubApi.DocsSnippets.Support;

namespace PubnubApi.DocsSnippets.Maintenance;

/// <summary>
/// Runs the preflight alone, as `docs-snippets.sh preflight` does: the Admin API keyset checks when the admin key is set,
/// then the live probes of every role with keys. Not in the Live namespace, so the root setup fixture does not run these.
/// </summary>
[TestFixture]
public class PreflightTests
{
    [Test]
    public async Task PreflightProbesEveryFeatureOfTheRoles()
    {
        await Preflight.RunAsync(Enum.GetValues<Role>()).ConfigureAwait(false);
    }
}
