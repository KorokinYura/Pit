using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.AI
{
    /// <summary>
    /// Autobattle with exclusive buffs (Plan 06 M3 Task 5): a looped buff is wanted on a unit only when the unit would take
    /// it and holds nothing of its group (or itself) at an equal or higher level, so it never loops a buff the swing start
    /// refuses and never casts an equal one again before it ends. ExclusiveContent: Battle cry (levels 1 to 5) and the rage
    /// potion (level 3) share the group "attack"; guard is a Self buff of the group "defense". The hero is alone in the
    /// arena, a rat far off.
    /// </summary>
    public sealed class ExclusiveBuffAutobattleTests
    {
        private const string BattleCryEffect = "battle_cry_fx";
        private const string RageEffect = "rage_fx";
        private const int Ticks = 30;

        /// <summary>
        /// Review focus 2 (M3): a looped Battle cry nobody would take (the hero holds the rage potion's level 3, it knows the
        /// cry at level 1) is skipped for the next looped skill, never tried.
        /// </summary>
        [Test]
        public void Autobattle_SkipsUnusableLoopedSkill_UsesNext()
        {
            using var sim = new SimTestWorld(new ExclusiveContent().Create());
            var stage = new ExclusiveBuffStage(sim);
            var hero = HeldHero(sim);
            stage.AddEffect(hero, RageEffect, level: 3);
            Loop(sim, hero, 0, "battle_cry");
            Loop(sim, hero, 1, ExclusiveContent.Guard);
            sim.EnableSystem<CharacterDecisionSystem>();

            for (int tick = 0; tick < Ticks; tick++)
            {
                sim.Tick();
                Assert.That(sim.EntityManager.GetComponentData<LastSkillResult>(hero).Value, Is.Not.EqualTo(SkillUseResult.StrongerEffectActive), $"battle_cry tried in tick {tick}");
            }

            Assert.That(stage.IsReady(hero, "battle_cry"), Is.True, "battle_cry never used");
            Assert.That(stage.LevelOf(hero, ExclusiveContent.GuardEffect), Is.EqualTo(1), "the next looped skill is used");
            Assert.That(stage.LevelOf(hero, RageEffect), Is.EqualTo(3));
        }

        /// <summary>A weaker Battle cry on the hero (level 1) is cast over at the level the hero knows it at (5).</summary>
        [Test]
        public void Autobattle_WeakerOnUnit_CastsStronger()
        {
            using var sim = new SimTestWorld(new ExclusiveContent().Create());
            var stage = new ExclusiveBuffStage(sim);
            var hero = HeldHero(sim);
            sim.SetKnownLevel(hero, "battle_cry", 5);
            stage.AddEffect(hero, BattleCryEffect, level: 1);
            Loop(sim, hero, 0, "battle_cry");
            sim.EnableSystem<CharacterDecisionSystem>();

            sim.Tick(2);

            var cry = stage.EffectOf(hero, BattleCryEffect);
            Assert.That((cry.Level, cry.PowerPercent), Is.EqualTo((5, 200)));
        }

        /// <summary>An equal level of the group on the hero (the rage potion's 3, the cry known at 3) is not cast over.</summary>
        [Test]
        public void Autobattle_EqualOnUnit_NotRecast()
        {
            using var sim = new SimTestWorld(new ExclusiveContent().Create());
            var stage = new ExclusiveBuffStage(sim);
            var hero = HeldHero(sim);
            sim.SetKnownLevel(hero, "battle_cry", 3);
            stage.AddEffect(hero, RageEffect, level: 3);
            Loop(sim, hero, 0, "battle_cry");
            sim.EnableSystem<CharacterDecisionSystem>();

            sim.Tick(Ticks);

            Assert.That(stage.IsReady(hero, "battle_cry"), Is.True);
            Assert.That(stage.LevelOf(hero, RageEffect), Is.EqualTo(3));
        }

        /// <summary>
        /// A looped rage potion (level 3) is drunk over a level 1 Battle cry and kept under a level 5 one: never tried, so
        /// never refused.
        /// </summary>
        [Test]
        public void Autobattle_Potion_OnlyOverWeakerBuff([Values(1, 5)] int cryLevel)
        {
            using var sim = new SimTestWorld(new ExclusiveContent().Create());
            var stage = new ExclusiveBuffStage(sim);
            var hero = HeldHero(sim);
            stage.AddEffect(hero, BattleCryEffect, level: cryLevel);
            var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(hero);
            bar[0] = new SkillBarSlot { ItemId = new ContentId("rage_potion"), IsLooped = true };
            sim.Give(hero, "rage_potion", 1);
            sim.EnableSystem<CharacterDecisionSystem>();

            for (int tick = 0; tick < Ticks; tick++)
            {
                sim.Tick();
                Assert.That(sim.EntityManager.GetComponentData<LastSkillResult>(hero).Value, Is.Not.EqualTo(SkillUseResult.StrongerEffectActive), $"the potion tried in tick {tick}");
            }

            bool drinks = cryLevel < ExclusiveContent.PotionPriority;
            Assert.That(stage.CountOf(hero, "rage_potion"), Is.EqualTo(drinks ? 0 : 1));
            Assert.That(stage.LevelOf(hero, RageEffect), Is.EqualTo(drinks ? ExclusiveContent.PotionPriority : 0));
        }

        /// <summary>
        /// A hero alone in the arena with decisions held and an empty skill bar, a rat far off; the test fills the bar, then
        /// enables CharacterDecisionSystem.
        /// </summary>
        private Entity HeldHero(SimTestWorld sim)
        {
            sim.DisableSystem<CharacterDecisionSystem>();
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), "arena");
            var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(hero);
            for (int slot = 0; slot < bar.Length; slot++)
            {
                bar[slot] = default;
            }

            sim.SpawnEnemy("rat", "arena", new float2(8.5f, 8.5f));
            return hero;
        }

        private void Loop(SimTestWorld sim, Entity hero, int slot, string skillKey)
        {
            var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(hero);
            bar[slot] = new SkillBarSlot { SkillId = new ContentId(skillKey), IsLooped = true };
        }
    }
}
