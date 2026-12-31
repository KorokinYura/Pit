using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.Combat
{
    /// <summary>
    /// The taunt (Plan 06 M7): the enemies it reaches attack only the taunter and deal half their damage until it runs out, or
    /// at once ends with the taunter's fall or leaving. The rats here hardly move and see 2 tiles; every body is 0.3 in radius.
    /// </summary>
    public sealed class TauntTests : AreaHitFixture
    {
        private const string Field = "field";
        private const string Bite = "bite";
        private const string Taunt = TauntContent.Taunt;
        private const float AggroRange = 2f;

        [Test]
        public void EnemiesInRadius_TurnToTaunter()
        {
            using var sim = NewTauntSim();
            var tank = Hire(sim, Arena, ("tank", Center)).Single();
            var rats = Rats(sim, At(0f, 3f), At(120f, 4f), At(240f, 4.5f));
            sim.Tick(2);
            Assert.That(rats.Select(rat => TargetOf(sim, rat)), Has.All.EqualTo(Entity.Null), "precondition: beyond their aggro range");

            Use(sim, tank, Taunt, rats[0]);
            Assert.That(rats.Select(rat => IsTaunted(sim, rat)), Has.All.True);
            sim.Tick();

            Assert.That(rats.Select(rat => TargetOf(sim, rat)), Has.All.EqualTo(tank));
            Assert.That(rats.Select(rat => DamageDealt(sim, rat)), Has.All.EqualTo(-50));
            Assert.That(rats.Select(rat => Lost(sim, rat)), Has.All.Zero, "it hurts nobody");
        }

        [Test]
        public void OutsideRadius_Unchanged()
        {
            using var sim = NewTauntSim();
            var heroes = Hire(sim, Arena, ("tank", new float2(1.5f, 5.5f)), ("mate", new float2(8.5f, 5.5f)));
            var rats = Rats(sim, new float2(3.5f, 5.5f), new float2(6.9f, 5.5f));

            Use(sim, heroes[0], Taunt, rats[0]);
            sim.Tick();

            Assert.That(rats.Select(rat => IsTaunted(sim, rat)), Is.EqualTo(new[] { true, false }), "4.8 from edge to edge is beyond 4");
            Assert.That(rats.Select(rat => TargetOf(sim, rat)), Is.EqualTo(heroes));
        }

        [Test]
        public void NearerCharacter_Ignored()
        {
            using var sim = NewTauntSim();
            var (tank, mate, rat) = TankMateAndRat(sim);

            Use(sim, tank, Taunt, rat);

            for (int tick = 0; tick < 20; tick++)
            {
                sim.Tick();
                Assert.That(TargetOf(sim, rat), Is.EqualTo(tank), $"tick {tick}");
                Assert.That(MoveTarget(sim, rat), Is.EqualTo(PositionOf(sim, tank)), $"tick {tick}");
            }

            Assert.That(Lost(sim, mate), Is.Zero, "though it stands beside it");
        }

        [Test]
        public void TaunterWalksAway_FollowedPastAggroRange()
        {
            using var sim = NewTauntSim();
            var tank = Hire(sim, Field, ("tank", new float2(3.5f, 3.5f))).Single();
            var rat = sim.SpawnEnemy("rat", Field, new float2(6.5f, 3.5f));
            Use(sim, tank, Taunt, rat);

            sim.Teleport(tank, new float2(17.5f, 17.5f));
            sim.Tick(5);

            Assert.That(TargetOf(sim, rat), Is.EqualTo(tank), "17 tiles away");
            Assert.That(MoveTarget(sim, rat), Is.EqualTo(PositionOf(sim, tank)));
        }

        /// <summary>A taunt reaches over a wall, but a taunted enemy that can't get at the taunter picks its target as ever.</summary>
        [Test]
        public void TaunterUnreachable_NearestInstead()
        {
            using var sim = NewTauntSim(new TestContent().AddFieldWall(TauntingContent()));
            var heroes = Hire(sim, Field, ("tank", new float2(6.5f, 5.5f)), ("mate", new float2(11.5f, 5.5f)));
            var rat = sim.SpawnEnemy("rat", Field, new float2(10.1f, 5.5f));
            var alone = sim.SpawnEnemy("rat", Field, new float2(9.5f, 7.5f));

            Use(sim, heroes[0], Taunt, rat);
            sim.Tick();

            Assert.That((IsTaunted(sim, rat), IsTaunted(sim, alone)), Is.EqualTo((true, true)), "precondition");
            Assert.That(TargetOf(sim, rat), Is.EqualTo(heroes[1]));
            sim.Teleport(heroes[1], new float2(17.5f, 17.5f));
            sim.Tick(2);
            Assert.That(TargetOf(sim, alone), Is.EqualTo(Entity.Null));

            sim.Teleport(heroes[0], new float2(15.5f, 5.5f));
            sim.Tick(2);
            Assert.That((TargetOf(sim, rat), TargetOf(sim, alone)), Is.EqualTo((heroes[0], heroes[0])), "on their side of the wall now");
        }

        [Test]
        public void TauntRunsOut_NearestAgain()
        {
            using var sim = NewTauntSim();
            var (tank, mate, rat) = TankMateAndRat(sim);
            var place = sim.LocalPosition(rat);
            Use(sim, tank, Taunt, rat);

            sim.Tick(TauntContent.DurationTicks - 2);
            // It walked toward the tank: back to where the mate is the nearest.
            sim.Teleport(rat, place);
            sim.Tick(2);

            Assert.That(TargetOf(sim, rat), Is.EqualTo(tank), "the last tick of it");
            Assert.That(IsTaunted(sim, rat), Is.False, "counted down to its end");
            sim.Tick();
            Assert.That(TargetOf(sim, rat), Is.EqualTo(mate));
            Assert.That(DamageDealt(sim, rat), Is.Zero);
        }

        [Test]
        public void SwingInProgress_LandsOnOldTarget()
        {
            var content = TauntingContent();
            Skill(content, Bite).ImpactTicks = 8;
            using var sim = NewTauntSim(content);
            var heroes = Hire(sim, Arena, ("tank", new float2(5.5f, 7.5f)), ("mate", Center));
            var rat = Rats(sim, new float2(6.2f, 5.5f)).Single();
            TickUntil(sim, () => IsSwinging(sim, rat), 10);

            sim.OrderSkill(heroes[0], Taunt, rat);
            sim.Tick(2);
            Assert.That((IsSwinging(sim, rat), TargetOf(sim, rat)), Is.EqualTo((true, heroes[0])), "precondition: turned while it swings");
            sim.Tick(8);

            Assert.That((Lost(sim, heroes[0]) > 0, Lost(sim, heroes[1]) > 0), Is.EqualTo((false, true)));
        }

        [Test]
        public void TaunterDies_TauntEnds()
        {
            using var sim = NewTauntSim();
            var (tank, mate, rat) = TankMateAndRat(sim);
            Use(sim, tank, Taunt, rat);
            sim.Tick(5);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(tank), "precondition");

            sim.RequestDamage(tank, 1_000_000);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(tank), Is.True, "precondition: fell");
            sim.Tick();

            AssertFree(sim, rat, mate);
        }

        [Test]
        public void TaunterRecalled_TauntEnds()
        {
            using var sim = NewTauntSim();
            var tank = Hire(sim, Arena, ("tank", Center)).Single();
            var rat = Rats(sim, At(0f, 3.5f)).Single();
            Use(sim, tank, Taunt, rat);
            sim.Tick(5);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(tank), "precondition");
            var group = sim.EntityManager.GetComponentData<GroupMember>(tank).Group;

            sim.Recall(group);
            AssertFree(sim, rat, Entity.Null);

            sim.SendGroup(group, Arena);
            sim.Tick();
            AssertFree(sim, rat, Entity.Null);
        }

        [Test]
        public void TaunterRejoinedAtOnce_TauntEnds()
        {
            using var sim = NewTauntSim();
            var tank = Hire(sim, Arena, ("tank", Center)).Single();
            var rat = Rats(sim, At(0f, 3.5f)).Single();
            Use(sim, tank, Taunt, rat);
            sim.Tick(5);

            sim.RequestDamage(tank, 1_000_000);
            sim.Tick();
            Assert.That(IsTaunted(sim, rat), Is.True, "precondition: nobody asked since the fall");
            RejoinAlive(sim, tank);

            AssertFree(sim, rat, Entity.Null);
        }

        /// <summary>The fall comes after the taunt within the tick, so it is no older than the taunt: it ends it too.</summary>
        [Test]
        public void TaunterFallsInLandingTick_RejoinedNextTick_TauntEnds()
        {
            using var sim = NewTauntSim();
            var tank = Hire(sim, Arena, ("tank", Center)).Single();
            var rat = Rats(sim, At(0f, 3.5f)).Single();
            sim.Tick();

            sim.OrderSkill(tank, Taunt, rat);
            sim.RequestDamage(tank, 1_000_000);
            sim.Tick();
            Assert.That((IsTaunted(sim, rat), sim.EntityManager.IsComponentEnabled<Fallen>(tank)), Is.EqualTo((true, true)), "precondition: both in one tick");
            RejoinAlive(sim, tank);

            AssertFree(sim, rat, Entity.Null);
        }

        /// <summary>A fall before the taunt is of an earlier life: it takes nothing from it, on its first tick or its last.</summary>
        [Test]
        public void TaunterFellBefore_TauntHolds()
        {
            using var sim = NewTauntSim();
            var tank = Hire(sim, Arena, ("tank", Center)).Single();
            sim.RequestDamage(tank, 1_000_000);
            sim.Tick();
            RejoinAlive(sim, tank);
            var rat = Rats(sim, sim.LocalPosition(tank) + new float2(3.5f, 0f)).Single();

            Use(sim, tank, Taunt, rat);

            for (int tick = 1; tick <= TauntContent.DurationTicks; tick++)
            {
                sim.Tick();
                Assert.That(TargetOf(sim, rat), Is.EqualTo(tank), $"tick {tick}");
            }
        }

        [Test]
        public void Taunt_NoLastAttacker()
        {
            using var sim = NewTauntSim();
            var tank = Hire(sim, Arena, ("tank", Center)).Single();
            var rat = Rats(sim, At(0f, 3.5f)).Single();

            Use(sim, tank, Taunt, rat);
            sim.Tick(5);

            Assert.That(IsTaunted(sim, rat), Is.True, "precondition");
            Assert.That(sim.EntityManager.GetComponentData<LastAttacker>(rat), Is.EqualTo(default(LastAttacker)));
        }

        [TestCase(1, TauntContent.CooldownTicks)]
        [TestCase(2, TauntContent.SecondLevelCooldownTicks)]
        public void HigherLevel_ShorterCooldown(int level, int cooldownTicks)
        {
            using var sim = NewTauntSim();
            var tank = Hire(sim, Arena, ("tank", Center)).Single();
            sim.SetKnownLevel(tank, Taunt, level);
            var rat = Rats(sim, At(0f, 3.5f)).Single();

            Use(sim, tank, Taunt, rat);

            var cooldown = sim.EntityManager.GetBuffer<SkillCooldown>(tank).AsNativeArray().ToArray().Single(entry => entry.SkillId == new ContentId(Taunt));
            Assert.That(cooldown.ReadyTick - sim.CurrentTick, Is.EqualTo(cooldownTicks));
            Assert.That(EffectOn(sim, rat).RemainingTicks, Is.EqualTo(TauntContent.DurationTicks), "as long on every level");
        }

        [TestCase(1, 1)]
        [TestCase(1, 2)]
        public void SecondTaunter_SameOrHigherLevel_TakesOver(int firstLevel, int secondLevel)
        {
            using var sim = NewTauntSim();
            var (first, second, rat) = TauntTwice(sim, firstLevel, secondLevel);

            Assert.That(EffectOn(sim, rat).Source, Is.EqualTo(second));
            Assert.That(TargetOf(sim, rat), Is.EqualTo(second));
            Assert.That(DamageDealt(sim, rat), Is.EqualTo(-50), "halved once");

            sim.RequestDamage(first, 1_000_000);
            sim.Tick(2);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(second), "the first one's fall is nothing to it any more");
        }

        /// <summary>Requests on one target land by the source's PersistentId, so the one hired later is the last to land.</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void TwoTauntsInOneTick_HigherIdWins(bool isLaterHiredFirst)
        {
            using var sim = NewTauntSim();
            var heroes = Hire(sim, Arena, ("first", Center), ("second", Center + new float2(-3f, 0f)));
            var rat = Rats(sim, Center + new float2(-1.5f, 0f)).Single();
            sim.Tick();

            foreach (var hero in isLaterHiredFirst ? heroes.Reverse() : heroes)
            {
                sim.OrderSkill(hero, Taunt, rat);
            }

            sim.Tick();
            Assert.That(heroes.Select(hero => sim.EntityManager.GetBuffer<SkillCooldown>(hero).Length), Has.All.EqualTo(1), "precondition: both used it");
            sim.Tick();

            Assert.That(EffectOn(sim, rat).Source, Is.EqualTo(heroes[1]));
            Assert.That(TargetOf(sim, rat), Is.EqualTo(heroes[1]));
            Assert.That(DamageDealt(sim, rat), Is.EqualTo(-50), "halved once");
        }

        [Test]
        public void SecondTaunter_LowerLevel_Refused()
        {
            using var sim = NewTauntSim();
            var (first, _, rat) = TauntTwice(sim, firstLevel: 2, secondLevel: 1);

            Assert.That(EffectOn(sim, rat).Source, Is.EqualTo(first));
            Assert.That(TargetOf(sim, rat), Is.EqualTo(first));
        }

        /// <summary>
        /// The same bites, with their spread and crits, by a rat whose taunt halves and by one whose taunt changes nothing: each
        /// hit is half the other's final damage, rounded half up.
        /// </summary>
        [Test]
        public void Taunted_DealsHalf()
        {
            var halved = Bites(isHalved: true);
            var full = Bites(isHalved: false);

            Assert.That(full.Select(hit => hit.IsCritical), Has.Some.True.And.Some.False, "precondition");
            Assert.That(full.Select(hit => hit.Amount % 2), Has.Some.EqualTo(1), "precondition: something to round");
            Assert.That(halved, Is.EqualTo(full.Select(hit => ((hit.Amount + 1) / 2, hit.IsCritical))));
        }

        [TestCase(-50)]
        [TestCase(-100)]
        public void Taunted_NeverBelowMinDamage(int damageDealt)
        {
            var content = TauntingContent();
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.Attack = 5;
            content.Effects.Find(effect => effect.Key == TauntContent.Taunted).Modifiers[0] = new StatModifier { Stat = StatType.DamageDealt, Flat = damageDealt };
            using var sim = NewTauntSim(content);
            var tank = Hire(sim, Arena, ("tank", Center)).Single();
            var rat = Rats(sim, At(0f, 0.8f)).Single();
            Use(sim, tank, Taunt, rat);

            TickUntil(sim, () => Hits(sim).Length > 0, 30);

            Assert.That(DamageDealt(sim, rat), Is.EqualTo(damageDealt), "precondition");
            Assert.That(Hits(sim).Single().Points(), Is.EqualTo(1), "5 attack against 300 defense, cut by half or all: 1, and no less");
        }

        [Test]
        public void Taunted_PoisonUnchanged()
        {
            using var sim = NewTauntSim();
            var tank = Hire(sim, Arena, ("tank", Center)).Single();
            var rat = Rats(sim, At(0f, 3.5f)).Single();
            sim.EntityManager.GetBuffer<ActiveEffect>(tank).Add(new ActiveEffect { EffectId = new ContentId("poison"), Level = 1, PowerPercent = 100, HitDamage = PointReads.Hundredths(3), Source = rat, RemainingTicks = 50 });
            Use(sim, tank, Taunt, rat);
            sim.Tick();

            TickUntil(sim, () => Hits(sim).Length > 0, 20);

            Assert.That(DamageDealt(sim, rat), Is.EqualTo(-50), "precondition");
            var hit = Hits(sim).Single();
            Assert.That((hit.Source, hit.IsOverTime, hit.Points()), Is.EqualTo((rat, true, 3)));
        }

        /// <summary>An arrow keeps what its shooter had when it left; the next one is halved.</summary>
        [Test]
        public void ArcherTauntedMidFlight_ArrowFull()
        {
            var content = new ShootContent().Add(TauntingContent());
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.Attack = 24;
            using var sim = NewSim(content);
            var tank = Hire(sim, Arena, ("tank", Center)).Single();
            var archer = Rats(sim, At(0f, 4f)).Single();
            Use(sim, archer, ShootContent.Shoot, tank);
            Assert.That(sim.Projectiles(), Has.Length.EqualTo(1), "precondition: in the air");

            sim.OrderSkill(tank, Taunt, archer);
            sim.Tick();
            Assert.That((IsTaunted(sim, archer), Lost(sim, tank)), Is.EqualTo((true, 0)), "precondition: taunted before it lands");
            sim.Tick(10);
            Assert.That(Lost(sim, tank), Is.EqualTo(8), "24 attack against 300 defense");

            Use(sim, archer, ShootContent.Shoot, tank);
            sim.Tick(10);
            Assert.That(Lost(sim, tank), Is.EqualTo(8 + 4));
        }

        /// <summary>An enemy that goes for the taunter attacks its group: members in defend mode take it before a nearer idle one.</summary>
        [Test]
        public void DefendMode_TauntedEnemyCountsAsAttacker()
        {
            using var sim = new SimTestWorld(TauntingContent(), ticks: 1);
            var heroes = Hire(sim, Arena, ("tank", new float2(1.5f, 1.5f)), ("mate", new float2(5.5f, 1.5f)));
            var idle = sim.SpawnEnemy("rat", Arena, new float2(9.3f, 1.5f));
            var taunted = sim.SpawnEnemy("rat", Arena, new float2(1.5f, 5.5f));
            // The sensor sees the physics world of the tick before.
            sim.Tick(2);
            Assert.That(math.distance(MoveTarget(sim, heroes[1]), PositionOf(sim, idle)), Is.LessThan(0.2f), "precondition: the nearest one");

            // The taunt has just landed.
            sim.EntityManager.GetBuffer<ActiveEffect>(taunted).Add(new ActiveEffect { EffectId = new ContentId(TauntContent.Taunted), Level = 1, PowerPercent = 100, Source = heroes[0], RemainingTicks = TauntContent.DurationTicks, AppliedTick = sim.CurrentTick });
            sim.Tick(2);

            Assert.That(TargetOf(sim, taunted), Is.EqualTo(heroes[0]), "precondition");
            Assert.That(math.distance(MoveTarget(sim, heroes[1]), PositionOf(sim, taunted)), Is.LessThan(0.2f));
        }

        /// <summary>Autobattle uses it as any attack skill, alone too (Yura, 2026-12-23), and fights on between two uses.</summary>
        [Test]
        public void Autobattle_Alone_Used()
        {
            using var sim = new SimTestWorld(TauntingContent(), ticks: 1);
            var hero = Hire(sim, Arena, ("hero", new float2(1.5f, 1.5f))).Single();
            sim.SetKnownLevel(hero, Taunt, 1);
            sim.PutOnBar(hero, 0, Taunt, isLooped: true);
            var rat = Rats(sim, new float2(3.5f, 1.5f)).Single();

            var swung = sim.SkillsSwung(hero, TauntContent.CooldownTicks + 20);

            Assert.That(swung.Count(skill => skill == new ContentId(Taunt)), Is.EqualTo(2), "at once and as soon as it is ready again");
            Assert.That(swung, Does.Contain(new ContentId("slash")));
            Assert.That(Lost(sim, rat), Is.GreaterThan(0));
        }

        /// <summary>An enemy's chunk still has room for sixteen (dots-guidelines, Components: the chunk budget).</summary>
        [Test]
        public void Enemy_ChunkHoldsSixteen()
        {
            using var sim = NewTauntSim();
            var rat = Rats(sim, Center).Single();

            Assert.That(sim.EntityManager.GetChunk(rat).Capacity, Is.GreaterThanOrEqualTo(16));
        }

        /// <summary>A kind that can charge pays for it, and only that kind.</summary>
        [Test]
        public void ChargingEnemy_ChunkHoldsFifteen()
        {
            using var sim = NewTauntSim(new BoarContent().Add(TauntingContent()));
            var boar = sim.SpawnEnemy(BoarContent.Boar, Field, Center);

            Assert.That(sim.EntityManager.GetChunk(boar).Capacity, Is.EqualTo(15));
        }

        [Test]
        public void SameSeed_SameResult()
        {
            var first = Fight(seed: 7);

            Assert.That(Fight(seed: 7), Is.EqualTo(first));
            Assert.That(Fight(seed: 8), Is.Not.EqualTo(first), "the seed matters: a resisted taunt, a crit");
        }

        /// <summary>The test content with the taunt; rats that hardly move, see 2 tiles and live for ever, and characters that do too.</summary>
        private ContentDefinitions TauntingContent()
        {
            var content = new TauntContent().Add(new TestContent().Create());
            var rat = content.Enemies.Find(enemy => enemy.Key == "rat");
            (rat.Stats.MaxHp, rat.Stats.MoveSpeed, rat.AggroRange) = (100_000, 1, AggroRange);
            content.Classes.Find(definition => definition.Key == "warrior").BaseStats.MaxHp = 100_000;
            content.Locations.Find(location => location.Key == Field).SpawnZones.Clear();
            return content;
        }

        /// <summary>A world in which only the enemies decide, after its first tick.</summary>
        private SimTestWorld NewTauntSim(ContentDefinitions? content = null, uint seed = 1)
        {
            var sim = new SimTestWorld(content ?? TauntingContent(), seed, ticks: 1);
            try
            {
                sim.DisableSystem<CharacterDecisionSystem>();
                return sim;
            }
            catch
            {
                sim.Dispose();
                throw;
            }
        }

        /// <summary>Warriors in one group, the first of them its leader, each at its local position.</summary>
        private Entity[] Hire(SimTestWorld sim, string location, params (string Name, float2 Position)[] heroes)
        {
            var hired = heroes.Select(hero => sim.Hire(hero.Name, "warrior")).ToArray();
            sim.SendGroup(sim.CreateGroup(hired), location);
            for (int i = 0; i < hired.Length; i++)
            {
                sim.Teleport(hired[i], heroes[i].Position);
            }

            return hired;
        }

        /// <summary>A rat 3 tiles from the tank that goes for the mate 1.4 from it, out of its bite.</summary>
        private (Entity Tank, Entity Mate, Entity Rat) TankMateAndRat(SimTestWorld sim)
        {
            var heroes = Hire(sim, Arena, ("tank", Center), ("mate", Center + new float2(3f, 1.4f)));
            var rat = Rats(sim, Center + new float2(3f, 0f)).Single();
            sim.Tick(2);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(heroes[1]), "precondition: the nearest");
            return (heroes[0], heroes[1], rat);
        }

        /// <summary>Two taunters on both sides of a rat, the second a few ticks after the first; after the next decision.</summary>
        private (Entity First, Entity Second, Entity Rat) TauntTwice(SimTestWorld sim, int firstLevel, int secondLevel)
        {
            var heroes = Hire(sim, Arena, ("first", Center), ("second", Center + new float2(-3f, 0f)));
            sim.SetKnownLevel(heroes[0], Taunt, firstLevel);
            sim.SetKnownLevel(heroes[1], Taunt, secondLevel);
            var rat = Rats(sim, Center + new float2(-1.5f, 0f)).Single();
            Use(sim, heroes[0], Taunt, rat);
            sim.Tick(5);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(heroes[0]), "precondition");
            Use(sim, heroes[1], Taunt, rat);
            sim.Tick();
            return (heroes[0], heroes[1], rat);
        }

        /// <summary>What a taunted rat beside the tank bites for, in order, with a spread of 50% and a crit every other time.</summary>
        private (int Amount, bool IsCritical)[] Bites(bool isHalved)
        {
            var content = TauntingContent();
            var stats = content.Enemies.Find(enemy => enemy.Key == "rat").Stats;
            (stats.Attack, stats.BasicCritChance, stats.BasicCritPower) = (61, 500, 150);
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats = stats;
            var taunted = content.Effects.Find(effect => effect.Key == TauntContent.Taunted);
            taunted.DurationTicks = 400;
            if (!isHalved)
            {
                taunted.Modifiers.Clear();
            }

            using var sim = NewTauntSim(content);
            var rules = sim.GetSingleton<CombatRules>();
            rules.DamageSpreadPercent = 50;
            sim.SetSingleton(rules);
            var tank = Hire(sim, Arena, ("tank", Center)).Single();
            var rat = Rats(sim, At(0f, 0.8f)).Single();
            // Its first bite is a taunted one.
            sim.DisableSystem<EnemyDecisionSystem>();
            Use(sim, tank, Taunt, rat);
            sim.EnableSystem<EnemyDecisionSystem>();
            var bites = new List<(int, bool)>();
            for (int tick = 0; tick < taunted.DurationTicks; tick++)
            {
                sim.Tick();
                bites.AddRange(Hits(sim).Select(hit => (hit.Amount, hit.IsCritical)));
            }

            Assert.That(bites, Has.Count.GreaterThan(20), "precondition");
            return bites.ToArray();
        }

        /// <summary>Two looping taunters against rats that resist half the taunts and crit; the state after 20 seconds.</summary>
        private ulong Fight(uint seed)
        {
            var content = TauntingContent();
            var rat = content.Enemies.Find(enemy => enemy.Key == "rat");
            (rat.Stats.DebuffResist, rat.Stats.BasicCritChance, rat.Stats.BasicCritPower, rat.Stats.MoveSpeed, rat.AggroRange) = (100, 500, 200, 100, 5f);
            using var sim = new SimTestWorld(content, seed, ticks: 1);
            var heroes = Hire(sim, Arena, ("first", Center), ("second", Center + new float2(-2f, 0f)));
            foreach (var hero in heroes)
            {
                sim.SetKnownLevel(hero, Taunt, 1);
                sim.PutOnBar(hero, 0, Taunt, isLooped: true);
            }

            Rats(sim, At(0f, 3f), At(90f, 3f), At(270f, 3f), At(45f, 3.5f));
            sim.Tick(200);
            return new SimStateHasher().Hash(sim);
        }

        private void TickUntil(SimTestWorld sim, Func<bool> isReached, int maxTicks)
        {
            int ticks = 0;
            do
            {
                sim.Tick();
                ticks++;
            }
            while (!isReached() && ticks < maxTicks);

            Assert.That(isReached(), Is.True, $"reached in {maxTicks} ticks");
        }

        private void RejoinAlive(SimTestWorld sim, Entity character)
        {
            sim.Rejoin(sim.EntityManager.GetComponentData<GroupMember>(character).Group);
            Assert.That(sim.EntityManager.HasComponent<Team>(character), Is.True, "precondition: alive in the location again");
        }

        /// <summary>No taunt and none of its modifiers left, and the enemy's own choice of a target.</summary>
        private void AssertFree(SimTestWorld sim, Entity enemy, Entity target)
        {
            Assert.That(TargetOf(sim, enemy), Is.EqualTo(target));
            Assert.That(IsTaunted(sim, enemy), Is.False);
            Assert.That(DamageDealt(sim, enemy), Is.Zero);
        }

        private bool IsTaunted(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetBuffer<ActiveEffect>(unit).AsNativeArray().ToArray().Any(effect => effect.EffectId == new ContentId(TauntContent.Taunted));
        }

        private ActiveEffect EffectOn(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetBuffer<ActiveEffect>(unit).AsNativeArray().ToArray().Single(effect => effect.EffectId == new ContentId(TauntContent.Taunted));
        }

        private int DamageDealt(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<FinalStats>(unit).Value.DamageDealt;
        }

        private bool IsSwinging(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.IsComponentEnabled<Swing>(unit);
        }

        private Entity TargetOf(SimTestWorld sim, Entity enemy)
        {
            return sim.EntityManager.GetComponentData<EnemyTarget>(enemy).Value;
        }

        private float2 MoveTarget(SimTestWorld sim, Entity unit)
        {
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(unit), Is.True, "it walks");
            return sim.EntityManager.GetComponentData<MoveIntent>(unit).TargetPosition;
        }

        private float2 PositionOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<LocalTransform>(unit).Position.xy;
        }
    }
}
