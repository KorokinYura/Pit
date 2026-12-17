using System.Collections.Generic;
using System.Text;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Sim.Content;
using Pit.Sim.Items;
using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>What the interface says about an item: its tooltip's short text and its card's whole one.</summary>
    public sealed class ItemText
    {
        private readonly ContentAssetIndex _assets;
        private readonly UiConfig _config;
        private readonly ContentFacts _facts;
        // Each item's kind line, made once.
        private readonly Dictionary<ContentId, string> _kindLines = new Dictionary<ContentId, string>();

        public ItemText(ContentAssetIndex assets, UiConfig config, ContentFacts facts)
        {
            _assets = assets;
            _config = config;
            _facts = facts;
        }

        /// <summary>The display name, with +N when enhanced.</summary>
        public string NameOf(in ShownItem item)
        {
            string name = _assets.ItemName(item.Id);
            return item.Level > 0 ? $"{name} +{item.Level}" : name;
        }

        /// <summary>The display name, with +N when enhanced, written with no new string (a list row rebound as it scrolls).</summary>
        public StringBuilder AppendName(StringBuilder text, in ShownItem item)
        {
            text.Append(_assets.ItemName(item.Id));
            return item.Level > 0 ? default(NumberText).AppendWhole(text.Append(" +"), item.Level) : text;
        }

        /// <summary>What the item is in one line, as a list row shows it: "One-handed weapon, rank 1", "Consumable"; made once per item.</summary>
        public string KindLineOf(ContentId id)
        {
            if (_kindLines.TryGetValue(id, out string line))
            {
                return line;
            }

            line = "";
            if (_assets.TryGetItem(id, out var asset))
            {
                line = asset.Kind == ItemKind.Equipment ? WordsFor(asset.Equipment) : WordsFor(asset.Kind);
                line = line.Length > 0 ? char.ToUpperInvariant(line[0]) + line.Substring(1) : line;
                if (default(EquipmentFit).HasRank(asset.Kind, asset.Equipment))
                {
                    line += $", rank {asset.Rank}";
                }
            }

            _kindLines.Add(id, line);
            return line;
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

        /// <summary>The name's color: the rarity's name color, apart from the slot's background.</summary>
        public Color ColorOf(in ShownItem item)
        {
            return _assets.TryGetItem(item.Id, out var asset) ? _config.NameColorOf(asset.Rarity) : _config.DigitColor;
        }

        /// <summary>
        /// The tooltip's text under the name, in place of what the text held: the stat lines, the enhancement's included, then
        /// what using it gives.
        /// </summary>
        public void WriteStats(StringBuilder text, in ShownItem item)
        {
            text.Clear();
            if (_assets.TryGetItem(item.Id, out var asset))
            {
                AddStats(text, asset, item.Level);
                AddUse(text, item.Id);
            }
        }

        /// <summary>
        /// The card's text under the name, a line each, in place of what the text held: everything, and what a right click
        /// does. For a text that reads markup: the description, the content's own words, is written as it is, in a color.
        /// </summary>
        /// <param name="descriptionColor">The markup that colors the description, such as "&lt;color=#b3a891ff&gt;".</param>
        /// <param name="shiftTarget">Where a Shift+click sends it ("the stash"); empty for nowhere.</param>
        public void WriteBody(StringBuilder text, in ShownItem item, string descriptionColor, string shiftTarget = "")
        {
            text.Clear();
            if (!_assets.TryGetItem(item.Id, out var asset))
            {
                return;
            }

            AddLine(text, asset.Rarity.ToString());
            AddLine(text, asset.Kind == ItemKind.Equipment ? $"Equipment: {WordsFor(asset.Equipment)}" : WordsFor(asset.Kind));
            if (default(EquipmentFit).HasRank(asset.Kind, asset.Equipment))
            {
                AddLine(text, $"Rank {asset.Rank}");
            }

            AddStats(text, asset, item.Level);
            AddUse(text, item.Id);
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
                AddLine(text, descriptionColor).Append("<noparse>").Append(asset.Description).Append("</noparse></color>");
            }

            AddLine(text, $"Price {asset.Price}");
            AddHints(text, asset, item);
            if (shiftTarget.Length > 0)
            {
                AddLine(text, "Shift+click: to ").Append(shiftTarget);
            }
        }

        private void AddStats(StringBuilder text, ItemAsset asset, int level)
        {
            foreach (var stat in _config.StatLines)
            {
                AddModifiers(text, stat, asset, level);
            }
        }

        /// <summary>What using it gives, a line each; nothing for an item without a use.</summary>
        private void AddUse(StringBuilder text, ContentId item)
        {
            string use = _facts.Use(item);
            if (use.Length > 0)
            {
                AddLine(text, use);
            }
        }

        private void AddModifiers(StringBuilder text, in StatLine stat, ItemAsset asset, int level)
        {
            var sum = default(ItemModifiers).SumOf(asset, stat.Stat, level);
            if (sum.Flat != 0)
            {
                stat.AppendAmount(AddLine(text, stat.Name).Append(' '), sum.Flat, isPercent: false);
            }

            if (sum.Percent != 0)
            {
                stat.AppendAmount(AddLine(text, stat.Name).Append(' '), sum.Percent, isPercent: true);
            }
        }

        private void AddHints(StringBuilder text, ItemAsset asset, in ShownItem item)
        {
            var place = item.Place;
            if (place == ItemPlace.Elsewhere)
            {
                return;
            }

            if (IsShop(place))
            {
                AddShopHints(text, asset, item);
                return;
            }

            if (place == ItemPlace.DismantleItem || place == ItemPlace.DismantleLine || place == ItemPlace.DismantleDimmed)
            {
                // The forge's list (decision 42); a dimmed one is locked and says so in its "Locked" line.
                if (place != ItemPlace.DismantleDimmed)
                {
                    AddLine(text, place == ItemPlace.DismantleItem ? ListTexts.ToList : ListTexts.Back);
                }

                return;
            }

            if (place == ItemPlace.Equipment)
            {
                AddLine(text, "Right click: take off");
            }
            else if (asset.Kind == ItemKind.Equipment && place != ItemPlace.Stash)
            {
                AddLine(text, "Right click: equip");
            }
            else if (asset.Kind == ItemKind.Scroll)
            {
                AddLine(text, "Right click: enhance an item");
            }
        }

        /// <summary>
        /// What a right click does in the shop (decision 18), without the counts, which the tooltip has; a dimmed item says
        /// why the shop doesn't take it (a locked one has its "Locked" line).
        /// </summary>
        private void AddShopHints(StringBuilder text, ItemAsset asset, in ShownItem item)
        {
            switch (item.Place)
            {
                case ItemPlace.ShopGood:
                    AddLine(text, ShopHints.OneToList);
                    if (asset.MaxStack > 1)
                    {
                        AddLine(text, ShopHints.WholeStack);
                    }

                    break;
                case ItemPlace.ShopStashItem:
                    AddLine(text, ShopHints.OneToList);
                    if (asset.MaxStack > 1)
                    {
                        AddLine(text, ShopHints.AllOfIt);
                    }

                    break;
                case ItemPlace.ShopSale:
                    AddLine(text, ShopHints.SaleToList);
                    break;
                case ItemPlace.ShopLine:
                    AddLine(text, ShopHints.OneBack);
                    if (asset.MaxStack > 1)
                    {
                        AddLine(text, ShopHints.WholeLine);
                    }

                    break;
                case ItemPlace.ShopSaleLine:
                    AddLine(text, ShopHints.SaleBack);
                    break;
                case ItemPlace.ShopDimmed when !item.IsLocked:
                    AddLine(text, ShopHints.NotBought);
                    break;
            }
        }

        private bool IsShop(ItemPlace place)
        {
            switch (place)
            {
                case ItemPlace.ShopGood:
                case ItemPlace.ShopStashItem:
                case ItemPlace.ShopSale:
                case ItemPlace.ShopLine:
                case ItemPlace.ShopSaleLine:
                case ItemPlace.ShopDimmed:
                    return true;
                default:
                    return false;
            }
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
