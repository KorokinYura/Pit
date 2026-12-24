using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Combat
{
    /// <summary>
    /// The swing start's refusal of a buff nobody it reaches would take (Plan 06 M3 Task 5): StrongerEffectActive, before
    /// any cooldown or item is spent. ExclusiveContent: Battle cry (levels 1 to 5) and the rage potion (level 3) share the
    /// group "attack"; rally heals and applies Battle cry's effect. Heroes stand at the arena's entry (1.5, 1.5), within
    /// Battle cry's range of each other.
    /// </summary>
    public sealed class ExclusiveBuffSwingTests
    {
        private const string Arena = "arena";
        private const string BattleCryEffect = "battle_cry_fx";
        private const string RageEffect = "rage_fx";

        [Test]
        public void Swing_NoTargetWouldTake_RefusedNoCooldownNoItem()
        {
            using var sim = NewSim();
            var stage = new ExclusiveBuffStage(sim);
            var hero = Solo(sim);
            sim.SetKnownLevel(hero, "battle_cry", 5);
            sim.OrderSkill(hero, "battle_cry", hero);
            sim.Tick();
            Assert.That(stage.LevelOf(hero, BattleCryEffect), Is.EqualTo(5), "precondition: a level 5 Battle cry is on");
            sim.Give(hero, "rage_potion", 1);

            sim.OrderSkill(hero, "drink_rage", hero, "rage_potion");
            sim.Tick();

            var last = sim.EntityManager.GetComponentData<LastSkillResult>(hero);
            Assert.That((last.Value, last.SkillId), Is.EqualTo((SkillUseResult.StrongerEffectActive, new ContentId("drink_rage"))));
            Assert.That(stage.CountOf(hero, "rage_potion"), Is.EqualTo(1), "the potion is kept");
            Assert.That(stage.IsReady(hero, "drink_rage"), Is.True, "no cooldown spent");
            Assert.That(sim.EntityManager.GetComponentData<Swing>(hero).SkillId, Is.EqualTo(new ContentId("battle_cry")), "no swing started");
            Assert.That(stage.LevelOf(hero, RageEffect), Is.EqualTo(0));
        }

        /// <summary>The rage potion's use counts at its item's EffectPriority (3), its values are its use skill's level 1.</summary>
        [Test]
        public void ItemUse_CountsAtItsEffectPriority()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            sim.Give(hero, "rage_potion", 1);

            sim.OrderSkill(hero, "drink_rage", hero, "rage_potion");
            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<Swing>(hero).Level, Is.EqualTo(ExclusiveContent.PotionPriority));
            var rage = new ExclusiveBuffStage(sim).EffectOf(hero, RageEffect);
            Assert.That((rage.Level, rage.PowerPercent), Is.EqualTo((ExclusiveContent.PotionPriority, 100)));
        }

        [Test]
        public void GroupBuff_OneMemberTakes_Used_OthersKeepStronger()
        {
            using var sim = NewSim();
            var stage = new ExclusiveBuffStage(sim);
            var (caster, member) = Pair(sim);
            stage.AddEffect(member, RageEffect, level: 3);

            sim.OrderSkill(caster, "battle_cry", caster);
            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<LastSkillResult>(caster).Value, Is.EqualTo(SkillUseResult.Used));
            Assert.That(stage.LevelOf(caster, BattleCryEffect), Is.EqualTo(1));
            Assert.That(stage.LevelOf(member, RageEffect), Is.EqualTo(3), "the member keeps its stronger one");
            Assert.That(stage.LevelOf(member, BattleCryEffect), Is.EqualTo(0));
        }

        /// <summary>The caster itself holding the stronger buff doesn't stop a group buff its member would take.</summary>
        [Test]
        public void GroupBuff_CasterHoldsStronger_Used_MemberTakes()
        {
            using var sim = NewSim();
            var stage = new ExclusiveBuffStage(sim);
            var (caster, member) = Pair(sim);
            stage.AddEffect(caster, RageEffect, level: 3);

            sim.OrderSkill(caster, "battle_cry", caster);
            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<LastSkillResult>(caster).Value, Is.EqualTo(SkillUseResult.Used));
            Assert.That(stage.IsReady(caster, "battle_cry"), Is.False, "its cooldown is spent");
            Assert.That(stage.LevelOf(caster, RageEffect), Is.EqualTo(3), "the caster keeps its stronger one");
            Assert.That(stage.LevelOf(caster, BattleCryEffect), Is.EqualTo(0));
            Assert.That(stage.LevelOf(member, BattleCryEffect), Is.EqualTo(1));
        }

        /// <summary>
        /// A level 1 Battle cry on a group whose other member holds a level 5 one of the same effect, from a third unit: the
        /// cry is used (the caster takes it), and the member keeps its level 5 and its source.
        /// </summary>
        [Test]
        public void GroupBuff_MemberHoldsHigherLevelOfSameEffect_KeepsLevelAndSource()
        {
            using var sim = NewSim();
            var stage = new ExclusiveBuffStage(sim);
            var (caster, member) = Pair(sim);
            var third = sim.EntityManager.CreateEntity();
            stage.AddEffect(member, BattleCryEffect, level: 5, powerPercent: 200, source: third);

            sim.OrderSkill(caster, "battle_cry", caster);
            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<LastSkillResult>(caster).Value, Is.EqualTo(SkillUseResult.Used));
            Assert.That(sim.EntityManager.GetComponentData<Swing>(caster).Level, Is.EqualTo(1));
            Assert.That(stage.LevelOf(caster, BattleCryEffect), Is.EqualTo(1));
            var kept = stage.EffectOf(member, BattleCryEffect);
            Assert.That((kept.Level, kept.PowerPercent, kept.Source), Is.EqualTo((5, 200, third)));
        }

        [Test]
        public void GroupBuff_NoMemberTakes_Refused()
        {
            using var sim = NewSim();
            var stage = new ExclusiveBuffStage(sim);
            var (caster, member) = Pair(sim);
            stage.AddEffect(caster, RageEffect, level: 3);
            stage.AddEffect(member, RageEffect, level: 3);

            sim.OrderSkill(caster, "battle_cry", caster);
            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<LastSkillResult>(caster).Value, Is.EqualTo(SkillUseResult.StrongerEffectActive));
            Assert.That(stage.IsReady(caster, "battle_cry"), Is.True);
        }

        /// <summary>
        /// A heal with a buff is no buff-only use: on a hero holding a stronger buff of the group it is used, the heal lands
        /// and only its effect is dropped (rally heals 20% of 100 max HP).
        /// </summary>
        [Test]
        public void HealWithBuff_NobodyTakesTheBuff_HealUsed_EffectDropped()
        {
            using var sim = NewSim();
            var stage = new ExclusiveBuffStage(sim);
            var hero = Solo(sim);
            stage.AddEffect(hero, BattleCryEffect, level: 5, powerPercent: 200);
            sim.EntityManager.SetComponentData(hero, new Health { Current = 50 });

            sim.OrderSkill(hero, ExclusiveContent.Rally, hero);
            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<LastSkillResult>(hero).Value, Is.EqualTo(SkillUseResult.Used));
            Assert.That(sim.EntityManager.GetComponentData<Health>(hero).Current, Is.EqualTo(70));
            var cry = stage.EffectOf(hero, BattleCryEffect);
            Assert.That((cry.Level, cry.PowerPercent), Is.EqualTo((5, 200)), "the stronger one stays");
        }

        /// <summary>
        /// Only a skill that is a buff and nothing more is refused: an attack whose debuff the target would not take still
        /// swings (the rat king's poison bite on a hero holding a stronger poison), and only its debuff is dropped.
        /// </summary>
        [Test]
        public void Swing_DebuffAttack_NeverRefused()
        {
            var content = new ExclusiveContent().Create();
            // For sure, so that only the rule keeps the bite's poison off.
            content.Skills.Find(skill => skill.Key == "poison_bite").EffectChancePermille = 1000;
            using var sim = new SimTestWorld(content, decisions: false);
            var stage = new ExclusiveBuffStage(sim);
            var hero = Solo(sim);
            var king = sim.SpawnEnemy("rat_king", Arena, new float2(2.2f, 1.5f));
            stage.AddEffect(hero, "poison", level: 2, remainingTicks: 50, hitDamage: 50);

            sim.OrderSkill(king, "poison_bite", hero);
            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<LastSkillResult>(king).Value, Is.EqualTo(SkillUseResult.Used));
            Assert.That(stage.LevelOf(hero, "poison"), Is.EqualTo(2));
        }

        private SimTestWorld NewSim()
        {
            return new SimTestWorld(new ExclusiveContent().Create(), decisions: false);
        }

        private Entity Solo(SimTestWorld sim)
        {
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), Arena);
            return hero;
        }

        private (Entity Caster, Entity Member) Pair(SimTestWorld sim)
        {
            var caster = sim.Hire("caster", "warrior");
            var member = sim.Hire("member", "warrior");
            sim.SendGroup(sim.CreateGroup(caster, member), Arena);
            return (caster, member);
        }
    }
}
