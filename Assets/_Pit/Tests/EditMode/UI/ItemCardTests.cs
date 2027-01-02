using System;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.Presentation.Items;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Pit.UI;
using Pit.UI.Common;
using TMPro;
using Unity.Entities;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Pit.Tests.UI
{
    public sealed class ItemCardTests
    {
        private const string SwordKind = "One-handed sword · Rank 2";
        private readonly Entity _instance = new Entity { Index = 5, Version = 1 };
        private ItemStage _stage = null!;
        private TestCardSlot _slot = null!;

        private ItemCard Card => _stage.Parts.Card;

        [SetUp]
        public void SetUp()
        {
            _stage = new ItemStage();
            _slot = new TestCardSlot(_stage.CreateSlot(100f, 100f)) { Item = new ShownItem(_stage.Sword, _instance, 2, place: ItemPlace.Inventory) };
        }

        [TearDown]
        public void TearDown()
        {
            _stage.Dispose();
        }

        /// <summary>Decision 11: a card says where a Shift+click sends the item, as its slot names it, on the last line.</summary>
        [Test]
        public void Card_ShiftTarget_LastLine()
        {
            Card.Open(_slot);
            Assert.That(Card.Box.Description.text, Does.Not.Contain("Shift+click"), "nowhere");
            Card.TryClose();

            _slot.ShiftTarget = "Aldric's bag";
            Card.Open(_slot);

            Assert.That(Parsed(), Does.EndWith("Shift+click: to Aldric's bag"));
            AssertLineColor("Shift+click: to Aldric's bag", _stage.Ui.Config.HintColor);
        }

        [Test]
        public void Card_ShowsItemText_OnScreen_OneAtATime()
        {
            Card.Open(_slot);
            Assert.That(Card.IsOpen && Card.gameObject.activeSelf, Is.True);
            Assert.That(Card.transform.parent.childCount - 1, Is.EqualTo(Card.transform.GetSiblingIndex()), "over the windows");
            Assert.That(Drawn(Card.Box.Name), Is.EqualTo("+2 Fine sword"));
            Assert.That(Parsed(), Does.Contain("Physical attack 8").And.Not.Contain("Click"));
            Assert.That(Bounds(Card).xMin, Is.GreaterThanOrEqualTo(Bounds(_slot.Rect).xMax), "right of its slot");
            Assert.That(Card.Lock.gameObject.activeSelf, Is.True);
            Assert.That(Card.Lock.Control.image.sprite.name, Is.EqualTo("lock_open"));
            Assert.That(Card.Lock.Control.image.raycastTarget, Is.True);
            Assert.That(Bounds(Card.Lock).xMin, Is.GreaterThanOrEqualTo(Bounds(Card.Box.Name).xMax - Card.LockRoom), "beside the name");
            AssertOnScreen();

            // At the screen's bottom right corner.
            var other = new TestCardSlot(_stage.CreateSlot(960f, 560f)) { Item = new ShownItem(_stage.Ring), CanLock = false };
            Card.Open(other);
            Assert.That(Drawn(Card.Box.Name), Is.EqualTo("Plain ring"));
            Assert.That(Card.Lock.gameObject.activeSelf, Is.False);
            Assert.That(Bounds(Card).xMax, Is.LessThanOrEqualTo(Bounds(other.Rect).xMin), "left of its slot");
            AssertOnScreen();

            Card.Open(new TestCardSlot(_slot.Rect));
            Assert.That(Card.IsOpen, Is.False, "nothing to show");
        }

        /// <summary>All the tooltip doesn't say, and what a right click does; a left click shows the card.</summary>
        [Test]
        public void Card_ShowsEverything_WithRightClickHint_NoClickLine()
        {
            Card.Open(_slot);
            AssertBody(SwordKind, "Max health 4", "Physical attack 8 (6 +2)", "About the Fine sword.", "Price 120", "Right click: equip");

            _slot.Item = new ShownItem(_stage.Sword, _instance, 2, isLocked: true, place: ItemPlace.Inventory);
            Card.Sync();
            AssertBody(SwordKind, "Max health 4", "Physical attack 8 (6 +2)", "About the Fine sword.", "Locked", "Price 120", "Right click: equip");

            Open(new ShownItem(_stage.Ring, place: ItemPlace.Equipment));
            AssertBody("Ring", "Physical attack 10%", "Basic crit chance 0.5%", "About the Plain ring.", "Price 120", "Right click: take off");
            Open(new ShownItem(_stage.Scroll, place: ItemPlace.Inventory));
            AssertBody("Scroll", "About the Scroll.", "Price 120", "Right click: enhance an item");
            Open(new ShownItem(_stage.Potion, place: ItemPlace.Inventory));
            AssertBody("Consumable", "About the Potion.", "Price 120", "Right click: use");
            Open(new ShownItem(_stage.Potion, place: ItemPlace.Stash));
            AssertBody("Consumable", "About the Potion.", "Price 120");
            Open(new ShownItem(_stage.Potion));
            AssertBody("Consumable", "About the Potion.", "Price 120");
        }

        /// <summary>Every shipped weapon's card says both attacks and the speed; a shield's says none of them.</summary>
        [Test]
        public void ShippedWeapons_SayAttacksAndSpeed_ShieldsNone()
        {
            var assets = new ContentAssetIndex(new ShippedContent().LoadCatalog());
            var text = new ItemText(assets, _stage.Ui.Config, _stage.Parts.Facts, new ItemSetText(assets, _stage.Ui.Config, _stage.Parts.Facts), _stage.Parts.SelectedSets, _stage.Parts.KnownRecipes);
            int shields = 0;
            int weapons = 0;
            foreach (var item in new ShippedContent().LoadCatalog().Assets.OfType<ItemAsset>().Where(item => item.Weapon != WeaponType.None))
            {
                var body = new StringBuilder();
                text.WriteBody(body, new ShownItem(new ContentId(item.name)));
                var lines = Regex.Replace(body.ToString(), "<[^>]*>", "").Split('\n');
                bool isWeapon = item.Weapon != WeaponType.Shield;
                weapons += isWeapon ? 1 : 0;
                shields += isWeapon ? 0 : 1;
                Assert.That(lines.Contains($"Attack speed {item.AttackSpeed}%"), Is.EqualTo(isWeapon), item.name);
                Assert.That(lines.Any(line => line.StartsWith("Attack speed")), Is.EqualTo(isWeapon), item.name);
                Assert.That(lines.Any(line => line.StartsWith("Physical attack")), Is.EqualTo(isWeapon), item.name);
                Assert.That(lines.Any(line => line.StartsWith("Magic attack")), Is.EqualTo(isWeapon), item.name);
            }

            Assert.That((weapons > 0, shields > 0), Is.EqualTo((true, true)), "precondition");
        }

        /// <summary>
        /// Decision 18: in the shop the card's last lines say what a right click does there, without counts (the tooltip
        /// has them), the Shift+right click only for an item that stacks; never the inventory's equip or enhance hints. A
        /// dimmed item has none: its "Locked" line, or why the shop doesn't take it. The shop's slots have no padlock.
        /// </summary>
        [Test]
        public void ShopCard_SaysRightClickActions_NoInventoryHints_NoPadlock()
        {
            Assert.That(_stage.Assets.TryGetItem(_stage.Potion, out var potion), Is.True);
            potion!.MaxStack = 20;
            _slot.CanLock = false;

            Open(new ShownItem(_stage.Sword, place: ItemPlace.ShopGood));
            Assert.That(Card.Lock.gameObject.activeSelf, Is.False, "no padlock");
            AssertBody(SwordKind, "Physical attack 6", "About the Fine sword.", "Price 120", "Right click: one to the list");
            Open(new ShownItem(_stage.Potion, place: ItemPlace.ShopGood));
            AssertBody("Consumable", "About the Potion.", "Price 120", "Right click: one to the list", "Shift+right click: a whole stack");
            Open(new ShownItem(_stage.Scroll, place: ItemPlace.ShopGood));
            AssertBody("Scroll", "About the Scroll.", "Price 120", "Right click: one to the list");
            Open(new ShownItem(_stage.Potion, place: ItemPlace.ShopSale));
            AssertBody("Consumable", "About the Potion.", "Price 120", "Right click: to the list");
            Open(new ShownItem(_stage.Potion, place: ItemPlace.ShopLine));
            AssertBody("Consumable", "About the Potion.", "Price 120", "Right click: one back", "Shift+right click: the whole line");
            Open(new ShownItem(_stage.Sword, place: ItemPlace.ShopLine));
            AssertBody(SwordKind, "Physical attack 6", "About the Fine sword.", "Price 120", "Right click: one back");
            Open(new ShownItem(_stage.Potion, place: ItemPlace.ShopSaleLine));
            AssertBody("Consumable", "About the Potion.", "Price 120", "Right click: back");
            Open(new ShownItem(_stage.Sword, isLocked: true, place: ItemPlace.ShopDimmed));
            AssertBody(SwordKind, "Physical attack 6", "About the Fine sword.", "Locked", "Price 120");
            Open(new ShownItem(_stage.Ring, place: ItemPlace.ShopDimmed));
            AssertBody("Ring", "Physical attack 10%", "Basic crit chance 0.5%", "About the Plain ring.", "Price 120", "The shop doesn't buy this.");
            Assert.That(Card.Lock.gameObject.activeSelf, Is.False);
        }

        /// <summary>Design review: a stash item on the Sell tab says what its tooltip says, "all of it", not a whole stack.</summary>
        [Test]
        public void ShopCard_SellStashItem_ShiftHintSaysAllOfIt()
        {
            Assert.That(_stage.Assets.TryGetItem(_stage.Potion, out var potion), Is.True);
            potion!.MaxStack = 20;
            _slot.CanLock = false;

            Open(new ShownItem(_stage.Potion, place: ItemPlace.ShopStashItem));
            AssertBody("Consumable", "About the Potion.", "Price 120", "Right click: one to the list", "Shift+right click: all of it");
            Open(new ShownItem(_stage.Sword, place: ItemPlace.ShopStashItem));
            AssertBody(SwordKind, "Physical attack 6", "About the Fine sword.", "Price 120", "Right click: one to the list");
        }

        /// <summary>A trophy has no use: its kind line says "Trophy" and no right click is offered.</summary>
        [Test]
        public void Card_Trophy_KindLineTrophy_NoRightClickHint()
        {
            Open(new ShownItem(_stage.RatTail, place: ItemPlace.Inventory));

            AssertBody("Trophy", "About the Rat tail.", "Price 120");
            Assert.That(Parsed(), Does.Not.Contain("Right click:"));
        }

        [Test]
        public void Card_BossKey_KindLineInWords_ItsLocation_NoRightClickHint()
        {
            Open(new ShownItem(_stage.DenKey, place: ItemPlace.Inventory));

            Assert.That(Parsed(), Does.StartWith("Boss key\nOpens Old den\n").And.Not.Contain("Right click:"));
        }

        /// <summary>What a consumable gives stands with the stats, before its description.</summary>
        [Test]
        public void Card_RagePotion_WhatItGivesThenDescription()
        {
            Open(new ShownItem(_stage.RagePotion, place: ItemPlace.Inventory));

            AssertBody("Consumable", "Physical attack +30%", "Duration 20 s", "Cooldown 3 s", "About the Rage potion.", "Price 120", "Right click: use");
        }

        /// <summary>
        /// A bow says how its shot goes after its stats, in a skill's lines and colors, from the content's skill (Plan 06 M5), without the damage (Yura, 2026-12-26).
        /// Its cooldown is not said: the holder's shot waits for it at the bow's attack speed, which the stats name.
        /// </summary>
        [Test]
        public void Card_Bow_ItsShotAfterTheStats_NoCooldown()
        {
            Assert.That(_stage.Assets.TryGetItem(_stage.ShortBow, out var bow), Is.True);
            bow!.AttackSpeed = 50;

            Open(new ShownItem(_stage.ShortBow, place: ItemPlace.Inventory));

            AssertBody("Physical bow · Rank 0", "Physical attack 3", "Attack speed 50%", "Range 6", "About the Short bow.", "Price 120", "Right click: equip");
            AssertLineColor("Range 6", _stage.Ui.Config.LineColors.Use);
        }

        /// <summary>
        /// Yura (2026-12-21): each part of the card in its own color, the enhancement and its bonus in one; no rarity word,
        /// no Enhancement line (Yura, 2026-12-21).
        /// </summary>
        [Test]
        public void Card_EachPartInItsColor()
        {
            var config = _stage.Ui.Config;
            _slot.Item = new ShownItem(_stage.Sword, _instance, 2, isLocked: true, place: ItemPlace.Inventory);
            Card.Open(_slot);

            AssertLineColor(SwordKind, config.ItemKindColor);
            AssertLineColor("Max health 4", config.LineColors.Gain);
            AssertLineColor("Physical attack 8 (6 ", config.LineColors.Gain, "Physical attack 8 (6 +2)");
            AssertColor(LineStart("Physical attack 8 (6 +2)") + "Physical attack 8 (6 ".Length, "+2".Length, config.EnhancementColor, "the enhancement's part");
            AssertColor(LineStart("Physical attack 8 (6 +2)") + "Physical attack 8 (6 +2".Length, 1, config.LineColors.Gain, "the bracket");
            AssertLineColor("About the Fine sword.", config.DescriptionColor);
            Assert.That(Parsed(), Does.Not.Contain("Enhancement"), "no enhancement line");
            AssertLineColor("Locked", config.WarningColor);
            AssertLineColor("Price 120", config.PriceColor);
            AssertLineColor("Right click: equip", config.HintColor);

            Open(new ShownItem(_stage.RagePotion, place: ItemPlace.Inventory));
            AssertLineColor("Physical attack +30%", config.LineColors.Gain);
            AssertLineColor("Duration 20 s", config.LineColors.Duration);
            AssertLineColor("Cooldown 3 s", config.LineColors.Cooldown);
            AssertLineColor("Consumable", config.ItemKindColor);
            _slot.CanLock = false;
            Open(new ShownItem(_stage.Sword, place: ItemPlace.ShopGood));
            AssertLineColor("Right click: one to the list", config.HintColor);
            Open(new ShownItem(_stage.Ring, place: ItemPlace.ShopDimmed));
            AssertLineColor("The shop doesn't buy this.", config.WarningColor);
        }

        /// <summary>
        /// Yura (2026-12-21): an item's stat says its total without "+" ("Physical attack 9"), a negative one with its "-";
        /// the brackets keep "base +enhancement".
        /// </summary>
        [Test]
        public void Card_StatTotals_NoPlus_NegativeKeepsMinus()
        {
            Assert.That(_stage.Assets.TryGetItem(_stage.Sword, out var sword), Is.True);
            sword!.Modifiers.Add(new StatModifierEntry { Stat = StatType.Defense, Flat = -2 });

            Open(new ShownItem(_stage.Sword, _instance, 3, place: ItemPlace.Inventory));
            Assert.That(Parsed().Split('\n'), Does.Contain("Physical attack 9 (6 +3)").And.Contain("Physical defense -2"));

            Open(new ShownItem(_stage.SwiftRing, place: ItemPlace.Inventory));
            Assert.That(Parsed().Split('\n'), Does.Contain("Attack speed 10%").And.Contain("Attack speed 10% of total"), "no enhancement: no brackets");
            Open(new ShownItem(_stage.SwiftRing, _instance, 1, place: ItemPlace.Inventory));
            Assert.That(Parsed().Split('\n'), Does.Contain("Attack speed 15% of total (10% +5%)"));
            AssertColor(LineStart("Attack speed 15% of total (10% +5%)") + "Attack speed 15% of total (10% ".Length, "+5%".Length, _stage.Ui.Config.EnhancementColor, "a percent's enhancement");
        }

        /// <summary>The card is wider than a tooltip: every shipped item's kind line fits on one of its lines.</summary>
        [Test]
        public void Card_KindLine_EveryShippedItemFitsOneLine()
        {
            var config = _stage.Ui.Config;
            Assert.That(config.ItemCardTextWidth, Is.GreaterThan(config.TooltipTextWidth));
            var shipped = new ContentAssetIndex(new ShippedContent().LoadCatalog());
            var text = new ItemText(shipped, config, _stage.Parts.Facts, new ItemSetText(shipped, config, _stage.Parts.Facts), _stage.Parts.SelectedSets, _stage.Parts.KnownRecipes);
            var body = Card.Box.Description;
            float margins = body.margin.x + body.margin.z;
            int items = 0;
            foreach (var item in new ShippedContent().LoadCatalog().Assets.OfType<ItemAsset>())
            {
                string line = text.KindLineOf(new ContentId(item.name));
                float width = body.GetPreferredValues(line, float.PositiveInfinity, float.PositiveInfinity).x + margins;
                Assert.That(width + 4f, Is.LessThanOrEqualTo(config.ItemCardTextWidth), $"{item.name}: {line}");
                items++;
            }

            Assert.That(items, Is.GreaterThan(0), "precondition");
        }

        /// <summary>The content's text is never read as markup.</summary>
        [Test]
        public void Card_DescriptionWithAngleBrackets_ShownAsWritten()
        {
            const string Written = "Hits <b>hard</b> <color=red>2 < 3</color> <br>";
            Assert.That(_stage.Assets.TryGetItem(_stage.Sword, out var sword), Is.True);
            sword!.Description = Written;

            Card.Open(_slot);

            Assert.That(Parsed(), Does.Contain("\n" + Written + "\n"));
        }

        /// <summary>Yura (2026-12-21): the name is always in one color, whatever the rarity, apart from the slot's background.</summary>
        [Test]
        public void Name_AlwaysItemNameColor_SlotBackgroundUnchanged()
        {
            var config = _stage.Ui.Config;
            Open(new ShownItem(_stage.Ring, place: ItemPlace.Inventory));
            Assert.That(Card.Box.Name.color, Is.EqualTo(config.ItemNameColor));
            Open(new ShownItem(_stage.Sword, place: ItemPlace.Inventory));
            Assert.That(Card.Box.Name.color, Is.EqualTo(config.ItemNameColor), "a rare one's too");

            _stage.Parts.ItemTooltip.Show(_slot.Rect, _slot.Rect, new ShownItem(_stage.Sword));
            Assert.That(_stage.Parts.Tooltip.Name.color, Is.EqualTo(config.ItemNameColor), "the tooltip's too");
            Assert.That(_stage.Parts.Looks.BackOf(default, _stage.Ring), Is.EqualTo(config.RarityColors[0]));
            Assert.That(_stage.Parts.Looks.BackOf(default, _stage.Sword), Is.EqualTo(config.RarityColors[(int)ItemRarity.Rare / 10]));
        }

        [Test]
        public void UiConfig_EveryRarityHasANameColor()
        {
            var config = AssetDatabase.LoadAssetAtPath<UiConfig>(UiStage.ConfigPath);
            foreach (ItemRarity rarity in Enum.GetValues(typeof(ItemRarity)))
            {
                Assert.That(config.NameColorOf(rarity).a, Is.EqualTo(1f), rarity.ToString());
            }

            Assert.That(config.RarityNameColors, Has.Length.EqualTo(Enum.GetValues(typeof(ItemRarity)).Length));
            Assert.That(config.NameColorOf(ItemRarity.Common), Is.EqualTo(config.TitleColor));
            Assert.That(config.DescriptionColor.a, Is.EqualTo(1f));
        }

        /// <summary>
        /// Yura (2026-12-21): the card's parts each in a color of its own, all opaque, far enough apart to tell (review:
        /// RGB distance), the price apart from the rarities' name colors too.
        /// </summary>
        [Test]
        public void UiConfig_CardColors_OpaqueAndApart()
        {
            const float Apart = 0.15f;
            var config = AssetDatabase.LoadAssetAtPath<UiConfig>(UiStage.ConfigPath);
            var colors = new (string Name, Color Color)[]
            {
                (nameof(config.ItemNameColor), config.ItemNameColor), (nameof(config.ItemKindColor), config.ItemKindColor),
                (nameof(config.EnhancementColor), config.EnhancementColor), (nameof(config.LineColors.Gain), config.LineColors.Gain),
                (nameof(config.DescriptionColor), config.DescriptionColor), (nameof(config.PriceColor), config.PriceColor),
                (nameof(config.HintColor), config.HintColor), (nameof(config.SetLitColor), config.SetLitColor),
                (nameof(config.SetDimColor), config.SetDimColor), (nameof(config.WarningColor), config.WarningColor),
                (nameof(config.LineColors.Duration), config.LineColors.Duration), (nameof(config.LineColors.Use), config.LineColors.Use),
                (nameof(config.LineColors.Cooldown), config.LineColors.Cooldown),
            };

            Assert.That(colors.Select(color => color.Color.a), Has.All.EqualTo(1f));
            for (int i = 0; i < colors.Length; i++)
            {
                for (int j = i + 1; j < colors.Length; j++)
                {
                    Assert.That(Distance(colors[i].Color, colors[j].Color), Is.GreaterThanOrEqualTo(Apart), $"{colors[i].Name} and {colors[j].Name}");
                }
            }

            foreach (var rarity in config.RarityNameColors)
            {
                Assert.That(Distance(config.PriceColor, rarity), Is.GreaterThanOrEqualTo(Apart), $"the price and {rarity}");
            }
        }

        /// <summary>While the card shows, its slot's own tooltip doesn't; another's does.</summary>
        [Test]
        public void Card_KeepsItsSlotsTooltipAway()
        {
            var tooltips = _stage.Parts.ItemTooltip;
            tooltips.Show(_slot.Rect, _slot.Rect, _slot.Item);
            Card.Open(_slot);
            Assert.That(_stage.Parts.Tooltip.gameObject.activeSelf, Is.False);
            tooltips.Show(_slot.Rect, _slot.Rect, _slot.Item);
            Assert.That(_stage.Parts.Tooltip.gameObject.activeSelf, Is.False);
            var other = _stage.CreateSlot(300f, 300f);
            tooltips.Show(other, other, _slot.Item);
            Assert.That(_stage.Parts.Tooltip.gameObject.activeSelf, Is.True);

            tooltips.Show(_slot.Rect, _slot.Rect, _slot.Item);
            Card.TryClose();
            Assert.That(_stage.Parts.Tooltip.gameObject.activeSelf, Is.True, "back under the resting pointer");
            Assert.That(_stage.Parts.Tooltip.Hovered, Is.SameAs(_slot.Rect));

            Card.Open(_slot);
            _stage.Parts.Tooltip.Hide();
            Card.TryClose();
            Assert.That(_stage.Parts.Tooltip.gameObject.activeSelf, Is.False, "the pointer left");

            tooltips.Show(_slot.Rect, _slot.Rect, _slot.Item);
            Card.Open(_slot);
            _slot.Rect.gameObject.SetActive(false);
            Card.Sync();
            Assert.That(_stage.Parts.Tooltip.gameObject.activeSelf, Is.False, "its slot is gone");
        }

        [Test]
        public void Card_PadlockTakesItsRoomOnce()
        {
            Card.Open(_slot);
            float locked = Card.Box.NameWidth.preferredWidth;
            _slot.CanLock = false;
            Card.Open(_slot);

            Assert.That(locked - Card.Box.NameWidth.preferredWidth, Is.EqualTo(Card.LockRoom).Within(1f));
        }

        [TestCase(800f, 600f, 1f)]
        [TestCase(1000f, 600f, 2f)]
        public void Card_ClosesWhenTheScreenChanges(float width, float height, float scale)
        {
            Card.Open(_slot);
            Card.Sync();
            Assert.That(Card.IsOpen, Is.True, "precondition");

            var canvas = (RectTransform)_stage.Ui.Canvas.transform;
            canvas.sizeDelta = new Vector2(width, height);
            canvas.localScale = Vector3.one * scale;
            Card.Sync();

            Assert.That(Card.IsOpen, Is.False);
        }

        [Test]
        public void Card_ClosesOnOutsideClickEscWindowClose_OutsideClickStillWorks()
        {
            Card.Open(_slot);
            Card.OnPressed(Card.Lock.gameObject);
            Card.OnPressed(Card.Box.Name.gameObject);
            Assert.That(Card.IsOpen, Is.True, "a press on the card");

            Card.OnPressed(_slot.Rect.gameObject);
            Assert.That(Card.IsOpen, Is.True, "a press on its slot: the click toggles it");
            Card.Toggle(_slot);
            Assert.That(Card.IsOpen, Is.False);
            Assert.That(Card.gameObject.activeSelf, Is.False);
            Card.Toggle(_slot);
            Assert.That(Card.IsOpen, Is.True);
            Card.OnPressed(Card.transform.parent.gameObject);
            Assert.That(Card.IsOpen, Is.False, "a press elsewhere");
            Card.Open(_slot);
            Card.OnPressed(null);
            Assert.That(Card.IsOpen, Is.False, "a press on the world");

            Card.Open(_slot);
            Assert.That(Card.TryClose(), Is.True, "Esc");
            Assert.That(Card.TryClose(), Is.False);

            Card.Open(_slot);
            _slot.Rect.gameObject.SetActive(false);
            Card.Sync();
            Assert.That(Card.IsOpen, Is.False, "its window hides it");
            _slot.Rect.gameObject.SetActive(true);
            Card.Open(_slot);
            Object.DestroyImmediate(_slot.Rect.gameObject);
            Card.Sync();
            Assert.That(Card.IsOpen, Is.False, "its window closed");
            Assert.That(_slot.Toggles, Is.Zero);
        }

        /// <summary>A gliding camera carries the canvas, and the slot's place on it wavers by float error (issue 142).</summary>
        [TestCase(0.02f, true)]
        [TestCase(1f, false)]
        public void Card_SlotWavers_StaysOpen_SlotMoves_Closes(float moved, bool isOpen)
        {
            Card.Open(_slot);

            _slot.Rect.anchoredPosition += new Vector2(moved, -moved);
            Card.Sync();

            Assert.That(Card.IsOpen, Is.EqualTo(isOpen));
        }

        [Test]
        public void Card_SlotChangedWhileOpen_ClosesSendsNothing()
        {
            Card.Open(_slot);
            ClickLock();
            Assert.That(_slot.Toggles, Is.EqualTo(1));
            _slot.Item = new ShownItem(_stage.Sword, _instance, 3, isLocked: true);
            Card.Sync();
            Assert.That(Card.IsOpen, Is.True, "the same item");
            Assert.That(Drawn(Card.Box.Name), Is.EqualTo("+3 Fine sword"));
            Assert.That(Card.Lock.Control.image.sprite.name, Is.EqualTo("lock_closed"));

            // Clicked in the frame it changed.
            _slot.Item = new ShownItem(_stage.Sword);
            ClickLock();
            Assert.That(_slot.Toggles, Is.EqualTo(1));
            Assert.That(Card.IsOpen, Is.False);

            Card.Open(_slot);
            _slot.Item = default;
            Card.Sync();
            Assert.That(Card.IsOpen, Is.False, "emptied");
        }

        /// <summary>Yura's reference (2026-12-20): an enhanced item's +N stands before its name, on the card and in a list row.</summary>
        [Test]
        public void Name_EnhancedPrefix()
        {
            var item = new ShownItem(_stage.Sword, _instance, 3, place: ItemPlace.Inventory);
            Open(item);

            Assert.That(Drawn(Card.Box.Name), Is.EqualTo("+3 Fine sword"));
            Assert.That(_stage.Parts.ItemText.AppendName(new StringBuilder(), item).ToString(), Is.EqualTo("+3 Fine sword"), "a list row's");
            Assert.That(_stage.Parts.ItemText.NameOf(new ShownItem(_stage.Sword)), Is.EqualTo("Fine sword"), "not enhanced");
        }

        /// <summary>Yura (2026-12-21): the +N before the name in the enhancement's color, the name in the name's color.</summary>
        [Test]
        public void Name_PlusNInEnhancementColor_NameInItemNameColor()
        {
            var config = _stage.Ui.Config;
            Open(new ShownItem(_stage.Sword, _instance, 3, place: ItemPlace.Inventory));

            Assert.That(Drawn(Card.Box.Name), Is.EqualTo("+3 Fine sword"));
            var characters = Card.Box.Name.textInfo.characterInfo;
            Assert.That((characters[0].color, characters[1].color), Is.EqualTo(((Color32)config.EnhancementColor, (Color32)config.EnhancementColor)), "+3");
            Assert.That((characters[3].color, characters[12].color), Is.EqualTo(((Color32)config.ItemNameColor, (Color32)config.ItemNameColor)), "Fine sword");

            var other = _stage.CreateSlot(300f, 300f);
            _stage.Parts.ItemTooltip.Show(other, other, new ShownItem(_stage.Sword, _instance, 3));
            var tooltip = _stage.Parts.Tooltip;
            Assert.That(Drawn(tooltip.Name), Is.EqualTo("+3 Fine sword"));
            Assert.That(tooltip.Name.textInfo.characterInfo[0].color, Is.EqualTo((Color32)config.EnhancementColor), "the tooltip's too");
        }

        /// <summary>The name text reads markup now (the +N's color); a name, the content's or a player's, is still shown as written.</summary>
        [TestCase("Hits <b>hard</b> <color=red>2 < 3</color>")]
        [TestCase("Odd</noparse><b>name")]
        [TestCase("Odd</NOPARSE> </noparse></noparse>")]
        [TestCase("Odd</noparse ><b>x")]
        [TestCase("Odd</noparse=1><b>x")]
        [TestCase("Odd</NOPARSE x>y")]
        public void Name_WithMarkup_ShownAsWritten(string name)
        {
            Assert.That(_stage.Assets.TryGetItem(_stage.Sword, out var sword), Is.True);
            sword!.DisplayName = name;

            Open(new ShownItem(_stage.Sword, _instance, 3, place: ItemPlace.Inventory));
            Assert.That(Drawn(Card.Box.Name), Is.EqualTo("+3 " + name));

            var other = _stage.CreateSlot(300f, 300f);
            var tooltip = _stage.Parts.Tooltip;
            tooltip.Show(other, other, name, "A skill.");
            Assert.That(Drawn(tooltip.Name), Is.EqualTo(name), "another tooltip's name");
            tooltip.Show(other, other, "Slash", "A skill.");
            Assert.That(tooltip.Name.text, Is.EqualTo("Slash"), "a plain name stays plain");
        }

        /// <summary>
        /// The kind line wraps before a dot, never after one: each later part keeps its dot (review, Plan 06 M2 Task 6).
        /// </summary>
        [Test]
        public void Card_KindLine_WrapsBeforeADot()
        {
            Open(new ShownItem(_stage.Sword, place: ItemPlace.Inventory));
            // Wide enough for the first two parts and the next dot, not for the next part: a plain line would end with the dot.
            var body = Card.Box.Description;
            // Measuring a string (GetPreferredValues(string, …)) writes that string into the text's own arrays, so the card's
            // text is kept before and set back after, empty first so the setter doesn't skip it as unchanged.
            string written = body.text;
            float width = body.GetPreferredValues("One-handed sword ·", float.PositiveInfinity, float.PositiveInfinity).x + 1f;
            body.rectTransform.sizeDelta = new Vector2(width, 1000f);
            body.text = string.Empty;
            body.text = written;
            body.ForceMeshUpdate();
            Assert.That((LineText(body, 0), LineText(body, 1)), Is.EqualTo(("One-handed sword", "· Rank 2")));
            var config = _stage.Ui.Config;
            string kind = default(ColorTag).Of(config.ItemKindColor);
            Assert.That(body.text, Does.StartWith($"{kind}One-handed sword <nobr>· Rank 2</nobr></color>\n"), "each later part kept whole with its dot");
        }

        /// <summary>
        /// Yura (2026-12-21): the card's name line has no type at its right (its kind line names it), so the name has the
        /// line and, with the padlock, leaves only its room; the hover tooltip, with no kind line, keeps its short type.
        /// </summary>
        [Test]
        public void Card_NoTypeAtRight_TooltipKeepsIt()
        {
            Card.Open(_slot);
            Assert.That(Card.Box.Type.text, Is.Empty);
            Assert.That(Card.Box.Type.gameObject.activeSelf, Is.False);
            Assert.That(Card.Box.Name.margin.z, Is.EqualTo(Card.LockRoom).Within(0.5f), "the name leaves the padlock's room only");
            Open(new ShownItem(_stage.ClothArmor, place: ItemPlace.Inventory));
            Assert.That(Card.Box.Type.text, Is.Empty);
            Open(new ShownItem(_stage.LeatherCap, place: ItemPlace.Inventory));
            Assert.That(Card.Box.Type.text, Is.Empty);

            var other = _stage.CreateSlot(300f, 300f);
            _stage.Parts.ItemTooltip.Show(other, other, new ShownItem(_stage.Sword));
            var tooltip = _stage.Parts.Tooltip;
            Assert.That(tooltip.Type.text, Is.EqualTo("Sword"));
            AssertTypeAtRight(tooltip, 0f);
            _stage.Parts.ItemTooltip.Show(other, other, new ShownItem(_stage.ClothArmor));
            Assert.That(tooltip.Type.text, Is.EqualTo("Robe"));
            tooltip.Show(other, other, "Slash", "A skill.");
            Assert.That(tooltip.Type.gameObject.activeSelf, Is.False, "another tooltip has none");
            Assert.That(tooltip.Name.margin.z, Is.Zero);
        }

        /// <summary>Yura (2026-12-21): the kind line names what the item is in one phrase, then its rank.</summary>
        [Test]
        public void KindLine_NamesTheWeaponOrArmorType()
        {
            var cases = new (string Key, EquipmentType Equipment, WeaponType Weapon, ArmorType Armor, string Line)[]
            {
                ("fine_sword", EquipmentType.OneHandedWeapon, WeaponType.OneHandedSword, ArmorType.None, "One-handed sword · Rank 2"),
                ("fine_sword", EquipmentType.TwoHandedWeapon, WeaponType.TwoHandedAxe, ArmorType.None, "Two-handed axe · Rank 2"),
                ("fine_sword", EquipmentType.Shield, WeaponType.Shield, ArmorType.None, "Shield · Rank 2"),
                ("fine_sword", EquipmentType.TwoHandedWeapon, WeaponType.MagicBow, ArmorType.None, "Magic bow · Rank 2"),
                ("leather_cap", EquipmentType.Helmet, WeaponType.None, ArmorType.Light, "Light helmet · Rank 0"),
                ("cloth_armor", EquipmentType.Armor, WeaponType.None, ArmorType.Robe, "Robe armor · Rank 0"),
                ("cloth_armor", EquipmentType.Armor, WeaponType.None, ArmorType.Heavy, "Heavy armor · Rank 0"),
                ("cloth_gloves", EquipmentType.Gloves, WeaponType.None, ArmorType.Robe, "Robe gloves · Rank 0"),
                ("cloth_gloves", EquipmentType.Gloves, WeaponType.None, ArmorType.None, "Gloves for any armor · Rank 0"),
                ("cloth_boots", EquipmentType.Boots, WeaponType.None, ArmorType.None, "Boots for any armor · Rank 0"),
                ("leather_cap", EquipmentType.Helmet, WeaponType.None, ArmorType.None, "Helmet · Rank 0"),
                ("cloth_armor", EquipmentType.Cloak, WeaponType.None, ArmorType.None, "Cloak · Rank 0"),
                ("plain_ring", EquipmentType.Ring, WeaponType.None, ArmorType.None, "Ring"),
                ("potion", EquipmentType.None, WeaponType.None, ArmorType.None, "Consumable"),
            };
            foreach (var kind in cases)
            {
                Assert.That(_stage.Assets.TryGetItem(new ContentId(kind.Key), out var asset), Is.True);
                asset!.Equipment = kind.Equipment;
                asset.Weapon = kind.Weapon;
                asset.Armor = kind.Armor;
                var text = new ItemText(_stage.Assets, _stage.Ui.Config, _stage.Parts.Facts, new ItemSetText(_stage.Assets, _stage.Ui.Config, _stage.Parts.Facts), _stage.Parts.SelectedSets, _stage.Parts.KnownRecipes);

                Assert.That(Regex.Replace(text.KindLineOf(new ContentId(kind.Key)), "<[^>]*>", ""), Is.EqualTo(kind.Line));
            }
        }

        /// <summary>Yura's reference: a stat the enhancement changed says its base and the enhancement's part in brackets.</summary>
        [Test]
        public void Card_EnhancedStat_ShowsBaseAndEnhancement()
        {
            Open(new ShownItem(_stage.Sword, _instance, 3, place: ItemPlace.Inventory));
            Assert.That(Parsed().Split('\n'), Does.Contain("Physical attack 9 (6 +3)").And.Contain("Max health 6"), "a stat only the enhancement gives has no brackets");

            Open(new ShownItem(_stage.Sword, place: ItemPlace.Inventory));
            Assert.That(Parsed().Split('\n'), Does.Contain("Physical attack 6"), "not enhanced: no brackets");
            Assert.That(Parsed(), Does.Not.Contain("Max health"));
        }

        /// <summary>
        /// Yura's reference (answer 10): an armor piece of a set lists the set's pieces, those its owner wears bright, and its
        /// steps, those reached bright (UiConfig's set colors); the count is its owner's.
        /// </summary>
        [Test]
        public void Card_SetBlock_WornPiecesAndReachedSteps()
        {
            var config = _stage.Ui.Config;
            var worn = _stage.WornSetsOf(_stage.Wear("cloth_hood", "cloth_armor"));

            Open(new ShownItem(_stage.ClothArmor, place: ItemPlace.Inventory, sets: worn));

            AssertBody(
                "Robe armor · Rank 0", "Max health 5", "Physical defense 1",
                "Cloth set (2/4)", "  Cloth hood", "  Cloth armor", "  Cloth gloves", "  Cloth boots",
                "2 pieces: Physical defense +1", "4 pieces: Magic defense +1, Max health +10",
                "About the Cloth armor.", "Price 120", "Right click: equip");
            AssertLineColor("Cloth set (2/4)", config.TextColor);
            AssertLineColor("  Cloth hood", config.SetLitColor);
            AssertLineColor("  Cloth armor", config.SetLitColor);
            AssertLineColor("  Cloth gloves", config.SetDimColor);
            AssertLineColor("  Cloth boots", config.SetDimColor);
            AssertLineColor("2 pieces: Physical defense +1", config.SetLitColor);
            AssertLineColor("4 pieces: Magic defense +1, Max health +10", config.SetDimColor);
            AssertLineColor("Price 120", config.PriceColor);

            var all = _stage.WornSetsOf(_stage.Wear("cloth_hood", "cloth_armor", "cloth_gloves", "cloth_boots"));
            _slot.Item = new ShownItem(_stage.ClothArmor, place: ItemPlace.Equipment, sets: all);
            Card.Sync();
            Assert.That(Parsed(), Does.Contain("Cloth set (4/4)"), "it follows its owner's gear");
            AssertLineColor("  Cloth boots", config.SetLitColor);
            AssertLineColor("4 pieces: Magic defense +1, Max health +10", config.SetLitColor);
        }

        /// <summary>
        /// Gloves in several sets show one, the set that gives its bonuses: its four pieces a line each, the worn ones bright, as
        /// many as the count says.
        /// </summary>
        [TestCase("greywatch_hood", "greywatch_robe", "Greywatch robe set (4/4)", "  Greywatch hood", "  Greywatch robe", true)]
        [TestCase("greywatch_helmet", "greywatch_armor", "Greywatch armor set (4/4)", "  Greywatch helmet", "  Greywatch armor", true)]
        [TestCase("greywatch_cap", "greywatch_robe", "Greywatch robe set (3/4)", "  Greywatch hood", "  Greywatch robe", false)]
        public void SetBlock_SharedGloves_TheSetThatGivesItsBonuses(string wornHelmet, string wornArmor, string header, string helmet, string armor, bool isWhole)
        {
            using var sim = new SimTestWorld(new ShippedContent().Create(), decisions: false);

            DrawSetBlock(sim, "greywatch_gloves", WearGreywatch(sim, wornHelmet, wornArmor));

            var lit = _stage.Ui.Config.SetLitColor;
            Assert.That(Parsed().Split('\n').Take(5), Is.EqualTo(new[] { header, helmet, armor, "  Greywatch gloves", "  Greywatch boots" }));
            AssertLineColor(helmet, isWhole ? lit : _stage.Ui.Config.SetDimColor);
            AssertLineColor(armor, lit);
            AssertLineColor("  Greywatch gloves", lit);
            AssertLineColor("  Greywatch boots", lit);
            AssertLineColor("2 pieces: Physical defense +12", lit);
        }

        /// <summary>A set that shares its worn pieces with the one that gives the bonus lights the step its count reaches too: the bonus works, whichever gives it.</summary>
        [Test]
        public void SetBlock_AnotherSetGivesTheBonus_ReachedStepLit()
        {
            using var sim = new SimTestWorld(new ShippedContent().Create(), decisions: false);

            DrawSetBlock(sim, "greywatch_cap", WearGreywatch(sim, "greywatch_cap", "greywatch_robe"));

            var config = _stage.Ui.Config;
            Assert.That(Parsed(), Does.StartWith("Greywatch leathers set (3/4)\n"));
            AssertLineColor("  Greywatch cap", config.SetLitColor);
            AssertLineColor("  Greywatch leathers", config.SetDimColor);
            AssertLineColor("  Greywatch gloves", config.SetLitColor);
            AssertLineColor("  Greywatch boots", config.SetLitColor);
            AssertLineColor("2 pieces: Physical defense +12", config.SetLitColor);
            AssertLineColor(Parsed().Split('\n').Single(line => line.StartsWith("4 pieces: ", StringComparison.Ordinal)), config.SetDimColor);
        }

        /// <summary>On no one, gloves in several sets show the first, the robe's.</summary>
        [Test]
        public void SetBlock_SharedGloves_NoWearer_TheRobesSet()
        {
            using var sim = new SimTestWorld(new ShippedContent().Create(), decisions: false);

            DrawSetBlock(sim, "greywatch_gloves", default);

            Assert.That(Parsed(), Does.StartWith("Greywatch robe set (0/4)\n  Greywatch hood\n"));
            AssertLineColor("  Greywatch gloves", _stage.Ui.Config.SetDimColor);
        }

        /// <summary>Another body armor on the selected character changes the set a stash's gloves show, though no set's piece is worn.</summary>
        [Test]
        public void Card_SharedStashGloves_FollowTheSelectedCharactersBodyArmor()
        {
            using var sim = new SimTestWorld(new ShippedContent().Create(), decisions: false);
            using var ui = new UiStage(sim.World);
            var parts = new UiParts(ui, new ContentAssetIndex(new ShippedContent().LoadCatalog()), new Controls());
            var slot = new GameObject("Slot", typeof(RectTransform));
            slot.transform.SetParent(ui.Canvas.transform, false);
            int armor = default(EquipmentLayout).SlotOf(EquipmentSlotKind.Armor);
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "battered_cuirass", armor);
            sim.Tick();
            Assert.That(parts.Selection.TrySelect(hero), Is.True, "precondition");
            parts.SelectedSets.Read();

            parts.Card.Open(new TestCardSlot((RectTransform)slot.transform) { Item = new ShownItem(new ContentId("greywatch_gloves"), place: ItemPlace.Stash) });
            Assert.That(parts.Card.Box.Description.text, Does.Contain("Greywatch armor set"));

            sim.Equip(hero, "leather_armor", armor);
            parts.SelectedSets.Read();
            parts.Card.Sync();
            Assert.That(parts.Card.Box.Description.text, Does.Contain("Greywatch leathers set"));
        }

        /// <summary>The card of every shipped set's piece is no taller than the canvas of a full HD screen.</summary>
        [Test]
        public void Card_EveryShippedSetPiece_FitsTheCanvas()
        {
            var screen = new Vector2(960f, 540f);
            using var sim = new SimTestWorld(new ShippedContent().Create(), decisions: false);
            using var ui = new UiStage(sim.World);
            var canvas = (RectTransform)ui.Canvas.transform;
            canvas.sizeDelta = screen;
            var card = new UiParts(ui, new ContentAssetIndex(new ShippedContent().LoadCatalog()), new Controls()).Card;
            var slot = new GameObject("Slot", typeof(RectTransform));
            slot.transform.SetParent(canvas, false);

            ref var content = ref sim.GetSingleton<ContentDatabase>().Blob.Value;
            for (int i = 0; i < content.Sets.Length; i++)
            {
                for (int piece = 0; piece < content.Sets[i].ItemIds.Length; piece++)
                {
                    var item = content.Sets[i].ItemIds[piece];
                    card.Open(new TestCardSlot((RectTransform)slot.transform) { Item = new ShownItem(item, place: ItemPlace.Inventory) });
                    Assert.That(card.IsOpen, Is.True, item.ToString());
                    Assert.That(((RectTransform)card.transform).rect.height, Is.LessThanOrEqualTo(screen.y), item.ToString());
                }
            }
        }

        /// <summary>A set step's line wraps between its modifiers, never inside one (Task 8 review: "Max" / "health +10").</summary>
        [Test]
        public void Card_SetStep_WrapsBetweenModifiers()
        {
            Open(new ShownItem(_stage.ClothArmor, place: ItemPlace.Inventory));
            var body = Card.Box.Description;
            // Narrow enough that the four pieces' step can't stand on one line.
            string written = body.text;
            float width = body.GetPreferredValues("4 pieces: Magic defense +1, Max", float.PositiveInfinity, float.PositiveInfinity).x + 1f;
            body.rectTransform.sizeDelta = new Vector2(width, 1000f);
            body.text = string.Empty;
            body.text = written;
            body.ForceMeshUpdate();

            var lines = Enumerable.Range(0, body.textInfo.lineCount).Select(line => LineText(body, line)).ToList();
            Assert.That(lines, Does.Contain("4 pieces: Magic defense +1,").And.Contain("Max health +10"), string.Join(" | ", lines));
        }

        /// <summary>An item of no one's (a stash's, a shop's) counts the selected character's pieces, and follows them.</summary>
        [Test]
        public void Card_StashItem_CountsSelectedCharactersPieces()
        {
            var hero = _stage.Wear("cloth_hood", "cloth_armor", "cloth_gloves");
            _stage.Sim.Tick();
            Assert.That(_stage.Parts.Selection.TrySelect(hero), Is.True, "precondition");
            _stage.Parts.SelectedSets.Read();
            _slot.CanLock = false;

            Open(new ShownItem(_stage.ClothArmor, place: ItemPlace.Stash));
            Assert.That(Parsed(), Does.Contain("Cloth set (3/4)"));

            _stage.Sim.Equip(hero, "cloth_boots", default(EquipmentLayout).SlotOf(EquipmentSlotKind.Boots));
            _stage.Parts.SelectedSets.Read();
            Card.Sync();
            Assert.That(Parsed(), Does.Contain("Cloth set (4/4)"), "the selected character's gear changed");
        }

        /// <summary>An item of no set has no set block; a set's item without a wearer counts none worn.</summary>
        [Test]
        public void Card_NoSet_NoSetBlock()
        {
            Open(new ShownItem(_stage.LeatherCap, place: ItemPlace.Inventory, sets: _stage.WornSetsOf(_stage.Wear("cloth_hood", "cloth_armor"))));
            Assert.That(Parsed(), Does.Not.Contain("set").And.Not.Contain("pieces:"));

            Open(new ShownItem(_stage.ClothArmor, place: ItemPlace.Stash));
            Assert.That(Parsed(), Does.Contain("Cloth set (0/4)"), "no one selected");
            AssertLineColor("  Cloth hood", _stage.Ui.Config.SetDimColor);
        }

        [Test]
        public void UiConfig_SetColors_Opaque_LitApartFromDim()
        {
            var config = AssetDatabase.LoadAssetAtPath<UiConfig>(UiStage.ConfigPath);

            Assert.That((config.SetLitColor.a, config.SetDimColor.a), Is.EqualTo((1f, 1f)));
            Assert.That(config.SetLitColor, Is.Not.EqualTo(config.SetDimColor));
        }

        /// <summary>The sets of a hired warrior in this helmet and armor and the Greywatch gloves and boots.</summary>
        private WornSets WearGreywatch(SimTestWorld sim, string helmet, string armor)
        {
            var layout = default(EquipmentLayout);
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, helmet, layout.SlotOf(EquipmentSlotKind.Helmet));
            sim.Equip(hero, armor, layout.SlotOf(EquipmentSlotKind.Armor));
            sim.Equip(hero, "greywatch_gloves", layout.SlotOf(EquipmentSlotKind.Gloves));
            sim.Equip(hero, "greywatch_boots", layout.SlotOf(EquipmentSlotKind.Boots));
            ref var content = ref sim.GetSingleton<ContentDatabase>().Blob.Value;
            return new WornSets(sim.EntityManager.GetBuffer<EquipmentSlot>(hero, true), ref content);
        }

        /// <summary>Draws a shipped piece's set block by the card's own text, which the color checks read.</summary>
        private void DrawSetBlock(SimTestWorld sim, string item, in WornSets worn)
        {
            var assets = new ContentAssetIndex(new ShippedContent().LoadCatalog());
            var facts = new ContentFacts(sim.World, _stage.Ui.Config, assets);
            facts.Read();
            var block = new StringBuilder();
            new ItemSetText(assets, _stage.Ui.Config, facts).AppendBlock(block, new ContentId(item), worn);
            Card.Open(_slot);
            Card.Box.Description.text = block.ToString();
        }

        private void Open(in ShownItem item)
        {
            _slot.Item = item;
            Card.Open(_slot);
        }

        /// <summary>A drawn line's characters, from its first to its last visible one.</summary>
        private string LineText(TMP_Text text, int line)
        {
            var info = text.textInfo;
            var drawn = new StringBuilder();
            for (int i = info.lineInfo[line].firstCharacterIndex; i <= info.lineInfo[line].lastVisibleCharacterIndex; i++)
            {
                drawn.Append(info.characterInfo[i].character);
            }

            return drawn.ToString();
        }

        /// <summary>The body as it reads, the markup gone.</summary>
        private string Parsed()
        {
            Card.Box.Description.ForceMeshUpdate();
            return Card.Box.Description.GetParsedText();
        }

        private void AssertBody(params string[] lines)
        {
            Assert.That(Parsed(), Is.EqualTo(string.Join("\n", lines)));
        }

        private float Distance(Color a, Color b)
        {
            return Vector3.Distance(new Vector3(a.r, a.g, a.b), new Vector3(b.r, b.g, b.b));
        }

        /// <summary>A text as it is drawn, its markup gone.</summary>
        private string Drawn(TMP_Text text)
        {
            return default(DrawnText).Of(text);
        }

        /// <summary>A whole line of the body, its first and last characters, is in a color.</summary>
        private void AssertLineColor(string line, Color color)
        {
            AssertLineColor(line, color, line);
        }

        /// <summary>A line's start, <paramref name="part"/> of the <paramref name="whole"/> line, its first and last visible characters, is in a color.</summary>
        private void AssertLineColor(string part, Color color, string whole)
        {
            int start = LineStart(whole);
            int first = part.Length - part.TrimStart().Length;
            int length = part.TrimEnd().Length - first;
            AssertColor(start + first, 1, color, $"'{part}' starts");
            AssertColor(start + first + length - 1, 1, color, $"'{part}' ends");
        }

        /// <summary>Where a whole line of the body starts among its drawn characters.</summary>
        private int LineStart(string line)
        {
            string text = "\n" + Parsed() + "\n";
            int start = text.IndexOf("\n" + line + "\n", StringComparison.Ordinal);
            Assert.That(start, Is.GreaterThanOrEqualTo(0), $"no line '{line}'");
            return start;
        }

        /// <summary>Some drawn characters of the body are in a color.</summary>
        private void AssertColor(int start, int length, Color color, string what)
        {
            var characters = Card.Box.Description.textInfo.characterInfo;
            for (int i = start; i < start + length; i++)
            {
                Assert.That(characters[i].color, Is.EqualTo((Color32)color), $"{what}: '{characters[i].character}' at {i}");
            }
        }

        /// <summary>The type stands on the name's line at the box's right, left of the padlock's room, and the name never runs under it.</summary>
        private void AssertTypeAtRight(Tooltip box, float room)
        {
            int padding = box.GetComponent<VerticalLayoutGroup>().padding.right;
            Assert.That(Bounds(box.Type).xMax, Is.EqualTo(Bounds(box).xMax - padding - room).Within(1f), "at the right");
            Assert.That(Bounds(box.Type).yMax, Is.EqualTo(Bounds(box.Name).yMax).Within(1f), "on the name's line");
            Assert.That(box.Name.margin.z, Is.GreaterThanOrEqualTo(room + box.Type.preferredWidth - 0.5f), "the name leaves it room");
        }

        private void ClickLock()
        {
            ExecuteEvents.Execute(Card.Lock.Control.gameObject, new PointerEventData(null), ExecuteEvents.pointerClickHandler);
        }

        private void AssertOnScreen()
        {
            var screen = Bounds(_stage.Ui.Canvas);
            var card = Bounds(Card);
            Assert.That(card.xMin >= screen.xMin && card.xMax <= screen.xMax && card.yMin >= screen.yMin && card.yMax <= screen.yMax, Is.True, $"{card} in {screen}");
        }

        private Rect Bounds(Component part)
        {
            var corners = new Vector3[4];
            ((RectTransform)part.transform).GetWorldCorners(corners);
            return new Rect(corners[0], corners[2] - corners[0]);
        }
    }
}
