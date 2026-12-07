using System.Collections.Generic;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;

namespace Pit.Tests.Combat
{
    /// <summary>
    /// Swings: a skill starts at its use and lands at its impact. Test content gives slash, bite, whirlwind, spark,
    /// battle_cry and drink_bandage an ImpactTicks of 3 (slash: 12 damage on a rat with 30 HP, cooldown 10).
    /// </summary>
    public sealed class SwingTests
    {
        private const string Arena = "arena";
        private const int Impact = 3;
        private static readonly float2 RatPosition = new float2(2.5f, 1.5f);
        /// <summary>In slash range of a rat at <see cref="RatPosition"/>, on its other side from the entry.</summary>
        private static readonly float2 BesideRat = new float2(3.5f, 1.5f);

        [Test]
        public void ImpactTicksZero_LandsInStartTick()
        {
            using var sim = NewSim(new TestContent().Create());
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, RatPosition);

            sim.OrderSkill(hero, "slash", rat);
            sim.Tick();

            Assert.That(Hp(sim, rat), Is.EqualTo(18));
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.False);
        }

        [Test]
        public void Swing_LandsAtImpactTick_NotBefore()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, RatPosition);

            sim.OrderSkill(hero, "slash", rat);
            sim.Tick();
            uint start = sim.CurrentTick;
            var swing = sim.EntityManager.GetComponentData<Swing>(hero);

            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.True);
            Assert.That((swing.SkillId, swing.Target, swing.StartTick, swing.ImpactTick), Is.EqualTo((new ContentId("slash"), rat, start, start + Impact)));
            Assert.That(Hp(sim, rat), Is.EqualTo(30), "start tick");
            sim.Tick();
            Assert.That(Hp(sim, rat), Is.EqualTo(30), "1 tick after the start");
            sim.Tick();
            Assert.That(Hp(sim, rat), Is.EqualTo(30), "2 ticks after the start");
            sim.Tick();
            Assert.That(Hp(sim, rat), Is.EqualTo(18), "the impact");
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.False);
        }

        [Test]
        public void Swing_CooldownStartsAtStart()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, RatPosition);

            sim.OrderSkill(hero, "slash", rat);
            sim.Tick();

            Assert.That(ReadyTick(sim, hero, "slash"), Is.EqualTo(sim.CurrentTick + 10));
        }

        [Test]
        public void AttackSpeed_ShortensBasicAndPhysicalSwing()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat_king", Arena, RatPosition);
            AddModifier(sim, hero, StatType.AttackSpeed, 100);

            sim.OrderSkill(hero, "slash", rat);
            sim.Tick();
            Assert.That(SwingLength(sim, hero), Is.EqualTo(1), "basic: 3 * 100 / 200");
            sim.Tick();

            sim.OrderSkill(hero, "whirlwind", rat);
            sim.Tick();
            Assert.That(SwingLength(sim, hero), Is.EqualTo(1), "physical: 3 * 100 / 200");
        }

        [Test]
        public void CastSpeed_ShortensMagicSwing()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat_king", Arena, RatPosition);
            AddModifier(sim, hero, StatType.CastSpeed, 200);

            sim.OrderSkill(hero, "spark", rat);
            sim.Tick();
            Assert.That(SwingLength(sim, hero), Is.EqualTo(1), "magic: 3 * 100 / 300");
            sim.Tick();

            sim.OrderSkill(hero, "slash", rat);
            sim.Tick();
            Assert.That(SwingLength(sim, hero), Is.EqualTo(Impact), "cast speed leaves the basic attack alone");
        }

        [Test]
        public void ImpactNeverBelowOneTick()
        {
            var content = SwingContent();
            Skill(content, "slash").ImpactTicks = 1;
            using var sim = NewSim(content);
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, RatPosition);
            AddModifier(sim, hero, StatType.AttackSpeed, 900);

            sim.OrderSkill(hero, "slash", rat);
            sim.Tick();

            Assert.That(SwingLength(sim, hero), Is.EqualTo(1), "1 * 100 / 1000 rounds to 0, raised to 1");
            Assert.That(Hp(sim, rat), Is.EqualTo(30));
            sim.Tick();
            Assert.That(Hp(sim, rat), Is.EqualTo(18));
        }

        [Test]
        public void ItemUse_Instant()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            sim.Give(hero, "bandage", 1);
            sim.EntityManager.SetComponentData(hero, new Health { Current = 50 });

            sim.OrderSkill(hero, "drink_bandage", hero, "bandage");
            sim.Tick();

            Assert.That(Hp(sim, hero), Is.EqualTo(80));
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.False);
            Assert.That(sim.EntityManager.GetComponentData<Swing>(hero).ItemId, Is.EqualTo(new ContentId("bandage")));
        }

        [Test]
        public void TargetDiesBeforeImpact_NoHit_CooldownSpent()
        {
            using var sim = NewSim();
            sim.DisableSystem<ApplyDamageSystem>();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, RatPosition);

            sim.OrderSkill(hero, "slash", rat);
            sim.Tick();
            uint start = sim.CurrentTick;
            sim.EntityManager.SetComponentEnabled<Dead>(rat, true);
            sim.Tick(Impact);

            Assert.That(sim.CountEntitiesWith<DamageRequest>(), Is.EqualTo(0));
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.False);
            Assert.That(ReadyTick(sim, hero, "slash"), Is.EqualTo(start + 10));
        }

        [Test]
        public void TargetOutOfRangeAtImpact_NoHit()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, RatPosition);

            sim.OrderSkill(hero, "slash", rat);
            sim.Tick();
            sim.Teleport(rat, new float2(6.5f, 1.5f));
            sim.Tick(Impact);

            Assert.That(Hp(sim, rat), Is.EqualTo(30));
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.False);
        }

        [Test]
        public void TargetRecalledBeforeImpact_NoHit()
        {
            using var sim = NewSim();
            sim.DisableSystem<ApplyDamageSystem>();
            var hero = sim.Hire("hero", "warrior");
            var group = sim.CreateGroup(hero);
            sim.SendGroup(group, Arena);
            var rat = sim.SpawnEnemy("rat", Arena, RatPosition);

            sim.OrderSkill(rat, "bite", hero);
            sim.Tick();
            sim.Recall(group);
            sim.Tick(Impact);

            Assert.That(sim.CountEntitiesWith<DamageRequest>(), Is.EqualTo(0));
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(rat), Is.False);
        }

        [Test]
        public void AttackerDiesBeforeImpact_NoHit()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, RatPosition);

            sim.OrderSkill(hero, "slash", rat);
            sim.Tick();
            sim.EntityManager.SetComponentEnabled<Dead>(hero, true);
            sim.Tick(Impact);

            Assert.That(Hp(sim, rat), Is.EqualTo(30));
        }

        [Test]
        public void DiedMidSwing_NoHitAfterRejoin()
        {
            using var sim = NewSim();
            var hero = sim.Hire("hero", "warrior");
            var other = sim.Hire("other", "warrior");
            var group = sim.CreateGroup(hero, other);
            sim.SendGroup(group, Arena);
            var rat = sim.SpawnEnemy("rat", Arena, RatPosition);

            sim.OrderSkill(hero, "slash", rat);
            sim.Tick();
            sim.EntityManager.SetComponentEnabled<Dead>(hero, true);
            sim.Tick();
            Assert.That(sim.EntityManager.HasComponent<Swing>(hero), Is.False, "the swing leaves with the unit");

            sim.Rejoin(group);
            sim.Teleport(hero, BesideRat);
            sim.Tick(Impact);

            Assert.That(Hp(sim, rat), Is.EqualTo(30));
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.False);
        }

        [Test]
        public void RecalledMidSwing_NoHitAfterSentAgain()
        {
            using var sim = NewSim();
            var hero = sim.Hire("hero", "warrior");
            var group = sim.CreateGroup(hero);
            sim.SendGroup(group, Arena);
            var rat = sim.SpawnEnemy("rat", Arena, RatPosition);

            sim.OrderSkill(hero, "slash", rat);
            sim.Tick();
            sim.Recall(group);
            sim.SendGroup(group, Arena);
            sim.Teleport(hero, BesideRat);
            sim.Tick(Impact);

            Assert.That(Hp(sim, rat), Is.EqualTo(30));
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.False);
        }

        [Test]
        public void ImpactTicksAboveCooldown_NextSwingAfterImpact()
        {
            var content = SwingContent();
            Skill(content, "slash").ImpactTicks = 15;
            using var sim = NewSim(content);
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat_king", Arena, RatPosition);

            sim.OrderSkill(hero, "slash", rat);
            sim.Tick();
            uint start = sim.CurrentTick;

            sim.Tick(9);
            sim.OrderSkill(hero, "slash", rat);
            sim.Tick();
            Assert.That(sim.CurrentTick, Is.EqualTo(start + 10));
            Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.Swinging), "ready again, still swinging");

            sim.Tick(4);
            sim.OrderSkill(hero, "slash", rat);
            sim.Tick();
            Assert.That(sim.CurrentTick, Is.EqualTo(start + 15));
            Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.Swinging), "the impact tick itself");
            Assert.That(Hp(sim, rat), Is.EqualTo(110), "the first swing landed: 12 - 2");

            sim.OrderSkill(hero, "slash", rat);
            sim.Tick();
            Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.Used), "the tick after the impact");
            Assert.That(sim.EntityManager.GetComponentData<Swing>(hero).StartTick, Is.EqualTo(start + 16));
        }

        [Test]
        public void ManualMoveCancelsSwing()
        {
            using var sim = NewSim();
            var hero = sim.Hire("hero", "warrior");
            var group = sim.CreateGroup(hero);
            sim.SendGroup(group, Arena);
            sim.Observe(group);
            sim.SetControlMode(hero, ControlMode.Manual);
            var rat = sim.SpawnEnemy("rat", Arena, RatPosition);

            sim.OrderSkill(hero, "slash", rat);
            sim.Tick();
            uint start = sim.CurrentTick;
            sim.OrderManualMove(hero, new float2(1.5f, 4.5f));

            Assert.That(sim.CurrentTick, Is.EqualTo(start + 1));
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.False);
            Assert.That(ReadyTick(sim, hero, "slash"), Is.EqualTo(start + 10), "the cooldown stays spent");
            sim.Tick(Impact);
            Assert.That(Hp(sim, rat), Is.EqualTo(30));
        }

        [Test]
        public void ManualAttackOrder_DoesNotCancelSwing()
        {
            using var sim = NewSim();
            var hero = sim.Hire("hero", "warrior");
            var group = sim.CreateGroup(hero);
            sim.SendGroup(group, Arena);
            sim.Observe(group);
            sim.SetControlMode(hero, ControlMode.Manual);
            var rat = sim.SpawnEnemy("rat", Arena, RatPosition);

            sim.OrderSkill(hero, "slash", rat);
            sim.Tick();
            sim.OrderManualAttack(hero, rat);

            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.True);
            sim.Tick(Impact);
            Assert.That(Hp(sim, rat), Is.EqualTo(18));
        }

        [Test]
        public void ControlModeChangeMidSwing_DoesNotCancelSwing()
        {
            using var sim = NewSim();
            var hero = sim.Hire("hero", "warrior");
            var group = sim.CreateGroup(hero);
            sim.SendGroup(group, Arena);
            sim.Observe(group);
            sim.SetControlMode(hero, ControlMode.Manual);
            var rat = sim.SpawnEnemy("rat", Arena, RatPosition);

            sim.OrderSkill(hero, "slash", rat);
            sim.Tick();
            sim.SetControlMode(hero, ControlMode.Auto);

            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.True);
            sim.Tick(Impact);
            Assert.That(Hp(sim, rat), Is.EqualTo(18));
        }

        [Test]
        public void RejectedMoveRequest_KeepsSwing()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, RatPosition);

            sim.OrderSkill(hero, "slash", rat);
            sim.Tick();
            sim.OrderManualMove(hero, new float2(1.5f, 4.5f));

            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1), "not under manual control, its group not observed");
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.True);
            sim.Tick(Impact);
            Assert.That(Hp(sim, rat), Is.EqualTo(18));
        }

        [Test]
        public void Swinging_StandsStill()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, RatPosition);

            sim.OrderSkill(hero, "slash", rat);
            sim.Tick();
            var position = sim.LocalPosition(hero);
            sim.OrderMove(hero, new float2(1.5f, 6.5f));
            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<PhysicsVelocity>(hero).Linear, Is.EqualTo(float3.zero));
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.True, "the move waits for the swing");
            Assert.That(sim.LocalPosition(hero), Is.EqualTo(position));

            sim.Tick(Impact);
            Assert.That(sim.LocalPosition(hero).y, Is.GreaterThan(position.y), "walks on after the impact");
        }

        [Test]
        public void Swinging_IntentRejected()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, RatPosition);

            sim.OrderSkill(hero, "slash", rat);
            sim.Tick();
            sim.OrderSkill(hero, "whirlwind", rat);
            sim.Tick();

            Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.Swinging));
            Assert.That(HasCooldown(sim, hero, "whirlwind"), Is.False);
            Assert.That(sim.EntityManager.GetComponentData<Swing>(hero).SkillId, Is.EqualTo(new ContentId("slash")));
        }

        [Test]
        public void Autobattle_AttacksAgainAfterSwing()
        {
            using var sim = new SimTestWorld(SwingContent());
            sim.DisableSystem<EnemyDecisionSystem>();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat_king", Arena, RatPosition);

            var hits = RunAndRecordHits(sim, hero, rat, 25, out bool sawSwinging);

            Assert.That(hits.Count, Is.GreaterThanOrEqualTo(2));
            Assert.That(hits[1] - hits[0], Is.EqualTo(10u), "one cooldown apart");
            Assert.That(sawSwinging, Is.False, "the AI issues nothing mid-swing");
        }

        [Test]
        public void Autobattle_TargetDiesMidSwing_AttacksAnotherAfter()
        {
            using var sim = new SimTestWorld(SwingContent());
            sim.DisableSystem<EnemyDecisionSystem>();
            var hero = Solo(sim);
            var first = sim.SpawnEnemy("rat", Arena, RatPosition);
            var second = sim.SpawnEnemy("rat", Arena, new float2(1.5f, 2.5f));

            for (int i = 0; i < 20 && !IsSwingingAt(sim, hero, first); i++)
            {
                sim.Tick();
            }

            Assert.That(IsSwingingAt(sim, hero, first), Is.True, "the hero swings at the first rat");
            sim.EntityManager.SetComponentEnabled<Dead>(first, true);
            sim.Tick(Impact + 10 + Impact);

            Assert.That(sim.EntityManager.Exists(first), Is.False, "the first rat died mid-swing");
            Assert.That(Hp(sim, second), Is.LessThan(30), "after the wasted swing the hero picked the other rat");
        }

        private bool IsSwingingAt(SimTestWorld sim, Entity unit, Entity target)
        {
            return sim.EntityManager.IsComponentEnabled<Swing>(unit) && sim.EntityManager.GetComponentData<Swing>(unit).Target == target;
        }

        [Test]
        public void Autobattle_NoIntentWhileSwinging()
        {
            var content = SwingContent();
            Skill(content, "slash").ImpactTicks = 15;
            using var sim = new SimTestWorld(content);
            sim.DisableSystem<EnemyDecisionSystem>();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat_king", Arena, RatPosition);

            var hits = RunAndRecordHits(sim, hero, rat, 40, out bool sawSwinging);

            Assert.That(hits.Count, Is.GreaterThanOrEqualTo(2));
            Assert.That(hits[1] - hits[0], Is.EqualTo(16u), "the next swing starts in the tick after the impact");
            Assert.That(sawSwinging, Is.False, "the cooldown is ready mid-swing, still nothing is issued");
        }

        [Test]
        public void EnemyAI_NoIntentWhileSwinging()
        {
            var content = SwingContent();
            Skill(content, "bite").ImpactTicks = 15;
            using var sim = new SimTestWorld(content);
            sim.DisableSystem<CharacterDecisionSystem>();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, RatPosition);

            var hits = RunAndRecordHits(sim, rat, hero, 40, out bool sawSwinging);

            Assert.That(hits.Count, Is.GreaterThanOrEqualTo(2));
            Assert.That(hits[1] - hits[0], Is.EqualTo(16u));
            Assert.That(sawSwinging, Is.False);
        }

        [Test]
        public void GroupSkill_HitsMembersAliveAtImpact()
        {
            using var sim = NewSim();
            sim.DisableSystem<ApplyEffectSystem>();
            var a = sim.Hire("a", "warrior");
            var b = sim.Hire("b", "warrior");
            var c = sim.Hire("c", "warrior");
            sim.SendGroup(sim.CreateGroup(a, b, c), Arena);

            sim.OrderSkill(a, "battle_cry", Entity.Null);
            sim.Tick();
            Assert.That(EffectRequestsFor(sim, a), Is.EqualTo(0), "nothing lands at the start");
            sim.EntityManager.SetComponentEnabled<Dead>(b, true);
            sim.Tick(Impact);

            Assert.That(EffectRequestsFor(sim, a), Is.EqualTo(1));
            Assert.That(EffectRequestsFor(sim, b), Is.EqualTo(0), "died mid-swing");
            Assert.That(EffectRequestsFor(sim, c), Is.EqualTo(1));
        }

        [Test]
        public void CritRolledAtImpact_SameSequenceAsBefore()
        {
            // The series the instant hits rolled with seed 7 before swings existed (CriticalHitTests' content).
            var before = new List<int> { 20, 20, 10, 10, 10 };

            Assert.That(CritSeries(impactTicks: 0), Is.EqualTo(before), "ImpactTicks 0");
            Assert.That(CritSeries(impactTicks: Impact), Is.EqualTo(before), "rolled at the impact, same draws");
        }

        [Test]
        public void Crit_UsesStatsAtImpact()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var king = sim.SpawnEnemy("rat_king", Arena, RatPosition);

            sim.OrderSkill(hero, "slash", king);
            sim.Tick();
            sim.EntityManager.GetBuffer<StatModifier>(hero).Add(new StatModifier { Stat = StatType.BasicCritChance, Flat = 1000 });
            sim.EntityManager.GetBuffer<StatModifier>(hero).Add(new StatModifier { Stat = StatType.BasicCritPower, Flat = 200 });
            sim.EntityManager.SetComponentEnabled<StatsDirty>(hero, true);
            sim.Tick(Impact);

            Assert.That(Hp(sim, king), Is.EqualTo(120 - 20), "10 * 200 / 100 with the crit stats gained mid-swing");
        }

        /// <summary>Ticks <paramref name="ticks"/> times, recording the ticks the target lost health in and whether the attacker's last result ever was Swinging.</summary>
        private List<uint> RunAndRecordHits(SimTestWorld sim, Entity attacker, Entity target, int ticks, out bool sawSwinging)
        {
            var hits = new List<uint>();
            sawSwinging = false;
            int hp = Hp(sim, target);
            for (int i = 0; i < ticks; i++)
            {
                sim.Tick();
                sawSwinging |= Result(sim, attacker) == SkillUseResult.Swinging;
                if (!sim.EntityManager.Exists(target) || !sim.EntityManager.HasComponent<Health>(target))
                {
                    break;
                }

                int now = Hp(sim, target);
                if (now < hp)
                {
                    hits.Add(sim.CurrentTick);
                }

                hp = now;
            }

            return hits;
        }

        /// <summary>Five basic attacks of a warrior with a 50% basic crit chance (power 200) on a rat king, seed 7.</summary>
        private List<int> CritSeries(int impactTicks)
        {
            var content = new TestContent().Create();
            var warrior = content.Classes.Find(characterClass => characterClass.Key == "warrior");
            warrior.BaseStats.BasicCritChance = 500;
            warrior.BaseStats.BasicCritPower = 200;
            Skill(content, "slash").ImpactTicks = impactTicks;
            var sim = new SimTestWorld(content, 7);
            try
            {
                sim.DisableDecisions();
                var hero = Solo(sim);
                var king = sim.SpawnEnemy("rat_king", Arena, RatPosition);
                var series = new List<int>();
                for (int i = 0; i < 5; i++)
                {
                    int before = Hp(sim, king);
                    sim.OrderSkill(hero, "slash", king);
                    sim.Tick(1 + impactTicks);
                    series.Add(before - Hp(sim, king));
                    sim.Tick(100);
                }

                return series;
            }
            finally
            {
                sim.Dispose();
            }
        }

        private int EffectRequestsFor(SimTestWorld sim, Entity target)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ApplyEffectRequest>());
            using var requests = query.ToComponentDataArray<ApplyEffectRequest>(Unity.Collections.Allocator.Temp);
            int count = 0;
            foreach (var request in requests)
            {
                count += request.Target == target ? 1 : 0;
            }

            return count;
        }

        /// <summary>Test content where the attacks, the group buff and the bandage take <see cref="Impact"/> ticks to land.</summary>
        private ContentDefinitions SwingContent()
        {
            var content = new TestContent().Create();
            foreach (var key in new[] { "slash", "bite", "whirlwind", "spark", "battle_cry", "drink_bandage" })
            {
                Skill(content, key).ImpactTicks = Impact;
            }

            return content;
        }

        private SkillDefinition Skill(ContentDefinitions content, string key)
        {
            return content.Skills.Find(skill => skill.Key == key);
        }

        private SimTestWorld NewSim(ContentDefinitions? content = null)
        {
            var sim = new SimTestWorld(content ?? SwingContent());
            sim.DisableDecisions();
            return sim;
        }

        /// <summary>A warrior sent alone to the arena; it stands at the entry (1.5, 1.5).</summary>
        private Entity Solo(SimTestWorld sim)
        {
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), Arena);
            return hero;
        }

        private void AddModifier(SimTestWorld sim, Entity unit, StatType stat, int percent)
        {
            sim.EntityManager.GetBuffer<StatModifier>(unit).Add(new StatModifier { Stat = stat, Percent = percent });
            sim.EntityManager.SetComponentEnabled<StatsDirty>(unit, true);
            sim.Tick();
        }

        private uint SwingLength(SimTestWorld sim, Entity unit)
        {
            var swing = sim.EntityManager.GetComponentData<Swing>(unit);
            return swing.ImpactTick - swing.StartTick;
        }

        private int Hp(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<Health>(unit).Current;
        }

        private SkillUseResult Result(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<LastSkillResult>(unit).Value;
        }

        private bool HasCooldown(SimTestWorld sim, Entity unit, string skillKey)
        {
            var id = new ContentId(skillKey);
            foreach (var cooldown in sim.EntityManager.GetBuffer<SkillCooldown>(unit))
            {
                if (cooldown.SkillId == id)
                {
                    return true;
                }
            }

            return false;
        }

        private uint ReadyTick(SimTestWorld sim, Entity unit, string skillKey)
        {
            var id = new ContentId(skillKey);
            foreach (var cooldown in sim.EntityManager.GetBuffer<SkillCooldown>(unit))
            {
                if (cooldown.SkillId == id)
                {
                    return cooldown.ReadyTick;
                }
            }

            Assert.Fail($"No cooldown for '{skillKey}'.");
            return 0;
        }
    }
}
