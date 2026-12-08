using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;

namespace Pit.Tests.Roster
{
    /// <summary>
    /// A dead character's body lies where it died, in its location, until Rejoin or Recall removes it (Yura, 2026-12-07,
    /// 2026-12-08); a wiped group lies there too, every member with a body, until Recall (Yura, 2026-12-08).
    /// </summary>
    public sealed class BodyTests
    {
        [Test]
        public void Death_WithLivingGroupmate_BodyWhereItDied()
        {
            using var sim = new SimTestWorld(decisions: false);
            var heroes = SendParty(sim, "arena", "a", "b");
            sim.Teleport(heroes[0], new float2(5.5f, 4.5f));
            sim.Tick();
            var deathPosition = sim.EntityManager.GetComponentData<LocalTransform>(heroes[0]).Position;

            Kill(sim, heroes[0]);

            var bodies = sim.Bodies();
            Assert.That(bodies.Length, Is.EqualTo(1));
            var body = bodies[0];
            Assert.That(sim.EntityManager.GetComponentData<FallenBody>(body).Character, Is.EqualTo(heroes[0]));
            Assert.That(sim.EntityManager.GetComponentData<Fallen>(heroes[0]).Body, Is.EqualTo(body));
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(heroes[0]), Is.True);
            Assert.That(sim.EntityManager.GetSharedComponent<LocationId>(body).Index, Is.EqualTo(IndexOf(sim, "arena")));
            float3 bodyPosition = sim.EntityManager.GetComponentData<LocalTransform>(body).Position;
            Assert.That(math.distance(bodyPosition, deathPosition), Is.LessThan(0.01f), $"{bodyPosition} is not where it died, {deathPosition}");
            sim.AssertNoBodyLeaks();
        }

        [Test]
        public void Body_IsNoUnit_NotTargeted_NoCollider()
        {
            using var sim = new SimTestWorld(decisions: false);
            var heroes = SendParty(sim, "arena", "a", "b");
            var spot = new float2(5.5f, 5.5f);
            sim.Teleport(heroes[0], spot);
            sim.Teleport(heroes[1], new float2(1.5f, 8.5f));
            sim.Tick();
            Kill(sim, heroes[0]);
            var body = sim.Bodies()[0];

            Assert.That(sim.EntityManager.HasComponent<PhysicsCollider>(body), Is.False);
            Assert.That(sim.EntityManager.HasComponent<Team>(body), Is.False, "not a unit");
            Assert.That(sim.EntityManager.HasComponent<Health>(body), Is.False);
            Assert.That(sim.EntityManager.HasComponent<PersistentId>(body), Is.False, "not saved");

            sim.OrderMove(heroes[1], spot);
            sim.Tick(40);
            Assert.That(math.distance(sim.LocalPosition(heroes[1]), spot), Is.LessThan(0.15f), "b stands on the body's spot");

            sim.EnableSystem<EnemyDecisionSystem>();
            var rat = sim.SpawnEnemy("rat", "arena", spot + new float2(0.6f, 0f));
            for (int i = 0; i < 5; i++)
            {
                sim.Tick();
                Assert.That(sim.EntityManager.GetComponentData<EnemyTarget>(rat).Value, Is.Not.EqualTo(body));
            }
        }

        [Test]
        public void TwoDieSameTick_OneAlive_TwoBodies()
        {
            using var sim = new SimTestWorld(decisions: false);
            var heroes = SendParty(sim, "arena", "a", "b", "c");

            sim.RequestDamage(heroes[0], 1000);
            sim.RequestDamage(heroes[1], 1000);
            sim.Tick();

            Assert.That(sim.Bodies().Length, Is.EqualTo(2));
            for (int i = 0; i < 2; i++)
            {
                var body = sim.EntityManager.GetComponentData<Fallen>(heroes[i]).Body;
                Assert.That(sim.EntityManager.GetComponentData<FallenBody>(body).Character, Is.EqualTo(heroes[i]));
            }

            sim.AssertNoBodyLeaks();
        }

        [Test]
        public void LastMemberDies_GroupStaysInLocation_AllBodies()
        {
            using var sim = new SimTestWorld(decisions: false);
            var heroes = SendParty(sim, "arena", "a", "b");
            var group = GroupOf(sim, heroes[0]);
            Kill(sim, heroes[0]);
            var firstBody = sim.EntityManager.GetComponentData<Fallen>(heroes[0]).Body;
            sim.Teleport(heroes[1], new float2(6.5f, 4.5f));
            sim.Tick();
            var deathPosition = sim.EntityManager.GetComponentData<LocalTransform>(heroes[1]).Position;

            Kill(sim, heroes[1]);

            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(sim.GetLocation("arena")), "the group stays");
            Assert.That(sim.Bodies().Length, Is.EqualTo(2), "one body per member");
            Assert.That(sim.EntityManager.GetComponentData<Fallen>(heroes[0]).Body, Is.EqualTo(firstBody), "a's body still lies");
            AssertLying(sim, heroes);
            var lastBody = sim.EntityManager.GetComponentData<Fallen>(heroes[1]).Body;
            float3 bodyPosition = sim.EntityManager.GetComponentData<LocalTransform>(lastBody).Position;
            Assert.That(math.distance(bodyPosition, deathPosition), Is.LessThan(0.01f), "the last one lies where it died");
            sim.AssertNoBodyLeaks();
        }

        [Test]
        public void AllDieSameTick_GroupStays_AllBodies()
        {
            using var sim = new SimTestWorld(decisions: false);
            var heroes = SendParty(sim, "arena", "a", "b", "c");
            var group = GroupOf(sim, heroes[0]);

            foreach (var hero in heroes)
            {
                sim.RequestDamage(hero, 1000);
            }

            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(sim.GetLocation("arena")));
            Assert.That(sim.Bodies().Length, Is.EqualTo(3));
            AssertLying(sim, heroes);
            foreach (var hero in heroes)
            {
                Assert.That(sim.EntityManager.GetComponentData<Fallen>(hero).Tick, Is.EqualTo(sim.CurrentTick), "the tick it died in");
            }

            sim.AssertNoBodyLeaks();
        }

        [Test]
        public void WipedGroup_Recall_AllInHubAlive_NoBodies()
        {
            using var sim = new SimTestWorld(decisions: false);
            var heroes = SendParty(sim, "arena", "a", "b");
            var group = GroupOf(sim, heroes[0]);
            Kill(sim, heroes[0]);
            Kill(sim, heroes[1]);
            Assert.That(sim.Bodies().Length, Is.EqualTo(2), "precondition: the wiped group lies there");

            sim.Recall(group);

            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(0));
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(Entity.Null));
            Assert.That(sim.Bodies(), Is.Empty);
            AssertRaised(sim, heroes);
            sim.AssertNoBodyLeaks();

            sim.SendGroup(group, "arena");

            foreach (var hero in heroes)
            {
                Assert.That(sim.EntityManager.HasComponent<LocalTransform>(hero), Is.True, "sent again whole");
                Assert.That(sim.EntityManager.GetComponentData<Health>(hero).Current, Is.EqualTo(100), "at full health");
            }
        }

        /// <summary>
        /// The dead lie in the location, not in the hub: a wiped group's members take no hub actions (no item from the
        /// stash), and Unload still sends their items to the stash.
        /// </summary>
        [Test]
        public void WipedGroup_DeadMembers_TakeNoHubActions()
        {
            using var sim = new SimTestWorld(decisions: false);
            var heroes = SendParty(sim, "arena", "a", "b");
            sim.Give(heroes[0], "rat_tail", 2);
            Kill(sim, heroes[0]);
            Kill(sim, heroes[1]);
            var containers = sim.CreateItemContainers();
            foreach (var hero in heroes)
            {
                Assert.That(containers.IsInHub(sim.InventoryOf(hero)), Is.False, "dead in the arena");
            }

            sim.Put(sim.InventoryOf(sim.Stash), 0, "rat_tail", 3);
            sim.MoveItem(sim.InventoryOf(sim.Stash), 0, sim.InventoryOf(heroes[1]), 0);
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1), "no item for the dead");
            Assert.That(sim.SeenStack(sim.InventoryOf(heroes[1]), 0).IsEmpty, Is.True);

            sim.Unload(heroes[0]);

            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(0));
            Assert.That(sim.SeenStack(sim.InventoryOf(heroes[0]), 0).IsEmpty, Is.True, "unloaded");
            Assert.That(CountInStash(sim, "rat_tail"), Is.EqualTo(5), "the stash's three and a's two");
        }

        [Test]
        public void Rejoin_DestroysBody_ArrivesAtEntry()
        {
            using var sim = new SimTestWorld(decisions: false);
            var heroes = SendParty(sim, "arena", "a", "b");
            var group = GroupOf(sim, heroes[0]);
            sim.Teleport(heroes[0], new float2(6.5f, 6.5f));
            sim.Teleport(heroes[1], new float2(8.5f, 8.5f));
            sim.Tick();
            Kill(sim, heroes[0]);
            var body = sim.Bodies()[0];

            sim.Rejoin(group);

            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(0));
            Assert.That(sim.EntityManager.Exists(body), Is.False);
            AssertRaised(sim, heroes[0]);
            Assert.That(math.distance(sim.LocalPosition(heroes[0]), new float2(1.5f, 1.5f)), Is.LessThan(0.01f), "at the entry, not at its body");
            sim.AssertNoBodyLeaks();
        }

        [Test]
        public void Recall_DestroysBodies_EveryoneInHub()
        {
            using var sim = new SimTestWorld(decisions: false);
            var heroes = SendParty(sim, "arena", "a", "b", "c");
            var group = GroupOf(sim, heroes[0]);
            Kill(sim, heroes[0]);
            Kill(sim, heroes[1]);
            Assert.That(sim.Bodies().Length, Is.EqualTo(2), "precondition: two bodies lie there");

            sim.Recall(group);

            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(Entity.Null));
            Assert.That(sim.Bodies(), Is.Empty);
            AssertRaised(sim, heroes);
            Assert.That(heroes.Any(hero => sim.EntityManager.HasComponent<LocalTransform>(hero)), Is.False, "nobody is a unit in the hub");
            sim.AssertNoBodyLeaks();
        }

        /// <summary>
        /// Recall plays back in the command group, before damage: the recalled member is no unit by then, so the blow
        /// lands on nobody and no body is made in a group that is already in the hub.
        /// </summary>
        [Test]
        public void SameTickDeathAndRecall_NoBody()
        {
            using var sim = new SimTestWorld(decisions: false);
            var heroes = SendParty(sim, "arena", "a", "b", "c");
            var group = GroupOf(sim, heroes[0]);
            Kill(sim, heroes[0]);

            sim.RequestDamage(heroes[1], 1000);
            sim.Recall(group);

            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(Entity.Null));
            Assert.That(sim.Bodies(), Is.Empty);
            AssertRaised(sim, heroes);
            sim.AssertNoBodyLeaks();
        }

        /// <summary>
        /// Two groups in two locations; each tick a seeded roll may kill a member, ask for a Rejoin or a Recall, or send a
        /// group in the hub out again, several of them in one tick, so groups are wiped out and lie there until a Rejoin
        /// or a Recall. No body may outlive its fall or go missing.
        /// </summary>
        [Test]
        public void Soak_WithWipes_NoBodyLeaks()
        {
            using var sim = new SimTestWorld(decisions: false);
            var arenaParty = SendParty(sim, "arena", "a", "b", "c");
            sim.ActiveCharacterLimit = 5;
            var parties = new[] { arenaParty, SendParty(sim, "field", "d", "e") };
            var locationKeys = new[] { "arena", "field" };
            var random = new Unity.Mathematics.Random(7);
            int mostBodies = 0;
            int returnsToHub = 0;
            int wipedTicks = 0;

            for (int tick = 0; tick < 400; tick++)
            {
                for (int p = 0; p < parties.Length; p++)
                {
                    var group = GroupOf(sim, parties[p][0]);
                    bool isInHub = sim.EntityManager.GetComponentData<Group>(group).Location == Entity.Null;
                    int roll = random.NextInt(100);
                    if (isInHub)
                    {
                        if (roll < 30)
                        {
                            sim.Queue(new SendGroupRequest { Group = group, LocationId = new ContentId(locationKeys[p]) });
                        }

                        continue;
                    }

                    if (roll < 30)
                    {
                        sim.RequestDamage(parties[p][random.NextInt(parties[p].Length)], 1000);
                    }

                    if (roll >= 20 && roll < 35)
                    {
                        sim.Queue(new RejoinGroupRequest { Group = group });
                    }

                    if (roll >= 28 && roll < 33)
                    {
                        sim.Queue(new RecallGroupRequest { Group = group });
                    }
                }

                var wasInLocation = parties.Select(party => sim.EntityManager.GetComponentData<Group>(GroupOf(sim, party[0])).Location != Entity.Null).ToArray();
                sim.Tick();
                sim.AssertNoBodyLeaks();
                mostBodies = math.max(mostBodies, sim.Bodies().Length);
                for (int p = 0; p < parties.Length; p++)
                {
                    bool isInHub = sim.EntityManager.GetComponentData<Group>(GroupOf(sim, parties[p][0])).Location == Entity.Null;
                    returnsToHub += wasInLocation[p] && isInHub ? 1 : 0;
                    wipedTicks += !isInHub && parties[p].All(hero => sim.EntityManager.IsComponentEnabled<Fallen>(hero)) ? 1 : 0;
                }
            }

            Assert.That(mostBodies, Is.GreaterThanOrEqualTo(2), "the run had bodies to lose");
            Assert.That(returnsToHub, Is.GreaterThan(0), "groups went back to the hub");
            Assert.That(wipedTicks, Is.GreaterThan(0), "wiped groups lay in their locations");
        }

        [Test]
        public void DeadMember_GetsNoKillXp()
        {
            using var sim = new SimTestWorld(decisions: false);
            var heroes = SendParty(sim, "arena", "a", "b");
            Kill(sim, heroes[0]);
            var rat = sim.SpawnEnemy("rat", "arena", new float2(7.5f, 7.5f));

            sim.RequestDamage(rat, 1000, source: heroes[1]);
            sim.Tick();

            Assert.That(sim.EntityManager.Exists(rat), Is.False, "precondition: the rat died");
            Assert.That(sim.EntityManager.GetComponentData<Character>(heroes[0]).Xp, Is.EqualTo(0), "dead members get no share");
            Assert.That(sim.EntityManager.GetComponentData<Character>(heroes[1]).Xp, Is.EqualTo(20));
            Assert.That(sim.Bodies().Length, Is.EqualTo(1), "a's body still lies there");
        }

        /// <summary>Right after a load a fallen member has no body yet (Body is Entity.Null): raising it only clears Fallen.</summary>
        [Test]
        public void Raise_WithoutBody_OnlyClearsFallen()
        {
            using var sim = new SimTestWorld(decisions: false);
            var hero = sim.Hire("a", "warrior");
            sim.EntityManager.SetComponentData(hero, new Fallen { Tick = 1 });
            sim.EntityManager.SetComponentEnabled<Fallen>(hero, true);
            int entityCount = sim.EntityManager.UniversalQuery.CalculateEntityCount();

            var commands = new EntityCommandBuffer(Allocator.Temp);
            new FallenMembers(commands, sim.GetLookup<Fallen>()).Raise(hero);
            commands.Playback(sim.EntityManager);
            commands.Dispose();

            AssertRaised(sim, hero);
            Assert.That(sim.EntityManager.UniversalQuery.CalculateEntityCount(), Is.EqualTo(entityCount), "nothing destroyed");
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

        private int IndexOf(SimTestWorld sim, string locationKey)
        {
            return sim.EntityManager.GetComponentData<Location>(sim.GetLocation(locationKey)).Index;
        }

        private void Kill(SimTestWorld sim, Entity unit)
        {
            sim.RequestDamage(unit, 1000);
            sim.Tick();
        }

        /// <summary>Each character is fallen, no unit, with its own body in the group's location.</summary>
        private void AssertLying(SimTestWorld sim, params Entity[] characters)
        {
            foreach (var character in characters)
            {
                Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(character), Is.True);
                Assert.That(sim.EntityManager.HasComponent<LocalTransform>(character), Is.False, "no unit");
                var body = sim.EntityManager.GetComponentData<Fallen>(character).Body;
                Assert.That(sim.EntityManager.Exists(body), Is.True);
                Assert.That(sim.EntityManager.GetComponentData<FallenBody>(body).Character, Is.EqualTo(character));
            }
        }

        private int CountInStash(SimTestWorld sim, string itemKey)
        {
            var id = new ContentId(itemKey);
            return sim.EntityManager.GetBuffer<Pit.Sim.Items.InventorySlot>(sim.Stash).AsNativeArray().ToArray().Where(slot => slot.ItemId == id).Sum(slot => slot.Count);
        }

        private void AssertRaised(SimTestWorld sim, params Entity[] characters)
        {
            foreach (var character in characters)
            {
                Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(character), Is.False);
                Assert.That(sim.EntityManager.GetComponentData<Fallen>(character).Body, Is.EqualTo(Entity.Null));
            }
        }
    }
}
