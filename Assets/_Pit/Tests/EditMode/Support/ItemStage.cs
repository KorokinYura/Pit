using System;
using System.Collections.Generic;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Presentation.Items;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Stats;
using Unity.Entities;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The interface's shared parts with a rare one-handed sword (+6 attack, +1 attack and +2 health an upgrade, up to 10), a
    /// common ring (+10% attack, 5 permille of basic crit chance), another (+10 and +10% attack speed), a potion, a scroll and
    /// a trophy (the rat tail), the four pieces of the cloth set (a robe hood and armor, gloves and boots for any armor; two
    /// steps: 2 pieces defense +1, 4 pieces magic defense +1 and health +10), a light leather cap of no set and a short bow
    /// with its shot; and the test content's healing and rage potions, over a world of the test content with the cloth set
    /// (<see cref="ClothSetContent"/>) and the bows (<see cref="BowContent"/>).
    /// </summary>
    public sealed class ItemStage : IDisposable
    {
        private readonly List<Object> _created = new List<Object>();
        private int _wearers;

        public ItemStage()
        {
            Sim = new SimTestWorld(new BowContent().Add(new ClothSetContent().Create()), decisions: false);
            try
            {
                Ui = new UiStage(Sim.World);
                var catalog = Track(ScriptableObject.CreateInstance<ContentCatalog>());
                var sword = Create(catalog, "fine_sword", "Fine sword", ItemKind.Equipment);
                sword.Rarity = ItemRarity.Rare;
                sword.Equipment = EquipmentType.OneHandedWeapon;
                sword.Weapon = WeaponType.OneHandedSword;
                sword.Rank = 2;
                sword.MaxEnhancementLevel = 10;
                sword.Modifiers.Add(new StatModifierEntry { Stat = StatType.Attack, Flat = 6 });
                sword.EnhancementModifiers.Add(new StatModifierEntry { Stat = StatType.MaxHp, Flat = 2 });
                sword.EnhancementModifiers.Add(new StatModifierEntry { Stat = StatType.Attack, Flat = 1 });
                var ring = Create(catalog, "plain_ring", "Plain ring", ItemKind.Equipment);
                ring.Equipment = EquipmentType.Ring;
                ring.Modifiers.Add(new StatModifierEntry { Stat = StatType.BasicCritChance, Flat = 5 });
                ring.Modifiers.Add(new StatModifierEntry { Stat = StatType.Attack, Percent = 10 });
                var swift = Create(catalog, "swift_ring", "Swift ring", ItemKind.Equipment);
                swift.Equipment = EquipmentType.Ring;
                swift.Modifiers.Add(new StatModifierEntry { Stat = StatType.AttackSpeed, Flat = 10, Percent = 10 });
                swift.MaxEnhancementLevel = 10;
                swift.EnhancementModifiers.Add(new StatModifierEntry { Stat = StatType.AttackSpeed, Percent = 5 });
                Create(catalog, "potion", "Potion", ItemKind.Consumable);
                Create(catalog, "scroll", "Scroll", ItemKind.Scroll);
                Create(catalog, "heal_potion", "Healing potion", ItemKind.Consumable);
                Create(catalog, "rage_potion", "Rage potion", ItemKind.Consumable);
                Create(catalog, "rat_tail", "Rat tail", ItemKind.Trophy);
                var set = Track(ScriptableObject.CreateInstance<SetAsset>());
                set.name = "cloth_set";
                set.DisplayName = "Cloth set";
                // The keys of the test content's cloth set, so a hero of the stage's world wears them.
                set.Items.Add(CreatePiece(catalog, "cloth_hood", "Cloth hood", EquipmentType.Helmet, ArmorType.Robe));
                var armor = CreatePiece(catalog, "cloth_armor", "Cloth armor", EquipmentType.Armor, ArmorType.Robe);
                armor.Modifiers.Add(new StatModifierEntry { Stat = StatType.Defense, Flat = 1 });
                armor.Modifiers.Add(new StatModifierEntry { Stat = StatType.MaxHp, Flat = 5 });
                set.Items.Add(armor);
                set.Items.Add(CreatePiece(catalog, "cloth_gloves", "Cloth gloves", EquipmentType.Gloves, ArmorType.None));
                set.Items.Add(CreatePiece(catalog, "cloth_boots", "Cloth boots", EquipmentType.Boots, ArmorType.None));
                set.Steps.Add(new SetStepEntry { Pieces = 2, Modifiers = { new StatModifierEntry { Stat = StatType.Defense, Flat = 1 } } });
                set.Steps.Add(new SetStepEntry
                {
                    Pieces = 4,
                    Modifiers = { new StatModifierEntry { Stat = StatType.MagicDefense, Flat = 1 }, new StatModifierEntry { Stat = StatType.MaxHp, Flat = 10 } },
                });
                catalog.Assets.Add(set);
                var helmet = Create(catalog, "leather_cap", "Leather cap", ItemKind.Equipment);
                helmet.Equipment = EquipmentType.Helmet;
                helmet.Armor = ArmorType.Light;
                var bow = Create(catalog, BowContent.ShortBow, "Short bow", ItemKind.Equipment);
                bow.Equipment = EquipmentType.TwoHandedWeapon;
                bow.Weapon = WeaponType.PhysicalBow;
                bow.Modifiers.Add(new StatModifierEntry { Stat = StatType.Attack, Flat = 3 });
                var den = Track(ScriptableObject.CreateInstance<LocationAsset>());
                den.name = TestContent.Den;
                den.DisplayName = "Old den";
                den.KeyItem = Create(catalog, TestContent.DenKey, "Wolf lure", ItemKind.BossKey);
                catalog.Assets.Add(den);
                Assets = new ContentAssetIndex(catalog);
                Parts = new UiParts(Ui, Assets, new Controls());
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public ContentId Sword { get; } = new ContentId("fine_sword");

        public ContentId Ring { get; } = new ContentId("plain_ring");

        public ContentId SwiftRing { get; } = new ContentId("swift_ring");

        public ContentId Potion { get; } = new ContentId("potion");

        public ContentId Scroll { get; } = new ContentId("scroll");

        public ContentId HealPotion { get; } = new ContentId("heal_potion");

        public ContentId RagePotion { get; } = new ContentId("rage_potion");

        public ContentId RatTail { get; } = new ContentId("rat_tail");

        /// <summary>A boss key, which opens the stage's one location, "Old den".</summary>
        public ContentId DenKey { get; } = new ContentId(TestContent.DenKey);

        /// <summary>A robe armor of the cloth set (+1 defense, +5 health), which a hero of the stage's world can wear.</summary>
        public ContentId ClothArmor { get; } = new ContentId("cloth_armor");

        /// <summary>A light helmet of no set.</summary>
        public ContentId LeatherCap { get; } = new ContentId("leather_cap");

        /// <summary>The test content's short bow, whose shot its world knows.</summary>
        public ContentId ShortBow { get; } = new ContentId(BowContent.ShortBow);

        public SimTestWorld Sim { get; }

        public UiStage Ui { get; } = null!;

        /// <summary>The stage's items, which a test may change.</summary>
        public ContentAssetIndex Assets { get; } = null!;

        public UiParts Parts { get; } = null!;

        /// <summary>
        /// A hero of the stage's world wearing exactly these armor pieces of the test content (helmet, armor, gloves or
        /// boots), the others taken off; a new hero each call.
        /// </summary>
        public Entity Wear(params string[] pieces)
        {
            var hero = Sim.Hire($"wearer{_wearers++}", "warrior");
            var layout = default(EquipmentLayout);
            var equipment = Sim.EntityManager.GetBuffer<EquipmentSlot>(hero);
            foreach (var kind in new[] { EquipmentSlotKind.Helmet, EquipmentSlotKind.Armor, EquipmentSlotKind.Gloves, EquipmentSlotKind.Boots })
            {
                int slot = layout.SlotOf(kind);
                equipment[slot] = new EquipmentSlot { Kind = kind };
            }

            foreach (var piece in pieces)
            {
                Assert.That(Assets.TryGetItem(new ContentId(piece), out var item), Is.True, piece);
                Sim.Equip(hero, piece, layout.SlotOf(SlotKindOf(item!.Equipment)));
            }

            return hero;
        }

        /// <summary>The set pieces a character wears, as a reader reads them.</summary>
        public WornSets WornSetsOf(Entity character)
        {
            var content = Sim.GetSingleton<ContentDatabase>();
            return new WornSets(Sim.EntityManager.GetBuffer<EquipmentSlot>(character, true), ref content.Blob.Value);
        }

        /// <summary>A slot's rect on the canvas, its top left corner at a place from the canvas's.</summary>
        public RectTransform CreateSlot(float x, float y)
        {
            var slot = new GameObject("Slot", typeof(RectTransform));
            var rect = (RectTransform)slot.transform;
            rect.SetParent(Ui.Canvas.transform, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(36f, 36f);
            rect.anchoredPosition = new Vector2(x, -y);
            return rect;
        }

        public void Dispose()
        {
            try
            {
                Ui?.Dispose();
                foreach (var created in _created)
                {
                    Object.DestroyImmediate(created);
                }
            }
            finally
            {
                Sim.Dispose();
            }
        }

        private ItemAsset Create(ContentCatalog catalog, string key, string name, ItemKind kind)
        {
            var item = Track(ScriptableObject.CreateInstance<ItemAsset>());
            item.name = key;
            item.DisplayName = name;
            item.Description = $"About the {name}.";
            item.Kind = kind;
            item.Price = 120;
            catalog.Assets.Add(item);
            return item;
        }

        private EquipmentSlotKind SlotKindOf(EquipmentType equipment)
        {
            return equipment switch
            {
                EquipmentType.Helmet => EquipmentSlotKind.Helmet,
                EquipmentType.Armor => EquipmentSlotKind.Armor,
                EquipmentType.Gloves => EquipmentSlotKind.Gloves,
                _ => EquipmentSlotKind.Boots,
            };
        }

        private ItemAsset CreatePiece(ContentCatalog catalog, string key, string name, EquipmentType equipment, ArmorType armor)
        {
            var piece = Create(catalog, key, name, ItemKind.Equipment);
            piece.Equipment = equipment;
            piece.Armor = armor;
            return piece;
        }

        private T Track<T>(T created) where T : Object
        {
            _created.Add(created);
            return created;
        }
    }
}
