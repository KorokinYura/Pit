using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Combat
{
    public sealed class SkillExecutionTests
    {
        private const string Arena = "arena";

        [Test]
        public void Slash_HitsAdjacentEnemy()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(2.5f, 1.5f));

            sim.OrderSkill(hero, "slash", rat);
            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<Health>(rat).Current, Is.EqualTo(18));
            Assert.That(sim.EntityManager.GetComponentData<LastDamagedBy>(rat).Source, Is.EqualTo(hero));
            Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.Used));
            Assert.That(sim.EntityManager.IsComponentEnabled<ActionIntent>(hero), Is.False);
        }

        [Test]
        public void OutOfRange_NoDamage()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(3.0f, 1.5f));

            sim.OrderSkill(hero, "slash", rat);
            sim.Tick();

            Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.OutOfRange));
            Assert.That(sim.EntityManager.GetComponentData<Health>(rat).Current, Is.EqualTo(30));
            Assert.That(sim.EntityManager.IsComponentEnabled<ActionIntent>(hero), Is.False);
        }

        [Test]
        public void Cooldown_Blocks()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(2.5f, 1.5f));
            sim.OrderSkill(hero, "slash", rat);
            sim.Tick();

            sim.OrderSkill(hero, "slash", rat);
            sim.Tick();
            Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.OnCooldown));
            Assert.That(sim.EntityManager.IsComponentEnabled<ActionIntent>(hero), Is.False);

            sim.Tick(7);
            sim.OrderSkill(hero, "slash", rat);
            sim.Tick();
            Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.OnCooldown), "one tick before the cooldown ends");

            sim.OrderSkill(hero, "slash", rat);
            sim.Tick();
            Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.Used));
            Assert.That(sim.EntityManager.GetComponentData<Health>(rat).Current, Is.EqualTo(6));
        }

        [Test]
        public void GroupBuff_HitsOwnGroupOnly()
        {
            using var sim = NewSim();
            var a = sim.Hire("a", "warrior");
            var b = sim.Hire("b", "warrior");
            var c = sim.Hire("c", "warrior");
            sim.SendGroup(sim.CreateGroup(a, b), Arena);
            sim.SendGroup(sim.CreateGroup(c), Arena);

            sim.OrderSkill(a, "battle_cry", Entity.Null);
            sim.Tick();

            Assert.That(HasEffect(sim, a, "battle_cry_fx"), Is.True);
            Assert.That(HasEffect(sim, b, "battle_cry_fx"), Is.True);
            Assert.That(HasEffect(sim, c, "battle_cry_fx"), Is.False);
        }

        [Test]
        public void DeadTarget_Invalid()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(2.5f, 1.5f));
            sim.EntityManager.SetComponentEnabled<Dead>(rat, true);

            sim.OrderSkill(hero, "slash", rat);
            sim.Tick();

            Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.InvalidTarget));
            Assert.That(sim.EntityManager.IsComponentEnabled<ActionIntent>(hero), Is.False);
        }

        [Test]
        public void UnknownSkill_Invalid()
        {
            using var sim = NewSim();
            var hero = Solo(sim);

            sim.OrderSkill(hero, "fireball", Entity.Null);
            sim.Tick();

            Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.InvalidTarget));
        }

        [Test]
        public void SelfSkill_AffectsUser()
        {
            using var sim = NewSim(ContentWithSupportSkills());
            var hero = Solo(sim);

            sim.OrderSkill(hero, "guard", Entity.Null);
            sim.Tick();

            Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.Used));
            Assert.That(HasEffect(sim, hero, "battle_cry_fx"), Is.True);
        }

        [Test]
        public void AllySkill_HitsAllyInRangeOrSelf()
        {
            using var sim = NewSim(ContentWithSupportSkills());
            var a = sim.Hire("a", "warrior");
            var b = sim.Hire("b", "warrior");
            sim.SendGroup(sim.CreateGroup(a, b), Arena);

            sim.OrderSkill(a, "bless", b);
            sim.OrderSkill(b, "bless", b);
            sim.Tick();

            Assert.That(Result(sim, a), Is.EqualTo(SkillUseResult.Used));
            Assert.That(Result(sim, b), Is.EqualTo(SkillUseResult.Used));
            Assert.That(HasEffect(sim, b, "battle_cry_fx"), Is.True);
            Assert.That(HasEffect(sim, a, "battle_cry_fx"), Is.False);
        }

        [Test]
        public void AllySkill_OnEnemy_Invalid()
        {
            using var sim = NewSim(ContentWithSupportSkills());
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(2.5f, 1.5f));

            sim.OrderSkill(hero, "bless", rat);
            sim.Tick();

            Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.InvalidTarget));
        }

        [Test]
        public void AllyAsEnemyTarget_Invalid()
        {
            using var sim = NewSim();
            var a = sim.Hire("a", "warrior");
            var b = sim.Hire("b", "warrior");
            sim.SendGroup(sim.CreateGroup(a, b), Arena);

            sim.OrderSkill(a, "slash", b);
            sim.Tick();

            Assert.That(Result(sim, a), Is.EqualTo(SkillUseResult.InvalidTarget));
            Assert.That(sim.EntityManager.GetComponentData<Health>(b).Current, Is.EqualTo(100));
        }

        [Test]
        public void TargetInAnotherLocation_Invalid()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", "field", new float2(2.5f, 1.5f));

            sim.OrderSkill(hero, "slash", rat);
            sim.Tick();

            Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.InvalidTarget));
        }

        [Test]
        public void AttackSpeed200_HalvesBasicCooldown()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(2.5f, 1.5f));
            sim.EntityManager.GetBuffer<StatModifier>(hero).Add(new StatModifier { Stat = StatType.AttackSpeed, Percent = 100 });
            sim.EntityManager.SetComponentEnabled<StatsDirty>(hero, true);
            sim.Tick();

            sim.OrderSkill(hero, "slash", rat);
            sim.Tick();

            Assert.That(ReadyTick(sim, hero, "slash"), Is.EqualTo(sim.CurrentTick + 5));
        }

        [Test]
        public void AttackSpeed_DoesNotShortenOtherSkills()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            sim.EntityManager.GetBuffer<StatModifier>(hero).Add(new StatModifier { Stat = StatType.AttackSpeed, Percent = 100 });
            sim.EntityManager.SetComponentEnabled<StatsDirty>(hero, true);
            sim.Tick();

            sim.OrderSkill(hero, "battle_cry", Entity.Null);
            sim.Tick();

            Assert.That(ReadyTick(sim, hero, "battle_cry"), Is.EqualTo(sim.CurrentTick + 150));
        }

        [Test]
        public void EnemyBasicAttack_UsesAttackSpeed()
        {
            using var sim = NewSim();
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(2.5f, 1.5f));
            sim.EntityManager.GetBuffer<StatModifier>(rat).Add(new StatModifier { Stat = StatType.AttackSpeed, Percent = 100 });
            sim.EntityManager.SetComponentEnabled<StatsDirty>(rat, true);
            sim.Tick();

            sim.OrderSkill(rat, "bite", hero);
            sim.Tick();

            Assert.That(Result(sim, rat), Is.EqualTo(SkillUseResult.Used));
            Assert.That(ReadyTick(sim, rat, "bite"), Is.EqualTo(sim.CurrentTick + 6));
            Assert.That(sim.EntityManager.GetComponentData<Health>(hero).Current, Is.EqualTo(98), "bite: attack 6 - defense 4");
        }

        /// <summary>A test world without enemy AI, so intents set by the tests are the only ones.</summary>
        private SimTestWorld NewSim(ContentDefinitions? content = null)
        {
            var sim = new SimTestWorld(content);
            sim.DisableSystem<EnemyDecisionSystem>();
            return sim;
        }

        /// <summary>Test content plus a Self skill 'guard' and an Ally skill 'bless' (range 1), both giving battle_cry_fx.</summary>
        private ContentDefinitions ContentWithSupportSkills()
        {
            var content = new TestContent().Create();
            content.Skills.Add(new SkillDefinition { Key = "guard", Target = SkillTarget.Self, CooldownTicks = 10, Effect = "battle_cry_fx" });
            content.Skills.Add(new SkillDefinition { Key = "bless", Target = SkillTarget.Ally, Range = 1f, CooldownTicks = 10, Effect = "battle_cry_fx" });
            return content;
        }

        /// <summary>A warrior sent alone to the arena; it stands at the entry (1.5, 1.5).</summary>
        private Entity Solo(SimTestWorld sim)
        {
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), Arena);
            return hero;
        }

        private SkillUseResult Result(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<LastSkillResult>(unit).Value;
        }

        private bool HasEffect(SimTestWorld sim, Entity unit, string effectKey)
        {
            var id = new ContentId(effectKey);
            foreach (var effect in sim.EntityManager.GetBuffer<ActiveEffect>(unit))
            {
                if (effect.EffectId == id)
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
