using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using NUnit.Framework;
using PubnubApi.DocsSnippets.Maintenance;
using PubnubApi.DocsSnippets.Support;

namespace PubnubApi.DocsSnippets.Live;

/// <summary>
/// Root setup of the live docs snippet tests: checks the roles, runs the janitor and preflight.
/// The janitor runs again after the run, and a failure there prints a banner without failing the run.
/// </summary>
[SetUpFixture]
public sealed class DocsSnippetsSetUpFixture
{
    private IReadOnlyCollection<Role> roles = Array.Empty<Role>();
    private IReadOnlyCollection<Role> maintenanceRoles = Array.Empty<Role>();

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        TestContext.Progress.WriteLine(Env.RoleReport());

        roles = RequiredRoles();
        maintenanceRoles = MaintenanceRolesOf(roles);
        var missing = roles.Where(role => !Env.HasRole(role)).Select(RoleName).ToList();
        if (missing.Count > 0)
        {
            Assert.Fail("missing roles, set their key names: " + string.Join(", ", missing));
        }

        if (Env.Switch("LIVE_JANITOR", true))
        {
            await Janitor.RunAsync(maintenanceRoles).ConfigureAwait(false);
            await Janitor.WaitGrantClosedAsync(maintenanceRoles).ConfigureAwait(false);
        }

        if (Env.Switch("LIVE_PREFLIGHT", true))
        {
            await Preflight.RunAsync(maintenanceRoles).ConfigureAwait(false);
        }
    }

    [OneTimeTearDown]
    public async Task OneTimeTearDown()
    {
        if (!Env.Switch("LIVE_JANITOR", true))
        {
            return;
        }

        try
        {
            await Janitor.RunAsync(maintenanceRoles).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            var message = Redact.Text(ex.Message).Replace('\r', ' ').Replace('\n', ' ');
            TestContext.Progress.WriteLine("!!!!! JANITOR FAILED AFTER THE RUN: " + message + " !!!!!");
        }
    }

    private static IReadOnlyCollection<Role> RequiredRoles()
    {
        var group = Env.Get("LIVE_GROUP");
        if (!string.IsNullOrEmpty(group))
        {
            return RolesOfGroup(group!);
        }

        if (!string.IsNullOrEmpty(Env.Get("LIVE_FILTER")))
        {
            return Array.Empty<Role>();
        }

        return new[] { Role.Open, Role.Pam, Role.DataSync };
    }

    /// <summary>
    /// The roles the janitor and the preflight act on. A filtered run (LIVE_FILTER set, LIVE_GROUP not set) requires no
    /// role, but still resets and checks every role whose keys are set. Other runs use the required roles.
    /// </summary>
    private static IReadOnlyCollection<Role> MaintenanceRolesOf(IReadOnlyCollection<Role> required)
    {
        if (!string.IsNullOrEmpty(Env.Get("LIVE_FILTER")) && string.IsNullOrEmpty(Env.Get("LIVE_GROUP")))
        {
            return Enum.GetValues<Role>().Where(Env.HasRole).ToList();
        }

        return required;
    }

    private static IReadOnlyCollection<Role> RolesOfGroup(string group)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "groups.json");
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        foreach (var item in document.RootElement.GetProperty("groups").EnumerateArray())
        {
            if (item.GetProperty("name").GetString() != group)
            {
                continue;
            }

            var result = new List<Role>();
            foreach (var name in item.GetProperty("roles").EnumerateArray())
            {
                if (!Enum.TryParse<Role>(name.GetString(), ignoreCase: true, out var role))
                {
                    throw new InvalidOperationException($"groups.json: unknown role in group {group}");
                }

                result.Add(role);
            }

            return result;
        }

        throw new InvalidOperationException($"unknown group: {group}");
    }

    private static string RoleName(Role role) => role.ToString().ToLowerInvariant();
}
