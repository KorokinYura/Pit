using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Items;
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

            sim.Equip(hero, "great_axe", 0);
            Assert.That(Check(sim, ref usability, hero, Bound), Is.EqualTo(SkillUseResult.OnCooldown), "an axe, cooling");

            SetReadyTick(sim, hero, Bound, sim.CurrentTick + 1);
            Assert.That(Check(sim, ref usability, hero, Bound), Is.EqualTo(SkillUseResult.None), "an axe, ready");
        }

        /// <summary>The test content with whirlwind tied to swords and axes, as shipped.</summary>
        private ContentDefinitions BoundWhirlwind()
        {
            var content = new TestContent().Create();
            content.Skills.Find(skill => skill.Key == Bound).Weapons = WeaponType.OneHandedSword | WeaponType.TwoHandedSword | WeaponType.OneHandedAxe | WeaponType.TwoHandedAxe;
            return content;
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
