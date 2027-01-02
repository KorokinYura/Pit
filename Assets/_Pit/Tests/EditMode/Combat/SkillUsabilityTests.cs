using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Effects;
using Pit.Sim.Items;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Combat
{
    /// <summary>
    /// SkillUsability asked directly, as of the next tick; HandUseTests, ConsumableTests and SkillExecutionTests cover what
    /// its callers make of the answers.
    /// </summary>
    public sealed class SkillUsabilityTests
    {
        private const string Skill = "drink_rage";
        private const string Item = "rage_potion";
        private const string Bound = "whirlwind";

        /// <summary>The check alone and the swing start give the same answer, in the same tick.</summary>
        [TestCase(null, false, SkillUseResult.None)]
        [TestCase(null, true, SkillUseResult.OnCooldown)]
        [TestCase("heal_potion", false, SkillUseResult.InvalidTarget)]
        [TestCase("no_such_item", false, SkillUseResult.InvalidTarget)]
        [TestCase(Item, false, SkillUseResult.NoItem)]
        [TestCase(Item, true, SkillUseResult.OnCooldown)]
        public void Usability_SameRefusals_AsBefore(string? itemKey, bool isCooling, SkillUseResult expected)
        {
            using var sim = new SimTestWorld(decisions: false);
            var hero = Solo(sim);
            if (isCooling)
            {
                SetReadyTick(sim, hero, Skill, sim.CurrentTick + 100);
            }

            var usability = Usability(sim);
            Assert.That(Check(sim, ref usability, hero, Skill, itemKey), Is.EqualTo(expected));

            sim.OrderSkill(hero, Skill, hero, itemKey);
            sim.Tick();
            var swingStart = sim.EntityManager.GetComponentData<LastSkillResult>(hero).Value;
            Assert.That(swingStart, Is.EqualTo(expected == SkillUseResult.None ? SkillUseResult.Used : expected));
        }

        [Test]
        public void Check_HeldItemOfTheSkill_None()
        {
            using var sim = new SimTestWorld(decisions: false);
            var hero = Solo(sim);
            sim.Give(hero, Item, 1);

            var usability = Usability(sim);

            Assert.That(Check(sim, ref usability, hero, Skill, Item), Is.EqualTo(SkillUseResult.None));
        }

        [Test]
        public void Check_ReadyInItsTick_None()
        {
            using var sim = new SimTestWorld(decisions: false);
            var hero = Solo(sim);
            var usability = Usability(sim);

            SetReadyTick(sim, hero, Skill, sim.CurrentTick + 2);
            Assert.That(Check(sim, ref usability, hero, Skill), Is.EqualTo(SkillUseResult.OnCooldown), "one tick before it is ready");

            SetReadyTick(sim, hero, Skill, sim.CurrentTick + 1);
            Assert.That(Check(sim, ref usability, hero, Skill), Is.EqualTo(SkillUseResult.None));
        }

        /// <summary>An enemy has cooldowns but no inventory.</summary>
        [Test]
        public void Check_UserWithoutInventory_OnlyItsItemIsMissing()
        {
            using var sim = new SimTestWorld(decisions: false);
            Solo(sim);
            var rat = sim.SpawnEnemy("rat", "arena", new float2(8.5f, 8.5f));

            var usability = Usability(sim);

            Assert.That(Check(sim, ref usability, rat, Skill), Is.EqualTo(SkillUseResult.None));
            Assert.That(Check(sim, ref usability, rat, Skill, Item), Is.EqualTo(SkillUseResult.NoItem));
        }

        /// <summary>The swing start writes cooldowns and inventories through lookups of its own after the update.</summary>
        [Test]
        public void Check_SeesWritesThroughOtherLookups_SinceItsUpdate()
        {
            using var sim = new SimTestWorld(decisions: false);
            var hero = Solo(sim);
            sim.Give(hero, Item, 1);
            var cooldowns = sim.GetBufferLookup<SkillCooldown>();
            var inventories = sim.GetBufferLookup<InventorySlot>();
            var usability = Usability(sim);
            Assert.That(Check(sim, ref usability, hero, Skill, Item), Is.EqualTo(SkillUseResult.None), "precondition: usable");

            new InventoryEditor(inventories[hero], Content(sim)).TryRemove(new ContentId(Item), 1);
            Assert.That(Check(sim, ref usability, hero, Skill, Item), Is.EqualTo(SkillUseResult.NoItem));

            // More entries than the buffer keeps in its chunk, so it moves to the heap meanwhile.
            var editor = new SkillCooldownEditor(cooldowns[hero]);
            for (int i = 0; i < 64; i++)
            {
                editor.SetReadyTick(new ContentId("other_" + i), sim.CurrentTick + 100);
            }

            editor.SetReadyTick(new ContentId(Skill), sim.CurrentTick + 100);
            Assert.That(Check(sim, ref usability, hero, Skill, Item), Is.EqualTo(SkillUseResult.OnCooldown));
        }

        /// <summary>The item alone: a cooldown changes nothing, so a caller can ask for the item first.</summary>
        [TestCase(null, false, SkillUseResult.None)]
        [TestCase(Item, true, SkillUseResult.None)]
        [TestCase(Item, false, SkillUseResult.NoItem)]
        [TestCase("heal_potion", true, SkillUseResult.InvalidTarget)]
        public void CheckItem_OnCooldown_OnlyTheItem(string? itemKey, bool isHeld, SkillUseResult expected)
        {
            using var sim = new SimTestWorld(decisions: false);
            var hero = Solo(sim);
            SetReadyTick(sim, hero, Skill, sim.CurrentTick + 100);
            if (isHeld)
            {
                sim.Give(hero, itemKey!, 1);
            }

            var usability = Usability(sim);

            Assert.That(usability.CheckItem(hero, new ContentId(Skill), Id(itemKey), Content(sim)), Is.EqualTo(expected));
        }

        /// <summary>An item removed from content casts no skill; the slot it left on the bar names none either, so only the count is asked.</summary>
        [Test]
        public void CheckItem_UnknownItemOfNoSkill_CountsIt()
        {
            using var sim = new SimTestWorld(decisions: false);
            var hero = Solo(sim);
            var usability = Usability(sim);
            Assert.That(usability.CheckItem(hero, default, Id("no_such_item"), Content(sim)), Is.EqualTo(SkillUseResult.NoItem));

            sim.Put(sim.InventoryOf(hero), 0, "no_such_item", 1);

            Assert.That(usability.CheckItem(hero, default, Id("no_such_item"), Content(sim)), Is.EqualTo(SkillUseResult.None));
        }

        /// <summary>
        /// Requirements are asked before the cooldown (M2 [builder]): waiting doesn't cure them. The swing start gives the
        /// same answer; a unit without equipment (an enemy) holds and wears nothing.
        /// </summary>
        [Test]
        public void Check_RequirementsNotMet_BeforeCooldown()
        {
            using var sim = new SimTestWorld(BoundWhirlwind(), decisions: false);
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", "arena", new float2(8.5f, 8.5f));
            sim.OrderSkill(hero, Bound, rat);
            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<LastSkillResult>(hero).Value, Is.EqualTo(SkillUseResult.RequirementsNotMet), "the swing start, no weapon");

            SetReadyTick(sim, hero, Bound, sim.CurrentTick + 100);
            var usability = Usability(sim);
            Assert.That(Check(sim, ref usability, hero, Bound), Is.EqualTo(SkillUseResult.RequirementsNotMet), "no weapon, cooling");
            Assert.That(Check(sim, ref usability, rat, Bound), Is.EqualTo(SkillUseResult.RequirementsNotMet), "no equipment at all");

            sim.Equip(hero, "great_axe", default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
            Assert.That(Check(sim, ref usability, hero, Bound), Is.EqualTo(SkillUseResult.OnCooldown), "an axe, cooling");

            SetReadyTick(sim, hero, Bound, sim.CurrentTick + 1);
            Assert.That(Check(sim, ref usability, hero, Bound), Is.EqualTo(SkillUseResult.None), "an axe, ready");
        }

        /// <summary>The answer knows a pair from a single weapon of the same type (only a passive needs one; nobody uses it, but the question is the same).</summary>
        [Test]
        public void Check_NeedsPair_AWeaponInEachHand()
        {
            using var sim = new SimTestWorld(decisions: false);
            var hero = Solo(sim);
            var usability = Usability(sim);

            sim.Equip(hero, "rusty_sword", default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
            Assert.That(Check(sim, ref usability, hero, TestContent.Parry), Is.EqualTo(SkillUseResult.RequirementsNotMet), "one sword");

            sim.Equip(hero, "rusty_sword", default(EquipmentLayout).SlotOf(EquipmentSlotKind.OffHand));
            Assert.That(Check(sim, ref usability, hero, TestContent.Parry), Is.EqualTo(SkillUseResult.None), "two");
        }

        /// <summary>One point short of the cost: refused, by the check alone and by the swing start.</summary>
        [Test]
        public void Check_ManaBelowCost_NoMana()
        {
            using var sim = new SimTestWorld(Costly("battle_cry", 8), decisions: false);
            var hero = Solo(sim);
            sim.SetMana(hero, 7, fraction: 99);

            var usability = Usability(sim);
            Assert.That(Check(sim, ref usability, hero, "battle_cry"), Is.EqualTo(SkillUseResult.NoMana));

            sim.OrderSkill(hero, "battle_cry", Entity.Null);
            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<LastSkillResult>(hero).Value, Is.EqualTo(SkillUseResult.NoMana), "the swing start");
        }

        [Test]
        public void Check_ManaEqualsCost_None()
        {
            using var sim = new SimTestWorld(Costly("battle_cry", 8), decisions: false);
            var hero = Solo(sim);
            sim.SetMana(hero, 8);

            var usability = Usability(sim);

            Assert.That(Check(sim, ref usability, hero, "battle_cry"), Is.EqualTo(SkillUseResult.None));
        }

        /// <summary>
        /// The first refusal wins: what waiting doesn't cure, the cooldown, the mana, the item. No skill costs mana and takes
        /// an item of its own (the bake refuses it), so the item here is another skill's.
        /// </summary>
        [Test]
        public void Check_Order_RequirementsCooldownManaItem()
        {
            var content = BoundWhirlwind();
            content.Skills.Find(skill => skill.Key == Bound).ManaCost = 8;
            using var sim = new SimTestWorld(content, decisions: false);
            var hero = Solo(sim);
            sim.SetMana(hero, 0);
            SetReadyTick(sim, hero, Bound, sim.CurrentTick + 100);

            var usability = Usability(sim);
            Assert.That(Check(sim, ref usability, hero, Bound, Item), Is.EqualTo(SkillUseResult.RequirementsNotMet), "nothing is there");

            sim.Equip(hero, "great_axe", default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
            Assert.That(Check(sim, ref usability, hero, Bound, Item), Is.EqualTo(SkillUseResult.OnCooldown), "an axe");

            SetReadyTick(sim, hero, Bound, sim.CurrentTick + 1);
            Assert.That(Check(sim, ref usability, hero, Bound, Item), Is.EqualTo(SkillUseResult.NoMana), "ready");

            sim.SetMana(hero, 8);
            Assert.That(Check(sim, ref usability, hero, Bound, Item), Is.EqualTo(SkillUseResult.InvalidTarget), "with mana, the item is asked for");
            Assert.That(Check(sim, ref usability, hero, Bound), Is.EqualTo(SkillUseResult.None), "without an item");
        }

        /// <summary>Only the refusals waiting doesn't cure.</summary>
        [Test]
        public void CheckLasting_ShortOfManaAndCooling_None()
        {
            var content = BoundWhirlwind();
            content.Skills.Find(skill => skill.Key == Bound).ManaCost = 8;
            using var sim = new SimTestWorld(content, decisions: false);
            var hero = Solo(sim);
            SetReadyTick(sim, hero, Bound, sim.CurrentTick + 100);
            sim.SetMana(hero, 7);

            var usability = Usability(sim);
            Assert.That(CheckLasting(sim, ref usability, hero, Bound), Is.EqualTo(SkillUseResult.RequirementsNotMet));

            sim.Equip(hero, "great_axe", default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
            Assert.That(CheckLasting(sim, ref usability, hero, Bound), Is.EqualTo(SkillUseResult.None));
            Assert.That(Check(sim, ref usability, hero, Bound), Is.EqualTo(SkillUseResult.OnCooldown), "precondition");
            SetReadyTick(sim, hero, Bound, sim.CurrentTick);
            Assert.That(Check(sim, ref usability, hero, Bound), Is.EqualTo(SkillUseResult.NoMana), "precondition");
        }

        /// <summary>
        /// Before every other refusal, for a character and an enemy; a stance's requirements are not asked about it, nor is what
        /// the character could use once the stun and the cooldown are over.
        /// </summary>
        [Test]
        public void Check_Stunned_First()
        {
            using var sim = new SimTestWorld(BoundWhirlwind(), decisions: false);
            var hero = Solo(sim);
            var rat = sim.SpawnEnemy("rat", "arena", new float2(8.5f, 8.5f));
            sim.EntityManager.SetComponentEnabled<Stunned>(hero, true);
            sim.EntityManager.SetComponentEnabled<Stunned>(rat, true);
            SetReadyTick(sim, hero, Bound, sim.CurrentTick + 100);

            var usability = Usability(sim);
            Assert.That(Check(sim, ref usability, hero, Bound), Is.EqualTo(SkillUseResult.Stunned), "with no weapon, cooling down");
            Assert.That(CheckLasting(sim, ref usability, hero, Bound), Is.EqualTo(SkillUseResult.RequirementsNotMet));
            Assert.That(CheckLasting(sim, ref usability, hero, "battle_cry"), Is.EqualTo(SkillUseResult.None));
            Assert.That(Check(sim, ref usability, hero, Skill, Item), Is.EqualTo(SkillUseResult.Stunned), "without the item");
            Assert.That(Check(sim, ref usability, rat, "bite"), Is.EqualTo(SkillUseResult.Stunned));
            Assert.That(sim.AreRequirementsMet(hero, Skill), Is.True);

            sim.EntityManager.SetComponentEnabled<Stunned>(hero, false);
            Assert.That(Check(sim, ref usability, hero, Bound), Is.EqualTo(SkillUseResult.RequirementsNotMet), "free");
        }

        /// <summary>An enemy has no mana, so nothing refuses it for a cost.</summary>
        [Test]
        public void Check_Enemy_NeverNoMana()
        {
            using var sim = new SimTestWorld(Costly("battle_cry", 8), decisions: false);
            Solo(sim);
            var rat = sim.SpawnEnemy("rat", "arena", new float2(8.5f, 8.5f));
            Assert.That(sim.EntityManager.HasComponent<Mana>(rat), Is.False, "precondition");

            var usability = Usability(sim);

            Assert.That(Check(sim, ref usability, rat, "battle_cry"), Is.EqualTo(SkillUseResult.None));
        }

        [Test]
        public void Check_Consumable_CostsNothing()
        {
            using var sim = new SimTestWorld(decisions: false);
            var hero = Solo(sim);
            sim.Give(hero, Item, 1);
            sim.SetMana(hero, 0);

            var usability = Usability(sim);
            Assert.That(Check(sim, ref usability, hero, Skill, Item), Is.EqualTo(SkillUseResult.None));

            sim.OrderSkill(hero, Skill, hero, Item);
            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<LastSkillResult>(hero).Value, Is.EqualTo(SkillUseResult.Used));
        }

        /// <summary>The cost of the level the character knows the skill at, whether it grows or falls with the level.</summary>
        [TestCase(1, SkillUseResult.None)]
        [TestCase(2, SkillUseResult.NoMana)]
        [TestCase(3, SkillUseResult.None)]
        public void Check_CostAtKnownLevel(int level, SkillUseResult expected)
        {
            var content = new LevelledContent().Create();
            var cry = content.Skills.Find(skill => skill.Key == "battle_cry");
            (cry.ManaCost, cry.Raises[0].ManaCost, cry.Raises[1].ManaCost) = (15, 16, 10);
            using var sim = new SimTestWorld(content, decisions: false);
            var hero = Solo(sim);
            sim.SetKnownLevel(hero, "battle_cry", level);
            sim.SetMana(hero, 15);

            var usability = Usability(sim);

            Assert.That(Check(sim, ref usability, hero, "battle_cry"), Is.EqualTo(expected));
        }

        /// <summary>The test content with one skill costing mana.</summary>
        private ContentDefinitions Costly(string skillKey, int manaCost)
        {
            var content = new TestContent().Create();
            content.Skills.Find(skill => skill.Key == skillKey).ManaCost = manaCost;
            return content;
        }

        /// <summary>The test content with whirlwind tied to swords and axes, as shipped.</summary>
        private ContentDefinitions BoundWhirlwind()
        {
            return new TestContent().CreateWithBoundWhirlwind();
        }

        private Entity Solo(SimTestWorld sim)
        {
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), "arena");
            return hero;
        }

        private void SetReadyTick(SimTestWorld sim, Entity unit, string skillKey, uint tick)
        {
            new SkillCooldownEditor(sim.EntityManager.GetBuffer<SkillCooldown>(unit)).SetReadyTick(new ContentId(skillKey), tick);
        }

        /// <summary>Built and updated as a system does it.</summary>
        private SkillUsability Usability(SimTestWorld sim)
        {
            ref var state = ref sim.World.Unmanaged.ResolveSystemStateRef(sim.World.GetExistingSystem<LookupSourceSystem>());
            var usability = new SkillUsability(ref state);
            usability.Update(ref state);
            return usability;
        }

        private SkillUseResult CheckLasting(SimTestWorld sim, ref SkillUsability usability, Entity user, string skillKey)
        {
            var content = Content(sim);
            ref var skill = ref content.Value.Skills[content.Value.FindSkill(new ContentId(skillKey))];
            return usability.CheckLasting(user, ref skill, content);
        }

        private SkillUseResult Check(SimTestWorld sim, ref SkillUsability usability, Entity user, string skillKey, string? itemKey = null)
        {
            var content = Content(sim);
            ref var skill = ref content.Value.Skills[content.Value.FindSkill(new ContentId(skillKey))];
            return usability.Check(user, ref skill, Id(itemKey), content, sim.CurrentTick + 1);
        }

        private ContentId Id(string? key)
        {
            return key != null ? new ContentId(key) : default;
        }

        private BlobAssetReference<ContentBlob> Content(SimTestWorld sim)
        {
            return sim.GetSingleton<ContentDatabase>().Blob;
        }
    }
}
