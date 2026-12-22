using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Skills;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Skills
{
    /// <summary>SkillLevels asked directly: the level a use of a skill counts at (Plan 06 M3).</summary>
    public sealed class SkillLevelsTests
    {
        [Test]
        public void LevelOf_KnownSkill_ItsLevel()
        {
            using var sim = new SimTestWorld(new LevelledContent().Create(), decisions: false);
            var hero = sim.Hire("hero", "warrior");
            sim.SetKnownLevel(hero, "battle_cry", 3);
            sim.SetKnownLevel(hero, LevelledContent.Strike, 2);

            var levels = Levels(sim);

            Assert.That(LevelOf(sim, ref levels, hero, "battle_cry"), Is.EqualTo(3));
            Assert.That(LevelOf(sim, ref levels, hero, LevelledContent.Strike), Is.EqualTo(2));
        }

        /// <summary>An enemy has no KnownSkill: its skills count as level 1 (Yura, 2026-12-21, answer 7).</summary>
        [Test]
        public void LevelOf_Enemy_One()
        {
            using var sim = new SimTestWorld(new LevelledContent().Create(), decisions: false, ticks: 1);
            var rat = sim.SpawnEnemy("rat", "arena", new float2(8.5f, 8.5f));

            var levels = Levels(sim);

            Assert.That(LevelOf(sim, ref levels, rat, "bite"), Is.EqualTo(1));
            Assert.That(LevelOf(sim, ref levels, rat, "battle_cry"), Is.EqualTo(1));
        }

        /// <summary>A skill the character doesn't know, its basic attack (never in KnownSkill) and an entry never given a level count as level 1.</summary>
        [Test]
        public void LevelOf_Unknown_One()
        {
            using var sim = new SimTestWorld(new LevelledContent().Create(), decisions: false);
            var hero = sim.Hire("hero", "warrior");
            sim.EntityManager.GetBuffer<KnownSkill>(hero).Add(new KnownSkill { SkillId = new ContentId("second_wind") });

            var levels = Levels(sim);

            Assert.That(LevelOf(sim, ref levels, hero, LevelledContent.Strike), Is.EqualTo(1), "not known");
            Assert.That(LevelOf(sim, ref levels, hero, "slash"), Is.EqualTo(1), "the basic attack");
            Assert.That(LevelOf(sim, ref levels, hero, "second_wind"), Is.EqualTo(1), "level 0 reads as 1");
        }

        /// <summary>A level the skill no longer has (content that lost levels) counts as its maximum, so no use holds an out-of-range level.</summary>
        [Test]
        public void LevelOf_AboveMax_CutToMax()
        {
            using var sim = new SimTestWorld(new LevelledContent().Create(), decisions: false);
            var hero = sim.Hire("hero", "warrior");
            sim.SetKnownLevel(hero, "battle_cry", 9);
            sim.SetKnownLevel(hero, "second_wind", -2);

            var levels = Levels(sim);

            Assert.That(LevelOf(sim, ref levels, hero, "battle_cry"), Is.EqualTo(3));
            Assert.That(LevelOf(sim, ref levels, hero, "second_wind"), Is.EqualTo(1));
        }

        [Test]
        public void HireAndLearning_KnownAtLevelOne()
        {
            using var sim = new SimTestWorld(new LevelledContent().Create(), decisions: false);
            var hero = sim.Hire("hero", "warrior");
            sim.SetLevel(hero, 2);
            sim.Gold = 300;

            sim.Learn(hero, "toughness");

            Assert.That(sim.KnownLevel(hero, "battle_cry"), Is.EqualTo(1), "a class skill from the hire");
            Assert.That(sim.KnownLevel(hero, "toughness"), Is.EqualTo(1), "a learned skill");
        }

        private int LevelOf(SimTestWorld sim, ref SkillLevels levels, Entity unit, string skillKey)
        {
            var content = sim.GetSingleton<ContentDatabase>().Blob;
            return levels.LevelOf(unit, ref content.Value.Skills[content.Value.FindSkill(new ContentId(skillKey))]);
        }

        /// <summary>Built and updated as a system does it.</summary>
        private SkillLevels Levels(SimTestWorld sim)
        {
            ref var state = ref sim.World.Unmanaged.ResolveSystemStateRef(sim.World.GetExistingSystem<LookupSourceSystem>());
            var levels = new SkillLevels(ref state);
            levels.Update(ref state);
            return levels;
        }
    }
}
