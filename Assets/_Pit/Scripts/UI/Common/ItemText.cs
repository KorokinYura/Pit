using System.Collections.Generic;
using System.Text;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Items;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Stats;
using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>
    /// What the interface says about an item, after Yura's reference (2026-12-20): its name with +N before it, the type at
    /// the name's right in the hover tooltip (the card's kind line names it instead), its tooltip's short text and its card's whole one, a set's piece's set (<see cref="ItemSetText"/>)
    /// counted on its owner's gear or, for an item of no one's, the selected character's. Each part of the texts in its own
    /// color (Yura, 2026-12-21), the UiConfig's, as markup made once.
    /// </summary>
    public sealed class ItemText
    {
        // A part after the first: kept whole with its dot, so a wrapped line starts with the dot, never ends with it (the card reads markup).
        private const string PartStart = " <nobr>· ";
        private const string PartEnd = "</nobr>";
        private const string EndColor = ColorTag.End;
        private const string AnyArmor = "any armor";

        private readonly ContentAssetIndex _assets;
        private readonly UiConfig _config;
        private readonly ContentFacts _facts;
        private readonly ItemSetText _sets;
        private readonly SelectedSets _selected;
        private readonly KnownRecipes _recipes;
        private readonly StringBuilder _line = new StringBuilder();
        // Each item's kind line and its type, made once.
        private readonly Dictionary<ContentId, string> _kindLines = new Dictionary<ContentId, string>();
        private readonly Dictionary<ContentId, string> _types = new Dictionary<ContentId, string>();

        public ItemText(ContentAssetIndex assets, UiConfig config, ContentFacts facts, ItemSetText sets, SelectedSets selected, KnownRecipes recipes)
        {
            _assets = assets;
            _config = config;
            _facts = facts;
            _sets = sets;
            _selected = selected;
            _recipes = recipes;
            Markup = new ItemMarkup(config);
        }

        /// <summary>The colors of the texts' parts, for the lines others write under an item's (the shop's, the forge's).</summary>
        public ItemMarkup Markup { get; }

        /// <summary>The display name alone, the content's words (a card or a tooltip writes its +N apart, in its own color).</summary>
        public string NameOf(ContentId id)
        {
            return _assets.ItemName(id);
        }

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
        /// What the hover tooltip's name line says at its right (the card shows none), made once per item: a weapon's family ("Sword", "Bow"), an armor piece's
        /// type ("Robe", "Light", "Heavy"; "Any armor" for gloves and boots without one); empty for anything else, a recipe too: its name starts with the word.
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
                if (IsForAnyArmor(asset))
                {
                    _line.Append(AnyArmor);
                }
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
        /// Grows when what an item's text takes from elsewhere changes, so the text is written again: for an item of a set that
        /// is no one's (a stash's, a shop's) the selected character's set pieces, for a recipe the ones the player knows; 0
        /// for any other.
        /// </summary>
        public uint VersionOf(in ShownItem item)
        {
            if (_assets.TryGetItem(item.Id, out var asset) && asset.Kind == ItemKind.Recipe)
            {
                return _recipes.Version;
            }

            return !item.Sets.IsRead && !item.IsNone && _sets.HasSet(item.Id) ? _selected.Sets.Version : 0;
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

        /// <summary>
        /// An item's name in its rarity's name color, for the enhancement window (the forge, the quests and the loot's names on
        /// the field take the same color from the config), apart from the slot's background. Every item's card and tooltip
        /// name it in <see cref="UiConfig.ItemNameColor"/>, whatever its rarity.
        /// </summary>
        public Color ColorOf(in ShownItem item)
        {
            return _assets.TryGetItem(item.Id, out var asset) ? _config.NameColorOf(asset.Rarity) : _config.DigitColor;
        }

        /// <summary>
        /// The tooltip's text under the name, in place of what the text held: the stat lines, the enhancement's included, then
        /// what using it gives, in the card's colors, then its set's line ("Cloth set (2/4)"); a recipe's, what it makes of
        /// what, and that the player knows it. For a text that reads markup.
        /// </summary>
        public void WriteStats(StringBuilder text, in ShownItem item)
        {
            text.Clear();
            if (_assets.TryGetItem(item.Id, out var asset))
            {
                AddStats(text, asset, item.Level);
                AddLines(text, _facts.Use(item.Id));
                AddRecipe(text, asset);
                _sets.AppendLine(text, item.Id, SetsOf(item));
                AddKnown(text, item.Id);
            }
        }

        /// <summary>
        /// The card's text under the name, a line each, in place of what the text held: everything, and what a right click
        /// does, each part in its color. For a text that reads markup: the description, the content's own words, is written
        /// as it is.
        /// </summary>
        /// <param name="shiftTarget">Where a Shift+click sends it ("the stash"); empty for nowhere.</param>
        public void WriteBody(StringBuilder text, in ShownItem item, string shiftTarget = "")
        {
            text.Clear();
            if (!_assets.TryGetItem(item.Id, out var asset))
            {
                return;
            }

            var number = default(NumberText);
            AddLine(text, KindLineOf(item.Id, asset));
            if (_assets.TryGetOpenedBy(item.Id, out var location))
            {
                default(RawText).Append(AddLine(text, Markup.Stat).Append("Opens "), _assets.LocationName(location)).Append(EndColor);
            }

            AddStats(text, asset, item.Level);
            AddLines(text, _facts.BasicAttack(item.Id));
            AddLines(text, _facts.Use(item.Id));
            AddRecipe(text, asset);
            _sets.AppendBlock(text, item.Id, SetsOf(item));
            if (asset.Description.Length > 0)
            {
                default(RawText).Append(AddLine(text, Markup.Description), asset.Description).Append(EndColor);
            }

            if (item.IsLocked)
            {
                AddLine(text, Markup.Warning).Append("Locked").Append(EndColor);
            }

            AddKnown(text, item.Id);
            number.AppendWhole(AddLine(text, Markup.Price).Append("Price "), asset.Price).Append(EndColor);
            AddHints(text, asset, item);
            if (shiftTarget.Length > 0)
            {
                default(RawText).Append(AddLine(text, Markup.Hint).Append("Shift+click: to "), shiftTarget).Append(EndColor);
            }
        }

        /// <summary>
        /// "One-handed sword · Rank 1", "Light helmet · Rank 0", "Consumable": what the item is in one line, as its card and the
        /// shop's and the forge's tooltips say it, made once per item, each later part with its dot kept on one line; in
        /// <see cref="UiConfig.ItemKindColor"/>, no rarity word (Yura, 2026-12-21: the slot's frame shows it). For a text that reads markup; empty for
        /// no item.
        /// </summary>
        public string KindLineOf(ContentId id)
        {
            return _assets.TryGetItem(id, out var asset) ? KindLineOf(id, asset) : "";
        }

        private string KindLineOf(ContentId id, ItemAsset asset)
        {
            if (_kindLines.TryGetValue(id, out string line))
            {
                return line;
            }

            _line.Clear().Append(Markup.Kind);
            AppendKind(_line, asset);
            if (_line.Length > Markup.Kind.Length)
            {
                _line[Markup.Kind.Length] = char.ToUpperInvariant(_line[Markup.Kind.Length]);
            }

            if (default(EquipmentFit).HasRank(asset.Kind, asset.Equipment))
            {
                default(NumberText).AppendWhole(_line.Append(PartStart).Append("Rank "), asset.Rank).Append(PartEnd);
            }

            line = _line.Append(EndColor).ToString();
            _kindLines.Add(id, line);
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
                if (stat.Stat == StatType.AttackSpeed && asset.AttackSpeed > 0)
                {
                    AddWeaponSpeed(text, stat, asset.AttackSpeed);
                }

                AddModifiers(text, stat, asset, level);
            }
        }

        /// <summary>What the content says an item gives besides its stats, each line in its kind's color; nothing for an empty text.</summary>
        private void AddLines(StringBuilder text, string lines)
        {
            if (lines.Length > 0)
            {
                AddLine(text, lines);
            }
        }

        /// <summary>"Makes Greywatch sword", "Makes 2 Arrows", then each ingredient, "5 Iron ingot", a line each; nothing for an item that teaches no recipe.</summary>
        private void AddRecipe(StringBuilder text, ItemAsset asset)
        {
            var recipe = asset.TaughtRecipe;
            if (asset.Kind != ItemKind.Recipe || recipe == null || recipe.Result == null)
            {
                return;
            }

            AddLine(text, Markup.Stat).Append("Makes ");
            AppendAmount(text, recipe.ResultCount > 1 ? recipe.ResultCount : 0, recipe.Result).Append(EndColor);
            foreach (var ingredient in recipe.Ingredients)
            {
                if (ingredient.Item != null)
                {
                    AppendAmount(AddLine(text, Markup.Stat), ingredient.Count, ingredient.Item).Append(EndColor);
                }
            }
        }

        /// <summary>A count, left out when 0, and the item's name.</summary>
        private StringBuilder AppendAmount(StringBuilder text, int count, ItemAsset item)
        {
            if (count > 0)
            {
                default(NumberText).AppendWhole(text, count).Append(' ');
            }

            return default(RawText).Append(text, _assets.ItemName(new ContentId(item.name)));
        }

        private void AddKnown(StringBuilder text, ContentId id)
        {
            if (_recipes.TeachesKnown(id))
            {
                AddLine(text, Markup.Warning).Append("You know this recipe.").Append(EndColor);
            }
        }

        /// <summary>"Attack speed 80%": a weapon's own, which its holder's is multiplied by; a shield has none.</summary>
        private void AddWeaponSpeed(StringBuilder text, in StatLine stat, int percent)
        {
            // A percent has no regeneration step.
            stat.Append(AddLine(text, Markup.Stat).Append(stat.Name).Append(' '), percent, perInterval: "");
            text.Append(EndColor);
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
        /// "Physical attack 9": the stat's total, without "+" (Yura, 2026-12-21; a negative one keeps its "-"), except a flat
        /// regeneration's, "Mana regeneration +2" (Yura, 2026-12-28; <see cref="StatLine.AppendTotal"/>); one the
        /// enhancement changed and the item has some of says its own part and the enhancement's in brackets, "Physical attack 9
        /// (6 +3)" (Yura's reference), the enhancement's in its color; a percent's both as percents, "Attack speed 15% of total
        /// (10% +5%)". Nothing for a total of 0.
        /// </summary>
        private void AddModifier(StringBuilder text, in StatLine stat, int own, int enhanced, bool isPercent)
        {
            if (own + enhanced == 0)
            {
                return;
            }

            stat.AppendTotal(AddLine(text, Markup.Stat).Append(stat.Name).Append(' '), own + enhanced, isPercent);
            if (enhanced != 0 && own != 0)
            {
                text.Append(" (");
                if (isPercent)
                {
                    var number = default(NumberText);
                    number.AppendWhole(text, own).Append("% ").Append(Markup.Enhancement);
                    number.AppendWhole(enhanced >= 0 ? text.Append('+') : text, enhanced).Append('%');
                }
                else
                {
                    stat.AppendPart(text, own, isPercent: false);
                    stat.AppendAmount(text.Append(' ').Append(Markup.Enhancement), enhanced, isPercent: false);
                }

                text.Append(EndColor).Append(')');
            }

            text.Append(EndColor);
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
                    AddHint(text, place == ItemPlace.DismantleItem ? ListTexts.ToList : ListTexts.Back);
                }

                return;
            }

            if (place == ItemPlace.Equipment)
            {
                AddHint(text, "Right click: take off");
            }
            else if (asset.Kind == ItemKind.Equipment && place != ItemPlace.Stash)
            {
                AddHint(text, "Right click: equip");
            }
            else if (asset.Kind == ItemKind.Scroll)
            {
                AddHint(text, "Right click: enhance an item");
            }
            else if (asset.Kind == ItemKind.Consumable && place == ItemPlace.Inventory)
            {
                AddHint(text, "Right click: use");
            }
            else if (asset.Kind == ItemKind.Recipe && !_recipes.TeachesKnown(item.Id))
            {
                AddHint(text, "Right click: learn");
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
                    AddHint(text, ShopHints.OneToList);
                    if (asset.MaxStack > 1)
                    {
                        AddHint(text, ShopHints.WholeStack);
                    }

                    break;
                case ItemPlace.ShopStashItem:
                    AddHint(text, ShopHints.OneToList);
                    if (asset.MaxStack > 1)
                    {
                        AddHint(text, ShopHints.AllOfIt);
                    }

                    break;
                case ItemPlace.ShopSale:
                    AddHint(text, ShopHints.SaleToList);
                    break;
                case ItemPlace.ShopLine:
                    AddHint(text, ShopHints.OneBack);
                    if (asset.MaxStack > 1)
                    {
                        AddHint(text, ShopHints.WholeLine);
                    }

                    break;
                case ItemPlace.ShopSaleLine:
                    AddHint(text, ShopHints.SaleBack);
                    break;
                case ItemPlace.ShopDimmed when !item.IsLocked:
                    AddLine(text, Markup.Warning).Append(ShopHints.NotBought).Append(EndColor);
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

        /// <summary>What a click does, a line in the hints' color.</summary>
        private void AddHint(StringBuilder text, string hint)
        {
            AddLine(text, Markup.Hint).Append(hint).Append(EndColor);
        }

        /// <summary>What the item is: a weapon's type ("one-handed sword"), an armor piece's type and slot ("light helmet", "gloves for any armor"), else its kind.</summary>
        private void AppendKind(StringBuilder text, ItemAsset asset)
        {
            if (asset.Kind != ItemKind.Equipment)
            {
                text.Append(WordsFor(asset.Kind));
            }
            else if (asset.Weapon != WeaponType.None)
            {
                default(GearNames).AppendWeapon(text, asset.Weapon);
            }
            else if (IsForAnyArmor(asset))
            {
                text.Append(WordsFor(asset.Equipment)).Append(" for ").Append(AnyArmor);
            }
            else if (asset.Armor != ArmorType.None && asset.Equipment is EquipmentType.Helmet or EquipmentType.Armor or EquipmentType.Gloves or EquipmentType.Boots)
            {
                default(GearNames).AppendArmors(text, asset.Armor).Append(' ').Append(WordsFor(asset.Equipment));
            }
            else
            {
                text.Append(WordsFor(asset.Equipment));
            }
        }

        /// <summary>Gloves and boots without an armor type: the bake lets no other armor piece go without one.</summary>
        private bool IsForAnyArmor(ItemAsset asset)
        {
            return asset.Armor == ArmorType.None && default(EquipmentFit).HasArmorType(asset.Equipment);
        }

        private string WordsFor(ItemKind kind)
        {
            return kind switch
            {
                ItemKind.SkillBook => "Skill book",
                ItemKind.BossKey => "Boss key",
                _ => kind.ToString(),
            };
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
