using System;
using System.Collections.Generic;

namespace PubnubApi.DocsSnippets.Support;

/// <summary>
/// Every fixed name the live docs snippet tests touch. Data only.
/// The janitor cleans exactly the names listed here, on the keysets of each role, and never lists objects to find more.
/// The marker lint (rule R1) fails on a literal channel, channel group or user id in a snippet region when that literal
/// is not written in this file. Add a name here in the same change that adds the test that uses it.
/// Run-unique names (see <see cref="Unique"/>) cannot be listed, so the per-test cleanup removes them instead.
/// </summary>
public static class Resources
{
    /// <summary>The topic of the APNs device tokens. Set it together with the device tokens that are APNs tokens.</summary>
    public const string PushTopic = "myapptopic";

    /// <summary>The channel of the recorder smoke test.</summary>
    public const string SmokeChannel = "docs-snippets-smoke";

    /// <summary>The channel the preflight probes publish to and read from. The janitor cleans its history.</summary>
    public const string PreflightChannel = "docs-snippets-preflight";

    /// <summary>The channel the janitor probes to check that the application level grant is closed. It stores nothing.</summary>
    public const string JanitorProbeChannel = "docs-snippets-janitor-probe";

    /// <summary>The file channel the preflight lists files on.</summary>
    public const string FileChannel = "docs-snippets-files";

    /// <summary>The user id of the default support clients, and of the App Context probe.</summary>
    public const string DefaultUser = "docs-snippets-user";

    /// <summary>The push device the preflight adds a channel to, then removes. It is an FCM token.</summary>
    public const string PreflightPushDevice = "docs-snippets-preflight-device";

    /// <summary>Channels with history, presence occupants or metadata. A name with a star is a wildcard and is never cleaned.</summary>
    public static readonly IReadOnlyList<string> Channels = new[]
    {
        SmokeChannel,
        PreflightChannel,
        JanitorProbeChannel,
    };

    /// <summary>Channels that hold files. The janitor lists the files of these channels only.</summary>
    public static readonly IReadOnlyList<string> FileChannels = new[]
    {
        FileChannel,
    };

    /// <summary>Channel groups the tests create or use.</summary>
    public static readonly IReadOnlyList<string> ChannelGroups = Array.Empty<string>();

    /// <summary>App Context user ids and presence user ids. The default user ids of the support clients are listed here.</summary>
    public static readonly IReadOnlyList<string> Users = new[]
    {
        DefaultUser,
        "docs-snippets-server",
        "docs-snippets-observer",
    };

    /// <summary>Push device tokens. The first is an FCM token, the service takes any string for FCM.</summary>
    public static readonly IReadOnlyList<string> PushDevices = new[]
    {
        PreflightPushDevice,
    };

    /// <summary>DataSync object ids the tests create. The janitor removes them by id, never the classes.</summary>
    public static readonly DataSyncIds DataSync = new DataSyncIds(
        Relationships: Array.Empty<string>(),
        Memberships: Array.Empty<string>(),
        Entities: Array.Empty<string>(),
        Users: Array.Empty<string>(),
        Channels: Array.Empty<string>());

    /// <summary>The DataSync object ids, by kind. The janitor removes them in this order.</summary>
    /// <param name="Relationships">Relationship ids.</param>
    /// <param name="Memberships">Membership ids.</param>
    /// <param name="Entities">Entity ids.</param>
    /// <param name="Users">DataSync user ids.</param>
    /// <param name="Channels">DataSync channel ids.</param>
    public sealed record DataSyncIds(
        IReadOnlyList<string> Relationships,
        IReadOnlyList<string> Memberships,
        IReadOnlyList<string> Entities,
        IReadOnlyList<string> Users,
        IReadOnlyList<string> Channels);
}
