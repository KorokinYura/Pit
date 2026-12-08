using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Progression;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Effects
{
    public sealed class EffectTests
    {
        private const string BattleCry = "battle_cry_fx";
        private const string Poison = "poison";

        [Test]
        public void LandChance_ReducedByResist()
        {
            var rules = new TestConfig().CreateEffectRules();
            Assert.That(rules.CalculateLandChancePermille(500, 0), Is.EqualTo(500));
            Assert.That(rules.CalculateLandChancePermille(500, 100), Is.EqualTo(250));
        }

        [Test]
        public void Buff_AlwaysLands_EvenWithHugeResist()
        {
            using var sim = new SimTestWorld();
            var target = CreateTarget(sim, debuffResist: 1000);
            var randomBefore = sim.GetSingleton<SimRandom>().Value.state;
            RequestEffect(sim, target, BattleCry, 1000);

            sim.Tick();

            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(target).Length, Is.EqualTo(1));
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(target).Value.Attack, Is.EqualTo(12));
            Assert.That(sim.GetSingleton<SimRandom>().Value.state, Is.EqualTo(randomBefore), "a buff must not consume randomness");
        }

        [Test]
        public void Debuff_ChanceReducedByResist()
        {
            Assert.That(Landed(0), Is.InRange(900, 1100));
            Assert.That(Landed(100), Is.InRange(400, 600));
        }

        [Test]
        public void Reapply_RefreshesNotStacks()
        {
            using var sim = new SimTestWorld();
            var target = CreateTarget(sim);
            var firstSource = sim.EntityManager.CreateEntity();
            var secondSource = sim.EntityManager.CreateEntity();
            RequestEffect(sim, target, BattleCry, 1000, firstSource);
            sim.Tick();
            var effects = sim.EntityManager.GetBuffer<ActiveEffect>(target);
            effects[0] = new ActiveEffect { EffectId = effects[0].EffectId, Source = effects[0].Source, RemainingTicks = 3 };

            RequestEffect(sim, target, BattleCry, 1000, secondSource);
            sim.Tick();

            effects = sim.EntityManager.GetBuffer<ActiveEffect>(target);
            Assert.That(effects.Length, Is.EqualTo(1));
            Assert.That(effects[0].RemainingTicks, Is.EqualTo(100));
            Assert.That(effects[0].Source, Is.EqualTo(secondSource));
            Assert.That(sim.EntityManager.GetBuffer<StatModifier>(target).Length, Is.EqualTo(1));
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(target).Value.Attack, Is.EqualTo(12));
        }

        [Test]
        public void SameEffectTwiceInOneTick_LandsOnce()
        {
            using var sim = new SimTestWorld();
            var target = CreateTarget(sim);
            RequestEffect(sim, target, BattleCry, 1000);
            RequestEffect(sim, target, BattleCry, 1000);

            sim.Tick();

            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(target).Length, Is.EqualTo(1));
            Assert.That(sim.EntityManager.GetBuffer<StatModifier>(target).Length, Is.EqualTo(1));
        }

        [Test]
        public void UnknownEffect_SkippedAndRequestDestroyed()
        {
            using var sim = new SimTestWorld();
            var target = CreateTarget(sim);
            RequestEffect(sim, target, "missing_fx", 1000);

            sim.Tick();

            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(target).Length, Is.EqualTo(0));
            Assert.That(sim.CountEntitiesWith<ApplyEffectRequest>(), Is.EqualTo(0));
        }

        [Test]
        public void Rolls_DoNotDependOnRequestEntityOrder()
        {
            // The same requests created in opposite orders land on the same targets.
            Assert.That(LandedTargets(reverse: true), Is.EqualTo(LandedTargets(reverse: false)));
        }

        [Test]
        public void Expiry_RemovesModifierAndRecalculates()
        {
            using var sim = new SimTestWorld();
            var target = CreateTarget(sim);
            RequestEffect(sim, target, BattleCry, 1000);
            sim.Tick();

            sim.Tick(99);
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(target).Value.Attack, Is.EqualTo(12));

            sim.Tick();
            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(target).Length, Is.EqualTo(0));
            Assert.That(sim.EntityManager.GetBuffer<StatModifier>(target).Length, Is.EqualTo(0));
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(target).Value.Attack, Is.EqualTo(10));
        }

        [Test]
        public void Poison_DamagesOncePerSecondThenExpires()
        {
            using var sim = new SimTestWorld();
            var target = CreateTarget(sim);
            sim.EntityManager.GetBuffer<ActiveEffect>(target).Add(new ActiveEffect { EffectId = new ContentId(Poison), RemainingTicks = 50 });

            sim.Tick(9);
            Assert.That(sim.EntityManager.GetComponentData<Health>(target).Current, Is.EqualTo(100));
            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<Health>(target).Current, Is.EqualTo(97));

            sim.Tick(50);

            Assert.That(sim.EntityManager.GetComponentData<Health>(target).Current, Is.EqualTo(85));
            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(target).Length, Is.EqualTo(0));
            Assert.That(DamageRequests(sim).Length, Is.EqualTo(0));
        }

        [Test]
        public void DeadTarget_GetsNoEffect()
        {
            using var sim = new SimTestWorld();
            var target = CreateTarget(sim);
            sim.EntityManager.SetComponentEnabled<Dead>(target, true);
            RequestEffect(sim, target, BattleCry, 1000);

            sim.Tick();

            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(target).Length, Is.EqualTo(0));
            Assert.That(sim.CountEntitiesWith<ApplyEffectRequest>(), Is.EqualTo(0));
        }

        [Test]
        public void DeadUnit_EffectsDoNotTick()
        {
            using var sim = new SimTestWorld();
            var target = CreateTarget(sim);
            sim.EntityManager.GetBuffer<ActiveEffect>(target).Add(new ActiveEffect { EffectId = new ContentId(Poison), RemainingTicks = 50 });
            sim.EntityManager.SetComponentEnabled<Dead>(target, true);

            sim.Tick(20);

            Assert.That(DamageRequests(sim).Length, Is.EqualTo(0));
            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(target)[0].RemainingTicks, Is.EqualTo(50));
        }

        [Test]
        public void DotHit_SourceAliveInTargetsLocation_CreditedToSource()
        {
            using var sim = UnitSim();
            var target = sim.SpawnEnemy("rat", "field", new float2(5.5f, 5.5f));
            var source = sim.SpawnEnemy("rat", "field", new float2(3.5f, 5.5f));
            AddPoison(sim, target, source);

            TickUntilPoisonHit(sim, target);

            Assert.That(sim.EntityManager.GetComponentData<LastDamagedBy>(target).Source, Is.EqualTo(source));
            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(target)[0].Source, Is.EqualTo(source));
        }

        [Test]
        public void DotHit_SourceDead_HasNoSource()
        {
            using var sim = UnitSim();
            sim.DisableSystem<EnemyDeathSystem>();
            var target = sim.SpawnEnemy("rat", "field", new float2(5.5f, 5.5f));
            var source = sim.SpawnEnemy("rat", "field", new float2(3.5f, 5.5f));
            AddPoison(sim, target, source);
            sim.EntityManager.SetComponentEnabled<Dead>(source, true);

            TickUntilPoisonHit(sim, target);

            Assert.That(sim.EntityManager.GetComponentData<LastDamagedBy>(target).Source, Is.EqualTo(Entity.Null));
            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(target)[0].Source, Is.EqualTo(source), "the effect keeps its source");
        }

        [Test]
        public void DotHit_SourceInAnotherLocation_HasNoSource()
        {
            using var sim = UnitSim();
            var target = sim.SpawnEnemy("rat", "field", new float2(5.5f, 5.5f));
            var source = sim.SpawnEnemy("rat", "arena", new float2(3.5f, 5.5f));
            AddPoison(sim, target, source);

            TickUntilPoisonHit(sim, target);

            Assert.That(sim.EntityManager.GetComponentData<LastDamagedBy>(target).Source, Is.EqualTo(Entity.Null));
            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(target)[0].Source, Is.EqualTo(source), "the effect keeps its source");
        }

        [Test]
        public void DotHit_SourceDestroyed_HasNoSource()
        {
            using var sim = UnitSim();
            var target = sim.SpawnEnemy("rat", "field", new float2(5.5f, 5.5f));
            var source = sim.SpawnEnemy("rat", "field", new float2(3.5f, 5.5f));
            AddPoison(sim, target, source);
            sim.EntityManager.DestroyEntity(source);

            TickUntilPoisonHit(sim, target);

            Assert.That(sim.EntityManager.GetComponentData<LastDamagedBy>(target).Source, Is.EqualTo(Entity.Null));
            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(target)[0].Source, Is.EqualTo(source), "the effect keeps its source");
        }

        /// <summary>A bootstrapped test world without AI decisions, so only the tests' effects act.</summary>
        private SimTestWorld UnitSim()
        {
            var sim = new SimTestWorld();
            try
            {
                sim.Tick();
                sim.DisableDecisions();
                return sim;
            }
            catch
            {
                sim.Dispose();
                throw;
            }
        }

        /// <summary>
        /// Poisons <paramref name="target"/> from <paramref name="source"/> and marks the source as its last damager, so
        /// a hit without a source shows as Entity.Null.
        /// </summary>
        private void AddPoison(SimTestWorld sim, Entity target, Entity source)
        {
            sim.EntityManager.GetBuffer<ActiveEffect>(target).Add(new ActiveEffect { EffectId = new ContentId(Poison), Source = source, RemainingTicks = 50 });
            sim.EntityManager.SetComponentData(target, new LastDamagedBy { Source = source });
        }

        /// <summary>Ticks until the next poison hit on <paramref name="target"/> (at most one second).</summary>
        private void TickUntilPoisonHit(SimTestWorld sim, Entity target)
        {
            int before = sim.EntityManager.GetComponentData<Health>(target).Current;
            int ticksPerSecond = sim.GetSingleton<SimConfig>().TicksPerSecond;
            for (int tick = 0; tick < ticksPerSecond && sim.EntityManager.GetComponentData<Health>(target).Current == before; tick++)
            {
                sim.Tick();
            }

            Assert.That(sim.EntityManager.GetComponentData<Health>(target).Current, Is.LessThan(before), "precondition: the poison hit");
        }

        /// <summary>How many of 2000 fresh targets a 500 permille poison lands on.</summary>
        private int Landed(int debuffResist)
        {
            const int targetCount = 2000;
            using var sim = new SimTestWorld();
            var targets = new Entity[targetCount];
            for (int i = 0; i < targetCount; i++)
            {
                targets[i] = CreateTarget(sim, debuffResist: debuffResist);
                RequestEffect(sim, targets[i], Poison, 500);
            }

            sim.Tick();

            int landed = 0;
            foreach (var target in targets)
            {
                landed += sim.EntityManager.GetBuffer<ActiveEffect>(target).Length;
            }

            return landed;
        }

        /// <summary>Which of 20 targets (by creation order) a 500 permille poison lands on.</summary>
        private bool[] LandedTargets(bool reverse)
        {
            const int targetCount = 20;
            using var sim = new SimTestWorld();
            var targets = new Entity[targetCount];
            for (int i = 0; i < targetCount; i++)
            {
                targets[i] = CreateTarget(sim);
                sim.EntityManager.AddComponentData(targets[i], new PersistentId { Value = (ulong)(i + 1) });
            }

            for (int i = 0; i < targetCount; i++)
            {
                RequestEffect(sim, targets[reverse ? targetCount - 1 - i : i], Poison, 500);
            }

            sim.Tick();

            var landed = new bool[targetCount];
            for (int i = 0; i < targetCount; i++)
            {
                landed[i] = sim.EntityManager.GetBuffer<ActiveEffect>(targets[i]).Length > 0;
            }

            return landed;
        }

        /// <summary>An effect target like a unit: stats with Attack 10, health 100, effect and modifier buffers, damage source, alive.</summary>
        private Entity CreateTarget(SimTestWorld sim, int debuffResist = 0)
        {
            var target = sim.CreateStatEntity(maxHp: 100, currentHp: 100);
            var stats = sim.EntityManager.GetComponentData<BaseStats>(target).Value;
            stats.Attack = 10;
            stats.DebuffResist = debuffResist;
            sim.EntityManager.SetComponentData(target, new BaseStats { Value = stats });
            sim.EntityManager.SetComponentData(target, new FinalStats { Value = stats });
            sim.EntityManager.AddBuffer<ActiveEffect>(target);
            sim.EntityManager.AddComponentData(target, new LastDamagedBy { Source = Entity.Null });
            sim.EntityManager.AddComponent<Dead>(target);
            sim.EntityManager.SetComponentEnabled<Dead>(target, false);
            return target;
        }

        private void RequestEffect(SimTestWorld sim, Entity target, string effectKey, int chancePermille, Entity source = default)
        {
            var request = sim.EntityManager.CreateEntity();
            sim.EntityManager.AddComponentData(request, new ApplyEffectRequest { Target = target, Source = source, EffectId = new ContentId(effectKey), ChancePermille = chancePermille });
        }

        private DamageRequest[] DamageRequests(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<DamageRequest>());
            using var requests = query.ToComponentDataArray<DamageRequest>(Allocator.Temp);
            return requests.ToArray();
        }
    }
}
