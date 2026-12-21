using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Effects
{
    /// <summary>
    /// Exclusive buffs (Plan 06 M3 Task 5): a new application replaces the effect of its group (or the same effect) on the
    /// unit when its level is equal or higher, and is refused when the unit holds a higher one. ExclusiveContent:
    /// battle_cry_fx (+20% Attack at power 100) and rage_fx (+30%) share the group "attack", guard_fx (+20% Defense) is in
    /// "defense". The target has Attack 10 and Defense 10.
    /// </summary>
    public sealed class ExclusiveEffectsTests
    {
        private const string BattleCry = "battle_cry_fx";
        private const string Rage = "rage_fx";
        private const string Poison = "poison";

        [Test]
        public void Stronger_ReplacesWeaker_SameGroup()
        {
            using var sim = new SimTestWorld(new ExclusiveContent().Create());
            var target = CreateTarget(sim);
            RequestEffect(sim, target, BattleCry, level: 1);
            sim.Tick();

            RequestEffect(sim, target, Rage, level: 3);
            sim.Tick();

            Assert.That(EffectsOn(sim, target), Is.EqualTo(new[] { (Rage, 3) }));
            Assert.That(ModifiersOf(sim, target, BattleCry), Is.Empty, "the replaced effect's modifiers go with it");
            Assert.That(ModifiersOf(sim, target, Rage).Select(modifier => modifier.Percent), Is.EqualTo(new[] { 30 }));
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(target).Value.Attack, Is.EqualTo(13), "10 + 30%");
        }

        /// <summary>An equal level replaces: a level 3 Battle cry at power 150 (+30%) takes the place of a rage potion's.</summary>
        [Test]
        public void Equal_Replaces()
        {
            using var sim = new SimTestWorld(new ExclusiveContent().Create());
            var target = CreateTarget(sim);
            RequestEffect(sim, target, Rage, level: 3, source: sim.EntityManager.CreateEntity());
            sim.Tick();
            var crier = sim.EntityManager.CreateEntity();

            RequestEffect(sim, target, BattleCry, level: 3, powerPercent: 150, source: crier);
            sim.Tick();

            Assert.That(EffectsOn(sim, target), Is.EqualTo(new[] { (BattleCry, 3) }));
            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(target)[0].Source, Is.EqualTo(crier), "the new caster is the source");
            Assert.That(ModifiersOf(sim, target, Rage), Is.Empty);
            Assert.That(ModifiersOf(sim, target, BattleCry).Select(modifier => modifier.Percent), Is.EqualTo(new[] { 30 }));
        }

        [Test]
        public void Weaker_Refused_KeepsStronger()
        {
            using var sim = new SimTestWorld(new ExclusiveContent().Create());
            var target = CreateTarget(sim);
            RequestEffect(sim, target, BattleCry, level: 5, powerPercent: 200);
            sim.Tick();
            var before = sim.EntityManager.GetBuffer<ActiveEffect>(target)[0];

            RequestEffect(sim, target, Rage, level: 3);
            sim.Tick();

            Assert.That(EffectsOn(sim, target), Is.EqualTo(new[] { (BattleCry, 5) }));
            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(target)[0].RemainingTicks, Is.EqualTo(before.RemainingTicks - 1), "not refreshed");
            Assert.That(ModifiersOf(sim, target, Rage), Is.Empty);
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(target).Value.Attack, Is.EqualTo(14), "10 + 40%");
            Assert.That(sim.CountEntitiesWith<ApplyEffectRequest>(), Is.EqualTo(0), "the refused request is destroyed");
        }

        /// <summary>A level 1 Battle cry never weakens a level 5 one: the effect is exclusive with itself.</summary>
        [Test]
        public void SameEffect_LowerLevel_Refused()
        {
            using var sim = new SimTestWorld(new ExclusiveContent().Create());
            var target = CreateTarget(sim);
            var strong = sim.EntityManager.CreateEntity();
            RequestEffect(sim, target, BattleCry, level: 5, powerPercent: 200, source: strong);
            sim.Tick();

            RequestEffect(sim, target, BattleCry, level: 1, source: sim.EntityManager.CreateEntity());
            sim.Tick();

            var effect = sim.EntityManager.GetBuffer<ActiveEffect>(target)[0];
            Assert.That((effect.Level, effect.PowerPercent, effect.Source), Is.EqualTo((5, 200, strong)));
            Assert.That(ModifiersOf(sim, target, BattleCry).Select(modifier => modifier.Percent), Is.EqualTo(new[] { 40 }));
        }

        [Test]
        public void OtherGroup_Stacks()
        {
            using var sim = new SimTestWorld(new ExclusiveContent().Create());
            var target = CreateTarget(sim);
            RequestEffect(sim, target, Rage, level: 3);
            sim.Tick();

            RequestEffect(sim, target, ExclusiveContent.GuardEffect, level: 1);
            sim.Tick();

            Assert.That(EffectsOn(sim, target), Is.EquivalentTo(new[] { (Rage, 3), (ExclusiveContent.GuardEffect, 1) }));
            var stats = sim.EntityManager.GetComponentData<FinalStats>(target).Value;
            Assert.That((stats.Attack, stats.Defense), Is.EqualTo((13, 12)));
        }

        /// <summary>
        /// Without groups (the plain test content) different effects stack, and each is still exclusive with itself: a
        /// lower level of it is refused, an equal one refreshes it.
        /// </summary>
        [Test]
        public void Ungrouped_SameRuleWithItself()
        {
            using var sim = new SimTestWorld(new LevelledContent().Create());
            var target = CreateTarget(sim);
            RequestEffect(sim, target, BattleCry, level: 3, powerPercent: 150);
            RequestEffect(sim, target, Rage, level: 1);
            sim.Tick();

            RequestEffect(sim, target, BattleCry, level: 1);
            sim.Tick();

            Assert.That(EffectsOn(sim, target), Is.EquivalentTo(new[] { (BattleCry, 3), (Rage, 1) }));
            Assert.That(ModifiersOf(sim, target, BattleCry).Select(modifier => modifier.Percent), Is.EqualTo(new[] { 30 }));

            ShortenEffects(sim, target, 5);
            RequestEffect(sim, target, BattleCry, level: 3, powerPercent: 150);
            sim.Tick();

            var cry = sim.EntityManager.GetBuffer<ActiveEffect>(target).AsNativeArray().ToArray().Single(effect => effect.EffectId == new ContentId(BattleCry));
            Assert.That(cry.RemainingTicks, Is.EqualTo(100), "an equal level refreshes");
        }

        /// <summary>
        /// A refused request reads the effects only: it moves no change version of the unit's effect buffer (requests.md),
        /// nor of its modifiers (effect ticks held, since they write every unit's effects).
        /// </summary>
        [Test]
        public void Refused_MovesNoChangeVersion()
        {
            using var sim = new SimTestWorld(new ExclusiveContent().Create());
            var target = CreateTarget(sim);
            RequestEffect(sim, target, BattleCry, level: 5, powerPercent: 200);
            sim.Tick();
            // Effect ticks write every unit's effects each tick; held, only the request could move the version.
            sim.DisableSystem<EffectTickSystem>();
            sim.Tick();
            uint effectsBefore = sim.ChangeVersionOf<ActiveEffect>(target);
            uint modifiersBefore = sim.ChangeVersionOf<StatModifier>(target);
            sim.Tick();
            Assert.That((sim.ChangeVersionOf<ActiveEffect>(target), sim.ChangeVersionOf<StatModifier>(target)), Is.EqualTo((effectsBefore, modifiersBefore)), "precondition: a tick without requests writes neither");

            RequestEffect(sim, target, Rage, level: 3);
            sim.Tick();

            Assert.That(EffectsOn(sim, target), Is.EqualTo(new[] { (BattleCry, 5) }), "precondition: refused");
            Assert.That(sim.ChangeVersionOf<ActiveEffect>(target), Is.EqualTo(effectsBefore));
            Assert.That(sim.ChangeVersionOf<StatModifier>(target), Is.EqualTo(modifiersBefore));
        }

        /// <summary>A refused debuff draws no roll, so a refused request never shifts the random of later ones.</summary>
        [Test]
        public void Weaker_Debuff_Refused_NoRollDrawn()
        {
            using var sim = new SimTestWorld(new ExclusiveContent().Create());
            var target = CreateTarget(sim);
            sim.EntityManager.GetBuffer<ActiveEffect>(target).Add(new ActiveEffect { EffectId = new ContentId(Poison), Level = 2, PowerPercent = 100, RemainingTicks = 50 });
            var randomBefore = sim.GetSingleton<SimRandom>().Value.state;

            RequestEffect(sim, target, Poison, level: 1, chancePermille: 500);
            sim.Tick();

            Assert.That(sim.GetSingleton<SimRandom>().Value.state, Is.EqualTo(randomBefore));
            Assert.That(EffectsOn(sim, target), Is.EqualTo(new[] { (Poison, 2) }));
        }

        /// <summary>
        /// Two applications of one group in the same tick land in a content-only order, whatever order their requests were
        /// made in, and the higher level wins either way.
        /// </summary>
        [Test]
        public void SameTick_SameGroup_HigherLevelWins([Values] bool reverse)
        {
            using var sim = new SimTestWorld(new ExclusiveContent().Create());
            var target = CreateTarget(sim);
            if (reverse)
            {
                RequestEffect(sim, target, BattleCry, level: 5, powerPercent: 200);
                RequestEffect(sim, target, Rage, level: 3);
            }
            else
            {
                RequestEffect(sim, target, Rage, level: 3);
                RequestEffect(sim, target, BattleCry, level: 5, powerPercent: 200);
            }

            sim.Tick();

            Assert.That(EffectsOn(sim, target), Is.EqualTo(new[] { (BattleCry, 5) }));
            Assert.That(sim.EntityManager.GetBuffer<StatModifier>(target).Length, Is.EqualTo(1));
        }

        [Test]
        public void WouldTake_ComparesLevelsWithinGroup()
        {
            using var sim = new SimTestWorld(new ExclusiveContent().Create());
            var target = CreateTarget(sim);
            sim.EntityManager.GetBuffer<ActiveEffect>(target).Add(new ActiveEffect { EffectId = new ContentId(Rage), Level = 3, PowerPercent = 100, RemainingTicks = 50 });
            var blob = sim.GetSingleton<ContentDatabase>().Blob;
            ref var content = ref blob.Value;
            var effects = sim.EntityManager.GetBuffer<ActiveEffect>(target);
            var exclusive = default(ExclusiveEffects);

            Assert.That(exclusive.WouldTake(effects, new ContentId(BattleCry), 2, ref content), Is.False);
            Assert.That(exclusive.WouldTake(effects, new ContentId(BattleCry), 3, ref content), Is.True);
            Assert.That(exclusive.WouldTake(effects, new ContentId(Rage), 2, ref content), Is.False);
            Assert.That(exclusive.WouldTake(effects, new ContentId(ExclusiveContent.GuardEffect), 1, ref content), Is.True);
        }

        /// <summary>An effect target like a unit: stats with Attack 10 and Defense 10, health 100, effect and modifier buffers, alive.</summary>
        private Entity CreateTarget(SimTestWorld sim)
        {
            var target = sim.CreateStatEntity(maxHp: 100, currentHp: 100);
            var stats = sim.EntityManager.GetComponentData<BaseStats>(target).Value;
            stats.Attack = 10;
            stats.Defense = 10;
            sim.EntityManager.SetComponentData(target, new BaseStats { Value = stats });
            sim.EntityManager.SetComponentData(target, new FinalStats { Value = stats });
            sim.EntityManager.AddBuffer<ActiveEffect>(target);
            sim.EntityManager.AddComponentData(target, new LastDamagedBy { Source = Entity.Null });
            sim.EntityManager.AddComponent<Dead>(target);
            sim.EntityManager.SetComponentEnabled<Dead>(target, false);
            return target;
        }

        private void RequestEffect(SimTestWorld sim, Entity target, string effectKey, int level, int powerPercent = 100, Entity source = default, int chancePermille = 1000)
        {
            var request = sim.EntityManager.CreateEntity();
            sim.EntityManager.AddComponentData(request, new ApplyEffectRequest { Target = target, Source = source, EffectId = new ContentId(effectKey), ChancePermille = chancePermille, Level = level, PowerPercent = powerPercent });
        }

        private void ShortenEffects(SimTestWorld sim, Entity unit, int remainingTicks)
        {
            var effects = sim.EntityManager.GetBuffer<ActiveEffect>(unit);
            for (int i = 0; i < effects.Length; i++)
            {
                var effect = effects[i];
                effect.RemainingTicks = remainingTicks;
                effects[i] = effect;
            }
        }

        /// <summary>The unit's effects as (key, level), keys of the effects named in this fixture.</summary>
        private (string Key, int Level)[] EffectsOn(SimTestWorld sim, Entity unit)
        {
            var keys = new[] { BattleCry, Rage, Poison, ExclusiveContent.GuardEffect };
            return sim.EntityManager.GetBuffer<ActiveEffect>(unit, true).AsNativeArray().ToArray()
                .Select(effect => (keys.Single(key => new ContentId(key) == effect.EffectId), effect.Level))
                .ToArray();
        }

        private StatModifier[] ModifiersOf(SimTestWorld sim, Entity unit, string effectKey)
        {
            var id = new ContentId(effectKey);
            return sim.EntityManager.GetBuffer<StatModifier>(unit, true).AsNativeArray().ToArray().Where(modifier => modifier.SourceEffectId == id).ToArray();
        }
    }
}
