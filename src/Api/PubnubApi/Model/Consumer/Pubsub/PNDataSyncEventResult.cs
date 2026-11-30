namespace PubnubApi
{
    public class PNDataSyncEventResult
    {
        public string Version { get; internal set; } = ""; //e.g. "3.0"
        public string Event { get; internal set; } = ""; //values = create/update/delete
        public string Source { get; internal set; } = ""; //values = "data-sync"
        public string Type { get; internal set; } = ""; //values = entity/relationship
        public string ClassName { get; internal set; } = "";
        public int ClassVersion { get; internal set; }
        public string ClassLevel { get; internal set; } = ""; //values = Global/SubKey; distinguishes built-in classes from developer-defined ones of the same name
        public PNDataSyncEntityResult EntityData { get; internal set; } //Populated when Type = entity/user/channel (create/update)
        public PNDataSyncRelationshipResult RelationshipData { get; internal set; } //Populated when Type = relationship/membership (create/update)
        public string Id { get; internal set; } //Populated for delete events
        public string DeletedAt { get; internal set; } //Populated for delete events
        /// <summary>
        /// For relationship and membership delete events, the ID of the first entity that was part of the deleted
        /// relationship. For memberships this is the channel ID, matching <see cref="PNDataSyncRelationshipResult.EntityAId"/>
        /// in create and update events. Null for other events, or when the server doesn't send it.
        /// </summary>
        public string EntityAId { get; internal set; }
        /// <summary>
        /// For relationship and membership delete events, the ID of the second entity that was part of the deleted
        /// relationship. For memberships this is the user ID, matching <see cref="PNDataSyncRelationshipResult.EntityBId"/>
        /// in create and update events. Null for other events, or when the server doesn't send it.
        /// </summary>
        public string EntityBId { get; internal set; }
        public long Timestamp { get; internal set; }
        public string Channel { get; internal set; } = ""; //Subscribed channel
        public string Subscription { get; internal set; }
    }
}
