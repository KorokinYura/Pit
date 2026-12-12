using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Locations;
using Pit.Sim.Progression;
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

        // Group skills reach their Range (battle_cry: 6), edge to edge. Bodies of radius 0.5 stand on one row at whole
        // offsets, so every distance is exact.
        private const float Radius = 0.5f;
        private const float Row = 5f;
        // The test content's locations: field 0, cellar 1, arena 2, hub 3.
        private const int FieldIndex = 0;

        [Test]
        public void GroupSkill_ReachesMembersWithinRange_NotFarther()
        {
            using var sim = NewSim();
            var (user, near, far) = Trio(sim);
            Place(sim, user, 1f);
            Place(sim, near, 3f);
            // Centers 8 apart: edges 7, past the range of 6.
            Place(sim, far, 9f);

            sim.OrderSkill(user, "battle_cry", Entity.Null);
            sim.Tick();

            Assert.That(HasEffect(sim, user, "battle_cry_fx"), Is.True);
            Assert.That(HasEffect(sim, near, "battle_cry_fx"), Is.True);
            Assert.That(HasEffect(sim, far, "battle_cry_fx"), Is.False);
        }

        [Test]
        public void GroupSkill_MemberExactlyAtRange_Reached()
        {
            using var sim = NewSim();
            var user = sim.Hire("a", "warrior");
            var member = sim.Hire("b", "warrior");
            sim.SendGroup(sim.CreateGroup(user, member), Arena);
            // Centers 7 apart: edges exactly 6.
            Place(sim, user, 2f);
            Place(sim, member, 9f);

            sim.OrderSkill(user, "battle_cry", Entity.Null);
            sim.Tick();

            Assert.That(HasEffect(sim, member, "battle_cry_fx"), Is.True);
        }

        [Test]
        public void GroupSkill_UserAlwaysReached_AloneOrWithoutGroup()
        {
            using var sim = NewSim();
            var alone = Solo(sim);
            Place(sim, alone, 2f);
            // An enemy has no group: its group skill reaches only itself, not the character beside it.
            var rat = sim.SpawnEnemy("rat", Arena, new float2(4f, Row));
            sim.EntityManager.SetComponentData(rat, new BodyRadius { Value = Radius });

            sim.OrderSkill(alone, "battle_cry", Entity.Null);
            sim.Tick();
            Assert.That(HasEffect(sim, alone, "battle_cry_fx"), Is.True, "alone in its group");
            Assert.That(HasEffect(sim, rat, "battle_cry_fx"), Is.False, "not of its group");

            sim.EntityManager.GetBuffer<ActiveEffect>(alone).Clear();
            sim.OrderSkill(rat, "battle_cry", Entity.Null);
            sim.Tick();
            Assert.That(HasEffect(sim, rat, "battle_cry_fx"), Is.True, "without a group");
            Assert.That(HasEffect(sim, alone, "battle_cry_fx"), Is.False);
        }

        [Test]
        public void GroupSkill_DeadOrOtherLocationMember_NotReached()
        {
            using var sim = NewSim();
            sim.DisableSystem<CharacterDeathSystem>();
            var (user, dead, elsewhere) = Trio(sim);
            Place(sim, user, 2f);
            Place(sim, dead, 3f);
            Place(sim, elsewhere, 4f);
            sim.EntityManager.SetComponentEnabled<Dead>(dead, true);
            // Never so in play (a group is never split between locations): only the location sets it apart here.
            sim.EntityManager.SetSharedComponent(elsewhere, new LocationId { Index = FieldIndex });

            sim.OrderSkill(user, "battle_cry", Entity.Null);
            sim.Tick();

            Assert.That(HasEffect(sim, user, "battle_cry_fx"), Is.True);
            Assert.That(HasEffect(sim, dead, "battle_cry_fx"), Is.False);
            Assert.That(HasEffect(sim, elsewhere, "battle_cry_fx"), Is.False);
        }

        [Test]
        public void GroupSkill_RangeAtImpact_MemberWalkedAwayDuringSwing_NotReached()
        {
            var content = new TestContent().Create();
            content.Skills.Add(new SkillDefinition { Key = "slow_cry", Target = SkillTarget.Group, Range = 6f, CooldownTicks = 150, ImpactTicks = 3, Effect = "battle_cry_fx" });
            using var sim = NewSim(content);
            var user = sim.Hire("a", "warrior");
            var member = sim.Hire("b", "warrior");
            sim.SendGroup(sim.CreateGroup(user, member), Arena);
            Place(sim, user, 1f);
            Place(sim, member, 3f);

            sim.OrderSkill(user, "slow_cry", Entity.Null);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(user), Is.True, "precondition: it swings");
            Assert.That(HasEffect(sim, user, "battle_cry_fx"), Is.False, "precondition: before the impact");
            Place(sim, member, 9f);
            sim.Tick(5);

            Assert.That(HasEffect(sim, user, "battle_cry_fx"), Is.True);
            Assert.That(HasEffect(sim, member, "battle_cry_fx"), Is.False);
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

        /// <summary>A test world without AI decisions, so intents set by the tests are the only ones.</summary>
        private SimTestWorld NewSim(ContentDefinitions? content = null)
        {
            return new SimTestWorld(content, decisions: false);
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

        /// <summary>Three warriors sent to the arena as one group, the first the skill's user.</summary>
        private (Entity User, Entity Second, Entity Third) Trio(SimTestWorld sim)
        {
            var user = sim.Hire("a", "warrior");
            var second = sim.Hire("b", "warrior");
            var third = sim.Hire("c", "warrior");
            sim.SendGroup(sim.CreateGroup(user, second, third), Arena);
            return (user, second, third);
        }

        /// <summary>A body of radius 0.5 on the test row at a local x.</summary>
        private void Place(SimTestWorld sim, Entity unit, float x)
        {
            sim.EntityManager.SetComponentData(unit, new BodyRadius { Value = Radius });
            sim.Teleport(unit, new float2(x, Row));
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
