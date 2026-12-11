using System.Collections.Generic;
using System.Text;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Stats;
using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>What the interface says about an item: its tooltip's and its card's text.</summary>
    public sealed class ItemText
    {
        private readonly ContentAssetIndex _assets;
        private readonly UiConfig _config;

        public ItemText(ContentAssetIndex assets, UiConfig config)
        {
            _assets = assets;
            _config = config;
        }

        /// <summary>The display name, with +N when enhanced.</summary>
        public string NameOf(in ShownItem item)
        {
            string name = _assets.ItemName(item.Id);
            return item.Level > 0 ? $"{name} +{item.Level}" : name;
        }

        public string NameOf(EquipmentSlotKind kind)
        {
            return kind switch
            {
                EquipmentSlotKind.MainHand => "Main hand",
                EquipmentSlotKind.OffHand => "Off hand",
                _ => kind.ToString(),
            };
        }

        /// <summary>The name's color: the rarity's.</summary>
        public Color ColorOf(in ShownItem item)
        {
            return _assets.TryGetItem(item.Id, out var asset) ? _config.ColorOf(asset.Rarity) : _config.DigitColor;
        }

        /// <summary>Writes everything under the name, a line each, in place of what the text held.</summary>
        public void WriteBody(StringBuilder text, in ShownItem item)
        {
            text.Clear();
            if (!_assets.TryGetItem(item.Id, out var asset))
            {
                return;
            }

            AddLine(text, asset.Rarity.ToString());
            AddLine(text, asset.Kind == ItemKind.Equipment ? $"Equipment: {WordsFor(asset.Equipment)}" : WordsFor(asset.Kind));
            if (default(EquipmentFit).IsMain(asset.Equipment))
            {
                AddLine(text, $"Rank {asset.Rank}");
            }

            foreach (var stat in _config.StatLines)
            {
                AddModifiers(text, stat, asset, item.Level);
            }

            if (asset.MaxEnhancementLevel > 0)
            {
                AddLine(text, $"Enhancement {item.Level} / {asset.MaxEnhancementLevel}");
            }

            if (item.IsLocked)
            {
                AddLine(text, "Locked");
            }

            if (asset.Description.Length > 0)
            {
                AddLine(text, asset.Description);
            }

            AddLine(text, $"Price {asset.Price}");
            AddHints(text, asset, item.Place);
        }

        private void AddModifiers(StringBuilder text, in StatLine stat, ItemAsset asset, int level)
        {
            var sum = SumOf(asset.Modifiers, stat.Stat);
            var enhanced = default(EnhancementRules).CalculateEnhancedModifier(SumOf(asset.EnhancementModifiers, stat.Stat), level);
            int flat = sum.Flat + enhanced.Flat;
            int percent = sum.Percent + enhanced.Percent;
            if (flat != 0)
            {
                stat.Append(BeginModifier(text, stat, flat), flat);
            }

            if (percent != 0)
            {
                // On a stat written as a percent, "+10%" is ten more of it.
                BeginModifier(text, stat, percent).Append(percent).Append(stat.Format == StatFormat.Whole ? "%" : "% of total");
            }
        }

        private StringBuilder BeginModifier(StringBuilder text, in StatLine stat, int value)
        {
            AddLine(text, stat.Name).Append(' ');
            return value > 0 ? text.Append('+') : text;
        }

        private StatModifier SumOf(List<StatModifierEntry> modifiers, StatType stat)
        {
            var sum = new StatModifier { Stat = stat };
            foreach (var modifier in modifiers)
            {
                if (modifier.Stat == stat)
                {
                    sum.Flat += modifier.Flat;
                    sum.Percent += modifier.Percent;
                }
            }

            return sum;
        }

        private void AddHints(StringBuilder text, ItemAsset asset, ItemPlace place)
        {
            if (place == ItemPlace.Elsewhere)
            {
                return;
            }

            if (place == ItemPlace.Equipment)
            {
                AddLine(text, "Right click: take off");
            }
            else if (asset.Kind == ItemKind.Equipment)
            {
                AddLine(text, "Right click: equip");
            }
            else if (asset.Kind == ItemKind.Scroll)
            {
                AddLine(text, "Right click: enhance an item");
            }

            AddLine(text, "Click: details");
        }

        private StringBuilder AddLine(StringBuilder text, string line)
        {
            if (text.Length > 0)
            {
                text.Append('\n');
            }

            return text.Append(line);
        }

        private string WordsFor(ItemKind kind)
        {
            return kind == ItemKind.SkillBook ? "Skill book" : kind.ToString();
        }

        private string WordsFor(EquipmentType type)
        {
            return type switch
            {
                EquipmentType.OneHandedWeapon => "one-handed weapon",
                EquipmentType.TwoHandedWeapon => "two-handed weapon",
                _ => type.ToString().ToLowerInvariant(),
            };
        }
    }
}
