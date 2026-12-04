using System.Collections.Generic;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Roster
{
    /// <summary>Several group and control commands arriving in one tick (a double click, a reentry after a load).</summary>
    public sealed class SameTickCommandTests
    {
        [Test]
        public void DisbandTwice_DisbandsOnceAndRejectsTheOther()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            var group = sim.CreateGroup(hero);

            Queue(sim, new DisbandGroupRequest { Group = group });
            Queue(sim, new DisbandGroupRequest { Group = group });
            sim.Tick();

            Assert.That(sim.EntityManager.Exists(group), Is.False);
            Assert.That(sim.EntityManager.GetComponentData<GroupMember>(hero).Group, Is.EqualTo(Entity.Null));
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
        }

        [Test]
        public void SendTwice_SendsOnceAndRejectsTheOther()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            var group = sim.CreateGroup(hero);

            Queue(sim, new SendGroupRequest { Group = group, LocationId = new ContentId("field") });
            Queue(sim, new SendGroupRequest { Group = group, LocationId = new ContentId("arena") });
            sim.Tick();

            // Requests for one group are handled by location id, so the smaller id wins whatever the click order.
            string expected = new ContentId("field").Value < new ContentId("arena").Value ? "field" : "arena";
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(sim.GetLocation(expected)));
            Assert.That(sim.EntityManager.GetSharedComponent<LocationId>(hero).Index, Is.EqualTo(sim.EntityManager.GetComponentData<Location>(sim.GetLocation(expected)).Index));
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
        }

        [Test]
        public void RecallTwice_RecallsOnceAndRejectsTheOther()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            var group = sim.CreateGroup(hero);
            sim.SendGroup(group, "arena");

            Queue(sim, new RecallGroupRequest { Group = group });
            Queue(sim, new RecallGroupRequest { Group = group });
            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(Entity.Null));
            Assert.That(sim.EntityManager.HasComponent<LocationId>(hero), Is.False);
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
        }

        [Test]
        public void SendToHub_Rejected()
        {
            using var sim = new SimTestWorld();
            var group = sim.CreateGroup(sim.Hire("a", "warrior"));

            sim.SendGroup(group, "hub");

            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(Entity.Null));
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
        }

        [Test]
        public void CompetingCreateRequests_OrderedByMemberIds([Values(false, true)] bool reversed)
        {
            using var sim = new SimTestWorld();
            var a = sim.Hire("a", "warrior");
            var b = sim.Hire("b", "warrior");
            var c = sim.Hire("c", "warrior");

            // Both want b; the request listing a (the smaller id) first wins, whichever entity was created first.
            var requests = new[] { new[] { b, c }, new[] { a, b } };
            if (reversed)
            {
                System.Array.Reverse(requests);
            }

            foreach (var members in requests)
            {
                QueueCreateGroup(sim, members);
            }

            sim.Tick();

            var group = sim.EntityManager.GetComponentData<GroupMember>(a).Group;
            Assert.That(group, Is.Not.EqualTo(Entity.Null));
            Assert.That(sim.EntityManager.GetComponentData<GroupMember>(b).Group, Is.EqualTo(group));
            Assert.That(sim.EntityManager.GetComponentData<GroupMember>(c).Group, Is.EqualTo(Entity.Null));
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
        }

        [Test]
        public void ControlModeTwice_SameResultWhateverTheOrder([Values(false, true)] bool reversed)
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            var modes = reversed ? new[] { ControlMode.Manual, ControlMode.Auto } : new[] { ControlMode.Auto, ControlMode.Manual };

            foreach (var mode in modes)
            {
                Queue(sim, new SetControlModeRequest { Character = hero, Mode = mode });
            }

            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<Control>(hero).Mode, Is.EqualTo(ControlMode.Manual), "requests are applied by content, the larger mode last");
        }

        [Test]
        public void Formation_NineMembersStandApart()
        {
            var content = new TestContent().Create();
            content.Locations.Add(new LocationDefinition { Key = "plaza", Size = new int2(20, 20), EntryPosition = new float2(10.5f, 10.5f) });
            using var sim = new SimTestWorld(content);
            sim.ActiveCharacterLimit = 9;
            var heroes = new List<Entity>();
            for (int i = 0; i < 9; i++)
            {
                heroes.Add(sim.Hire($"h{i}", "warrior"));
            }

            sim.SendGroup(sim.CreateGroup(heroes.ToArray()), "plaza");

            for (int i = 0; i < heroes.Count; i++)
            {
                for (int j = i + 1; j < heroes.Count; j++)
                {
                    float distance = math.distance(sim.LocalPosition(heroes[i]), sim.LocalPosition(heroes[j]));
                    Assert.That(distance, Is.GreaterThanOrEqualTo(0.6f - 1e-3f), $"members {i} and {j} overlap");
                }
            }
        }

        private void Queue<T>(SimTestWorld sim, T request) where T : unmanaged, IComponentData
        {
            var entity = sim.EntityManager.CreateEntity();
            sim.EntityManager.AddComponentData(entity, request);
        }

        private void QueueCreateGroup(SimTestWorld sim, Entity[] characters)
        {
            var request = sim.EntityManager.CreateEntity(typeof(CreateGroupRequest));
            var members = sim.EntityManager.AddBuffer<CreateGroupRequestMember>(request);
            foreach (var character in characters)
            {
                members.Add(new CreateGroupRequestMember { Character = character });
            }
        }
    }
}
