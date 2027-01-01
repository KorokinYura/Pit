using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Combat
{
    /// <summary>
    /// Skills with several hits (Plan 06 M6): twin strikes one enemy within a tile twice, Interval ticks apart, the first time
    /// in the tick it is ordered in. The tests of what ends a use give it a third hit, which must not land either.
    /// </summary>
    public sealed class MultiHitTests : AreaHitFixture
    {
        private const string Twin = "twin";
        private const string Shoot = ShootContent.Shoot;
        private const int Interval = 3;
        private const int Lethal = 1_000_000;
        private static readonly float2 Right = new float2(1f, 0f);

        [Test]
        public void TwoHits_IntervalApart()
        {
            var content = TwinStrikes();
            Skill(content, Twin).ImpactTicks = 2;
            using var sim = NewSim(content);
            var hero = Hero(sim);
            var rat = Rats(sim, At(0f, 1.1f))[0];

            Use(sim, hero, Twin, rat);
            uint start = sim.CurrentTick;
            AssertSwings(sim, hero, start, start + 2, hitsLeft: 1);
            sim.Tick();
            Assert.That(Lost(sim, rat), Is.Zero, "before the first");
            sim.Tick();
            Assert.That(Lost(sim, rat), Is.EqualTo(Damage), "the first");
            AssertSwings(sim, hero, start + 2, start + 2 + Interval, hitsLeft: 0);
            sim.Tick(Interval - 1);
            Assert.That(Lost(sim, rat), Is.EqualTo(Damage), "between them");
            sim.Tick();
            Assert.That(Lost(sim, rat), Is.EqualTo(2 * Damage), "the second");
            Assert.That(IsSwinging(sim, hero), Is.False);
            sim.Tick(2 * Interval);
            Assert.That(Lost(sim, rat), Is.EqualTo(2 * Damage), "no third");
        }

        /// <summary>A swing keeps its level and hits in fewer bytes than an int: the most a content bake allows fits.</summary>
        [Test]
        public void Swing_HoldsTheLargestLevelAndHits()
        {
            var swing = new Swing
            {
                Level = ActiveEffect.MaxStrength,
                HitsLeft = ContentBlobBuilder.MaxHitCount - 1,
                HitIndex = ContentBlobBuilder.MaxHitCount - 1,
            };

            Assert.That((swing.Level, swing.HitsLeft, swing.HitIndex), Is.EqualTo((ActiveEffect.MaxStrength, ContentBlobBuilder.MaxHitCount - 1, ContentBlobBuilder.MaxHitCount - 1)));
        }

        /// <summary>Which hit of the use is next, for whoever draws it; every use counts anew.</summary>
        [Test]
        public void HitIndex_CountsTheUsesHits()
        {
            var content = TwinStrikes(hits: 3);
            Skill(content, Twin).ImpactTicks = 1;
            using var sim = NewSim(content);
            var hero = Hero(sim);
            var rat = Rats(sim, At(0f, 1.1f))[0];
            var perUse = new List<int[]>();
            for (int use = 0; use < 2; use++)
            {
                Use(sim, hero, Twin, rat);
                var indices = new List<int>();
                for (int i = 0; i < 3; i++)
                {
                    Assert.That(IsSwinging(sim, hero), Is.True, $"precondition: hit {i} is to come");
                    indices.Add(sim.EntityManager.GetComponentData<Swing>(hero).HitIndex);
                    sim.Tick(i == 0 ? 1 : Interval);
                }

                Assert.That(IsSwinging(sim, hero), Is.False, "precondition: over");
                perUse.Add(indices.ToArray());
                sim.Tick(10);
            }

            Assert.That(perUse, Is.EqualTo(new[] { new[] { 0, 1, 2 }, new[] { 0, 1, 2 } }));
        }

        [Test]
        public void ManaAndCooldown_SpentOnce()
        {
            using var sim = NewSim(TwinStrikes());
            var hero = Hero(sim);
            var rat = Rats(sim, At(0f, 1.1f))[0];
            int mana = sim.EntityManager.GetComponentData<Mana>(hero).Current;

            Use(sim, hero, Twin, rat);
            uint ready = ReadyTick(sim, hero, Twin);
            Assert.That(ready, Is.EqualTo(sim.CurrentTick + 10), "from the start");
            sim.Tick(Interval);

            Assert.That(Lost(sim, rat), Is.EqualTo(2 * Damage), "precondition: both landed");
            Assert.That(ReadyTick(sim, hero, Twin), Is.EqualTo(ready));
            Assert.That(sim.EntityManager.GetComponentData<Mana>(hero).Current, Is.EqualTo(mana - 8));
        }

        [Test]
        public void EachHit_RollsOwn()
        {
            var uses = RollingUses();

            Assert.That(uses.Any(use => use.First.IsCritical != use.Second.IsCritical), Is.True, "a crit of its own");
            Assert.That(uses.Any(use => use.First.IsCritical == use.Second.IsCritical && use.First.Amount != use.Second.Amount), Is.True, "a spread of its own");
        }

        [Test]
        public void SameSeed_SameResult()
        {
            Assert.That(RollingUses(), Is.EqualTo(RollingUses()));
        }

        [Test]
        public void EachHit_StatsOfItsTick()
        {
            using var sim = NewSim(TwinStrikes());
            var hero = Hero(sim);
            var rat = Rats(sim, At(0f, 1.1f))[0];

            Use(sim, hero, Twin, rat);
            Assert.That(Lost(sim, rat), Is.EqualTo(Damage), "precondition: the first landed");
            sim.AddModifier(hero, StatType.Attack, 8);
            sim.Tick(Interval);

            Assert.That(Lost(sim, rat), Is.EqualTo(Damage + Damage + 8));
        }

        [Test]
        public void TargetDiesAfterFirst_RestLost()
        {
            using var sim = NewSim(TwinStrikes(hits: 3));
            var hero = Hero(sim);
            var rats = Rats(sim, At(0f, 1.1f), At(90f, 1.1f));

            Use(sim, hero, Twin, rats[0]);
            sim.RequestDamage(rats[0], Lethal);
            sim.Tick();
            Assert.That(sim.EntityManager.Exists(rats[0]), Is.False, "precondition: dead between the hits");
            sim.Tick(Interval - 1);

            Assert.That(IsSwinging(sim, hero), Is.False, "the second reached nobody and ended the use");
            Assert.That(Lost(sim, rats[1]), Is.Zero, "it doesn't turn to another");
        }

        [Test]
        public void TargetWalksOut_RestLost()
        {
            using var sim = NewSim(TwinStrikes(hits: 3));
            var hero = Hero(sim);
            var rat = Rats(sim, At(0f, 1.1f))[0];

            Use(sim, hero, Twin, rat);
            sim.Teleport(rat, At(0f, 3f));
            sim.Tick(Interval);
            Assert.That(IsSwinging(sim, hero), Is.False, "the second reached nobody and ended the use");
            sim.Teleport(rat, At(0f, 1.1f));
            sim.Tick(2 * Interval);

            Assert.That(Lost(sim, rat), Is.EqualTo(Damage), "back in reach for the third");
        }

        [Test]
        public void MoveOrderBetweenHits_LandsTheRest_ThenWalks()
        {
            using var sim = NewSim(TwinStrikes(hits: 3));
            var hero = Hero(sim);
            sim.Observe(sim.EntityManager.GetComponentData<GroupMember>(hero).Group);
            sim.SetControlMode(hero, ControlMode.Manual);
            sim.SetAutoAttack(hero, false);
            var rat = Rats(sim, At(0f, 1.1f))[0];

            Use(sim, hero, Twin, rat);
            uint ready = ReadyTick(sim, hero, Twin);
            sim.EnableSystem<CharacterDecisionSystem>();
            sim.OrderManualMove(hero, At(180f, 1f));
            Assert.That(IsSwinging(sim, hero), Is.True);
            sim.Tick(2 * Interval - 1);

            Assert.That((Lost(sim, rat), IsSwinging(sim, hero)), Is.EqualTo((3 * Damage, false)));
            Assert.That(ReadyTick(sim, hero, Twin), Is.EqualTo(ready), "the cooldown is spent once");
            Assert.That(math.distance(sim.LocalPosition(hero), Center), Is.LessThan(0.01f), "it stood");
            sim.Tick(20);
            Assert.That(math.distance(sim.LocalPosition(hero), At(180f, 1f)), Is.LessThan(0.15f), "then it walked");
        }

        [Test]
        public void StopBetweenHits_NoMoreHits()
        {
            using var sim = NewSim(TwinStrikes(hits: 3));
            var hero = Hero(sim);
            sim.Observe(sim.EntityManager.GetComponentData<GroupMember>(hero).Group);
            sim.SetControlMode(hero, ControlMode.Manual);
            var rat = Rats(sim, At(0f, 1.1f))[0];

            Use(sim, hero, Twin, rat);
            uint ready = ReadyTick(sim, hero, Twin);
            int lost = Lost(sim, rat);
            sim.OrderManualStop(hero);
            sim.Tick(3 * Interval);

            Assert.That((Lost(sim, rat), IsSwinging(sim, hero)), Is.EqualTo((lost, false)));
            Assert.That(lost, Is.LessThan(3 * Damage), "precondition: hits were left");
            Assert.That(ReadyTick(sim, hero, Twin), Is.EqualTo(ready), "the cooldown stays spent");
        }

        [Test]
        public void RecallBetweenHits_NoHit()
        {
            using var sim = NewSim(TwinStrikes());
            var hero = Hero(sim);
            var group = sim.EntityManager.GetComponentData<GroupMember>(hero).Group;
            var rat = Rats(sim, At(0f, 1.1f))[0];

            Use(sim, hero, Twin, rat);
            sim.Recall(group);
            sim.SendGroup(group, Arena);
            sim.Teleport(hero, Center);
            sim.Tick(2 * Interval);

            Assert.That(Lost(sim, rat), Is.EqualTo(Damage));
            Assert.That(IsSwinging(sim, hero), Is.False);
        }

        [Test]
        public void UserDiesBetweenHits_NoHit()
        {
            using var sim = NewSim(TwinStrikes());
            var hero = Hero(sim);
            var rat = Rats(sim, At(0f, 1.1f))[0];

            Use(sim, hero, Twin, rat);
            sim.RequestDamage(hero, Lethal);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.True, "precondition: fell between the hits");
            sim.Tick(2 * Interval);

            Assert.That(Lost(sim, rat), Is.EqualTo(Damage));
        }

        [TestCase(SkillKind.Physical, StatType.AttackSpeed, 0, Interval)]
        [TestCase(SkillKind.Physical, StatType.AttackSpeed, 50, 2)]
        [TestCase(SkillKind.Physical, StatType.AttackSpeed, 400, 1)]
        [TestCase(SkillKind.Physical, StatType.CastSpeed, 400, Interval)]
        [TestCase(SkillKind.Magic, StatType.CastSpeed, 50, 2)]
        public void Interval_ShortenedByAttackSpeed_AtLeastOneTick(SkillKind kind, StatType speed, int bonus, int expected)
        {
            var content = TwinStrikes();
            Skill(content, Twin).Kind = kind;
            using var sim = NewSim(content);
            var hero = Hero(sim);
            var rat = Rats(sim, At(0f, 1.1f))[0];
            sim.AddModifier(hero, speed, bonus);

            Use(sim, hero, Twin, rat);

            AssertSwings(sim, hero, sim.CurrentTick, sim.CurrentTick + (uint)expected, hitsLeft: 0);
            sim.Tick(expected);
            Assert.That(Lost(sim, rat), Is.EqualTo(2 * Damage));
        }

        [Test]
        public void AreaSkill_SecondHit_CollectsAgain()
        {
            using var sim = NewSim(Repeated(AreaContent.Spin, hits: 2));
            var hero = Hero(sim);
            var rats = Rats(sim, At(0f, 1.3f), At(90f, 3f), At(180f, 1.3f));

            Use(sim, hero, AreaContent.Spin, rats[0]);
            AssertArea(sim, hero, AreaContent.Spin, hero);
            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.EqualTo(new[] { Damage, 0, Damage }));
            sim.Teleport(rats[0], At(0f, 3f));
            sim.Teleport(rats[1], At(90f, 1.3f));
            sim.Tick(Interval);

            AssertArea(sim, hero, AreaContent.Spin, hero);
            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.EqualTo(new[] { Damage, Damage, 2 * Damage }));
        }

        /// <summary>The empty hit is still an area that landed, and the last one: whoever comes back is safe from a third.</summary>
        [TestCase(AreaContent.Spin)]
        [TestCase(AreaContent.Sweep)]
        public void Area_NobodyLeft_RaisedOnceMore_ThenOver(string skill)
        {
            using var sim = NewSim(Repeated(skill, hits: 3));
            var hero = Hero(sim);
            var rat = Rats(sim, At(0f, 1.3f))[0];

            Use(sim, hero, skill, rat);
            sim.Teleport(rat, At(0f, 4f));
            sim.Tick(Interval);
            AssertArea(sim, hero, skill, hero, skill == AreaContent.Sweep ? Right : float2.zero);
            Assert.That(Hits(sim), Is.Empty);
            Assert.That(IsSwinging(sim, hero), Is.False);
            sim.Teleport(rat, At(0f, 1.3f));
            sim.Tick(Interval);

            Assert.That(Areas(sim), Is.Empty);
            Assert.That(Lost(sim, rat), Is.EqualTo(Damage));
        }

        /// <summary>An area around the target needs its target: a neighbour still inside doesn't keep the use going.</summary>
        [Test]
        public void AreaAroundTarget_TargetDead_NeighbourTakesNoMore()
        {
            using var sim = NewSim(Repeated(AreaContent.Blast, hits: 3));
            var hero = Hero(sim);
            var target = Center + new float2(2.5f, 0f);
            var rats = Rats(sim, target, target + new float2(0f, 1.2f));

            Use(sim, hero, AreaContent.Blast, rats[0]);
            Assert.That(Lost(sim, rats[1]), Is.EqualTo(Damage), "precondition: the neighbour is in the circle");
            sim.RequestDamage(rats[0], Lethal);
            sim.Tick(Interval);
            Assert.That(IsSwinging(sim, hero), Is.False, "the second reached nobody and ended the use");
            sim.Tick(2 * Interval);

            Assert.That(Lost(sim, rats[1]), Is.EqualTo(Damage));
        }

        [Test]
        public void Cone_SecondHit_SameDirection()
        {
            using var sim = NewSim(Repeated(AreaContent.Sweep, hits: 2));
            var hero = Hero(sim);
            var rats = Rats(sim, At(0f, 1.5f), At(35f, 1.5f));

            Use(sim, hero, AreaContent.Sweep, rats[0]);
            sim.Teleport(rats[0], At(180f, 1.5f));
            sim.Tick(Interval);

            AssertArea(sim, hero, AreaContent.Sweep, hero, Right);
            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.EqualTo(new[] { Damage, 2 * Damage }));
        }

        [Test]
        public void Shot_LaunchesOnePerHit()
        {
            using var sim = NewSim(Repeated(Shoot, hits: 2));
            var hero = Hero(sim);
            sim.Teleport(hero, At(180f, 3f));
            var rat = Rats(sim, At(0f, 1f))[0];

            Use(sim, hero, Shoot, rat);
            uint start = sim.CurrentTick;

            Assert.That(LaunchTicks(sim, 4 * Interval), Is.EqualTo(new[] { start, start + Interval }));
            Assert.That(Lost(sim, rat), Is.EqualTo(2 * Damage), "both arrived");
        }

        [Test]
        public void Shot_TargetGone_NoMoreLaunched()
        {
            using var sim = NewSim(Repeated(Shoot, hits: 3));
            var hero = Hero(sim);
            sim.Teleport(hero, At(180f, 3f));
            var rat = Rats(sim, At(0f, 1f))[0];

            Use(sim, hero, Shoot, rat);
            uint start = sim.CurrentTick;
            sim.RequestDamage(rat, Lethal);

            Assert.That(LaunchTicks(sim, 4 * Interval), Is.EqualTo(new[] { start }));
            Assert.That(IsSwinging(sim, hero), Is.False);
        }

        [Test]
        public void Unit_StandsAndStartsNothing_UntilLastHit()
        {
            using var sim = NewSim(TwinStrikes());
            var hero = Hero(sim);
            var rat = Rats(sim, At(0f, 1.1f))[0];

            Use(sim, hero, Twin, rat);
            var place = sim.LocalPosition(hero);
            sim.OrderMove(hero, At(180f, 3f));
            for (int i = 1; i <= Interval; i++)
            {
                sim.OrderSkill(hero, "whirlwind", rat);
                sim.Tick();
                Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.Swinging), $"{i} ticks after the first hit");
                Assert.That(sim.LocalPosition(hero), Is.EqualTo(place), $"{i} ticks after the first hit");
            }

            Assert.That(Lost(sim, rat), Is.EqualTo(2 * Damage), "precondition: the last landed");
            sim.Tick();
            Assert.That(sim.LocalPosition(hero).x, Is.LessThan(place.x), "walks on");
        }

        [Test]
        public void RaiseMidSwing_KeepsLevel()
        {
            var content = TwinStrikes();
            Skill(content, Twin).Raises.Add(new SkillLevelDefinition { CooldownTicks = 10, DamagePercent = 200 });
            using var sim = NewSim(content);
            var hero = Hero(sim);
            sim.SetKnownLevel(hero, Twin, 1);
            var rat = Rats(sim, At(0f, 1.1f))[0];

            Use(sim, hero, Twin, rat);
            sim.SetKnownLevel(hero, Twin, 2);
            sim.Tick(Interval);
            Assert.That(Lost(sim, rat), Is.EqualTo(2 * Damage));

            sim.Tick(10);
            Use(sim, hero, Twin, rat);
            Assert.That(Lost(sim, rat), Is.EqualTo(4 * Damage), "the next use counts at the new level");
        }

        /// <summary>The area skills, shoot, and twin with so many hits.</summary>
        private ContentDefinitions TwinStrikes(int hits = 2)
        {
            var content = new ShootContent().Add(AreaSkills());
            content.Skills.Add(new SkillDefinition { Key = Twin, Target = SkillTarget.Enemy, Range = 1f, HitCount = hits, HitIntervalTicks = Interval, CooldownTicks = 10, ManaCost = 8, DamagePercent = 100 });
            return content;
        }

        /// <summary>The same content with another of its skills landing so many hits.</summary>
        private ContentDefinitions Repeated(string key, int hits)
        {
            var content = TwinStrikes();
            (Skill(content, key).HitCount, Skill(content, key).HitIntervalTicks) = (hits, Interval);
            return content;
        }

        /// <summary>What both hits of eight uses of twin dealt, each rolling its crit and its spread.</summary>
        private List<((int Amount, bool IsCritical) First, (int Amount, bool IsCritical) Second)> RollingUses()
        {
            using var sim = NewRollingSim(TwinStrikes());
            var hero = Hero(sim);
            var rat = Rats(sim, At(0f, 1.1f))[0];
            var uses = new List<((int, bool), (int, bool))>();
            for (int i = 0; i < 8; i++)
            {
                Use(sim, hero, Twin, rat);
                var first = Hits(sim).Single();
                sim.Tick(Interval);
                var second = Hits(sim).Single();
                uses.Add(((first.Amount, first.IsCritical), (second.Amount, second.IsCritical)));
                sim.Tick(10);
            }

            return uses;
        }

        /// <summary>The launch ticks of the projectiles seen in the air now and over so many ticks, in order.</summary>
        private uint[] LaunchTicks(SimTestWorld sim, int ticks)
        {
            var launches = new SortedSet<uint>();
            for (int i = 0; i <= ticks; i++)
            {
                launches.UnionWith(sim.Projectiles().Select(shot => sim.EntityManager.GetComponentData<Projectile>(shot).LaunchTick));
                sim.Tick();
            }

            return launches.ToArray();
        }

        private void AssertSwings(SimTestWorld sim, Entity unit, uint startTick, uint impactTick, int hitsLeft)
        {
            var swing = sim.EntityManager.GetComponentData<Swing>(unit);
            Assert.That(IsSwinging(sim, unit), Is.True);
            Assert.That((swing.StartTick, swing.ImpactTick, swing.HitsLeft), Is.EqualTo((startTick, impactTick, hitsLeft)));
        }

        private bool IsSwinging(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.IsComponentEnabled<Swing>(unit);
        }

        private uint ReadyTick(SimTestWorld sim, Entity unit, string skill)
        {
            return sim.EntityManager.GetBuffer<SkillCooldown>(unit).AsNativeArray().ToArray().Single(cooldown => cooldown.SkillId == new ContentId(skill)).ReadyTick;
        }
    }
}
