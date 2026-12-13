using System;
using System.Collections.Generic;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Stats;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The interface's shared parts with a rare sword (+6 attack, +1 attack and +2 health an upgrade, up to 10), a common
    /// ring (+10% attack, 5 permille of basic crit chance), another (+10 and
    /// +10% attack speed), a potion, a scroll and a trophy (the rat tail); and the test content's healing and rage potions, over a world of the test content.
    /// </summary>
    public sealed class ItemStage : IDisposable
    {
        private readonly List<Object> _created = new List<Object>();

        public ItemStage()
        {
            Sim = new SimTestWorld(decisions: false);
            try
            {
                Ui = new UiStage(Sim.World);
                var catalog = Track(ScriptableObject.CreateInstance<ContentCatalog>());
                var sword = Create(catalog, "fine_sword", "Fine sword", ItemKind.Equipment);
                sword.Rarity = ItemRarity.Rare;
                sword.Equipment = EquipmentType.OneHandedWeapon;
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
                Create(catalog, "potion", "Potion", ItemKind.Consumable);
                Create(catalog, "scroll", "Scroll", ItemKind.Scroll);
                Create(catalog, "heal_potion", "Healing potion", ItemKind.Consumable);
                Create(catalog, "rage_potion", "Rage potion", ItemKind.Consumable);
                Create(catalog, "rat_tail", "Rat tail", ItemKind.Trophy);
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

        public SimTestWorld Sim { get; }

        public UiStage Ui { get; } = null!;

        /// <summary>The stage's items, which a test may change.</summary>
        public ContentAssetIndex Assets { get; } = null!;

        public UiParts Parts { get; } = null!;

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

        private T Track<T>(T created) where T : Object
        {
            _created.Add(created);
            return created;
        }
    }
}
