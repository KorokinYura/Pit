using System.Linq;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Loot;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.Progression
{
    public sealed class ProgressionTests
    {
        [Test]
        public void KillGivesGoldAndXp()
        {
            using var sim = new SimTestWorld();
            var hero = SendParty(sim, "field", "hero")[0];

            RunUntilRatDies(sim);

            Assert.That(sim.GetSingleton<PlayerWallet>().Gold, Is.InRange(1, 3));
            Assert.That(Xp(sim, hero), Is.EqualTo(20));
        }

        /// <summary>Only people carry gold; a beast's kill still gives its experience.</summary>
        [TestCase("rat", false)]
        [TestCase("wolf", false)]
        [TestCase("rat_king", false)]
        [TestCase("bandit", true)]
        [TestCase("bandit_archer", true)]
        public void ShippedEnemyKilled_GoldOnlyFromPeople(string enemyKey, bool hasGold)
        {
            var content = new ShippedContent().CreateNeutral();
            content.Locations = new TestContent().Create().Locations;
            var definition = content.Enemies.Find(enemy => enemy.Key == enemyKey);
            using var sim = new SimTestWorld(content, decisions: false);
            var hero = SendParty(sim, "arena", "hero")[0];
            var enemy = sim.SpawnEnemy(enemyKey, "arena", new float2(8.5f, 8.5f));

            sim.RequestDamage(enemy, definition.Stats.MaxHp, source: hero);
            sim.Tick();

            Assert.That(sim.EntityManager.Exists(enemy), Is.False, "precondition: killed");
            Assert.That(sim.Gold > 0, Is.EqualTo(hasGold), $"gold: {sim.Gold}");
            Assert.That(sim.Gold, Is.InRange(definition.GoldMin, definition.GoldMax));
            var character = sim.EntityManager.GetComponentData<Character>(hero);
            Assert.That(character.Level > 1 || character.Xp > 0, Is.True, "experience");
        }

        /// <summary>A kill without gold draws its roll all the same, so it leaves every later roll where it was.</summary>
        [Test]
        public void KillWithoutGold_DrawsAsOneWithGold()
        {
            var poor = new TestContent().Create();
            var rat = poor.Enemies.Find(enemy => enemy.Key == "rat");
            (rat.Kind, rat.GoldMin, rat.GoldMax) = (CreatureKind.Beast, 0, 0);

            var paid = KillFieldRat(new TestContent().Create());
            var unpaid = KillFieldRat(poor);

            Assert.That((paid.Gold > 0, unpaid.Gold), Is.EqualTo((true, 0L)));
            Assert.That(unpaid.RandomState, Is.EqualTo(paid.RandomState));
        }

        [Test]
        public void XpSplitEqually()
        {
            using var sim = new SimTestWorld();
            var heroes = SendParty(sim, "field", "a", "b");

            RunUntilRatDies(sim);

            Assert.That(Xp(sim, heroes[0]), Is.EqualTo(10));
            Assert.That(Xp(sim, heroes[1]), Is.EqualTo(10));
        }

        [Test]
        public void XpRemainder_ToSmallestPersistentId()
        {
            using var sim = new SimTestWorld();
            var heroes = SendParty(sim, "field", "a", "b", "c");

            RunUntilRatDies(sim);

            // Hired in order, so 'a' has the smallest PersistentId: 20 / 3 = 6 each, remainder 2 to 'a'.
            Assert.That(heroes.Select(hero => Xp(sim, hero)).ToArray(), Is.EqualTo(new long[] { 8, 6, 6 }));
        }

        [Test]
        public void TwoGroupsSameLocation_XpOnlyToKillersGroup()
        {
            using var sim = new SimTestWorld();
            var a = SendParty(sim, "field", "a")[0];
            var b = SendParty(sim, "field", "b")[0];

            var killer = RunUntilRatDies(sim);

            Assert.That(killer == a || killer == b, Is.True);
            var other = killer == a ? b : a;
            Assert.That(Xp(sim, killer), Is.EqualTo(20));
            Assert.That(Xp(sim, other), Is.EqualTo(0));
        }

        [Test]
        public void BaseStats_MaxManaGrowsPerLevel()
        {
            var stats = new TestConfig().CreateLevelingRules().CalculateBaseStats(new StatBlock { MaxMana = 100 }, new StatBlock { MaxMana = 5 }, 3);

            Assert.That(stats.MaxMana, Is.EqualTo(110), "100 + 5 * 2 levels");
        }

        [Test]
        public void AddXp_MultipleLevels()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("hero", "warrior");
            var character = sim.EntityManager.GetComponentData<Character>(hero);
            character.Xp = 450;
            sim.EntityManager.SetComponentData(hero, character);

            sim.Tick();

            character = sim.EntityManager.GetComponentData<Character>(hero);
            Assert.That(character.Level, Is.EqualTo(3));
            Assert.That(character.Xp, Is.EqualTo(50));
            Assert.That(sim.EntityManager.GetComponentData<BaseStats>(hero).Value.MaxHp, Is.EqualTo(120));

            sim.Tick();
            Assert.That(sim.EntityManager.MaxHealthOf(hero), Is.EqualTo(120));
        }

        [Test]
        public void DeadEnemy_RespawnsAfterTimer()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            sim.Tick();
            var rat = Rats(sim).Single();

            Kill(sim, rat);
            uint deathTick = sim.CurrentTick;
            Assert.That(sim.EntityManager.Exists(rat), Is.False);
            Assert.That(sim.EntityManager.GetBuffer<SpawnSlotState>(sim.GetLocation("field"))[0].RespawnTick, Is.EqualTo(deathTick + 100));

            sim.Tick(99);
            Assert.That(Rats(sim).Length, Is.EqualTo(0));

            sim.Tick();
            Assert.That(Rats(sim).Length, Is.EqualTo(1));

            // And again: respawning never runs out.
            Kill(sim, Rats(sim).Single());
            sim.Tick(100);
            Assert.That(Rats(sim).Length, Is.EqualTo(1));
        }

        [Test]
        public void EnemyWithoutSpawnSlot_RemovedWithoutTouchingSpawnSlots()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            sim.Tick();
            var extra = sim.SpawnEnemy("rat", "field", new float2(3.5f, 3.5f));
            var before = sim.EntityManager.GetBuffer<SpawnSlotState>(sim.GetLocation("field"))[0];

            Kill(sim, extra);

            Assert.That(sim.EntityManager.Exists(extra), Is.False);
            var after = sim.EntityManager.GetBuffer<SpawnSlotState>(sim.GetLocation("field"))[0];
            Assert.That(after.AliveEnemy, Is.EqualTo(before.AliveEnemy));
            Assert.That(after.RespawnTick, Is.EqualTo(before.RespawnTick));
        }

        [Test]
        public void CharacterDeath_SoloGroup_LiesInLocationKeepingProgress()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var hero = SendParty(sim, "arena", "hero")[0];
            var group = sim.EntityManager.GetComponentData<GroupMember>(hero).Group;
            sim.EntityManager.SetComponentData(hero, new Character { ClassId = new ContentId("warrior"), Level = 2, Xp = 30 });
            new InventoryEditor(sim.EntityManager.GetBuffer<InventorySlot>(hero), sim.GetSingleton<ContentDatabase>().Blob).TryAdd(new ContentId("rat_tail"), 3);
            sim.EntityManager.GetBuffer<StatModifier>(hero).Add(new StatModifier { Stat = StatType.Attack, Percent = 20, SourceEffectId = new ContentId("battle_cry_fx") });

            Kill(sim, hero);

            Assert.That(sim.EntityManager.HasComponent<LocalTransform>(hero), Is.False);
            Assert.That(sim.EntityManager.GetComponentData<GroupMember>(hero).Group, Is.EqualTo(group), "it stays in its group");
            Assert.That(sim.EntityManager.GetBuffer<GroupMemberEntry>(group).Length, Is.EqualTo(1));
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(sim.GetLocation("arena")), "a wiped group stays until Recall");
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.True, "it lies there dead");
            var character = sim.EntityManager.GetComponentData<Character>(hero);
            Assert.That(character.Level, Is.EqualTo(2));
            Assert.That(character.Xp, Is.EqualTo(30));
            Assert.That(new InventoryEditor(sim.EntityManager.GetBuffer<InventorySlot>(hero), sim.GetSingleton<ContentDatabase>().Blob).CountOf(new ContentId("rat_tail")), Is.EqualTo(3));
            Assert.That(sim.EntityManager.GetBuffer<StatModifier>(hero).Length, Is.EqualTo(0), "effect modifiers are dropped");
        }

        [Test]
        public void OneMemberDies_GroupStaysWithTheOthers()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var heroes = SendParty(sim, "arena", "a", "b");
            var group = sim.EntityManager.GetComponentData<GroupMember>(heroes[0]).Group;

            Kill(sim, heroes[0]);

            var members = sim.EntityManager.GetBuffer<GroupMemberEntry>(group);
            Assert.That(members.Length, Is.EqualTo(2), "the fallen member stays");
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(heroes[0]), Is.True);
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(sim.GetLocation("arena")));
        }

        /// <summary>
        /// A wiped group is still in its location, so the location is simulated as before (Yura, 2026-12-08): the rat king
        /// that killed the hero goes back home, and once killed it respawns on its zone's timer.
        /// </summary>
        [Test]
        public void WipedGroup_LocationStaysSimulated()
        {
            using var sim = new SimTestWorld();
            var hero = SendParty(sim, "cellar", "hero")[0];
            var group = sim.EntityManager.GetComponentData<GroupMember>(hero).Group;
            sim.EntityManager.SetHealth(hero, 1);

            for (int tick = 0; tick < 300 && sim.EntityManager.HasComponent<LocalTransform>(hero); tick++)
            {
                sim.Tick();
            }

            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.True, "precondition: the hero died");
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(sim.GetLocation("cellar")), "the wiped group stays");
            Assert.DoesNotThrow(() => sim.Tick(100));
            var king = Enemies(sim, "rat_king").Single();
            Assert.That(math.distance(sim.LocalPosition(king), new float2(6.5f, 6.5f)), Is.LessThanOrEqualTo(0.2f), "the rat king went back home");

            sim.RequestDamage(king, 100000);
            sim.Tick();
            Assert.That(Enemies(sim, "rat_king"), Is.Empty, "precondition: the king died");
            // The zone's RespawnTicks is 300; a few ticks more for the spawn itself.
            sim.Tick(310);

            Assert.That(Enemies(sim, "rat_king").Length, Is.EqualTo(1), "its zone respawned it");
            sim.AssertNoBodyLeaks();
        }

        [Test]
        public void DotKill_CreditsEffectSource()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var hero = SendParty(sim, "field", "hero")[0];
            var rat = PoisonedRat(sim, source: hero);

            for (int tick = 0; tick < 10 && sim.EntityManager.Exists(rat); tick++)
            {
                sim.Tick();
            }

            Assert.That(sim.EntityManager.Exists(rat), Is.False);
            Assert.That(Xp(sim, hero), Is.EqualTo(20));
            Assert.That(sim.GetSingleton<PlayerWallet>().Gold, Is.InRange(1, 3));
            Assert.That(sim.CountEntitiesWith<GroundItem>(), Is.GreaterThanOrEqualTo(1), "the rat's tail dropped");
        }

        [Test]
        public void SourceDiesSameTickAsDotKill_Credited()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var heroes = SendParty(sim, "field", "a", "b");
            var rat = PoisonedRat(sim, source: heroes[0]);

            // Poison hits on whole-second ticks; the killer is killed in that same tick.
            sim.Tick(TicksToNextPoisonHit(sim) - 1);
            sim.RequestDamage(heroes[0], 1000);
            sim.Tick();

            Assert.That(sim.EntityManager.Exists(rat), Is.False);
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(heroes[0]), Is.True);
            Assert.That(sim.GetSingleton<PlayerWallet>().Gold, Is.InRange(1, 3));
            Assert.That(Xp(sim, heroes[0]), Is.EqualTo(0), "dead members get no share");
            Assert.That(Xp(sim, heroes[1]), Is.EqualTo(20));
        }

        [Test]
        public void DeadSource_StillFallen_DotKillPaysNothing()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var heroes = SendParty(sim, "field", "a", "b");
            AfterPoisonHit(sim);
            var rat = PoisonedRat(sim, source: heroes[0]);
            Kill(sim, heroes[0]);
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(heroes[0]), Is.True, "precondition: the source is fallen, still in its group");

            TickUntilRemoved(sim, rat);

            Assert.That(sim.GetSingleton<PlayerWallet>().Gold, Is.EqualTo(0));
            Assert.That(Xp(sim, heroes[1]), Is.EqualTo(0));
        }

        [Test]
        public void DeadSource_GroupWiped_DotKillPaysNothing()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var heroes = SendParty(sim, "field", "a", "b");
            var group = sim.EntityManager.GetComponentData<GroupMember>(heroes[0]).Group;
            sim.TakeQuest("rat_hunt");
            AfterPoisonHit(sim);
            var rat = PoisonedRat(sim, source: heroes[0]);
            Kill(sim, heroes[0]);
            Kill(sim, heroes[1]);
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(sim.GetLocation("field")), "precondition: the wiped group lies there");
            Assert.That(heroes.All(hero => sim.EntityManager.IsComponentEnabled<Fallen>(hero)), Is.True, "precondition: nobody is alive to credit");

            TickUntilRemoved(sim, rat);

            Assert.That(sim.GetSingleton<PlayerWallet>().Gold, Is.EqualTo(0));
            Assert.That(sim.ActiveQuests.Single(quest => quest.QuestId == new ContentId("rat_hunt")).Progress.x, Is.EqualTo(0));
        }

        [Test]
        public void DeadSource_Rejoined_DotKillPaysGold()
        {
            using var sim = new SimTestWorld();
            var config = sim.GetSingleton<SimConfig>();
            config.RejoinDelayTicks = 0;
            sim.SetSingleton(config);
            sim.DisableDecisions();
            var heroes = SendParty(sim, "field", "a", "b");
            var group = sim.EntityManager.GetComponentData<GroupMember>(heroes[0]).Group;
            AfterPoisonHit(sim);
            var rat = PoisonedRat(sim, source: heroes[0]);
            Kill(sim, heroes[0]);
            sim.Rejoin(group);
            Assert.That(sim.EntityManager.HasComponent<LocalTransform>(heroes[0]), Is.True, "precondition: the source rejoined");

            TickUntilRemoved(sim, rat);

            Assert.That(sim.GetSingleton<PlayerWallet>().Gold, Is.InRange(1, 3), "the old poison is credited again");
            Assert.That(heroes.Select(hero => Xp(sim, hero)).ToArray(), Is.EqualTo(new long[] { 10, 10 }));
        }

        [Test]
        public void RecalledSource_DotKillPaysNothing()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var hero = SendParty(sim, "field", "hero")[0];
            var group = sim.EntityManager.GetComponentData<GroupMember>(hero).Group;
            AfterPoisonHit(sim);
            var rat = PoisonedRat(sim, source: hero);
            sim.Recall(group);
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(Entity.Null), "precondition: recalled alive");

            TickUntilRemoved(sim, rat);

            Assert.That(sim.GetSingleton<PlayerWallet>().Gold, Is.EqualTo(0));
            Assert.That(Xp(sim, hero), Is.EqualTo(0));
        }

        [Test]
        public void SourceInOtherLocation_DotKillPaysNothing()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var hero = SendParty(sim, "arena", "hero")[0];
            AfterPoisonHit(sim);
            var rat = PoisonedRat(sim, source: hero);

            TickUntilRemoved(sim, rat);

            Assert.That(sim.GetSingleton<PlayerWallet>().Gold, Is.EqualTo(0));
            Assert.That(Xp(sim, hero), Is.EqualTo(0));
        }

        [Test]
        public void SourcelessDotHitAndLivingBlowSameTick_LivingAttackerCredited()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            // The dead rat stays in place to be inspected; rewards run before enemy death.
            sim.DisableSystem<EnemyDeathSystem>();
            var hero = SendParty(sim, "field", "hero")[0];
            var rat = PoisonedRat(sim, source: Entity.Null);
            sim.EntityManager.SetHealth(rat, 3);

            // Both hits are lethal and land in the poison's whole-second tick.
            sim.Tick(TicksToNextPoisonHit(sim) - 1);
            Assert.That(sim.EntityManager.HealthOf(rat), Is.EqualTo(3), "precondition: the poison has not hit yet");
            sim.RequestDamage(rat, 5, source: hero);
            sim.Tick();

            Assert.That(sim.EntityManager.IsComponentEnabled<Dead>(rat), Is.True);
            Assert.That(sim.EntityManager.GetComponentData<LastDamagedBy>(rat).Source, Is.EqualTo(hero), "the living attacker's blow came first");
            Assert.That(sim.CountEntitiesWith<DamageRequest>(), Is.EqualTo(0), "both hits were handled in that tick");
            Assert.That(sim.GetSingleton<PlayerWallet>().Gold, Is.InRange(1, 3));
            Assert.That(Xp(sim, hero), Is.EqualTo(20));
        }

        [Test]
        public void KillXp_SplitAmongLivingOnly()
        {
            using var sim = new SimTestWorld();
            sim.DisableDecisions();
            var heroes = SendParty(sim, "field", "a", "b", "c");
            Kill(sim, heroes[0]);
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(heroes[0]), Is.True, "precondition: a is fallen, still in the group");
            var rat = PoisonedRat(sim, source: heroes[1]);

            for (int tick = 0; tick < 10 && sim.EntityManager.Exists(rat); tick++)
            {
                sim.Tick();
            }

            Assert.That(sim.EntityManager.Exists(rat), Is.False);
            Assert.That(heroes.Select(hero => Xp(sim, hero)).ToArray(), Is.EqualTo(new long[] { 0, 10, 10 }));
        }

        /// <summary>One blow of a hero kills the field's rat; the wallet and the state of the random numbers after it.</summary>
        private (long Gold, uint RandomState) KillFieldRat(ContentDefinitions content)
        {
            using var sim = new SimTestWorld(content, decisions: false);
            var hero = SendParty(sim, "field", "hero")[0];
            var rat = Rats(sim).Single();

            sim.RequestDamage(rat, sim.EntityManager.HealthOf(rat), source: hero);
            sim.Tick();

            Assert.That(sim.EntityManager.Exists(rat), Is.False, "precondition: killed");
            return (sim.Gold, sim.GetSingleton<SimRandom>().Value.state);
        }

        /// <summary>Hires warriors with the given names in order, groups them and sends the group to the location.</summary>
        private Entity[] SendParty(SimTestWorld sim, string locationKey, params string[] names)
        {
            var heroes = names.Select(name => sim.Hire(name, "warrior")).ToArray();
            sim.SendGroup(sim.CreateGroup(heroes), locationKey);
            return heroes;
        }

        /// <summary>Ticks until the field's spawn-point rat has died and been removed; returns its killer.</summary>
        private Entity RunUntilRatDies(SimTestWorld sim)
        {
            var rat = Rats(sim).Single();
            for (int tick = 0; tick < 600 && sim.EntityManager.Exists(rat); tick++)
            {
                sim.Tick();
            }

            Assert.That(sim.EntityManager.Exists(rat), Is.False, "the rat was not killed");
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<UnitDiedEvent>());
            using var deaths = query.ToComponentDataArray<UnitDiedEvent>(Allocator.Temp);
            return deaths.ToArray().Single(death => death.Victim == rat).Killer;
        }

        /// <summary>The field's rat at 1 HP with poison from <paramref name="source"/>; it dies on the next whole-second tick.</summary>
        private Entity PoisonedRat(SimTestWorld sim, Entity source)
        {
            var rat = Rats(sim).Single();
            sim.EntityManager.SetHealth(rat, 1);
            sim.EntityManager.GetBuffer<ActiveEffect>(rat).Add(new ActiveEffect { EffectId = new ContentId("poison"), Level = 1, PowerPercent = 100, HitDamage = PointReads.Hundredths(3), Source = source, RemainingTicks = 50 });
            return rat;
        }

        /// <summary>Ticks until a whole-second tick has just run, so poison added now hits only after a full second.</summary>
        private void AfterPoisonHit(SimTestWorld sim)
        {
            sim.Tick(TicksToNextPoisonHit(sim) % sim.GetSingleton<SimConfig>().TicksPerSecond);
        }

        /// <summary>How many ticks until the next whole-second tick, where poison hits (1 to TicksPerSecond).</summary>
        private int TicksToNextPoisonHit(SimTestWorld sim)
        {
            int ticksPerSecond = sim.GetSingleton<SimConfig>().TicksPerSecond;
            return ticksPerSecond - (int)(sim.CurrentTick % (uint)ticksPerSecond);
        }

        /// <summary>Ticks until <paramref name="unit"/> has died and been removed (at most one poison second).</summary>
        private void TickUntilRemoved(SimTestWorld sim, Entity unit)
        {
            for (int tick = 0; tick < 10 && sim.EntityManager.Exists(unit); tick++)
            {
                sim.Tick();
            }

            Assert.That(sim.EntityManager.Exists(unit), Is.False, "the unit did not die");
        }

        private void Kill(SimTestWorld sim, Entity unit)
        {
            sim.RequestDamage(unit, 1000);
            sim.Tick();
        }

        private long Xp(SimTestWorld sim, Entity hero)
        {
            return sim.EntityManager.GetComponentData<Character>(hero).Xp;
        }

        private Entity[] Rats(SimTestWorld sim)
        {
            return Enemies(sim, "rat");
        }

        private Entity[] Enemies(SimTestWorld sim, string enemyKey)
        {
            var id = new ContentId(enemyKey);
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<EnemyUnit>());
            using var enemies = query.ToEntityArray(Allocator.Temp);
            return enemies.ToArray().Where(enemy => sim.EntityManager.GetComponentData<EnemyUnit>(enemy).DefinitionId == id).ToArray();
        }
    }
}
