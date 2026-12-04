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
            content.Skills.Find(skill => skill.Key == "drink_bandage").HealAmount = int.MaxValue;
            using var sim = Started(content);
            var hero = Solo(sim);
            SetHealth(sim, hero, 50);

            sim.OrderSkill(hero, "drink_bandage", hero);
            sim.Tick();

            Assert.That(Health(sim, hero), Is.EqualTo(100), "current + amount must not overflow");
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
            Assert.That(CountOf(sim, hero, "bandage"), Is.EqualTo(3), "above the 50% threshold");

            SetHealth(sim, hero, 40);
            sim.Tick(3);
            Assert.That(CountOf(sim, hero, "bandage"), Is.EqualTo(2));
            Assert.That(Health(sim, hero), Is.EqualTo(70));
        }

        [Test]
        public void FlatGroupHeal_UsedWhenAMemberIsLow()
        {
            var content = new TestContent().Create();
            content.Skills.Add(new SkillDefinition { Key = "mend", Target = SkillTarget.Group, CooldownTicks = 50, HealAmount = 25 });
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

        [Test]
        public void Build_LowHealthConsumableWithFlatHeal_Valid()
        {
            using var blob = new ContentBlobBuilder().Build(new TestContent().Create());

            ref var bandage = ref blob.Value.Skills[blob.Value.FindSkill(new ContentId("drink_bandage"))];
            Assert.That((bandage.HealAmount, bandage.HealPercent, bandage.Heals), Is.EqualTo((30, 0, true)));
            Assert.That(blob.Value.Items[blob.Value.FindItem(new ContentId("bandage"))].UseTrigger, Is.EqualTo(ConsumableTrigger.LowHealth));
        }

        private SimTestWorld Started(ContentDefinitions content)
        {
            var sim = new SimTestWorld(content);
            sim.DisableDecisions();
            return sim;
        }

        private Entity Solo(SimTestWorld sim)
        {
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), "arena");
            return hero;
        }

        private int CountOf(SimTestWorld sim, Entity owner, string itemKey)
        {
            var id = new ContentId(itemKey);
            return sim.EntityManager.GetBuffer<InventorySlot>(owner).AsNativeArray().ToArray().Where(slot => slot.ItemId == id).Sum(slot => slot.Count);
        }

        private void SetHealth(SimTestWorld sim, Entity unit, int health)
        {
            sim.EntityManager.SetComponentData(unit, new Health { Current = health });
        }

        private int Health(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<Health>(unit).Current;
        }
    }
}
