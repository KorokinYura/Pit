using System.Linq;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.Roster
{
    /// <summary>A character that dies stays in its group as fallen until it rejoins (Yura, 2026-12-05).</summary>
    public sealed class FallenTests
    {
        [Test]
        public void Death_KeepsMembershipAndFallsToHub()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var heroes = SendParty(sim, "arena", "a", "b");
            var group = GroupOf(sim, heroes[0]);

            Kill(sim, heroes[0]);

            var entities = sim.EntityManager;
            Assert.That(entities.HasComponent<LocalTransform>(heroes[0]), Is.False, "no longer a unit");
            Assert.That(entities.GetComponentData<GroupMember>(heroes[0]).Group, Is.EqualTo(group));
            Assert.That(Members(sim, group), Is.EqualTo(heroes));
            Assert.That(entities.IsComponentEnabled<Fallen>(heroes[0]), Is.True);
            Assert.That(entities.GetComponentData<Fallen>(heroes[0]).Tick, Is.EqualTo(sim.CurrentTick), "the tick it died in");
            Assert.That(entities.IsComponentEnabled<Fallen>(heroes[1]), Is.False);
            Assert.That(entities.GetComponentData<Group>(group).Location, Is.EqualTo(sim.GetLocation("arena")), "b still lives there");
        }

        [Test]
        public void LastLivingMemberDies_WholeGroupInHub_NoneFallen()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var heroes = SendParty(sim, "arena", "a", "b");
            var group = GroupOf(sim, heroes[0]);
            Kill(sim, heroes[0]);
            // An effect that lowered b's MaxHp ends with its death: the next send gives the real full health.
            sim.EntityManager.GetBuffer<StatModifier>(heroes[1]).Add(new StatModifier { Stat = StatType.MaxHp, Flat = -50, SourceEffectId = new ContentId("battle_cry_fx") });
            sim.EntityManager.SetComponentEnabled<StatsDirty>(heroes[1], true);
            sim.Tick();

            Kill(sim, heroes[1]);

            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(Entity.Null));
            Assert.That(Members(sim, group), Is.EqualTo(heroes));
            foreach (var hero in heroes)
            {
                Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.False);
                Assert.That(sim.EntityManager.GetComponentData<GroupMember>(hero).Group, Is.EqualTo(group));
            }

            sim.SendGroup(group, "arena");

            foreach (var hero in heroes)
            {
                Assert.That(sim.EntityManager.HasComponent<LocalTransform>(hero), Is.True);
                Assert.That(sim.EntityManager.GetComponentData<Health>(hero).Current, Is.EqualTo(100));
            }
        }

        [Test]
        public void LastTwoLivingDieInOneTick_WholeGroupInHub_NoneFallen()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var heroes = SendParty(sim, "arena", "a", "b", "c");
            var group = GroupOf(sim, heroes[0]);
            Kill(sim, heroes[0]);

            RequestDamage(sim, heroes[1], 1000);
            RequestDamage(sim, heroes[2], 1000);
            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(Entity.Null));
            Assert.That(Members(sim, group), Is.EqualTo(heroes));
            foreach (var hero in heroes)
            {
                Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.False);
                Assert.That(sim.EntityManager.HasComponent<LocalTransform>(hero), Is.False);
            }
        }

        /// <summary>
        /// The rejoin plays back in the command group, before damage and death outcomes of the same tick, so the rejoined
        /// member is a living unit when the last other member dies: the group stays and only the dead one falls.
        /// </summary>
        [Test]
        public void Rejoin_InTheTickTheLastLivingMemberDies_GroupStaysWithTheRejoined()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var heroes = SendParty(sim, "arena", "a", "b");
            var group = GroupOf(sim, heroes[0]);
            Kill(sim, heroes[0]);

            RequestDamage(sim, heroes[1], 1000);
            sim.Rejoin(group);

            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(0));
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(sim.GetLocation("arena")));
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(heroes[0]), Is.False);
            Assert.That(sim.EntityManager.HasComponent<LocalTransform>(heroes[0]), Is.True);
            Assert.That(sim.EntityManager.GetComponentData<Health>(heroes[0]).Current, Is.EqualTo(100));
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(heroes[1]), Is.True);
            Assert.That(sim.EntityManager.HasComponent<LocalTransform>(heroes[1]), Is.False);
        }

        [Test]
        public void Rejoin_PlacesFallenAtEntryWithFullHealth()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var heroes = SendParty(sim, "arena", "a", "b", "c");
            var group = GroupOf(sim, heroes[0]);
            sim.Teleport(heroes[2], new float2(6.5f, 6.5f));
            sim.EntityManager.SetComponentData(heroes[2], new Health { Current = 40 });
            sim.Tick();
            var livingPosition = sim.LocalPosition(heroes[2]);
            RequestDamage(sim, heroes[0], 1000);
            RequestDamage(sim, heroes[1], 1000);
            sim.Tick();

            sim.Rejoin(group);

            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(0));
            AssertNear(sim.LocalPosition(heroes[0]), new float2(1.5f, 1.5f));
            AssertNear(sim.LocalPosition(heroes[1]), new float2(0.7f, 1.5f));
            for (int i = 0; i < 2; i++)
            {
                Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(heroes[i]), Is.False);
                Assert.That(sim.EntityManager.GetComponentData<Health>(heroes[i]).Current, Is.EqualTo(100));
                Assert.That(sim.EntityManager.IsComponentEnabled<Dead>(heroes[i]), Is.False);
                Assert.That(sim.EntityManager.GetSharedComponent<Pit.Sim.Locations.LocationId>(heroes[i]).Index, Is.EqualTo(2));
            }

            AssertNear(sim.LocalPosition(heroes[2]), livingPosition);
            Assert.That(sim.EntityManager.GetComponentData<Health>(heroes[2]).Current, Is.EqualTo(40), "living members are untouched");
        }

        [Test]
        public void Rejoin_GroupInHub_Rejected()
        {
            using var sim = new SimTestWorld();
            var group = sim.CreateGroup(sim.Hire("a", "warrior"));

            sim.Rejoin(group);

            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
        }

        [Test]
        public void Rejoin_NoFallenMember_Rejected()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var heroes = SendParty(sim, "arena", "a");

            sim.Rejoin(GroupOf(sim, heroes[0]));

            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
        }

        [Test]
        public void Rejoin_TwiceInOneTick_SecondRejected()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var heroes = SendParty(sim, "arena", "a", "b");
            var group = GroupOf(sim, heroes[0]);
            Kill(sim, heroes[0]);
            var extra = sim.EntityManager.CreateEntity();
            sim.EntityManager.AddComponentData(extra, new RejoinGroupRequest { Group = group });

            sim.Rejoin(group);

            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(heroes[0]), Is.False);
            Assert.That(sim.EntityManager.HasComponent<LocalTransform>(heroes[0]), Is.True);
        }

        [Test]
        public void Rejoin_BeforeDelay_Rejected_AfterIt_OnlyMembersPastTheDelay()
        {
            using var sim = new SimTestWorld();
            var config = sim.GetSingleton<SimConfig>();
            config.RejoinDelayTicks = 5;
            sim.SetSingleton(config);
            sim.DisableDecisions();
            var heroes = SendParty(sim, "arena", "a", "b", "c");
            var group = GroupOf(sim, heroes[0]);
            Kill(sim, heroes[0]);
            sim.Tick(2);
            Kill(sim, heroes[1]);

            // a fell 4 ticks before this request is handled, b 1.
            sim.Rejoin(group);

            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(heroes[0]), Is.True);
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(heroes[1]), Is.True);

            sim.Rejoin(group);

            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(0));
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(heroes[0]), Is.False);
            Assert.That(sim.EntityManager.HasComponent<LocalTransform>(heroes[0]), Is.True);
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(heroes[1]), Is.True, "b fell too recently");
            Assert.That(sim.EntityManager.HasComponent<LocalTransform>(heroes[1]), Is.False);
        }

        [Test]
        public void Recall_ClearsFallen()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var heroes = SendParty(sim, "arena", "a", "b");
            var group = GroupOf(sim, heroes[0]);
            Kill(sim, heroes[0]);

            sim.Recall(group);

            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(Entity.Null));
            Assert.That(Members(sim, group), Is.EqualTo(heroes));
            foreach (var hero in heroes)
            {
                Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.False);
                Assert.That(sim.EntityManager.HasComponent<LocalTransform>(hero), Is.False);
            }

            sim.SendGroup(group, "arena");

            Assert.That(heroes.All(hero => sim.EntityManager.HasComponent<LocalTransform>(hero)), Is.True, "the whole group goes out again");
        }

        [Test]
        public void Disband_GroupInLocationWithFallen_Rejected()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var heroes = SendParty(sim, "arena", "a", "b");
            var group = GroupOf(sim, heroes[0]);
            Kill(sim, heroes[0]);

            sim.Disband(group);

            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
            Assert.That(sim.EntityManager.Exists(group), Is.True);
            Assert.That(sim.EntityManager.GetComponentData<GroupMember>(heroes[0]).Group, Is.EqualTo(group));
        }

        [Test]
        public void CreateGroup_WithFallenCharacter_Rejected()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var heroes = SendParty(sim, "arena", "a", "b");
            var group = GroupOf(sim, heroes[0]);
            Kill(sim, heroes[0]);

            var other = sim.CreateGroup(heroes[0]);

            Assert.That(other, Is.EqualTo(Entity.Null));
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
            Assert.That(sim.EntityManager.GetComponentData<GroupMember>(heroes[0]).Group, Is.EqualTo(group));
        }

        [Test]
        public void FallenCharacter_CountsTowardTheActiveLimit()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var heroes = SendParty(sim, "arena", "a", "b");
            sim.ActiveCharacterLimit = 2;
            Kill(sim, heroes[0]);

            var other = sim.CreateGroup(sim.Hire("c", "warrior"));

            Assert.That(other, Is.EqualTo(Entity.Null));
        }

        [Test]
        public void ManualOrder_ToFallenCharacter_Rejected()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var heroes = SendParty(sim, "arena", "a", "b");
            var group = GroupOf(sim, heroes[0]);
            sim.Observe(group);
            sim.SetControlMode(heroes[0], ControlMode.Manual);
            Kill(sim, heroes[0]);

            var request = sim.EntityManager.CreateEntity();
            sim.EntityManager.AddComponentData(request, new ManualMoveRequest { Character = heroes[0], Position = new float2(3f, 3f) });
            sim.Tick();

            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
        }

        /// <summary>A fallen character is in the hub: it may take items from the stash like any character there.</summary>
        [Test]
        public void FallenCharacter_TakesItemsInTheHub()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var heroes = SendParty(sim, "arena", "a", "b");
            Kill(sim, heroes[0]);
            sim.Put(sim.InventoryOf(sim.Stash), 0, "rat_tail", 3);

            sim.MoveItem(sim.InventoryOf(sim.Stash), 0, sim.InventoryOf(heroes[0]), 0);

            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(0));
            Assert.That(sim.SeenStack(sim.InventoryOf(heroes[0]), 0).Count, Is.EqualTo(3));
            sim.MoveItem(sim.InventoryOf(sim.Stash), 0, sim.InventoryOf(heroes[1]), 0);
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1), "b is still out in the arena");
        }

        /// <summary>Hires warriors with the given names in order, groups them and sends the group to the location.</summary>
        private Entity[] SendParty(SimTestWorld sim, string locationKey, params string[] names)
        {
            var heroes = names.Select(name => sim.Hire(name, "warrior")).ToArray();
            sim.SendGroup(sim.CreateGroup(heroes), locationKey);
            return heroes;
        }

        private Entity GroupOf(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.GetComponentData<GroupMember>(character).Group;
        }

        private Entity[] Members(SimTestWorld sim, Entity group)
        {
            return sim.EntityManager.GetBuffer<GroupMemberEntry>(group).AsNativeArray().ToArray().Select(member => member.Character).ToArray();
        }

        private void Kill(SimTestWorld sim, Entity unit)
        {
            RequestDamage(sim, unit, 1000);
            sim.Tick();
        }

        private void RequestDamage(SimTestWorld sim, Entity target, int amount)
        {
            var request = sim.EntityManager.CreateEntity();
            sim.EntityManager.AddComponentData(request, new DamageRequest { Target = target, Amount = amount });
        }

        private void AssertNear(float2 actual, float2 expected)
        {
            Assert.That(math.distance(actual, expected), Is.LessThan(0.01f), $"{actual} is not near {expected}");
        }
    }
}
