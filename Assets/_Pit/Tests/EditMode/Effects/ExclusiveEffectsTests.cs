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
    /// unit when its level is higher, or equal and it would last at least as long as the held one has left (Yura,
    /// 2026-12-22), and is refused otherwise; damage over time goes by its damage instead (BleedingTests).
    /// ExclusiveContent: battle_cry_fx (+20% Attack at power 100, 100 ticks) and
    /// rage_fx (+30%, 200 ticks) share the group "attack", guard_fx (+20% Defense) is in "defense". The target has Attack 10
    /// and Defense 10.
    /// </summary>
    public sealed class ExclusiveEffectsTests
    {
        private const string BattleCry = "battle_cry_fx";
        private const string Rage = "rage_fx";
        private const string Poison = "poison";
        /// <summary>A debuff without damage over time (WithChill), which goes by levels as a buff does.</summary>
        private const string Chill = "chill_fx";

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
            Assert.That(sim.EntityManager.StatsInPoints(target).Attack, Is.EqualTo(13), "10 + 30%");
        }

        /// <summary>An effect that changes no stat takes the place of one that does: that one's bonus ends with it.</summary>
        [Test]
        public void WithoutModifiers_ReplacesOneWithThem_StatsRecalculated()
        {
            var content = new ExclusiveContent().Create();
            content.Effects.Find(effect => effect.Key == Rage).Modifiers.Clear();
            using var sim = new SimTestWorld(content);
            var target = CreateTarget(sim);
            RequestEffect(sim, target, BattleCry, level: 1);
            sim.Tick();
            Assert.That(sim.EntityManager.StatsInPoints(target).Attack, Is.EqualTo(12), "precondition: 10 + 20%");

            RequestEffect(sim, target, Rage, level: 3);
            sim.Tick();

            Assert.That(EffectsOn(sim, target), Is.EqualTo(new[] { (Rage, 3) }));
            Assert.That(ModifiersOf(sim, target, BattleCry), Is.Empty);
            Assert.That(sim.EntityManager.StatsInPoints(target).Attack, Is.EqualTo(10));
        }

        /// <summary>
        /// An equal level lasting at least as long replaces: a level 3 Battle cry at power 150 (+30%, 100 ticks) takes the
        /// place of a rage potion's with 50 ticks left.
        /// </summary>
        [Test]
        public void Equal_Longer_Replaces()
        {
            using var sim = new SimTestWorld(new ExclusiveContent().Create());
            var target = CreateTarget(sim);
            RequestEffect(sim, target, Rage, level: 3, source: sim.EntityManager.CreateEntity());
            sim.Tick();
            ShortenEffects(sim, target, 50);
            var crier = sim.EntityManager.CreateEntity();

            RequestEffect(sim, target, BattleCry, level: 3, powerPercent: 150, source: crier);
            sim.Tick();

            Assert.That(EffectsOn(sim, target), Is.EqualTo(new[] { (BattleCry, 3) }));
            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(target)[0].Source, Is.EqualTo(crier), "the new caster is the source");
            Assert.That(ModifiersOf(sim, target, Rage), Is.Empty);
            Assert.That(ModifiersOf(sim, target, BattleCry).Select(modifier => modifier.Percent), Is.EqualTo(new[] { 30 }));
        }

        /// <summary>
        /// An equal level that would end sooner is refused (Yura, 2026-12-22: the longer one stays): a level 3 Battle cry
        /// (100 ticks) over a fresh rage potion's (200) leaves the rage, its source, time and modifiers untouched.
        /// </summary>
        [Test]
        public void Equal_Shorter_Refused_KeepsLonger()
        {
            using var sim = new SimTestWorld(new ExclusiveContent().Create());
            var target = CreateTarget(sim);
            var drinker = sim.EntityManager.CreateEntity();
            RequestEffect(sim, target, Rage, level: 3, source: drinker);
            sim.Tick();
            var before = sim.EntityManager.GetBuffer<ActiveEffect>(target)[0];

            RequestEffect(sim, target, BattleCry, level: 3, powerPercent: 150, source: sim.EntityManager.CreateEntity());
            sim.Tick();

            var rage = sim.EntityManager.GetBuffer<ActiveEffect>(target)[0];
            Assert.That(EffectsOn(sim, target), Is.EqualTo(new[] { (Rage, 3) }));
            Assert.That((rage.Source, rage.PowerPercent, rage.RemainingTicks), Is.EqualTo((drinker, 100, before.RemainingTicks - 1)), "not touched");
            Assert.That(ModifiersOf(sim, target, BattleCry), Is.Empty);
            Assert.That(ModifiersOf(sim, target, Rage).Select(modifier => modifier.Percent), Is.EqualTo(new[] { 30 }));
            Assert.That(sim.CountEntitiesWith<ApplyEffectRequest>(), Is.EqualTo(0), "the refused request is destroyed");
        }

        /// <summary>A same-effect refresh at the same level still lands: its full time is never shorter than what is left.</summary>
        [Test]
        public void Equal_SameEffect_Refreshes()
        {
            using var sim = new SimTestWorld(new ExclusiveContent().Create());
            var target = CreateTarget(sim);
            RequestEffect(sim, target, BattleCry, level: 3, powerPercent: 150, source: sim.EntityManager.CreateEntity());
            sim.Tick();
            for (int tick = 0; tick < 10; tick++)
            {
                sim.Tick();
            }

            var second = sim.EntityManager.CreateEntity();
            RequestEffect(sim, target, BattleCry, level: 3, powerPercent: 150, source: second);
            sim.Tick();

            var cry = sim.EntityManager.GetBuffer<ActiveEffect>(target)[0];
            Assert.That((cry.Level, cry.Source, cry.RemainingTicks), Is.EqualTo((3, second, 100)));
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
            Assert.That(sim.EntityManager.StatsInPoints(target).Attack, Is.EqualTo(14), "10 + 40%");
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
            var stats = sim.EntityManager.StatsInPoints(target);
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
        /// nor of its modifiers (effect ticks held, since they write every unit's effects). Refused for a lower level, or for
        /// an equal one that would end sooner (a level 3 Battle cry over a fresh level 3 rage).
        /// </summary>
        [Test]
        public void Refused_MovesNoChangeVersion([Values] bool isTie)
        {
            using var sim = new SimTestWorld(new ExclusiveContent().Create());
            var target = CreateTarget(sim);
            var (held, heldLevel, incoming, incomingLevel) = isTie ? (Rage, 3, BattleCry, 3) : (BattleCry, 5, Rage, 3);
            RequestEffect(sim, target, held, level: heldLevel);
            sim.Tick();
            // Effect ticks write every unit's effects each tick; held, only the request could move the version.
            sim.DisableSystem<EffectTickSystem>();
            sim.Tick();
            uint effectsBefore = sim.ChangeVersionOf<ActiveEffect>(target);
            uint modifiersBefore = sim.ChangeVersionOf<StatModifier>(target);
            sim.Tick();
            Assert.That((sim.ChangeVersionOf<ActiveEffect>(target), sim.ChangeVersionOf<StatModifier>(target)), Is.EqualTo((effectsBefore, modifiersBefore)), "precondition: a tick without requests writes neither");

            RequestEffect(sim, target, incoming, level: incomingLevel);
            sim.Tick();

            Assert.That(EffectsOn(sim, target), Is.EqualTo(new[] { (held, heldLevel) }), "precondition: refused");
            Assert.That(sim.ChangeVersionOf<ActiveEffect>(target), Is.EqualTo(effectsBefore));
            Assert.That(sim.ChangeVersionOf<StatModifier>(target), Is.EqualTo(modifiersBefore));
        }

        /// <summary>A refused debuff draws no roll, so a refused request never shifts the random of later ones.</summary>
        [Test]
        public void Weaker_Debuff_Refused_NoRollDrawn()
        {
            using var sim = new SimTestWorld(WithChill());
            var target = CreateTarget(sim);
            sim.EntityManager.GetBuffer<ActiveEffect>(target).Add(new ActiveEffect { EffectId = new ContentId(Chill), Level = 2, PowerPercent = 100, RemainingTicks = 50 });
            var randomBefore = sim.GetSingleton<SimRandom>().Value.state;

            RequestEffect(sim, target, Chill, level: 1, chancePermille: 500);
            sim.Tick();

            Assert.That(sim.GetSingleton<SimRandom>().Value.state, Is.EqualTo(randomBefore));
            Assert.That(EffectsOn(sim, target), Is.EqualTo(new[] { (Chill, 2) }));
        }

        /// <summary>
        /// A debuff refused at an equal level draws no roll either: a level 2 chill with 60 ticks left (more than its 50,
        /// as after a content change) refuses a level 2 one.
        /// </summary>
        [Test]
        public void Equal_ShorterDebuff_Refused_NoRollDrawn()
        {
            using var sim = new SimTestWorld(WithChill());
            var target = CreateTarget(sim);
            var chiller = sim.EntityManager.CreateEntity();
            sim.EntityManager.GetBuffer<ActiveEffect>(target).Add(new ActiveEffect { EffectId = new ContentId(Chill), Source = chiller, Level = 2, PowerPercent = 100, RemainingTicks = 60 });
            var randomBefore = sim.GetSingleton<SimRandom>().Value.state;

            RequestEffect(sim, target, Chill, level: 2, source: sim.EntityManager.CreateEntity(), chancePermille: 500);
            sim.Tick();

            Assert.That(sim.GetSingleton<SimRandom>().Value.state, Is.EqualTo(randomBefore));
            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(target)[0].Source, Is.EqualTo(chiller));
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

            Assert.That(exclusive.WouldTake(effects, new ContentId(BattleCry), 2, 100, 0, ref content, out _), Is.False);
            Assert.That(exclusive.WouldTake(effects, new ContentId(BattleCry), 3, 100, 0, ref content, out _), Is.True);
            Assert.That(exclusive.WouldTake(effects, new ContentId(Rage), 2, 200, 0, ref content, out _), Is.False);
            Assert.That(exclusive.WouldTake(effects, new ContentId(ExclusiveContent.GuardEffect), 1, 100, 0, ref content, out _), Is.True);
        }

        /// <summary>At an equal level the time the new effect would get (here 100 ticks) must reach the rival's time left.</summary>
        [Test]
        public void WouldTake_EqualLevel_ComparesTimeLeft([Values(99, 100, 101)] int rageLeft)
        {
            using var sim = new SimTestWorld(new ExclusiveContent().Create());
            var target = CreateTarget(sim);
            sim.EntityManager.GetBuffer<ActiveEffect>(target).Add(new ActiveEffect { EffectId = new ContentId(Rage), Level = 3, PowerPercent = 100, RemainingTicks = rageLeft });
            var blob = sim.GetSingleton<ContentDatabase>().Blob;
            var effects = sim.EntityManager.GetBuffer<ActiveEffect>(target);
            var exclusive = default(ExclusiveEffects);

            Assert.That(exclusive.WouldTake(effects, new ContentId(BattleCry), 3, 100, 0, ref blob.Value, out _), Is.EqualTo(rageLeft <= 100));
            Assert.That(exclusive.WouldTake(effects, new ContentId(BattleCry), 4, 100, 0, ref blob.Value, out _), Is.True, "a higher level, whatever the time");
            Assert.That(exclusive.WouldGain(effects, new ContentId(BattleCry), 3, ref blob.Value), Is.False, "autobattle never casts an equal one");
        }

        /// <summary>The buffer's order, which the sign over a head relies on: by when each place was taken.</summary>
        [Test]
        public void Order_KeptByRefreshAndEnd_ReplacementTakesThePlace()
        {
            using var sim = new SimTestWorld(new ExclusiveContent().Create());
            var target = CreateTarget(sim);
            foreach (var effect in new[] { Poison, ExclusiveContent.GuardEffect, BattleCry })
            {
                RequestEffect(sim, target, effect, level: 1);
                sim.Tick();
            }

            RequestEffect(sim, target, Poison, level: 2);
            sim.Tick();
            Assert.That(EffectsOn(sim, target), Is.EqualTo(new[] { (Poison, 2), (ExclusiveContent.GuardEffect, 1), (BattleCry, 1) }), "applied again, it keeps its place");

            var effects = sim.EntityManager.GetBuffer<ActiveEffect>(target);
            var ending = effects[0];
            ending.RemainingTicks = 1;
            effects[0] = ending;
            sim.Tick();
            Assert.That(EffectsOn(sim, target), Is.EqualTo(new[] { (ExclusiveContent.GuardEffect, 1), (BattleCry, 1) }), "an end leaves the others' order");

            RequestEffect(sim, target, Poison, level: 1);
            sim.Tick();
            RequestEffect(sim, target, Rage, level: 3);
            sim.Tick();
            Assert.That(EffectsOn(sim, target), Is.EqualTo(new[] { (ExclusiveContent.GuardEffect, 1), (Rage, 3), (Poison, 1) }), "a new one goes last, a replacement into the replaced one's place");
        }

        private ContentDefinitions WithChill()
        {
            var content = new ExclusiveContent().Create();
            content.Effects.Add(new EffectDefinition { Key = Chill, IsDebuff = true, DurationTicks = 50 });
            return content;
        }

        /// <summary>An effect target like a unit: stats with Attack 10 and Defense 10, health 100, effect and modifier buffers, alive.</summary>
        private Entity CreateTarget(SimTestWorld sim)
        {
            var target = sim.CreateStatEntity(maxHp: 100, currentHp: 100);
            var stats = sim.EntityManager.GetComponentData<BaseStats>(target).Value;
            stats.Attack = 10;
            stats.Defense = 10;
            sim.EntityManager.SetComponentData(target, new BaseStats { Value = stats });
            sim.EntityManager.SetComponentData(target, new FinalStats { Value = sim.GetSingleton<StatRules>().CalculateFinalStats(stats) });
            sim.EntityManager.AddBuffer<ActiveEffect>(target);
            sim.EntityManager.AddComponentData(target, new LastDamagedBy { Source = Entity.Null });
            sim.EntityManager.AddComponent<Dead>(target);
            sim.EntityManager.SetComponentEnabled<Dead>(target, false);
            sim.EntityManager.AddComponent<Stunned>(target);
            sim.EntityManager.SetComponentEnabled<Stunned>(target, false);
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
            var keys = new[] { BattleCry, Rage, Poison, Chill, ExclusiveContent.GuardEffect };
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
