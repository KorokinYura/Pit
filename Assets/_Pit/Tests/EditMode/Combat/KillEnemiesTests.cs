using System.Linq;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Loot;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Combat
{
    /// <summary>The debug panel's kill request: a test tool that kills every living enemy of a group's location.</summary>
    public sealed class KillEnemiesTests
    {
        [Test]
        public void Kill_AllLivingEnemiesOfLocation_DieSameTick_OtherLocationsUntouched()
        {
            using var sim = new SimTestWorld(decisions: false);
            var hero = sim.HireInArena();
            var rats = SpawnRats(sim, "arena", 3);
            sim.EntityManager.SetComponentData(rats[1], new Health { Current = 4 });
            var king = sim.SpawnEnemy("rat_king", "arena", new float2(8.5f, 8.5f));
            int elsewhere = EnemiesIn(sim, "field") + EnemiesIn(sim, "cellar");
            Assert.That(elsewhere, Is.EqualTo(2), "precondition: the field's rat and the cellar's king");

            Kill(sim, GroupOf(sim, hero), Entity.Null);

            Assert.That(Reasons(sim), Is.Empty);
            Assert.That(EnemiesIn(sim, "arena"), Is.EqualTo(0));
            Assert.That(EnemiesIn(sim, "field") + EnemiesIn(sim, "cellar"), Is.EqualTo(elsewhere));
            Assert.That(sim.EntityManager.GetComponentData<Health>(hero).Current, Is.EqualTo(100), "no character is hurt");
            Assert.That(Hits(sim).Select(hit => hit.Amount).OrderBy(amount => amount), Is.EqualTo(new[] { 4, 30, 30, 120 }), "one hit each, of the health it had");
            Assert.That(Hits(sim).Select(hit => hit.Target), Is.EquivalentTo(rats.Append(king)));
            Assert.That(sim.CountEntitiesWith<KillEnemiesRequest>(), Is.EqualTo(0), "the request is used up");
        }

        /// <summary>The same run with the killer's own lethal blows ends in the same state: gold, experience, loot, quest, rolls.</summary>
        [Test]
        public void Kill_ThroughDamage_WithLivingCharacterKiller_GivesGoldXpLootQuestProgress_AsAFight()
        {
            using var fight = new SimTestWorld(decisions: false);
            var fighter = StartRatHunt(fight);
            foreach (var rat in Enemies(fight, "field"))
            {
                fight.RequestDamage(rat, fight.EntityManager.GetComponentData<Health>(rat).Current, source: fighter);
            }

            fight.Tick();
            using var sim = new SimTestWorld(decisions: false);
            var hero = StartRatHunt(sim);

            Kill(sim, GroupOf(sim, hero), hero);

            Assert.That(Reasons(sim), Is.Empty);
            Assert.That(EnemiesIn(sim, "field"), Is.EqualTo(0));
            Assert.That(sim.Gold, Is.InRange(3, 9), "1 to 3 for each of three rats");
            Assert.That(sim.EntityManager.GetComponentData<Character>(hero).Xp, Is.EqualTo(60));
            Assert.That(sim.CountEntitiesWith<GroundItem>(), Is.GreaterThanOrEqualTo(3), "each rat's tail");
            Assert.That(sim.ActiveQuests[0].Progress[0], Is.EqualTo(3));
            Assert.That(new SimStateHasher().Hash(sim), Is.EqualTo(new SimStateHasher().Hash(fight)), "as a fight's kills");
        }

        [Test]
        public void Kill_WithoutKiller_NoGoldNoXpNoQuestProgress_LootDrops()
        {
            using var sim = new SimTestWorld(decisions: false);
            var hero = StartRatHunt(sim);

            Kill(sim, GroupOf(sim, hero), Entity.Null);

            AssertNotCredited(sim, hero);
        }

        /// <summary>The credit rule of every hit: a killer that is dead, in the hub or in another location earns nothing.</summary>
        [Test]
        public void Kill_KillerNotAliveInTheLocation_NotCredited()
        {
            using var sim = new SimTestWorld(decisions: false);
            var hero = StartRatHunt(sim);
            var elsewhere = sim.Hire("elsewhere", "warrior");
            sim.SendGroup(sim.CreateGroup(elsewhere), "arena");

            Kill(sim, GroupOf(sim, hero), elsewhere);

            AssertNotCredited(sim, hero);
            Assert.That(sim.EntityManager.GetComponentData<Character>(elsewhere).Xp, Is.EqualTo(0));

            SpawnRats(sim, "field", 1);
            sim.RequestDamage(hero, 1000);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.True, "precondition: the hero is dead");
            Kill(sim, GroupOf(sim, hero), hero);

            Assert.That(Reasons(sim), Is.Empty);
            Assert.That(EnemiesIn(sim, "field"), Is.EqualTo(0), "a wiped group's location too");
            Assert.That(sim.Gold, Is.EqualTo(0));
        }

        [Test]
        public void Kill_StartsRespawnTimers()
        {
            using var sim = new SimTestWorld(decisions: false);
            var hero = sim.Hire("a", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), "field");
            Assert.That(EnemiesIn(sim, "field"), Is.EqualTo(1), "precondition: the zone's rat");

            Kill(sim, GroupOf(sim, hero), hero);

            var slot = sim.EntityManager.GetBuffer<SpawnSlotState>(sim.GetLocation("field"))[0];
            Assert.That(slot.RespawnTick, Is.EqualTo(sim.CurrentTick + 100));
            sim.Tick(99);
            Assert.That(EnemiesIn(sim, "field"), Is.EqualTo(0));
            sim.Tick();
            Assert.That(EnemiesIn(sim, "field"), Is.EqualTo(1), "its zone respawned it");
        }

        [Test]
        public void Kill_NoLivingEnemy_MissingOrHubGroup_Rejected()
        {
            using var sim = new SimTestWorld(decisions: false);
            var hero = sim.HireInArena();
            var inHub = sim.CreateGroup(sim.Hire("b", "warrior"));
            int enemies = sim.CountEntitiesWith<EnemyUnit>();

            Kill(sim, GroupOf(sim, hero), hero);
            Assert.That(Reasons(sim), Is.EqualTo(new[] { "No enemies to kill." }), "the arena is empty");

            Kill(sim, inHub, Entity.Null);
            Assert.That(Reasons(sim), Is.EqualTo(new[] { "The group is in the village." }));

            Kill(sim, Entity.Null, Entity.Null);
            Assert.That(Reasons(sim), Is.EqualTo(new[] { "Group does not exist." }), "no group");

            Kill(sim, hero, Entity.Null);
            Assert.That(Reasons(sim), Is.EqualTo(new[] { "Group does not exist." }), "a character is not a group");

            Assert.That(sim.CountEntitiesWith<EnemyUnit>(), Is.EqualTo(enemies));
            Assert.That(sim.CountEntitiesWith<KillEnemiesRequest>(), Is.EqualTo(0), "every request is used up");
        }

        [Test]
        public void Kill_TwiceInTick_SecondRejected()
        {
            using var sim = new SimTestWorld(decisions: false);
            var hero = sim.HireInArena();
            var group = GroupOf(sim, hero);
            SpawnRats(sim, "arena", 2);

            sim.Queue(new KillEnemiesRequest { Group = group, Killer = hero });
            Kill(sim, group, hero);

            Assert.That(Reasons(sim), Is.EqualTo(new[] { "The enemies were already killed this tick." }));
            Assert.That(Hits(sim).Length, Is.EqualTo(2), "one hit each");
            Assert.That(sim.EntityManager.GetComponentData<Character>(hero).Xp, Is.EqualTo(40));
        }

        /// <summary>Of several killers for one group the order they were sent in never decides; a request without one comes last.</summary>
        [Test]
        public void Kill_SeveralKillersOneTick_OrderedByContent_NotCreationOrder([Values] bool reversed)
        {
            using var sim = new SimTestWorld(decisions: false);
            var first = sim.Hire("a", "warrior");
            var second = sim.Hire("b", "warrior");
            var group = sim.CreateGroup(first, second);
            sim.SendGroup(group, "arena");
            SpawnRats(sim, "arena", 1);

            var killers = new[] { first, second, Entity.Null };
            foreach (var killer in reversed ? killers.Reverse() : killers)
            {
                sim.Queue(new KillEnemiesRequest { Group = group, Killer = killer });
            }

            sim.Tick();

            Assert.That(Hits(sim).Select(hit => hit.Source), Is.EqualTo(new[] { first }));
            Assert.That(Reasons(sim).Length, Is.EqualTo(2));
        }

        /// <summary>A warrior alone in the field with the rat hunt taken and three rats there: the zone's own and two more.</summary>
        private Entity StartRatHunt(SimTestWorld sim)
        {
            var hero = sim.Hire("a", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), "field");
            sim.TakeQuest("rat_hunt");
            SpawnRats(sim, "field", 2);
            Assert.That(EnemiesIn(sim, "field"), Is.EqualTo(3), "precondition: three rats");
            return hero;
        }

        private void AssertNotCredited(SimTestWorld sim, Entity hero)
        {
            Assert.That(Reasons(sim), Is.Empty);
            Assert.That(EnemiesIn(sim, "field"), Is.EqualTo(0));
            Assert.That(sim.Gold, Is.EqualTo(0));
            Assert.That(sim.EntityManager.GetComponentData<Character>(hero).Xp, Is.EqualTo(0));
            Assert.That(sim.ActiveQuests[0].Progress[0], Is.EqualTo(0));
            Assert.That(sim.CountEntitiesWith<GroundItem>(), Is.GreaterThanOrEqualTo(3), "the loot drops as for any death");
        }

        private Entity[] SpawnRats(SimTestWorld sim, string locationKey, int count)
        {
            return Enumerable.Range(0, count).Select(i => sim.SpawnEnemy("rat", locationKey, new float2(4.5f + i, 6.5f))).ToArray();
        }

        private void Kill(SimTestWorld sim, Entity group, Entity killer)
        {
            sim.Queue(new KillEnemiesRequest { Group = group, Killer = killer });
            sim.Tick();
        }

        private Entity GroupOf(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.GetComponentData<GroupMember>(character).Group;
        }

        private int EnemiesIn(SimTestWorld sim, string locationKey)
        {
            return Enemies(sim, locationKey).Length;
        }

        private Entity[] Enemies(SimTestWorld sim, string locationKey)
        {
            int index = sim.EntityManager.GetComponentData<Location>(sim.GetLocation(locationKey)).Index;
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<EnemyUnit>(), ComponentType.ReadOnly<LocationId>());
            query.SetSharedComponentFilter(new LocationId { Index = index });
            using var enemies = query.ToEntityArray(Allocator.Temp);
            return enemies.ToArray();
        }

        private HitEvent[] Hits(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<HitEvent>());
            using var hits = query.ToComponentDataArray<HitEvent>(Allocator.Temp);
            return hits.ToArray();
        }

        /// <summary>The reasons of this tick's rejections.</summary>
        private string[] Reasons(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<CommandRejectedEvent>());
            using var events = query.ToComponentDataArray<CommandRejectedEvent>(Allocator.Temp);
            return events.ToArray().Select(rejection => rejection.Reason.ToString()).ToArray();
        }
    }
}
