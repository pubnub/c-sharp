using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using PubnubApi;

namespace PubnubApi.Tests.DataSync
{
    [TestFixture]
    public class WhenDataSyncDeleteEventIsParsed
    {
        // Subscribe responses are deserialized without date parsing, so timestamps stay ISO strings.
        private static readonly JsonSerializerSettings payloadSettings =
            new JsonSerializerSettings { DateParseHandling = DateParseHandling.None };

        private EventDeserializer deserializer;

        [SetUp]
        public void Init()
        {
            var config = new PNConfiguration(new UserId("ds-parse-test"));
            deserializer = new EventDeserializer(new NewtonsoftJsonDotNet(config));
        }

        private PNDataSyncEventResult Parse(string channel, string payloadJson)
        {
            var jsonFields = new Dictionary<string, object>
            {
                { "payload", JsonConvert.DeserializeObject<JObject>(payloadJson, payloadSettings) },
                { "publishTimetoken", 17960439927409285L },
                { "channel", channel },
                { "channelGroup", "" }
            };
            return deserializer.Deserialize<PNDataSyncEventResult>(jsonFields);
        }

        [Test]
        public void ThenMembershipDeleteShouldExposeChannelAndUserIds()
        {
            var result = Parse("general", @"{
                ""version"": ""1.0"",
                ""metadata"": { ""event"": ""delete"", ""source"": ""data-sync"", ""type"": ""membership"",
                                ""className"": ""Membership"", ""classLevel"": ""Global"", ""classVersion"": 1 },
                ""data"": { ""id"": ""general__alice"", ""deletedAt"": ""2026-11-30T13:06:32.178308Z"",
                            ""channelId"": ""general"", ""userId"": ""alice"" }
            }");

            Assert.That(result, Is.Not.Null);
            Assert.That(result.Event, Is.EqualTo("delete"));
            Assert.That(result.Type, Is.EqualTo("membership"));
            Assert.That(result.Id, Is.EqualTo("general__alice"));
            Assert.That(result.DeletedAt, Is.EqualTo("2026-11-30T13:06:32.178308Z"));
            Assert.That(result.EntityAId, Is.EqualTo("general"));
            Assert.That(result.EntityBId, Is.EqualTo("alice"));
            Assert.That(result.RelationshipData, Is.Null);
        }

        [Test]
        public void ThenRelationshipDeleteShouldExposeEntityIds()
        {
            var result = Parse("vehicle-1", @"{
                ""version"": ""1.0"",
                ""metadata"": { ""event"": ""delete"", ""source"": ""data-sync"", ""type"": ""relationship"",
                                ""className"": ""ownership"", ""classLevel"": ""SubKey"", ""classVersion"": 1 },
                ""data"": { ""id"": ""rel-1"", ""deletedAt"": ""2026-11-30T13:06:32.178308Z"",
                            ""entityAId"": ""vehicle-1"", ""entityBId"": ""owner-1"" }
            }");

            Assert.That(result, Is.Not.Null);
            Assert.That(result.Id, Is.EqualTo("rel-1"));
            Assert.That(result.EntityAId, Is.EqualTo("vehicle-1"));
            Assert.That(result.EntityBId, Is.EqualTo("owner-1"));
            Assert.That(result.RelationshipData, Is.Null);
        }

        [Test]
        public void ThenMembershipDeleteWithoutEntityIdsShouldLeaveThemNull()
        {
            var result = Parse("general", @"{
                ""version"": ""1.0"",
                ""metadata"": { ""event"": ""delete"", ""source"": ""data-sync"", ""type"": ""membership"",
                                ""className"": ""Membership"", ""classLevel"": ""Global"", ""classVersion"": 1 },
                ""data"": { ""id"": ""general__alice"", ""deletedAt"": ""2026-08-13T16:05:15.029431Z"" }
            }");

            Assert.That(result, Is.Not.Null);
            Assert.That(result.Id, Is.EqualTo("general__alice"));
            Assert.That(result.DeletedAt, Is.EqualTo("2026-08-13T16:05:15.029431Z"));
            Assert.That(result.EntityAId, Is.Null);
            Assert.That(result.EntityBId, Is.Null);
        }

        [Test]
        public void ThenEntityDeleteShouldNotSetEntityIds()
        {
            var result = Parse("vehicle-1", @"{
                ""version"": ""1.0"",
                ""metadata"": { ""event"": ""delete"", ""source"": ""data-sync"", ""type"": ""entity"",
                                ""className"": ""vehicle"", ""classLevel"": ""SubKey"", ""classVersion"": 1 },
                ""data"": { ""id"": ""vehicle-1"", ""deletedAt"": ""2026-11-30T13:06:32.178308Z"" }
            }");

            Assert.That(result, Is.Not.Null);
            Assert.That(result.Id, Is.EqualTo("vehicle-1"));
            Assert.That(result.EntityAId, Is.Null);
            Assert.That(result.EntityBId, Is.Null);
        }
    }
}
