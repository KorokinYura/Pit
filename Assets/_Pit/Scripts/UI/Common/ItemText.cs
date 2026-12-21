using System.Collections.Generic;
using System.Text;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Items;
using Pit.Sim.Content;
using Pit.Sim.Items;
using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>
    /// What the interface says about an item, after Yura's reference (2026-12-20): its name with +N before it, the type at
    /// the name's right, its tooltip's short text and its card's whole one, a set's piece's set (<see cref="ItemSetText"/>)
    /// counted on its owner's gear or, for an item of no one's, the selected character's.
    /// </summary>
    public sealed class ItemText
    {
        // A part after the first: kept whole with its dot, so a wrapped line starts with the dot, never ends with it (the card reads markup).
        private const string PartStart = " <nobr>· ";
        private const string PartEnd = "</nobr>";

        private readonly ContentAssetIndex _assets;
        private readonly UiConfig _config;
        private readonly ContentFacts _facts;
        private readonly ItemSetText _sets;
        private readonly SelectedSets _selected;
        private readonly StringBuilder _line = new StringBuilder();
        // Each item's kind line, its card's kind line and its type, made once.
        private readonly Dictionary<ContentId, string> _kindLines = new Dictionary<ContentId, string>();
        private readonly Dictionary<ContentId, string> _cardKindLines = new Dictionary<ContentId, string>();
        private readonly Dictionary<ContentId, string> _types = new Dictionary<ContentId, string>();

        public ItemText(ContentAssetIndex assets, UiConfig config, ContentFacts facts, ItemSetText sets, SelectedSets selected)
        {
            _assets = assets;
            _config = config;
            _facts = facts;
            _sets = sets;
            _selected = selected;
        }

        /// <summary>Rises whenever the selected character's set pieces change, which an item of no one's counts.</summary>
        public uint SelectedSetsVersion => _selected.Sets.Version;

        /// <summary>The display name, with +N before it when enhanced.</summary>
        public string NameOf(in ShownItem item)
        {
            string name = _assets.ItemName(item.Id);
            return item.Level > 0 ? $"+{item.Level} {name}" : name;
        }

        /// <summary>The display name, with +N before it when enhanced, written with no new string (a list row rebound as it scrolls).</summary>
        public StringBuilder AppendName(StringBuilder text, in ShownItem item)
        {
            if (item.Level > 0)
            {
                default(NumberText).AppendWhole(text.Append('+'), item.Level).Append(' ');
            }

            return text.Append(_assets.ItemName(item.Id));
        }

        /// <summary>
        /// What the name's line says at its right, made once per item: a weapon's family ("Sword", "Bow"), an armor piece's
        /// type ("Robe", "Light", "Heavy"); empty for anything else.
        /// </summary>
        public string TypeOf(ContentId id)
        {
            if (_types.TryGetValue(id, out string type))
            {
                return type;
            }

            _line.Clear();
            if (_assets.TryGetItem(id, out var asset))
            {
                default(GearNames).AppendFamily(_line, asset.Weapon);
                default(GearNames).AppendArmors(_line, asset.Armor);
            }

            if (_line.Length > 0)
            {
                _line[0] = char.ToUpperInvariant(_line[0]);
            }

            type = _line.ToString();
            _types.Add(id, type);
            return type;
        }

        /// <summary>
        /// Whether its text counts the selected character's set pieces, so it is written again when they change: an item of a
        /// set that is no one's (a stash's, a shop's).
        /// </summary>
        public bool CountsSelected(in ShownItem item)
        {
            return !item.Sets.IsRead && !item.IsNone && _sets.HasSet(item.Id);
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
        /// what using it gives, then its set's line ("Cloth set (2/4)"). For a text that reads markup.
        /// </summary>
        public void WriteStats(StringBuilder text, in ShownItem item)
        {
            text.Clear();
            if (_assets.TryGetItem(item.Id, out var asset))
            {
                AddStats(text, asset, item.Level);
                AddUse(text, item.Id);
                _sets.AppendLine(text, item.Id, SetsOf(item));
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

            var number = default(NumberText);
            AddLine(text, CardKindLineOf(item.Id, asset));
            AddStats(text, asset, item.Level);
            AddUse(text, item.Id);
            _sets.AppendBlock(text, item.Id, SetsOf(item));
            if (asset.Description.Length > 0)
            {
                default(RawText).Append(AddLine(text, descriptionColor), asset.Description).Append("</color>");
            }

            if (asset.MaxEnhancementLevel > 0)
            {
                number.AppendWhole(AddLine(text, "Enhancement "), item.Level).Append(" / ");
                number.AppendWhole(text, asset.MaxEnhancementLevel);
            }

            if (item.IsLocked)
            {
                AddLine(text, "Locked");
            }

            number.AppendWhole(AddLine(text, "Price "), asset.Price);
            AddHints(text, asset, item);
            if (shiftTarget.Length > 0)
            {
                AddLine(text, "Shift+click: to ").Append(shiftTarget);
            }
        }

        /// <summary>
        /// "One-handed weapon · Rank 1 · Common", "Consumable · Common": the card's kind line, made once per item, each later
        /// part with its dot kept on one line.
        /// </summary>
        private string CardKindLineOf(ContentId id, ItemAsset asset)
        {
            if (_cardKindLines.TryGetValue(id, out string line))
            {
                return line;
            }

            _line.Clear().Append(asset.Kind == ItemKind.Equipment ? WordsFor(asset.Equipment) : WordsFor(asset.Kind));
            if (_line.Length > 0)
            {
                _line[0] = char.ToUpperInvariant(_line[0]);
            }

            if (default(EquipmentFit).HasRank(asset.Kind, asset.Equipment))
            {
                default(NumberText).AppendWhole(_line.Append(PartStart).Append("Rank "), asset.Rank).Append(PartEnd);
            }

            line = _line.Append(PartStart).Append(asset.Rarity.ToString()).Append(PartEnd).ToString();
            _cardKindLines.Add(id, line);
            return line;
        }

        /// <summary>Whose set pieces its set counts: its owner's, or for an item of no one's the selected character's.</summary>
        private WornSets SetsOf(in ShownItem item)
        {
            return item.Sets.IsRead ? item.Sets : _selected.Sets.Value;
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
            var modifiers = default(ItemModifiers);
            var own = modifiers.BaseOf(asset, stat.Stat);
            var enhanced = modifiers.EnhancementOf(asset, stat.Stat, level);
            AddModifier(text, stat, own.Flat, enhanced.Flat, isPercent: false);
            AddModifier(text, stat, own.Percent, enhanced.Percent, isPercent: true);
        }

        /// <summary>
        /// "Physical attack +9": the stat's total; one the enhancement changed and the item has some of says its own part and
        /// the enhancement's in brackets, "Physical attack +9 (6 +3)" (Yura's reference); a percent's both as percents,
        /// "Attack speed +15% of total (10% +5%)". Nothing for a total of 0.
        /// </summary>
        private void AddModifier(StringBuilder text, in StatLine stat, int own, int enhanced, bool isPercent)
        {
            if (own + enhanced == 0)
            {
                return;
            }

            stat.AppendAmount(AddLine(text, stat.Name).Append(' '), own + enhanced, isPercent);
            if (enhanced == 0 || own == 0)
            {
                return;
            }

            text.Append(" (");
            if (isPercent)
            {
                var number = default(NumberText);
                number.AppendWhole(text, own).Append("% ");
                number.AppendWhole(enhanced >= 0 ? text.Append('+') : text, enhanced).Append('%');
            }
            else
            {
                stat.Append(text, own);
                stat.AppendAmount(text.Append(' '), enhanced, isPercent: false);
            }

            text.Append(')');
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
