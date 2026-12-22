using System.Linq;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Progression;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.Combat
{
    /// <summary>A skill level's ManaPercent: a share of each target's max mana (100 here) back at the impact. Nothing regenerates.</summary>
    public sealed class RestoreManaTests
    {
        private const string Potion = "mana_potion";
        private const string Drink = "drink_mana";

        [Test]
        public void Potion_RestoresShareOfMaxMana()
        {
            using var sim = Started();
            var hero = sim.HireInArena();
            sim.Give(hero, Potion, 2);
            sim.SetMana(hero, 10, fraction: 30);

            sim.OrderSkill(hero, Drink, hero, Potion);
            sim.Tick();

            Assert.That(ManaOf(sim, hero), Is.EqualTo(new Mana { Current = 50, Fraction = 30 }), "10 + 40% of 100; the hundredths stay");
            Assert.That(sim.CountOf(hero, Potion), Is.EqualTo(1));
            Assert.That(sim.CountEntitiesWith<RestoreManaRequest>(), Is.Zero, "handled");
        }

        [Test]
        public void Potion_NeverAboveMax()
        {
            using var sim = Started();
            var hero = sim.HireInArena();
            sim.Give(hero, Potion, 1);
            sim.SetMana(hero, 90, fraction: 30);

            sim.OrderSkill(hero, Drink, hero, Potion);
            sim.Tick();

            Assert.That(ManaOf(sim, hero), Is.EqualTo(new Mana { Current = 100 }));
            Assert.That(Events(sim).Select(restored => restored.Amount), Is.EqualTo(new[] { 10 }), "what came back, not what was asked");
        }

        /// <summary>It is no buff: a use by hand at full mana goes through, and shows no number.</summary>
        [Test]
        public void Potion_AtFullMana_UsedUpByHand()
        {
            using var sim = Started();
            var hero = sim.HireInArena();
            sim.Give(hero, Potion, 1);

            sim.OrderSkill(hero, Drink, hero, Potion);
            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<LastSkillResult>(hero).Value, Is.EqualTo(SkillUseResult.Used));
            Assert.That(sim.CountOf(hero, Potion), Is.Zero);
            Assert.That(Events(sim), Is.Empty);
        }

        /// <summary>A skill that restores mana and applies a buff is more than a buff: a stronger effect on the user doesn't refuse it.</summary>
        [Test]
        public void RestoreWithABuff_StrongerEffectHeld_StillUsed()
        {
            var content = new TestContent().Create();
            content.Skills.Find(skill => skill.Key == Drink).Effect = "rage_fx";
            using var sim = Started(content);
            var hero = sim.HireInArena();
            sim.SetMana(hero, 10);
            sim.EntityManager.GetBuffer<ActiveEffect>(hero).Add(new ActiveEffect { EffectId = new ContentId("rage_fx"), Level = 5, PowerPercent = 100, RemainingTicks = 100 });

            sim.OrderSkill(hero, Drink, hero);
            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<LastSkillResult>(hero).Value, Is.EqualTo(SkillUseResult.Used));
            Assert.That(ManaOf(sim, hero).Current, Is.EqualTo(50));
        }

        [Test]
        public void GroupRestore_ShareOfEachMembersMax()
        {
            var content = new TestContent().Create();
            content.Skills.Add(new SkillDefinition { Key = "clear_mind", Target = SkillTarget.Group, Range = 6f, CooldownTicks = 50, ManaPercent = 20 });
            using var sim = Started(content);
            var caster = sim.Hire("caster", "warrior");
            var veteran = sim.Hire("veteran", "warrior");
            // 5 more max mana a level: 200.
            sim.SetLevel(veteran, 21);
            sim.SendGroup(sim.CreateGroup(caster, veteran), "arena");
            sim.SetMana(caster, 0);
            sim.SetMana(veteran, 0);

            sim.OrderSkill(caster, "clear_mind", caster);
            sim.Tick();

            Assert.That((ManaOf(sim, caster).Current, ManaOf(sim, veteran).Current), Is.EqualTo((20, 40)));
        }

        /// <summary>A target marked dead keeps its mana; an enemy has none. Both requests are used up.</summary>
        [Test]
        public void Restore_DeadTarget_Nothing()
        {
            using var sim = Started();
            var hero = sim.HireInArena();
            var rat = sim.SpawnEnemy("rat", "arena", new float2(8.5f, 8.5f));
            // Without it the dead hero leaves its unit in the same tick.
            sim.DisableSystem<CharacterDeathSystem>();
            sim.SetMana(hero, 10);
            sim.EntityManager.SetComponentData(hero, new Health { Current = 0 });
            sim.EntityManager.SetComponentEnabled<Dead>(hero, true);

            sim.RequestMana(hero, 40);
            sim.RequestMana(rat, 40);
            sim.Tick();

            Assert.That(ManaOf(sim, hero).Current, Is.EqualTo(10));
            Assert.That(sim.EntityManager.HasComponent<Mana>(rat), Is.False);
            Assert.That(Events(sim), Is.Empty);
            Assert.That(sim.CountEntitiesWith<RestoreManaRequest>(), Is.Zero);
        }

        [Test]
        public void Restore_ManaEvent()
        {
            using var sim = Started();
            var hero = sim.HireInArena();
            sim.SetMana(hero, 10);

            sim.RequestMana(hero, 40);
            sim.Tick();

            var restored = Events(sim).Single();
            Assert.That((restored.Target, restored.Amount, restored.IsRegeneration), Is.EqualTo((hero, 40, false)));
            Assert.That(restored.LocationIndex, Is.EqualTo(sim.EntityManager.GetSharedComponent<LocationId>(hero).Index));
            Assert.That(restored.Position, Is.EqualTo(sim.EntityManager.GetComponentData<LocalTransform>(hero).Position.xy));

            sim.Tick();
            Assert.That(Events(sim), Is.Empty, "gone with its tick");
        }

        /// <summary>A share rounds down, but a skill that restores mana gives at least a point; a huge maximum doesn't overflow.</summary>
        [TestCase(100, 40, 40)]
        [TestCase(105, 33, 34)]
        [TestCase(2, 10, 1)]
        [TestCase(100, 0, 0)]
        [TestCase(int.MaxValue, 100, int.MaxValue)]
        public void CalculateManaRestore_ShareOfMax(int maxMana, int percent, int expected)
        {
            Assert.That(new TestConfig().CreateCombatRules().CalculateManaRestore(maxMana, percent), Is.EqualTo(expected));
        }

        private SimTestWorld Started(ContentDefinitions? content = null)
        {
            return new SimTestWorld(content, decisions: false, ticks: 1);
        }

        private Mana ManaOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<Mana>(unit);
        }

        private ManaEvent[] Events(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ManaEvent>());
            using var events = query.ToComponentDataArray<ManaEvent>(Allocator.Temp);
            return events.ToArray();
        }
    }
}
