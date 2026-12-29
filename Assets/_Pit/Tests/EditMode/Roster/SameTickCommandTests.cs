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

            sim.Queue(new DisbandGroupRequest { Group = group });
            sim.Queue(new DisbandGroupRequest { Group = group });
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

            sim.Queue(new SendGroupRequest { Group = group, LocationId = new ContentId("field") });
            sim.Queue(new SendGroupRequest { Group = group, LocationId = new ContentId("arena") });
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

            sim.Queue(new RecallGroupRequest { Group = group });
            sim.Queue(new RecallGroupRequest { Group = group });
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
                sim.Queue(new SetControlModeRequest { Character = hero, Mode = mode });
            }

            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<Control>(hero).Mode, Is.EqualTo(ControlMode.Manual), "requests are applied by content, the larger mode last");
        }

        [Test]
        public void ManualMoveTwice_SameResultWhateverTheOrder([Values(false, true)] bool reversed)
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), "arena");
            sim.SetControlMode(hero, ControlMode.Manual);
            sim.Observe(sim.EntityManager.GetComponentData<GroupMember>(hero).Group);
            var near = sim.ToWorld("arena", new float2(1.5f, 6.5f));
            var far = sim.ToWorld("arena", new float2(6.5f, 1.5f));

            foreach (var position in reversed ? new[] { far, near } : new[] { near, far })
            {
                sim.Queue(new ManualMoveRequest { Character = hero, Position = position });
            }

            sim.Tick();

            var order = sim.EntityManager.GetComponentData<ManualOrder>(hero);
            Assert.That(order.Kind, Is.EqualTo(ManualOrderKind.Move));
            Assert.That(order.Position, Is.EqualTo(far), "requests are applied by content, the larger position last");
        }

        [Test]
        public void ManualFollowTwice_SameResultWhateverTheOrder([Values(false, true)] bool reversed)
        {
            using var sim = new SimTestWorld();
            var (hero, first, second) = OrderedTrio(sim);

            foreach (var ally in reversed ? new[] { second, first } : new[] { first, second })
            {
                sim.Queue(new ManualFollowRequest { Character = hero, Ally = ally });
            }

            sim.Tick();

            var order = sim.EntityManager.GetComponentData<ManualOrder>(hero);
            Assert.That((order.Kind, order.Target), Is.EqualTo((ManualOrderKind.Follow, second)), "the ally hired later has the larger PersistentId");
        }

        /// <summary>Of several kinds in one tick the approach stays, then the attack, then the follow order, whatever came first.</summary>
        [Test]
        public void ManualOrdersOfSeveralKinds_MoveThenFollowThenAttackThenApproach([Values(ManualOrderKind.Follow, ManualOrderKind.Attack, ManualOrderKind.Approach)] ManualOrderKind lastKind, [Values] bool reversed)
        {
            var npcs = new NpcContent();
            using var sim = new SimTestWorld(npcs.Create());
            var (hero, ally, _) = OrderedTrio(sim);
            var guard = npcs.Find(sim);
            var rat = sim.SpawnEnemy("rat", "arena", new float2(8.5f, 8.5f));
            var orders = new List<System.Action>
            {
                () => sim.Queue(new ManualMoveRequest { Character = hero, Position = sim.ToWorld("arena", new float2(1.5f, 6.5f)) }),
                () => sim.Queue(new ManualFollowRequest { Character = hero, Ally = ally }),
            };
            if (lastKind != ManualOrderKind.Follow)
            {
                orders.Add(() => sim.Queue(new ManualAttackRequest { Character = hero, Target = rat }));
            }

            if (lastKind == ManualOrderKind.Approach)
            {
                orders.Add(() => sim.Queue(new ManualApproachRequest { Character = hero, Target = guard }));
            }

            if (reversed)
            {
                orders.Reverse();
            }

            orders.ForEach(order => order());
            sim.Tick();

            var last = sim.EntityManager.GetComponentData<ManualOrder>(hero);
            Assert.That((last.Kind, last.Target, last.IsHoldingPlace), Is.EqualTo(lastKind switch
            {
                ManualOrderKind.Follow => (lastKind, ally, true),
                ManualOrderKind.Attack => (lastKind, rat, false),
                _ => (lastKind, guard, true),
            }));
        }

        [Test]
        public void ObserveTwice_SameResultWhateverTheOrder([Values(false, true)] bool reversed)
        {
            using var sim = new SimTestWorld();
            var first = sim.CreateGroup(sim.Hire("a", "warrior"));
            var second = sim.CreateGroup(sim.Hire("b", "warrior"));

            foreach (var group in reversed ? new[] { second, first } : new[] { first, second })
            {
                sim.Queue(new ObserveGroupRequest { Group = group });
            }

            sim.Tick();

            Assert.That(sim.GetSingleton<ObservedGroup>().Group, Is.EqualTo(second), "the group created later has the larger PersistentId");
        }

        /// <summary>
        /// A full formation on open ground, and one at an entry next to the map corner, where spots off the map are
        /// skipped instead of being moved onto a cell next to a member already standing there.
        /// </summary>
        [Test]
        public void Formation_MembersStandApart([Values("plaza", "arena")] string locationKey)
        {
            var content = new TestContent().Create();
            content.Locations.Add(new LocationDefinition { Key = "plaza", Size = new int2(20, 20), EntryPosition = new float2(10.5f, 10.5f) });
            using var sim = new SimTestWorld(content);
            var heroes = new List<Entity>();
            for (int i = 0; i < 12; i++)
            {
                heroes.Add(sim.Hire($"h{i}", "warrior"));
            }

            // The limit singleton exists once the first tick has run.
            sim.ActiveCharacterLimit = heroes.Count;
            sim.SendGroup(sim.CreateGroup(heroes.ToArray()), locationKey);

            Assert.That(sim.EntityManager.GetComponentData<Group>(sim.EntityManager.GetComponentData<GroupMember>(heroes[0]).Group).Location, Is.EqualTo(sim.GetLocation(locationKey)));
            for (int i = 0; i < heroes.Count; i++)
            {
                for (int j = i + 1; j < heroes.Count; j++)
                {
                    float distance = math.distance(sim.LocalPosition(heroes[i]), sim.LocalPosition(heroes[j]));
                    Assert.That(distance, Is.GreaterThanOrEqualTo(0.6f - 1e-3f), $"members {i} and {j} overlap");
                }
            }
        }

        /// <summary>A watched group in the arena, the first of it under manual control.</summary>
        private (Entity Hero, Entity First, Entity Second) OrderedTrio(SimTestWorld sim)
        {
            var hero = sim.Hire("a", "warrior");
            var first = sim.Hire("b", "warrior");
            var second = sim.Hire("c", "warrior");
            var group = sim.CreateGroup(hero, first, second);
            sim.SendGroup(group, "arena");
            sim.Observe(group);
            sim.SetControlMode(hero, ControlMode.Manual);
            return (hero, first, second);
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
