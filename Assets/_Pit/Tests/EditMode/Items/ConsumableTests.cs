using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Items
{
    public sealed class ConsumableTests
    {
        private const int PotionSlot = 1;

        [Test]
        public void Build_ConsumableWithoutUseSkill_Throws()
        {
            var definitions = new TestContent().Create();
            Item(definitions, "rage_potion").UseSkill = null;

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<KeyNotFoundException>().With.Message.Contains("rage_potion"));
        }

        [Test]
        public void Build_LowHealthTriggerWithoutHeal_Throws()
        {
            var definitions = new TestContent().Create();
            Item(definitions, "rage_potion").UseTrigger = ConsumableTrigger.LowHealth;

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("rage_potion"));
        }

        [Test]
        public void Build_BadConsumableData_Throws()
        {
            var buffWithoutEffect = new TestContent().Create();
            Item(buffWithoutEffect, "heal_potion").UseTrigger = ConsumableTrigger.EffectMissing;
            var useSkillOnEnemy = new TestContent().Create();
            Item(useSkillOnEnemy, "rage_potion").UseSkill = "slash";
            var useSkillOnResource = new TestContent().Create();
            Item(useSkillOnResource, "rat_tail").UseSkill = "drink_rage";
            var triggerOnResource = new TestContent().Create();
            Item(triggerOnResource, "rat_tail").UseTrigger = ConsumableTrigger.LowHealth;
            var tooMuchHeal = new TestContent().Create();
            tooMuchHeal.Skills.Find(skill => skill.Key == "drink_heal").HealPercent = 101;
            var healingAttack = new TestContent().Create();
            healingAttack.Skills.Find(skill => skill.Key == "slash").HealPercent = 10;

            Assert.That(() => new ContentBlobBuilder().Build(buffWithoutEffect), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("heal_potion"));
            Assert.That(() => new ContentBlobBuilder().Build(useSkillOnEnemy), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("rage_potion"));
            Assert.That(() => new ContentBlobBuilder().Build(useSkillOnResource), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("rat_tail"));
            Assert.That(() => new ContentBlobBuilder().Build(triggerOnResource), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("rat_tail"));
            Assert.That(() => new ContentBlobBuilder().Build(tooMuchHeal), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("drink_heal"));
            Assert.That(() => new ContentBlobBuilder().Build(healingAttack), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("slash"));
        }

        /// <summary>LowMana asks for a use skill that restores mana, and says so.</summary>
        [Test]
        public void Build_LowManaTriggerWithoutManaRestore_Throws()
        {
            foreach (string potion in new[] { "rage_potion", "heal_potion" })
            {
                var definitions = new TestContent().Create();
                Item(definitions, potion).UseTrigger = ConsumableTrigger.LowMana;

                Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains(potion).And.Message.Contains("ManaPercent or ManaAmount above 0) for LowMana"));
            }

            var healing = new TestContent().Create();
            Item(healing, "mana_potion").UseTrigger = ConsumableTrigger.LowHealth;
            Assert.That(() => new ContentBlobBuilder().Build(healing), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("mana_potion"), "mana is no heal");

            // Self or Group, as every use skill.
            var onAlly = new TestContent().Create();
            onAlly.Skills.Find(skill => skill.Key == "drink_mana").Target = SkillTarget.Ally;
            Assert.That(() => new ContentBlobBuilder().Build(onAlly), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("mana_potion"));
        }

        /// <summary>A use skill that raises a dead member and the trigger FallenMember go only with each other.</summary>
        [TestCase(ReviveContent.Scroll, ConsumableTrigger.EffectMissing)]
        [TestCase(ReviveContent.Scroll, ConsumableTrigger.LowHealth)]
        [TestCase(ReviveContent.Scroll, ConsumableTrigger.LowMana)]
        [TestCase("rage_potion", ConsumableTrigger.FallenMember)]
        [TestCase("heal_potion", ConsumableTrigger.FallenMember)]
        [TestCase("mana_potion", ConsumableTrigger.FallenMember)]
        public void Build_RaisingSkillAndFallenMember_OnlyTogether(string key, ConsumableTrigger trigger)
        {
            var definitions = new ReviveContent().Add(new TestContent().Create());
            Item(definitions, key).UseTrigger = trigger;

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains(key).And.Message.Contains("FallenMember"));
        }

        [Test]
        public void Build_RaisingScroll_Baked()
        {
            using var blob = new ContentBlobBuilder().Build(new ReviveContent().Add(new TestContent().Create()));
            ref var scroll = ref blob.Value.Items[blob.Value.FindItem(new ContentId(ReviveContent.Scroll))];

            Assert.That((scroll.UseSkillId, scroll.UseTrigger), Is.EqualTo((new ContentId(ReviveContent.ReadScroll), ConsumableTrigger.FallenMember)));
        }

        [Test]
        public void Build_ConsumableData()
        {
            using var blob = new ContentBlobBuilder().Build(new TestContent().Create());
            ref var potion = ref blob.Value.Items[blob.Value.FindItem(new ContentId("heal_potion"))];

            Assert.That(potion.UseSkillId, Is.EqualTo(new ContentId("drink_heal")));
            Assert.That(potion.UseTrigger, Is.EqualTo(ConsumableTrigger.LowHealth));
            Assert.That(blob.Value.Skills[blob.Value.FindSkill(new ContentId("drink_heal"))].AtLevel(1).HealPercent, Is.EqualTo(40));
            Assert.That(blob.Value.Items[blob.Value.FindItem(new ContentId("rat_tail"))].UseSkillId.IsNone, Is.True);
            Assert.That(blob.Value.Items[blob.Value.FindItem(new ContentId("mana_potion"))].UseTrigger, Is.EqualTo(ConsumableTrigger.LowMana));
            ref var drink = ref blob.Value.Skills[blob.Value.FindSkill(new ContentId("drink_mana"))];
            Assert.That((drink.AtLevel(1).ManaPercent, drink.RestoresMana, drink.Heals), Is.EqualTo((40, true, false)));
        }

        [Test]
        public void SetBarSlot_PotionLooped()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");

            sim.SetSkillBarSlot(hero, 2, null, "rage_potion", true);

            Assert.That(Rejections(sim), Is.EqualTo(0));
            var slot = Bar(sim, hero)[2];
            Assert.That(slot.ItemId, Is.EqualTo(new ContentId("rage_potion")));
            Assert.That(slot.SkillId.IsNone, Is.True);
            Assert.That(slot.IsLooped, Is.True);
        }

        [Test]
        public void SetBarSlot_ForeignOrBasicSkill_Rejected()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");

            sim.SetSkillBarSlot(hero, 2, "bite", null, true);
            Assert.That(RejectionReason(sim), Is.EqualTo("The character can't put this skill on its bar."), "foreign");
            sim.SetSkillBarSlot(hero, 2, "slash", null, true);
            Assert.That(RejectionReason(sim), Is.EqualTo("The character can't put this skill on its bar."), "basic");

            Assert.That(Bar(sim, hero)[2], Is.EqualTo(default(SkillBarSlot)));
        }

        [Test]
        public void SetBarSlot_InvalidRequests_Rejected()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");

            sim.SetSkillBarSlot(hero, 2, "battle_cry", "rage_potion", true);
            Assert.That(RejectionReason(sim), Is.EqualTo("A skill bar slot holds a skill or an item, not both."));
            sim.SetSkillBarSlot(hero, 2, null, "iron_sword", true);
            Assert.That(RejectionReason(sim), Is.EqualTo("Only a consumable can go on the skill bar."));
            sim.SetSkillBarSlot(hero, 30, null, "rage_potion", true);
            Assert.That(RejectionReason(sim), Is.EqualTo("No such skill bar slot."));
            sim.SetSkillBarSlot(hero, -1, null, "rage_potion", true);
            Assert.That(RejectionReason(sim), Is.EqualTo("No such skill bar slot."));
            sim.SetSkillBarSlot(sim.Stash, 2, null, "rage_potion", true);
            Assert.That(RejectionReason(sim), Is.EqualTo("Only a character has a skill bar."));

            Assert.That(Bar(sim, hero)[2], Is.EqualTo(default(SkillBarSlot)));
        }

        [Test]
        public void SetBarSlot_SameSkillMoves()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            Assert.That(Bar(sim, hero)[0].SkillId, Is.EqualTo(new ContentId("battle_cry")));

            sim.SetSkillBarSlot(hero, 3, "battle_cry", null, false);

            Assert.That(Bar(sim, hero)[0], Is.EqualTo(default(SkillBarSlot)));
            Assert.That(Bar(sim, hero)[3].SkillId, Is.EqualTo(new ContentId("battle_cry")));
            Assert.That(Bar(sim, hero)[3].IsLooped, Is.False);
        }

        [Test]
        public void SetBarSlot_SameItemMovesAndClears()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.SetSkillBarSlot(hero, 2, null, "rage_potion", true);

            sim.SetSkillBarSlot(hero, 5, null, "rage_potion", true);
            Assert.That(Bar(sim, hero)[2], Is.EqualTo(default(SkillBarSlot)));
            Assert.That(Bar(sim, hero)[5].ItemId, Is.EqualTo(new ContentId("rage_potion")));

            sim.SetSkillBarSlot(hero, 5, null, null, true);
            Assert.That(Bar(sim, hero)[5], Is.EqualTo(default(SkillBarSlot)));
        }

        [Test]
        public void SetBarSlot_InCombat_Allowed()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, "field");

            sim.SetSkillBarSlot(hero, PotionSlot, null, "rage_potion", true);

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(Bar(sim, hero)[PotionSlot].ItemId, Is.EqualTo(new ContentId("rage_potion")));
        }

        [Test]
        public void BuffPotion_UsedOnlyWhenEffectEnded()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, "arena");
            sim.Give(hero, "rage_potion", 3);
            sim.SetSkillBarSlot(hero, PotionSlot, null, "rage_potion", true);

            sim.Tick(3);
            Assert.That(HasEffect(sim, hero, "rage_fx"), Is.True);
            Assert.That(sim.CountOf(hero, "rage_potion"), Is.EqualTo(2));

            sim.Tick(150);
            Assert.That(sim.CountOf(hero, "rage_potion"), Is.EqualTo(2), "the effect is still active");

            int ticks = 0;
            while (HasEffect(sim, hero, "rage_fx") && ticks++ < 100)
            {
                sim.Tick();
            }

            Assert.That(HasEffect(sim, hero, "rage_fx"), Is.False, "the effect ended");
            sim.Tick(60);
            Assert.That(sim.CountOf(hero, "rage_potion"), Is.EqualTo(1));
            Assert.That(HasEffect(sim, hero, "rage_fx"), Is.True);
        }

        [Test]
        public void HealPotion_UsedBelowThreshold()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, "arena");
            Assert.That(sim.EntityManager.GetComponentData<HealThreshold>(hero).Percent, Is.EqualTo(50));
            sim.Give(hero, "heal_potion", 3);
            sim.SetSkillBarSlot(hero, PotionSlot, null, "heal_potion", true);

            SetHealth(sim, hero, 60);
            sim.Tick(5);
            Assert.That(sim.CountOf(hero, "heal_potion"), Is.EqualTo(3));

            SetHealth(sim, hero, 40);
            sim.Tick(3);
            Assert.That(sim.CountOf(hero, "heal_potion"), Is.EqualTo(2));
            Assert.That(Health(sim, hero), Is.EqualTo(80));
        }

        [Test]
        public void HealThreshold_PerCharacter()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, "arena");
            sim.Give(hero, "heal_potion", 3);
            sim.SetSkillBarSlot(hero, PotionSlot, null, "heal_potion", true);

            sim.SetHealThreshold(hero, 30);
            Assert.That(Rejections(sim), Is.EqualTo(0));
            SetHealth(sim, hero, 40);
            sim.Tick(5);
            Assert.That(sim.CountOf(hero, "heal_potion"), Is.EqualTo(3));

            SetHealth(sim, hero, 25);
            sim.Tick(3);
            Assert.That(sim.CountOf(hero, "heal_potion"), Is.EqualTo(2));
            Assert.That(Health(sim, hero), Is.EqualTo(65));
        }

        [Test]
        public void HealThreshold_OutOfRangeOrNotCharacter_Rejected()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");

            sim.SetHealThreshold(hero, 101);
            Assert.That(RejectionReason(sim), Is.EqualTo("The heal threshold must be 0…100."));
            sim.SetHealThreshold(hero, -1);
            Assert.That(RejectionReason(sim), Is.EqualTo("The heal threshold must be 0…100."));
            sim.SetHealThreshold(sim.Stash, 30);
            Assert.That(RejectionReason(sim), Is.EqualTo("Only a character has a heal threshold."));

            Assert.That(sim.EntityManager.GetComponentData<HealThreshold>(hero).Percent, Is.EqualTo(50));
        }

        [Test]
        public void Heal_CappedAtMaxHp()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, "arena");
            sim.DisableDecisions();
            sim.Give(hero, "heal_potion", 1);
            SetHealth(sim, hero, 90);

            sim.OrderSkill(hero, "drink_heal", hero, "heal_potion");
            sim.Tick();

            Assert.That(LastResult(sim, hero), Is.EqualTo(SkillUseResult.Used));
            Assert.That(Health(sim, hero), Is.EqualTo(100));
            Assert.That(sim.CountOf(hero, "heal_potion"), Is.EqualTo(0));
        }

        [Test]
        public void LoopedPotion_NoneLeft_AttacksContinue()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, "field");
            sim.SetSkillBarSlot(hero, PotionSlot, null, "rage_potion", true);
            var rat = Rat(sim);

            for (int tick = 0; tick < 600 && sim.EntityManager.Exists(rat); tick++)
            {
                sim.Tick();
            }

            Assert.That(sim.EntityManager.Exists(rat), Is.False, "the rat died");
            Assert.That(Bar(sim, hero)[PotionSlot].ItemId, Is.EqualTo(new ContentId("rage_potion")));
            Assert.That(HasEffect(sim, hero, "rage_fx"), Is.False);
        }

        [Test]
        public void LoopedPotion_Restocked_UsedAgain()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, "arena");
            sim.SetSkillBarSlot(hero, PotionSlot, null, "rage_potion", true);
            sim.Tick(5);
            Assert.That(HasEffect(sim, hero, "rage_fx"), Is.False);

            sim.Give(hero, "rage_potion", 1);
            sim.Tick(3);

            Assert.That(HasEffect(sim, hero, "rage_fx"), Is.True);
            Assert.That(sim.CountOf(hero, "rage_potion"), Is.EqualTo(0));
            Assert.That(Bar(sim, hero)[PotionSlot].ItemId, Is.EqualTo(new ContentId("rage_potion")));
        }

        [Test]
        public void LockedPotion_StillUsed()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, "arena");
            sim.Put(sim.InventoryOf(hero), 0, "rage_potion", 2, isLocked: true);
            sim.SetSkillBarSlot(hero, PotionSlot, null, "rage_potion", true);

            sim.Tick(3);

            Assert.That(HasEffect(sim, hero, "rage_fx"), Is.True);
            Assert.That(sim.CountOf(hero, "rage_potion"), Is.EqualTo(1));
        }

        [Test]
        public void ItemSkill_NoItem_Result()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, "arena");
            sim.DisableDecisions();

            sim.OrderSkill(hero, "drink_rage", hero, "rage_potion");
            sim.Tick();

            Assert.That(LastResult(sim, hero), Is.EqualTo(SkillUseResult.NoItem));
            Assert.That(HasEffect(sim, hero, "rage_fx"), Is.False);
        }

        [Test]
        public void ItemSkill_OtherSkill_RejectedItemKept()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, "arena");
            sim.DisableDecisions();
            sim.Give(hero, "heal_potion", 1);

            sim.OrderSkill(hero, "drink_rage", hero, "heal_potion");
            sim.Tick();

            Assert.That(LastResult(sim, hero), Is.EqualTo(SkillUseResult.InvalidTarget));
            Assert.That(sim.CountOf(hero, "heal_potion"), Is.EqualTo(1));
            Assert.That(HasEffect(sim, hero, "rage_fx"), Is.False);
        }

        [Test]
        public void ItemSkill_OnCooldown_ItemKept()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, "arena");
            sim.DisableDecisions();
            sim.Give(hero, "rage_potion", 1);
            sim.OrderSkill(hero, "drink_rage", hero, "rage_potion");
            sim.Tick();

            sim.OrderSkill(hero, "drink_rage", hero, "rage_potion");
            sim.Tick();

            Assert.That(LastResult(sim, hero), Is.EqualTo(SkillUseResult.OnCooldown), "the cooldown is checked before the item");
            Assert.That(sim.CountOf(hero, "rage_potion"), Is.EqualTo(0));
        }

        [Test]
        public void Heal_AppliedBeforeDamage()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, "arena");
            sim.DisableDecisions();
            var rat = sim.SpawnEnemy("rat", "arena", new float2(8.5f, 8.5f));
            sim.Give(hero, "heal_potion", 1);
            SetHealth(sim, hero, 10);

            sim.OrderSkill(hero, "drink_heal", hero, "heal_potion");
            sim.RequestDamage(hero, 30, source: rat);
            sim.Tick();

            Assert.That(Health(sim, hero), Is.EqualTo(20), "10 + 40 - 30");
        }

        [Test]
        public void Heal_DeadTarget_Ignored()
        {
            using var sim = new SimTestWorld();
            var hero = Solo(sim, "arena");
            sim.DisableDecisions();
            sim.DisableSystem<CharacterDeathSystem>();
            SetHealth(sim, hero, 0);
            sim.EntityManager.SetComponentEnabled<Dead>(hero, true);

            var heal = sim.EntityManager.CreateEntity();
            sim.EntityManager.AddComponentData(heal, new HealRequest { Target = hero, Source = hero, Amount = PointReads.Hundredths(50) });
            sim.Tick();

            Assert.That(Health(sim, hero), Is.EqualTo(0));
            Assert.That(sim.CountEntitiesWith<HealRequest>(), Is.EqualTo(0));
        }

        private ItemDefinition Item(ContentDefinitions definitions, string key)
        {
            return definitions.Items.Find(item => item.Key == key);
        }

        private Entity Solo(SimTestWorld sim, string locationKey)
        {
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), locationKey);
            return hero;
        }

        private Entity Rat(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<EnemyUnit>());
            using var enemies = query.ToEntityArray(Allocator.Temp);
            var id = new ContentId("rat");
            return enemies.ToArray().Single(enemy => sim.EntityManager.GetComponentData<EnemyUnit>(enemy).DefinitionId == id);
        }

        private DynamicBuffer<SkillBarSlot> Bar(SimTestWorld sim, Entity character)
        {
            return sim.EntityManager.GetBuffer<SkillBarSlot>(character);
        }

        private bool HasEffect(SimTestWorld sim, Entity unit, string effectKey)
        {
            var id = new ContentId(effectKey);
            return sim.EntityManager.GetBuffer<ActiveEffect>(unit).AsNativeArray().ToArray().Any(effect => effect.EffectId == id);
        }

        private void SetHealth(SimTestWorld sim, Entity unit, int health)
        {
            sim.EntityManager.SetHealth(unit, health);
        }

        private int Health(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.HealthOf(unit);
        }

        private SkillUseResult LastResult(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<LastSkillResult>(unit).Value;
        }

        private int Rejections(SimTestWorld sim)
        {
            return sim.CountEntitiesWith<CommandRejectedEvent>();
        }

        /// <summary>The reason of this tick's only rejection.</summary>
        private string RejectionReason(SimTestWorld sim)
        {
            Assert.That(Rejections(sim), Is.EqualTo(1));
            return sim.GetSingleton<CommandRejectedEvent>().Reason.ToString();
        }
    }
}
