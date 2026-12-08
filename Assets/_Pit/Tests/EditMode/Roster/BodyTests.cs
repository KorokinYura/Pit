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
    /// A dead character's body lies where it died, in its location, until Rejoin, Recall or the group's wipe removes it
    /// (Yura, 2026-12-07, 2026-12-08).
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

            var bodies = Bodies(sim);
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
            var body = Bodies(sim)[0];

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

            Assert.That(Bodies(sim).Length, Is.EqualTo(2));
            for (int i = 0; i < 2; i++)
            {
                var body = sim.EntityManager.GetComponentData<Fallen>(heroes[i]).Body;
                Assert.That(sim.EntityManager.GetComponentData<FallenBody>(body).Character, Is.EqualTo(heroes[i]));
            }

            sim.AssertNoBodyLeaks();
        }

        [Test]
        public void LastMemberDies_GroupInHub_NoBodies()
        {
            using var sim = new SimTestWorld(decisions: false);
            var heroes = SendParty(sim, "arena", "a", "b");
            var group = GroupOf(sim, heroes[0]);
            Kill(sim, heroes[0]);
            Assert.That(Bodies(sim).Length, Is.EqualTo(1), "precondition: a's body lies there");

            Kill(sim, heroes[1]);

            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(Entity.Null));
            Assert.That(Bodies(sim), Is.Empty, "a's earlier body is gone too");
            AssertRaised(sim, heroes);
            sim.AssertNoBodyLeaks();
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
            var body = Bodies(sim)[0];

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
            Assert.That(Bodies(sim).Length, Is.EqualTo(2), "precondition: two bodies lie there");

            sim.Recall(group);

            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(Entity.Null));
            Assert.That(Bodies(sim), Is.Empty);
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
            Assert.That(Bodies(sim), Is.Empty);
            AssertRaised(sim, heroes);
            sim.AssertNoBodyLeaks();
        }

        /// <summary>
        /// Two groups in two locations; each tick a seeded roll may kill a member, ask for a Rejoin or a Recall, or send a
        /// group in the hub out again, several of them in one tick. No body may outlive its fall or go missing.
        /// </summary>
        [Test]
        public void Soak_DeathsRejoinsRecalls_NoBodyLeaks()
        {
            using var sim = new SimTestWorld(decisions: false);
            var arenaParty = SendParty(sim, "arena", "a", "b", "c");
            sim.ActiveCharacterLimit = 5;
            var parties = new[] { arenaParty, SendParty(sim, "field", "d", "e") };
            var locationKeys = new[] { "arena", "field" };
            var random = new Unity.Mathematics.Random(7);
            int mostBodies = 0;
            int returnsToHub = 0;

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
                            AddRequest(sim, new SendGroupRequest { Group = group, LocationId = new ContentId(locationKeys[p]) });
                        }

                        continue;
                    }

                    if (roll < 30)
                    {
                        sim.RequestDamage(parties[p][random.NextInt(parties[p].Length)], 1000);
                    }

                    if (roll >= 20 && roll < 35)
                    {
                        AddRequest(sim, new RejoinGroupRequest { Group = group });
                    }

                    if (roll >= 28 && roll < 33)
                    {
                        AddRequest(sim, new RecallGroupRequest { Group = group });
                    }
                }

                var wasInLocation = parties.Select(party => sim.EntityManager.GetComponentData<Group>(GroupOf(sim, party[0])).Location != Entity.Null).ToArray();
                sim.Tick();
                sim.AssertNoBodyLeaks();
                mostBodies = math.max(mostBodies, Bodies(sim).Length);
                for (int p = 0; p < parties.Length; p++)
                {
                    bool isInHub = sim.EntityManager.GetComponentData<Group>(GroupOf(sim, parties[p][0])).Location == Entity.Null;
                    returnsToHub += wasInLocation[p] && isInHub ? 1 : 0;
                }
            }

            Assert.That(mostBodies, Is.GreaterThanOrEqualTo(2), "the run had bodies to lose");
            Assert.That(returnsToHub, Is.GreaterThan(0), "groups went back to the hub");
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
            Assert.That(Bodies(sim).Length, Is.EqualTo(1), "a's body still lies there");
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

        private Entity[] Bodies(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<FallenBody>());
            using var bodies = query.ToEntityArray(Allocator.Temp);
            return bodies.ToArray();
        }

        private void Kill(SimTestWorld sim, Entity unit)
        {
            sim.RequestDamage(unit, 1000);
            sim.Tick();
        }

        /// <summary>A request for the next tick, without ticking, so several can share one tick.</summary>
        private void AddRequest<T>(SimTestWorld sim, T request) where T : unmanaged, IComponentData
        {
            var entity = sim.EntityManager.CreateEntity();
            sim.EntityManager.AddComponentData(entity, request);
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
