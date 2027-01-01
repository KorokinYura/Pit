using System;
using System.Collections.Generic;
using Pit.Presentation;
using Pit.Sim.Content;

namespace Pit.UI.Common
{
    /// <summary>
    /// The shop filter's categories (decision 19), the one source of an item's category: from its content's kind and, for
    /// equipment, its type (the item's own type, not a slot: a one-handed weapon is a weapon in either hand, a shield is
    /// armor). Each item's category is made once per content, at the first lookup, never per frame. Names are the
    /// manifest's, kept on the prefab (decision 20).
    /// </summary>
    public sealed class ItemCategories
    {
        private readonly ContentAssetIndex _assets;
        private readonly Dictionary<ContentId, ItemCategory> _byItem = new Dictionary<ContentId, ItemCategory>();
        private bool _isFilled;
        private readonly ItemCategory[] _row =
        {
            ItemCategory.All, ItemCategory.Weapons, ItemCategory.Armor, ItemCategory.Jewelry, ItemCategory.Consumables,
            ItemCategory.ScrollsAndBooks, ItemCategory.Materials, ItemCategory.Other,
        };

        public ItemCategories(ContentAssetIndex assets)
        {
            _assets = assets;
        }

        /// <summary>The filter row's tabs, All first.</summary>
        public IReadOnlyList<ItemCategory> Row => _row;

        /// <summary>A kind's category, by the equipment's type for equipment; All for a pair the content can't have.</summary>
        public ItemCategory Categorize(ItemKind kind, EquipmentType type)
        {
            switch (kind)
            {
                case ItemKind.Equipment:
                    return type switch
                    {
                        EquipmentType.OneHandedWeapon or EquipmentType.TwoHandedWeapon => ItemCategory.Weapons,
                        EquipmentType.Shield or EquipmentType.Helmet or EquipmentType.Armor or EquipmentType.Gloves or EquipmentType.Boots or EquipmentType.Cloak => ItemCategory.Armor,
                        EquipmentType.Ring or EquipmentType.Earring or EquipmentType.Necklace => ItemCategory.Jewelry,
                        _ => ItemCategory.All,
                    };
                case ItemKind.Consumable:
                    return ItemCategory.Consumables;
                case ItemKind.Scroll:
                case ItemKind.SkillBook:
                case ItemKind.Recipe:
                    return ItemCategory.ScrollsAndBooks;
                case ItemKind.Resource:
                case ItemKind.Part:
                    return ItemCategory.Materials;
                case ItemKind.Trophy:
                    return ItemCategory.Other;
                default:
                    return ItemCategory.All;
            }
        }

        /// <summary>An item's category; All for an item the content doesn't have.</summary>
        public ItemCategory Of(ContentId item)
        {
            if (!_isFilled)
            {
                Fill();
            }

            return _byItem.TryGetValue(item, out var category) ? category : ItemCategory.All;
        }

        /// <summary>
        /// Whether a filter shows an item: All shows everything without a lookup, any other its own category's items. The
        /// filter's one rule, for the Sell tab's order and Buy's goods.
        /// </summary>
        public bool Shows(ItemCategory filter, ContentId item)
        {
            return filter == ItemCategory.All || Of(item) == filter;
        }

        /// <summary>
        /// Whether an item's name contains a search (<see cref="IsNameFound"/>); no search finds everything without reading
        /// a name.
        /// </summary>
        public bool IsFound(ContentId item, string search)
        {
            return search.Length == 0 || IsNameFound(_assets.ItemName(item), search);
        }

        /// <summary>The one rule of every search of names: the name contains it, case ignored (decision 24).</summary>
        public bool IsNameFound(string name, string search)
        {
            return name.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void Fill()
        {
            _isFilled = true;
            foreach (var id in _assets.ItemIds)
            {
                if (_assets.TryGetItem(id, out var item))
                {
                    _byItem[id] = Categorize(item.Kind, item.Equipment);
                }
            }
        }
    }
}
