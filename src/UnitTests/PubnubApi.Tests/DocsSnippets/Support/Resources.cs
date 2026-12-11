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

    /// <summary>The channel of the publish and subscribe docs samples. Its history is cleaned by the janitor.</summary>
    public const string MyChannel = "my_channel";

    /// <summary>The channel the publish with metadata sample stores its message on.</summary>
    public const string SuchChannel = "suchChannel";

    /// <summary>The channel the store for hours sample publishes to.</summary>
    public const string CoolChannel = "coolChannel";

    /// <summary>The user id the docs samples put in their own configuration. The janitor removes its presence and metadata.</summary>
    public const string SampleUser = "myUniqueUserId";

    /// <summary>The channel the fire sample publishes to. Fire is neither stored nor delivered to subscribers.</summary>
    public const string FireChannel = "my-channel";

    /// <summary>The channel the signal sample publishes to.</summary>
    public const string SignalChannel = "foo";

    /// <summary>The channel of the entity and new subscription samples.</summary>
    public const string ChannelName = "channelName";

    /// <summary>A channel of the subscription set samples.</summary>
    public const string Channel1 = "channel1";

    /// <summary>A channel of the subscription set samples.</summary>
    public const string Channel2 = "channel2";

    /// <summary>A channel group of the subscription set samples.</summary>
    public const string ChannelGroup1 = "channel_group_1";

    /// <summary>A channel group of the subscription set samples.</summary>
    public const string ChannelGroup2 = "channel_group_2";

    /// <summary>The second channel of the listener sample.</summary>
    public const string First = "first";

    /// <summary>A channel of the multiple channel samples.</summary>
    public const string MyChannel1 = "my_channel1";

    /// <summary>A channel of the multiple channel samples.</summary>
    public const string MyChannel2 = "my_channel2";

    /// <summary>The channel of the presence state sample.</summary>
    public const string AwesomeChannel = "awesomeChannel";

    /// <summary>The channel group of the presence state sample.</summary>
    public const string AwesomeChannelGroup = "awesomeChannelGroup";

    /// <summary>A channel of the channel group samples.</summary>
    public const string Ch1 = "ch1";

    /// <summary>A channel of the channel group samples.</summary>
    public const string Ch2 = "ch2";

    /// <summary>A channel of the unsubscribe samples.</summary>
    public const string Ch3 = "ch3";

    /// <summary>A channel group of the channel group samples.</summary>
    public const string Cg1 = "cg1";

    /// <summary>A channel group of the channel group samples.</summary>
    public const string Cg2 = "cg2";

    /// <summary>A channel group of the unsubscribe samples.</summary>
    public const string Cg3 = "cg3";

    /// <summary>The channel group of the entity sample. Its channel member receives the messages the test publishes.</summary>
    public const string ChannelGroupName = "channelGroupName";

    /// <summary>The channel a test puts into the channel group of the entity sample.</summary>
    public const string ChannelGroupMember = "channelGroupMember";

    /// <summary>The channel of the App Context entity sample. The test writes its metadata from another client.</summary>
    public const string ChannelMetadataId = "channelMetadata";

    /// <summary>A wildcard subscription. A name with a star is never cleaned, so it is not in Channels.</summary>
    public const string WildcardChannel = "foo.*";

    /// <summary>A concrete channel under the wildcard subscription.</summary>
    public const string WildcardMember = "foo.bar";

    /// <summary>The user id of the App Context entity sample. The test writes its metadata from another client.</summary>
    public const string UserMetadataId = "userMetadata";

    /// <summary>The DataSync product the DataSync samples read, update and delete. The janitor removes it by id.</summary>
    public const string SneakerProduct = "product-sneaker-42";

    // Presence
    /// <summary>The second channel of the here now sample.</summary>
    public const string CoolChannel2 = "coolChannel2";

    /// <summary>The channel the where now tests subscribe to. The janitor cleans its presence.</summary>
    public const string WhereNowChannel = "docs-snippets-where-now";

    /// <summary>The user id that holds presence and state in the presence tests. The janitor removes its presence.</summary>
    public const string PresenceOccupant = "docs-snippets-occupant";

    /// <summary>The user id of the get presence state sample.</summary>
    public const string SuchUuid = "suchUUID";

    /// <summary>The user id of the where now sample for another user.</summary>
    public const string SomeOtherUuid = "some-other-uuid";

    // ChannelGroup
    /// <summary>The third channel of the channel group samples.</summary>
    public const string Channel3 = "channel3";

    /// <summary>A channel of the remove from channel group sample.</summary>
    public const string Son = "son";

    /// <summary>A channel that stays in the family channel group after the remove sample.</summary>
    public const string Daughter = "daughter";

    /// <summary>The channel group of the add to channel group sample.</summary>
    public const string MyChannelGroup = "myChannelGroup";

    /// <summary>The channel group of the remove and delete samples.</summary>
    public const string Family = "family";

    // Push
    /// <summary>The FCM device of the push samples. The janitor removes its registrations on the FCM gateway.</summary>
    public const string GoogleDevice = "googleDevice";

    /// <summary>The APNs device of the push samples. The test removes its APNs registrations, because the janitor cleans APNs only for token shaped ids.</summary>
    public const string AppleDevice = "appleDevice";

    // MessageActions
    /// <summary>The user id of the remove message action sample.</summary>
    public const string MyTestUuid = "mytestuuid";
    // AccessManager
    /// <summary>The presence channel of the v2 grant sample. The test that grants it revokes the grant itself.</summary>
    public const string MyChannelPresence = "my_channel-pnpres";

    /// <summary>The uuid of the v2 grant sample with an auth key. The janitor removes its metadata.</summary>
    public const string MyUuid = "my_uuid";
    // Storage
    /// <summary>The channel the history, delete and paging samples read and delete from. The janitor cleans its history.</summary>
    public const string HistoryChannel = "history_channel";

    /// <summary>The first channel of the message count samples. The tests store a message on it before the count.</summary>
    public const string MessageCountChannel = "message_count_channel";

    /// <summary>The second channel of the multiple channel message count sample.</summary>
    public const string MessageCountChannel2 = "message_count_channel2";
    // DataSync
    /// <summary>The DataSync user the user samples and the membership samples use. The janitor removes it by id.</summary>
    public const string SneakerUser = "user-alice";

    /// <summary>The DataSync user that owns the product in the relationship samples. The janitor removes it by id.</summary>
    public const string SneakerSeller = "seller-bob";

    /// <summary>The DataSync channel the channel and membership samples use. The janitor removes it by id.</summary>
    public const string SummerChannel = "channel-summer-sale";

    /// <summary>The membership of the user and the channel. The janitor removes it by id.</summary>
    public const string AliceMembership = "membership-alice-summer-sale";

    /// <summary>The relationship of the seller and the product. The janitor removes it by id.</summary>
    public const string BobRelationship = "rel-bob-owns-sneaker-42";

    /// <summary>The admin projection channel of the product. The projection sample subscribes to it.</summary>
    public const string SneakerAdminProjection = "__admin__product-sneaker-42";

    /// <summary>The product with a dotted id that the admin projection wildcard sample creates. The janitor removes it by id.</summary>
    public const string SneakerWildcardProduct = "product.sneaker.43";

    /// <summary>The admin projection wildcard the wildcard sample subscribes to. A name with a star is never cleaned.</summary>
    public const string SneakerAdminWildcard = "__admin__product.*";

    // AppContext
    /// <summary>The user id the App Context samples write and read, with its memberships. The janitor removes its metadata and memberships.</summary>
    public const string SampleMyUuid = "my-uuid";

    /// <summary>The user id the remove channel members sample removes from a channel. The janitor removes its metadata.</summary>
    public const string SampleYourUuid = "your-uuid";

    /// <summary>The user id the remove memberships sample removes channels from. The janitor removes its memberships.</summary>
    public const string SamplePlainUuid = "uuid";

    /// <summary>The channel the App Context samples write, read and remove members from. The janitor removes its metadata and members.</summary>
    public const string SampleMyChannel = "my-channel";

    /// <summary>The channel the remove channel metadata sample names. It is not the channel the set sample writes.</summary>
    public const string SampleMyChannelNoDash = "mychannel";

    /// <summary>The second channel of the remove memberships sample. The janitor removes its metadata.</summary>
    public const string SampleYourChannel = "your-channel";

    /// <summary>The channel of the iterative update sample. The janitor removes its metadata.</summary>
    public const string SampleTeamChannel = "team.red";

    /// <summary>A channel the manage memberships sample removes from the user's memberships.</summary>
    public const string SampleCh4 = "ch4";

    // AccessManager
    /// <summary>The channel of the new Access Manager samples. Without a token the service refuses publishes to it.</summary>
    public const string SecureChannel = "secure-channel";

    /// <summary>Alice's room in the set token sample. The janitor removes its history.</summary>
    public const string RoomAlice = "room-alice";

    /// <summary>Bob's room in the set token sample. The janitor removes its history.</summary>
    public const string RoomBob = "room-bob";
    // Messaging
    /// <summary>The second channel of the here now channel group sample. The janitor cleans its presence.</summary>
    public const string HereNowChannel2 = "my_channel_2";

    /// <summary>The channel group of the here now channel group sample. The janitor deletes it.</summary>
    public const string HereNowGroup = "my_group";

    /// <summary>The channel name of the publish error sample that is empty, so the SDK refuses it before any request.</summary>
    public const string EmptyChannel = "";

    /// <summary>The APNs device token of the push samples. It is made up and has the shape of a real token, 64 hex characters.</summary>
    public const string AppleDeviceToken = "22715d97d7e63e44253a85ae35f3c102ad78f37732e782a59e4b18ef3232ce2a";

    /// <summary>Channels with history, presence occupants or metadata. A name with a star is a wildcard and is never cleaned.</summary>
    public static readonly IReadOnlyList<string> Channels = new[]
    {
        SmokeChannel,
        PreflightChannel,
        JanitorProbeChannel,
        MyChannel,
        SuchChannel,
        CoolChannel,
        FireChannel,
        SignalChannel,
        ChannelName,
        Channel1,
        Channel2,
        First,
        MyChannel1,
        MyChannel2,
        AwesomeChannel,
        Ch1,
        Ch2,
        Ch3,
        ChannelGroupMember,
        ChannelMetadataId,
        WildcardMember,
        SneakerProduct,
        // Presence
        CoolChannel2,
        WhereNowChannel,
        // ChannelGroup
        Channel3,
        Son,
        Daughter,
        // Storage
        HistoryChannel,
        MessageCountChannel,
        MessageCountChannel2,
        // DataSync
        SneakerAdminProjection,
        // AppContext
        SampleMyChannel,
        SampleMyChannelNoDash,
        SampleYourChannel,
        SampleTeamChannel,
        // AccessManager
        SecureChannel,
        RoomAlice,
        RoomBob,
        // Messaging
        HereNowChannel2,
    };

    /// <summary>Channels that hold files. The janitor lists the files of these channels only.</summary>
    public static readonly IReadOnlyList<string> FileChannels = new[]
    {
        FileChannel,
        // Files
        MyChannel,
    };

    /// <summary>Channel groups the tests create or use. The janitor deletes them.</summary>
    public static readonly IReadOnlyList<string> ChannelGroups = new[]
    {
        ChannelGroup1,
        ChannelGroup2,
        ChannelGroupName,
        AwesomeChannelGroup,
        Cg1,
        Cg2,
        Cg3,
        // ChannelGroup
        MyChannelGroup,
        Family,
        // Messaging
        HereNowGroup,
    };

    /// <summary>App Context user ids and presence user ids. The default user ids of the support clients are listed here.</summary>
    public static readonly IReadOnlyList<string> Users = new[]
    {
        DefaultUser,
        "docs-snippets-server",
        "docs-snippets-observer",
        SampleUser,
        UserMetadataId,
        // Presence
        PresenceOccupant,
        SuchUuid,
        SomeOtherUuid,
        // MessageActions
        MyTestUuid,
        // AccessManager
        MyUuid,
        // AppContext
        SampleMyUuid,
        SampleYourUuid,
        SamplePlainUuid,
    };

    /// <summary>Push device tokens. The first is an FCM token, the service takes any string for FCM.</summary>
    public static readonly IReadOnlyList<string> PushDevices = new[]
    {
        PreflightPushDevice,
        // Push
        GoogleDevice,
        AppleDevice,
        // Messaging
        AppleDeviceToken,
    };

    /// <summary>DataSync object ids the tests create. The janitor removes them by id, never the classes.</summary>
    public static readonly DataSyncIds DataSync = new DataSyncIds(
        Relationships: new[] { BobRelationship },
        Memberships: new[] { AliceMembership },
        Entities: new[] { SneakerProduct, SneakerWildcardProduct },
        Users: new[] { SneakerUser, SneakerSeller },
        Channels: new[] { SummerChannel });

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
