using System;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Combat
{
    public sealed class HealTests
    {
        private const int PotionSlot = 1;
        private const int SkillSlot = 2;
        private const string MagicHeal = "magic_heal";
        private const int MagicHealImpact = 8;

        [Test]
        public void FlatHeal_RestoresAmount()
        {
            using var sim = Started(new TestContent().Create());
            var hero = Solo(sim);
            SetHealth(sim, hero, 20);

            sim.OrderSkill(hero, "drink_bandage", hero);
            sim.Tick();

            Assert.That(Health(sim, hero), Is.EqualTo(50));
        }

        [Test]
        public void FlatAndPercent_AddUp()
        {
            var content = new TestContent().Create();
            var bandage = content.Skills.Find(skill => skill.Key == "drink_bandage");
            bandage.HealPercent = 10;
            using var sim = Started(content);
            var hero = Solo(sim);
            SetHealth(sim, hero, 20);

            sim.OrderSkill(hero, "drink_bandage", hero);
            sim.Tick();

            Assert.That(Health(sim, hero), Is.EqualTo(60), "30 + 10% of 100");
        }

        [Test]
        public void HugeHeal_FillsToMaxHp()
        {
            var content = new TestContent().Create();
            content.Skills.Find(skill => skill.Key == "drink_bandage").HealAmount = int.MaxValue / StatRules.Point;
            using var sim = Started(content);
            var hero = Solo(sim);
            SetHealth(sim, hero, 50);

            sim.OrderSkill(hero, "drink_bandage", hero);
            sim.Tick();

            Assert.That(Health(sim, hero), Is.EqualTo(100), "current + amount must not overflow");
        }

        /// <summary>150% of the healer's magic attack, not of its target's, and as it is when the heal lands.</summary>
        [Test]
        public void Heal_GrowsWithMagicAttack()
        {
            using var sim = Started(MagicHealContent());
            var healer = sim.Hire("healer", "warrior");
            var hurt = sim.Hire("hurt", "warrior");
            sim.SendGroup(sim.CreateGroup(healer, hurt), "arena");
            sim.AddModifier(healer, StatType.MagicAttack, 10);
            sim.AddModifier(hurt, StatType.MagicAttack, 100);
            sim.Tick();
            int magicAttack = sim.EntityManager.StatsInPoints(healer).MagicAttack;
            Assert.That(magicAttack, Is.EqualTo(10), "precondition: the test warrior has none of its own");
            SetHealth(sim, hurt, 20);

            sim.OrderSkill(healer, MagicHeal, hurt);
            sim.Tick(2);
            Assert.That(Health(sim, hurt), Is.EqualTo(20), "precondition: it has not landed");
            sim.AddModifier(healer, StatType.MagicAttack, 10);
            sim.Tick(MagicHealImpact);

            Assert.That(Health(sim, hurt), Is.EqualTo(50), "20 + 150% of 20");
        }

        /// <summary>The use skills of the potions have no percent of magic attack: a mage's potion heals as a warrior's does.</summary>
        [Test]
        public void Potion_Unchanged()
        {
            using var sim = Started(new TestContent().Create());
            var hero = Solo(sim);
            sim.AddModifier(hero, StatType.MagicAttack, 1000);
            sim.Tick();
            SetHealth(sim, hero, 20);

            sim.OrderSkill(hero, "drink_heal", hero);
            sim.Tick();

            Assert.That(Health(sim, hero), Is.EqualTo(60), "20 + 40% of 100");
        }

        /// <summary>Mending staff raises what comes from the healer's magic attack: a Heal, and neither a potion nor Second wind, which count by the health of whom they heal.</summary>
        [TestCase(RenewalContent.StaffHeal, 30, 36)]
        [TestCase("drink_heal", 40, 40)]
        [TestCase("second_wind", 30, 30)]
        public void MendingStaff_RaisesTheHeal_NotAShareOfHealth(string skill, int plain, int mending)
        {
            foreach (bool isMending in new[] { false, true })
            {
                using var sim = Started(new RenewalContent().Add(new TestContent().Create()));
                var hero = Solo(sim);
                HoldMending(sim, hero, RenewalContent.LightStaff, isMending);
                SetHealth(sim, hero, 20);

                sim.OrderSkill(hero, skill, hero);
                sim.Tick(1 + RenewalContent.CastTicks);

                Assert.That(Health(sim, hero), Is.EqualTo(20 + (isMending ? mending : plain)), $"mending: {isMending}");
            }
        }

        [Test]
        public void MendingStaff_WithoutAOneHandedStaff_GivesNothing()
        {
            using var sim = Started(new RenewalContent().Add(new TestContent().Create()));
            var hero = Solo(sim);
            HoldMending(sim, hero, RenewalContent.LongStaff, true);
            SetHealth(sim, hero, 20);

            sim.OrderSkill(hero, RenewalContent.StaffHeal, hero);
            sim.Tick(1 + RenewalContent.CastTicks);

            Assert.That(Health(sim, hero), Is.EqualTo(50), "20 + 150% of 20");
        }

        [Test]
        public void FlatHealPotion_UsedBelowThreshold()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim);
            sim.Give(hero, "bandage", 3);
            sim.SetSkillBarSlot(hero, PotionSlot, null, "bandage", true);

            SetHealth(sim, hero, 60);
            sim.Tick(5);
            Assert.That(sim.CountOf(hero, "bandage"), Is.EqualTo(3), "above the 50% threshold");

            SetHealth(sim, hero, 40);
            sim.Tick(3);
            Assert.That(sim.CountOf(hero, "bandage"), Is.EqualTo(2));
            Assert.That(Health(sim, hero), Is.EqualTo(70));
        }

        [Test]
        public void FlatGroupHeal_UsedWhenAMemberIsLow()
        {
            var content = new TestContent().Create();
            content.Skills.Add(new SkillDefinition { Key = "mend", Target = SkillTarget.Group, Range = 6f, CooldownTicks = 50, HealAmount = 25 });
            using var sim = new SimTestWorld(content);
            var healer = sim.Hire("healer", "warrior");
            var other = sim.Hire("other", "warrior");
            sim.SendGroup(sim.CreateGroup(healer, other), "arena");
            sim.EntityManager.GetBuffer<KnownSkill>(healer).Add(new KnownSkill { SkillId = new ContentId("mend") });
            sim.SetSkillBarSlot(healer, SkillSlot, "mend", null, true);

            sim.Tick(5);
            Assert.That(Health(sim, other), Is.EqualTo(100), "nobody is low, the heal waits");

            SetHealth(sim, other, 30);
            sim.Tick(3);

            Assert.That(Health(sim, other), Is.EqualTo(55));
            Assert.That(Health(sim, healer), Is.EqualTo(100), "the healer was full already");
        }

        [Test]
        public void FlatAllyHeal_GoesToTheMemberBelowThreshold()
        {
            var content = new TestContent().Create();
            content.Skills.Add(new SkillDefinition { Key = "patch_up", Target = SkillTarget.Ally, Range = 5f, CooldownTicks = 50, HealAmount = 25 });
            using var sim = new SimTestWorld(content);
            var healer = sim.Hire("healer", "warrior");
            var other = sim.Hire("other", "warrior");
            sim.SendGroup(sim.CreateGroup(healer, other), "arena");
            sim.EntityManager.GetBuffer<KnownSkill>(healer).Add(new KnownSkill { SkillId = new ContentId("patch_up") });
            sim.SetSkillBarSlot(healer, SkillSlot, "patch_up", null, true);

            sim.Tick(5);
            Assert.That(sim.EntityManager.GetBuffer<SkillCooldown>(healer).AsNativeArray().ToArray().Any(cooldown => cooldown.SkillId == new ContentId("patch_up")), Is.False, "nobody is low, the heal waits");

            SetHealth(sim, healer, 90);
            SetHealth(sim, other, 30);
            sim.Tick(3);

            Assert.That(Health(sim, other), Is.EqualTo(55));
            Assert.That(Health(sim, healer), Is.EqualTo(90), "the healer is above its threshold");
        }

        [Test]
        public void Build_NegativeHealAmount_Throws()
        {
            var definitions = new TestContent().Create();
            definitions.Skills.Find(skill => skill.Key == "drink_bandage").HealAmount = -1;

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("drink_bandage"));
        }

        [Test]
        public void Build_FlatHealOnEnemySkill_Throws()
        {
            var definitions = new TestContent().Create();
            definitions.Skills.Find(skill => skill.Key == "slash").HealAmount = 10;

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("slash"));
        }

        /// <summary>A skill that heals by magic attack alone heals, and a raise of that percent alone is a change.</summary>
        [Test]
        public void Heal_OnlyMagicPercentRaised_Bakes()
        {
            using var blob = new ContentBlobBuilder().Build(MagicHealContent());

            ref var heal = ref blob.Value.Skills[blob.Value.FindSkill(new ContentId(MagicHeal))];
            Assert.That((heal.MaxLevel, heal.Heals), Is.EqualTo((2, true)));
            Assert.That((heal.AtLevel(1).HealMagicPercent, heal.AtLevel(2).HealMagicPercent), Is.EqualTo((150, 180)));
            Assert.That((heal.AtLevel(2).HealPercent, heal.AtLevel(2).HealAmount), Is.EqualTo((0, 0)));
        }

        /// <summary>The percent is never negative on any level, an attack has none, and a skill heals on every level or on none.</summary>
        [Test]
        public void Build_BadHealMagicPercent_Throws()
        {
            var cases = new (Action<ContentDefinitions> Break, string Message)[]
            {
                (content => Skill(content, MagicHeal).HealMagicPercent = -1, $"'{MagicHeal}' level 1"),
                (content => Skill(content, MagicHeal).Raises[0].HealMagicPercent = -1, $"'{MagicHeal}' level 2"),
                (content => Skill(content, MagicHeal).Raises[0].HealMagicPercent = 0, $"'{MagicHeal}' level 2 changes the skill's shape"),
                (content => Skill(content, MagicHeal).Raises[0].HealMagicPercent = 150, $"'{MagicHeal}' level 2 changes nothing"),
                (content => Skill(content, "slash").HealMagicPercent = 10, "'slash' heals"),
            };
            for (int i = 0; i < cases.Length; i++)
            {
                var content = MagicHealContent();
                cases[i].Break(content);
                Assert.That(() => new ContentBlobBuilder().Build(content), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains(cases[i].Message), $"case {i}");
            }
        }

        [Test]
        public void Build_LowHealthConsumableWithFlatHeal_Valid()
        {
            using var blob = new ContentBlobBuilder().Build(new TestContent().Create());

            ref var bandage = ref blob.Value.Skills[blob.Value.FindSkill(new ContentId("drink_bandage"))];
            Assert.That((bandage.AtLevel(1).HealAmount, bandage.AtLevel(1).HealPercent, bandage.Heals), Is.EqualTo((PointReads.Hundredths(30), 0, true)));
            Assert.That(blob.Value.Items[blob.Value.FindItem(new ContentId("bandage"))].UseTrigger, Is.EqualTo(ConsumableTrigger.LowHealth));
        }

        /// <summary>The test content and a skill that heals an ally within 5 by magic attack alone, on two levels.</summary>
        private ContentDefinitions MagicHealContent()
        {
            var content = new TestContent().Create();
            content.Skills.Add(new SkillDefinition
            {
                Key = MagicHeal,
                Target = SkillTarget.Ally,
                Kind = SkillKind.Magic,
                Range = 5f,
                ImpactTicks = MagicHealImpact,
                CooldownTicks = 30,
                HealMagicPercent = 150,
                Raises = { new SkillLevelDefinition { Level = 4, CooldownTicks = 30, HealMagicPercent = 180 } },
            });
            return content;
        }

        private SkillDefinition Skill(ContentDefinitions content, string key)
        {
            return content.Skills.Find(skill => skill.Key == key);
        }

        private SimTestWorld Started(ContentDefinitions content)
        {
            return new SimTestWorld(content, decisions: false);
        }

        private Entity Solo(SimTestWorld sim)
        {
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), "arena");
            return hero;
        }

        private void HoldMending(SimTestWorld sim, Entity hero, string staff, bool isMending)
        {
            sim.Equip(hero, staff, default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
            if (isMending)
            {
                sim.SetKnownLevel(hero, RenewalContent.Mending, 1);
            }

            sim.Tick();
        }

        private void SetHealth(SimTestWorld sim, Entity unit, int health)
        {
            sim.EntityManager.SetHealth(unit, health);
        }

        private int Health(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.HealthOf(unit);
        }
    }
}
