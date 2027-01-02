using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Items
{
    public sealed class EquipmentTests
    {
        private const string HeavyArmor = "iron_armor";
        private const string ClothSet = ClothSetContent.Set;
        private const string IronSet = "iron_set";

        [Test]
        public void Hire_HasTwelveEmptySlotsInLayoutOrder()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");

            var kinds = sim.EntityManager.GetBuffer<EquipmentSlot>(hero).AsNativeArray().ToArray();
            Assert.That(kinds.Select(slot => slot.Kind), Is.EqualTo(new[]
            {
                EquipmentSlotKind.MainHand, EquipmentSlotKind.OffHand, EquipmentSlotKind.Helmet, EquipmentSlotKind.Armor,
                EquipmentSlotKind.Gloves, EquipmentSlotKind.Boots, EquipmentSlotKind.Ring, EquipmentSlotKind.Ring,
                EquipmentSlotKind.Earring, EquipmentSlotKind.Earring, EquipmentSlotKind.Necklace, EquipmentSlotKind.Cloak,
            }));
            Assert.That(kinds.All(slot => slot.IsEmpty && slot.Instance == Entity.Null), Is.True);
            Assert.That(sim.EntityManager.IsComponentEnabled<PermanentStatsChanged>(hero), Is.False);
        }

        [Test]
        public void Layout_SlotOf_FirstSlotOfTheKind()
        {
            var layout = default(EquipmentLayout);

            Assert.That(layout.SlotOf(EquipmentSlotKind.MainHand), Is.EqualTo(0));
            Assert.That(layout.SlotOf(EquipmentSlotKind.Boots), Is.EqualTo(5));
            Assert.That(layout.SlotOf(EquipmentSlotKind.Ring), Is.EqualTo(6), "the first of the two rings");
            Assert.That(layout.SlotOf(EquipmentSlotKind.None), Is.EqualTo(-1), "no slot of that kind");
            for (int slot = 0; slot < layout.Count; slot++)
            {
                Assert.That(layout.KindAt(layout.SlotOf(layout.KindAt(slot))), Is.EqualTo(layout.KindAt(slot)));
            }
        }

        /// <summary>
        /// The cloak (Yura, 2026-12-08) has a slot of its own, appended after the necklace (index 11), so old saves keep
        /// their indices: a cloak fits only it, and nothing else fits it.
        /// </summary>
        [Test]
        public void Cloak_EquipsInCloakSlot_Only()
        {
            var layout = default(EquipmentLayout);
            var fit = default(EquipmentFit);
            Assert.That(layout.SlotOf(EquipmentSlotKind.Cloak), Is.EqualTo(11), "appended after the necklace");
            for (int slot = 0; slot < layout.Count; slot++)
            {
                var kind = layout.KindAt(slot);
                Assert.That(fit.Fits(EquipmentType.Cloak, kind), Is.EqualTo(kind == EquipmentSlotKind.Cloak), $"a cloak in {kind}");
            }

            foreach (EquipmentType type in System.Enum.GetValues(typeof(EquipmentType)))
            {
                Assert.That(fit.Fits(type, EquipmentSlotKind.Cloak), Is.EqualTo(type == EquipmentType.Cloak), $"{type} in the cloak slot");
            }

            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            int cloak = layout.SlotOf(EquipmentSlotKind.Cloak);
            int armor = layout.SlotOf(EquipmentSlotKind.Armor);
            sim.Put(sim.InventoryOf(hero), 0, "cloth_cloak", 1);

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), armor);
            Assert.That(sim.SeenItem(sim.EquipmentOf(hero), armor).IsNone, Is.True, "not into the armor slot");
            Assert.That(sim.SeenItem(sim.InventoryOf(hero), 0), Is.EqualTo(new ContentId("cloth_cloak")), "stays in the inventory");

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), -1);
            sim.Tick();

            Assert.That(sim.SeenItem(sim.EquipmentOf(hero), cloak), Is.EqualTo(new ContentId("cloth_cloak")), "auto-equipped into the cloak slot");
            Assert.That(Stats(sim, hero).Defense, Is.EqualTo(300 + 1), "its Defense bonus");
        }

        /// <summary>A scroll enhances an item of its own rank and of its category; the window and the simulation ask the same.</summary>
        [Test]
        public void IsScrollFor_SameRankAndCategory()
        {
            var fit = default(EquipmentFit);
            Assert.That(fit.IsScrollFor(1, ScrollCategory.Weapon, 1, EquipmentType.TwoHandedWeapon), Is.True);
            Assert.That(fit.IsScrollFor(1, ScrollCategory.Armor, 1, EquipmentType.Shield), Is.True);
            Assert.That(fit.IsScrollFor(2, ScrollCategory.Weapon, 1, EquipmentType.OneHandedWeapon), Is.False, "another rank");
            Assert.That(fit.IsScrollFor(1, ScrollCategory.Armor, 1, EquipmentType.OneHandedWeapon), Is.False, "another category");
            Assert.That(fit.IsScrollFor(1, ScrollCategory.None, 1, EquipmentType.Ring), Is.False, "jewelry takes none");
        }

        /// <summary>Only main-slot equipment has a rank: what the item card, the shop's groups and its kind line ask.</summary>
        [Test]
        public void HasRank_MainSlotEquipmentOnly()
        {
            var fit = default(EquipmentFit);
            Assert.That(fit.HasRank(ItemKind.Equipment, EquipmentType.OneHandedWeapon), Is.True);
            Assert.That(fit.HasRank(ItemKind.Equipment, EquipmentType.Ring), Is.False, "jewelry");
            Assert.That(fit.HasRank(ItemKind.Scroll, EquipmentType.OneHandedWeapon), Is.False, "not equipment, whatever its type field says");
        }

        /// <summary>The weapon type decides the hands (Yura, 2026-12-20); the spear takes two [builder]; none or several types fit nothing.</summary>
        [Test]
        public void EquipmentTypeOf_EachWeaponType_TakesItsHands()
        {
            var fit = default(EquipmentFit);
            var expected = new (WeaponType Weapon, EquipmentType Equipment)[]
            {
                (WeaponType.OneHandedSword, EquipmentType.OneHandedWeapon),
                (WeaponType.TwoHandedSword, EquipmentType.TwoHandedWeapon),
                (WeaponType.OneHandedAxe, EquipmentType.OneHandedWeapon),
                (WeaponType.TwoHandedAxe, EquipmentType.TwoHandedWeapon),
                (WeaponType.Spear, EquipmentType.TwoHandedWeapon),
                (WeaponType.Shield, EquipmentType.Shield),
                (WeaponType.PhysicalBow, EquipmentType.TwoHandedWeapon),
                (WeaponType.MagicBow, EquipmentType.TwoHandedWeapon),
                (WeaponType.OneHandedStaff, EquipmentType.OneHandedWeapon),
                (WeaponType.TwoHandedStaff, EquipmentType.TwoHandedWeapon),
                (WeaponType.None, EquipmentType.None),
                (WeaponType.OneHandedSword | WeaponType.OneHandedAxe, EquipmentType.None),
            };

            foreach (var (weapon, equipment) in expected)
            {
                Assert.That(fit.EquipmentTypeOf(weapon), Is.EqualTo(equipment), weapon.ToString());
            }
        }

        /// <summary>
        /// Weapons and shields carry a weapon type; the helmet and the armor need an armor type, the gloves and the boots may
        /// have one; nothing else carries either.
        /// </summary>
        [Test]
        public void WeaponAndArmorTypes_ByEquipmentType()
        {
            var fit = default(EquipmentFit);
            var weapons = new[] { EquipmentType.OneHandedWeapon, EquipmentType.TwoHandedWeapon, EquipmentType.Shield };
            var armor = new[] { EquipmentType.Helmet, EquipmentType.Armor, EquipmentType.Gloves, EquipmentType.Boots };
            foreach (EquipmentType type in System.Enum.GetValues(typeof(EquipmentType)))
            {
                Assert.That(fit.HasWeaponType(type), Is.EqualTo(weapons.Contains(type)), $"{type}: weapon type");
                Assert.That(fit.HasArmorType(type), Is.EqualTo(armor.Contains(type)), $"{type}: armor type");
                Assert.That(fit.NeedsArmorType(type), Is.EqualTo(type is EquipmentType.Helmet or EquipmentType.Armor), $"{type}: never without one");
            }
        }

        /// <summary>The cloak is main-slot equipment like the other drawn slots: ranked, enhanced with armor scrolls [builder].</summary>
        [Test]
        public void Cloak_IsMain_CanHaveRankAndEnhancement()
        {
            var fit = default(EquipmentFit);
            Assert.That(fit.IsMain(EquipmentType.Cloak), Is.True);
            Assert.That(fit.ScrollCategoryOf(EquipmentType.Cloak), Is.EqualTo(ScrollCategory.Armor));
            Assert.That(fit.BlocksOffHand(EquipmentType.Cloak), Is.False);

            // The test content's fur_cloak: rank 1, Defense +2, Defense +1 per enhancement level.
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            int cloak = default(EquipmentLayout).SlotOf(EquipmentSlotKind.Cloak);
            sim.Equip(hero, "fur_cloak", cloak);
            sim.Put(sim.InventoryOf(hero), 0, "weapon_scroll", 1);
            sim.Put(sim.InventoryOf(hero), 1, "armor_scroll", 1);

            sim.Enhance(sim.EquipmentOf(hero), cloak, sim.InventoryOf(hero), 0);
            Assert.That(sim.GetSingleton<CommandRejectedEvent>().Reason.ToString(), Is.EqualTo("This scroll can't enhance this item."), "a weapon scroll is refused");
            Assert.That(sim.SeenStack(sim.EquipmentOf(hero), cloak).Instance, Is.EqualTo(Entity.Null), "still a fresh item");

            sim.Enhance(sim.EquipmentOf(hero), cloak, sim.InventoryOf(hero), 1);

            var instance = sim.SeenStack(sim.EquipmentOf(hero), cloak).Instance;
            Assert.That(instance, Is.Not.EqualTo(Entity.Null), "enhanced by the armor scroll");
            Assert.That(sim.EntityManager.GetComponentData<Enhancement>(instance).Level, Is.EqualTo(1));
            Assert.That(sim.SeenItem(sim.InventoryOf(hero), 1).IsNone, Is.True, "the armor scroll used");
            Assert.That(sim.SeenItem(sim.InventoryOf(hero), 0), Is.EqualTo(new ContentId("weapon_scroll")), "the weapon scroll kept");
            Assert.That(Stats(sim, hero).Defense, Is.EqualTo(300 + 2 + 1), "base, the cloak and one level");
        }

        /// <summary>A hood is headgear (Yura, 2026-12-08): it goes in the helmet slot and takes the cap's place.</summary>
        [Test]
        public void Hood_IsHelmet_ReplacesCap()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            int helmet = default(EquipmentLayout).SlotOf(EquipmentSlotKind.Helmet);
            sim.Equip(hero, "leather_cap", helmet);
            sim.Put(sim.InventoryOf(hero), 4, "cloth_hood", 1);

            sim.MoveItem(sim.InventoryOf(hero), 4, sim.EquipmentOf(hero), -1);

            Assert.That(sim.SeenItem(sim.EquipmentOf(hero), helmet), Is.EqualTo(new ContentId("cloth_hood")));
            Assert.That(sim.SeenItem(sim.InventoryOf(hero), 4), Is.EqualTo(new ContentId("leather_cap")), "the cap back in the inventory");
        }

        [Test]
        public void EquipSword_AddsAttack()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "rusty_sword", 0);
            sim.Tick();
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(15));
            Assert.That(sim.EntityManager.IsComponentEnabled<PermanentStatsChanged>(hero), Is.False);
            Assert.That(sim.EntityManager.IsComponentEnabled<StatsDirty>(hero), Is.False);
        }

        [Test]
        public void PercentRing_Applies()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "copper_ring", 6);
            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(hero).Value.Attack, Is.EqualTo(1320), "in hundredths");
        }

        [Test]
        public void TwoRings_StackPercent()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "copper_ring", 6);
            sim.Equip(hero, "copper_ring", 7);
            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(hero).Value.Attack, Is.EqualTo(1440), "in hundredths");
        }

        [Test]
        public void SwordAndCap_StackModifiers()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "rusty_sword", 0);
            sim.Equip(hero, "leather_cap", 2);
            sim.Tick();
            var stats = Stats(sim, hero);
            Assert.That(stats.Attack, Is.EqualTo(15));
            Assert.That(stats.Defense, Is.EqualTo(301));
            Assert.That(stats.MaxHp, Is.EqualTo(105));
        }

        [Test]
        public void Reapply_DoesNotDuplicateModifiers()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "rusty_sword", 0);
            sim.Equip(hero, "copper_ring", 6);
            sim.Tick();
            sim.EntityManager.SetComponentEnabled<PermanentStatsChanged>(hero, true);
            sim.Tick();
            Assert.That(sim.EntityManager.GetBuffer<StatModifier>(hero).Length, Is.EqualTo(1), "the ring's; the sword's attacks are held");
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(hero).Value.Attack, Is.EqualTo(1650), "15 and 10%, in hundredths");
        }

        [Test]
        public void Unequip_RestoresBaseStats()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "rusty_sword", 0);
            sim.Tick();

            var equipment = sim.EntityManager.GetBuffer<EquipmentSlot>(hero);
            equipment[0] = new EquipmentSlot { Kind = equipment[0].Kind };
            sim.EntityManager.SetComponentEnabled<PermanentStatsChanged>(hero, true);
            sim.Tick();

            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(12));
        }

        [Test]
        public void UnknownItem_AddsNothing()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "removed_item", 0);
            sim.Tick();
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(12));
            Assert.That(sim.EntityManager.IsComponentEnabled<PermanentStatsChanged>(hero), Is.False);
        }

        [Test]
        public void Recall_KeepsEquipmentBonus()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "rusty_sword", 0);
            var group = sim.CreateGroup(hero);
            sim.SendGroup(group, "arena");
            sim.Recall(group);
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(15));
        }

        [Test]
        public void EquipmentChange_KeepsActiveEffect()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), "arena");
            sim.SpawnEnemy("rat", "arena", new float2(8.5f, 8.5f));
            sim.Tick(2);
            Assert.That(HasEffect(sim, hero, "battle_cry_fx"), Is.True);

            sim.Equip(hero, "rusty_sword", 0);
            sim.Tick();

            Assert.That(HasEffect(sim, hero, "battle_cry_fx"), Is.True);
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(18));
        }

        /// <summary>
        /// A passive bound to an armor type (Yura, 2026-12-21: Toughness needs heavy armor) gives nothing while the body
        /// armor is of another type; a heavy helmet doesn't count (only the body piece does).
        /// </summary>
        [Test]
        public void BoundPassive_GivesNothingWithoutItsArmor()
        {
            using var sim = new SimTestWorld(HeavyToughness());
            var hero = LearnedToughness(sim);
            sim.Equip(hero, "iron_helmet", 2);
            sim.Equip(hero, "cloth_armor", 3);
            sim.Tick();

            // Level 2 base MaxHp is 110; the cloth armor adds 5; toughness nothing.
            Assert.That(sim.EntityManager.MaxHealthOf(hero), Is.EqualTo(115));
            Assert.That(ToughnessModifiers(sim, hero), Is.Zero);
        }

        /// <summary>Putting the armor on rebuilds the stats with the passive; taking it off drops it again.</summary>
        [Test]
        public void BoundPassive_ReturnsWhenArmorPutOn()
        {
            using var sim = new SimTestWorld(HeavyToughness());
            var hero = LearnedToughness(sim);
            Assert.That(sim.EntityManager.MaxHealthOf(hero), Is.EqualTo(110), "precondition: no armor, no toughness");

            sim.Put(sim.InventoryOf(hero), 0, HeavyArmor, 1);
            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), 3);
            sim.Tick();

            Assert.That(sim.SeenItem(sim.EquipmentOf(hero), 3), Is.EqualTo(new ContentId(HeavyArmor)), "precondition: worn");
            Assert.That(sim.EntityManager.MaxHealthOf(hero), Is.EqualTo(121), "110 + 10 percent");
            Assert.That(ToughnessModifiers(sim, hero), Is.EqualTo(1));

            sim.MoveItem(sim.EquipmentOf(hero), 3, sim.InventoryOf(hero), 0);
            sim.Tick();

            Assert.That(sim.EntityManager.MaxHealthOf(hero), Is.EqualTo(110), "taken off");
            Assert.That(ToughnessModifiers(sim, hero), Is.Zero);
        }

        /// <summary>
        /// A passive gives the modifiers of the level it is known at, at once (Plan 06 M3): toughness at level 2
        /// (LevelledContent) gives +15% max HP instead of level 1's +10%.
        /// </summary>
        [Test]
        public void Passive_Level2_GivesLevel2Modifiers()
        {
            using var sim = new SimTestWorld(new LevelledContent().Create());
            var hero = LearnedToughness(sim);
            Assert.That(sim.EntityManager.GetBuffer<StatModifier>(hero).AsNativeArray().ToArray().Single(modifier => modifier.SourceSkillId == new ContentId("toughness")).Percent, Is.EqualTo(10), "precondition: level 1");

            sim.SetKnownLevel(hero, "toughness", 2);
            sim.Tick();

            var toughness = sim.EntityManager.GetBuffer<StatModifier>(hero).AsNativeArray().ToArray().Where(modifier => modifier.SourceSkillId == new ContentId("toughness")).ToArray();
            Assert.That(toughness.Select(modifier => (modifier.Stat, modifier.Percent)), Is.EqualTo(new[] { (StatType.MaxHp, 15) }));
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(hero).Value.MaxHp, Is.EqualTo(12650), "110 + 15 percent, in hundredths");
        }

        /// <summary>Two of the cloth set's four pieces (Plan 06 M2 Task 5): its 2-piece step counts, the 4-piece one not yet.</summary>
        [Test]
        public void Set_TwoOfFour_GivesFirstStepOnly()
        {
            using var sim = new SimTestWorld(WithSets());
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "cloth_gloves", Slot(EquipmentSlotKind.Gloves));
            sim.Equip(hero, "cloth_boots", Slot(EquipmentSlotKind.Boots));
            sim.Tick();

            Assert.That(SetModifiers(sim, hero, ClothSet), Is.EqualTo(new[] { (StatType.Defense, 1) }));
            Assert.That(Stats(sim, hero).Defense, Is.EqualTo(300 + 1 + 1 + 1), "base, the gloves, the boots and the 2-piece step");
            Assert.That(Stats(sim, hero).MagicDefense, Is.EqualTo(100), "no 4-piece step");
        }

        /// <summary>The full set reaches every step: the partial bonus and the full one together.</summary>
        [Test]
        public void Set_Full_GivesEveryStep()
        {
            using var sim = new SimTestWorld(WithSets());
            var hero = sim.Hire("a", "warrior");
            WearClothSet(sim, hero);
            sim.Tick();

            Assert.That(SetModifiers(sim, hero, ClothSet), Is.EquivalentTo(new[] { (StatType.Defense, 1), (StatType.MagicDefense, 1), (StatType.MaxHp, 10) }));
            var stats = Stats(sim, hero);
            Assert.That(stats.Defense, Is.EqualTo(300 + 4 + 1), "base, one per piece and the 2-piece step");
            Assert.That(stats.MagicDefense, Is.EqualTo(100 + 1));
            Assert.That(stats.MaxHp, Is.EqualTo(100 + 5 + 10), "base, the cloth armor and the 4-piece step");
        }

        /// <summary>An enhanced piece (an instance on its slot) counts as its template, and its enhancement adds on top.</summary>
        [Test]
        public void Set_EnhancedPieceCountsAsTemplate()
        {
            using var sim = new SimTestWorld(WithSets());
            var hero = sim.Hire("a", "warrior");
            int helmet = Slot(EquipmentSlotKind.Helmet);
            sim.Equip(hero, "iron_helmet", helmet);
            sim.Equip(hero, HeavyArmor, Slot(EquipmentSlotKind.Armor));
            sim.Put(sim.InventoryOf(hero), 0, "armor_scroll", 1);

            sim.Enhance(sim.EquipmentOf(hero), helmet, sim.InventoryOf(hero), 0);
            sim.Tick();

            var instance = sim.SeenStack(sim.EquipmentOf(hero), helmet).Instance;
            Assert.That(instance, Is.Not.EqualTo(Entity.Null), "precondition: the helmet is an enhanced instance");
            Assert.That(sim.EntityManager.GetComponentData<Enhancement>(instance).Level, Is.EqualTo(1));
            Assert.That(SetModifiers(sim, hero, IronSet), Is.EqualTo(new[] { (StatType.Attack, 2) }), "both pieces counted");
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(12 + 2));
            Assert.That(sim.EntityManager.MaxHealthOf(hero), Is.EqualTo(100 + 5), "the helmet's enhancement level adds too");
        }

        /// <summary>Taking a piece off rebuilds the stats: a step no longer reached is gone.</summary>
        [Test]
        public void Set_PieceTakenOff_StepGone()
        {
            using var sim = new SimTestWorld(WithSets());
            var hero = sim.Hire("a", "warrior");
            int gloves = Slot(EquipmentSlotKind.Gloves);
            sim.Equip(hero, "cloth_gloves", gloves);
            sim.Equip(hero, "cloth_boots", Slot(EquipmentSlotKind.Boots));
            sim.Tick();
            Assert.That(SetModifiers(sim, hero, ClothSet), Has.Length.EqualTo(1), "precondition: the 2-piece step");

            sim.MoveItem(sim.EquipmentOf(hero), gloves, sim.InventoryOf(hero), 0);
            sim.Tick();

            Assert.That(sim.SeenItem(sim.InventoryOf(hero), 0), Is.EqualTo(new ContentId("cloth_gloves")), "precondition: taken off");
            Assert.That(SetModifiers(sim, hero, ClothSet), Is.Empty);
            Assert.That(Stats(sim, hero).Defense, Is.EqualTo(300 + 1), "base and the boots");
        }

        /// <summary>
        /// The sets the gear touches (SetPieces.FindWornSets, which the stats and the item card share): each once, in the
        /// order of the first slot wearing one of its pieces.
        /// </summary>
        [Test]
        public void Set_FindWornSets_EachOnceInSlotOrder()
        {
            using var sim = new SimTestWorld(WithSets());
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "iron_helmet", Slot(EquipmentSlotKind.Helmet));
            sim.Equip(hero, "cloth_gloves", Slot(EquipmentSlotKind.Gloves));
            sim.Equip(hero, "cloth_boots", Slot(EquipmentSlotKind.Boots));
            var database = sim.GetSingleton<ContentDatabase>();
            ref var content = ref database.Blob.Value;

            var sets = default(SetPieces).FindWornSets(sim.EntityManager.GetBuffer<EquipmentSlot>(hero, true).AsNativeArray(), ref content);

            var found = new ContentId[sets.Length];
            for (int i = 0; i < sets.Length; i++)
            {
                found[i] = content.Sets[sets[i]].Id;
            }

            Assert.That(found, Is.EqualTo(new[] { new ContentId(IronSet), new ContentId(ClothSet) }), "the helmet's slot first, the cloth set once");
        }

        /// <summary>Pieces of two sets combine (Yura, 2026-12-20): each set counts its own pieces and gives its own steps.</summary>
        [Test]
        public void Set_TwoSetsCombined_EachCounts()
        {
            using var sim = new SimTestWorld(WithSets());
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "iron_helmet", Slot(EquipmentSlotKind.Helmet));
            sim.Equip(hero, HeavyArmor, Slot(EquipmentSlotKind.Armor));
            sim.Equip(hero, "cloth_gloves", Slot(EquipmentSlotKind.Gloves));
            sim.Equip(hero, "cloth_boots", Slot(EquipmentSlotKind.Boots));
            sim.Tick();

            Assert.That(SetModifiers(sim, hero, ClothSet), Is.EqualTo(new[] { (StatType.Defense, 1) }), "two cloth pieces of four");
            Assert.That(SetModifiers(sim, hero, IronSet), Is.EqualTo(new[] { (StatType.Attack, 2) }), "both iron pieces");
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(12 + 2));
            Assert.That(Stats(sim, hero).Defense, Is.EqualTo(300 + 3 + 1 + 1 + 1), "base, the helmet, the gloves, the boots and the cloth step");
        }

        /// <summary>
        /// The test content with the cloth set as shipped (four pieces; 2 pieces: Defense +1; 4 pieces: MagicDefense +1
        /// and MaxHp +10) and a test-built iron set of the iron helmet and a heavy armor without stats (2 pieces: Attack +2).
        /// </summary>
        private ContentDefinitions WithSets()
        {
            var content = new ClothSetContent().Create();
            content.Items.Add(new ItemDefinition { Key = HeavyArmor, Kind = ItemKind.Equipment, MaxStack = 1, Equipment = EquipmentType.Armor, Armor = ArmorType.Heavy, Rank = 1, Price = 2000 });
            content.Sets.Add(new SetDefinition
            {
                Key = IronSet,
                Items = { "iron_helmet", HeavyArmor },
                Steps = { new SetStepDefinition { Pieces = 2, Modifiers = { new StatModifier { Stat = StatType.Attack, Flat = 2 } } } },
            });
            return content;
        }

        private void WearClothSet(SimTestWorld sim, Entity hero)
        {
            sim.Equip(hero, "cloth_hood", Slot(EquipmentSlotKind.Helmet));
            sim.Equip(hero, "cloth_armor", Slot(EquipmentSlotKind.Armor));
            sim.Equip(hero, "cloth_gloves", Slot(EquipmentSlotKind.Gloves));
            sim.Equip(hero, "cloth_boots", Slot(EquipmentSlotKind.Boots));
        }

        /// <summary>The set's modifiers on the unit, as (stat, flat) in buffer order; each tagged with the set only.</summary>
        private (StatType, int)[] SetModifiers(SimTestWorld sim, Entity unit, string setKey)
        {
            var id = new ContentId(setKey);
            var modifiers = sim.EntityManager.GetBuffer<StatModifier>(unit).AsNativeArray().ToArray().Where(modifier => modifier.SourceSetId == id).ToArray();
            Assert.That(modifiers.All(modifier => modifier.SourceItemId.IsNone && modifier.SourceSkillId.IsNone && modifier.SourceEffectId.IsNone), Is.True, $"{setKey}'s modifiers carry only the set's tag");
            return modifiers.Select(modifier => (modifier.Stat, modifier.Flat)).ToArray();
        }

        private int Slot(EquipmentSlotKind kind)
        {
            return default(EquipmentLayout).SlotOf(kind);
        }

        /// <summary>The test content with toughness tied to heavy armor, as shipped, and a heavy body armor without stats.</summary>
        private ContentDefinitions HeavyToughness()
        {
            var content = new TestContent().Create();
            content.Skills.Find(skill => skill.Key == "toughness").Armors = ArmorType.Heavy;
            content.Items.Add(new ItemDefinition { Key = HeavyArmor, Kind = ItemKind.Equipment, MaxStack = 1, Equipment = EquipmentType.Armor, Armor = ArmorType.Heavy, Rank = 1, Price = 2000 });
            return content;
        }

        private Entity LearnedToughness(SimTestWorld sim)
        {
            var hero = sim.Hire("a", "warrior");
            sim.SetLevel(hero, 2);
            sim.Gold = 300;
            sim.Learn(hero, "toughness");
            Assert.That(sim.EntityManager.GetBuffer<KnownSkill>(hero).AsNativeArray().ToArray().Any(known => known.SkillId == new ContentId("toughness")), Is.True, "precondition: learned");
            return hero;
        }

        private int ToughnessModifiers(SimTestWorld sim, Entity unit)
        {
            var id = new ContentId("toughness");
            return sim.EntityManager.GetBuffer<StatModifier>(unit).AsNativeArray().ToArray().Count(modifier => modifier.SourceSkillId == id);
        }

        private StatBlock Stats(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.StatsInPoints(unit);
        }

        private bool HasEffect(SimTestWorld sim, Entity unit, string effectKey)
        {
            var id = new ContentId(effectKey);
            return sim.EntityManager.GetBuffer<ActiveEffect>(unit).AsNativeArray().ToArray().Any(effect => effect.EffectId == id);
        }
    }
}
