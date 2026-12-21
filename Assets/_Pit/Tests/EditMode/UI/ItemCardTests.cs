using System;
using System.Text;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Items;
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
        private const string SwordKind = "One-handed weapon · Rank 2 · Rare";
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

            Assert.That(Card.Box.Description.text, Does.EndWith("Shift+click: to Aldric's bag"));
        }

        [Test]
        public void Card_ShowsItemText_OnScreen_OneAtATime()
        {
            Card.Open(_slot);
            Assert.That(Card.IsOpen && Card.gameObject.activeSelf, Is.True);
            Assert.That(Card.transform.parent.childCount - 1, Is.EqualTo(Card.transform.GetSiblingIndex()), "over the windows");
            Assert.That(Card.Box.Name.text, Is.EqualTo("+2 Fine sword"));
            Assert.That(Card.Box.Description.text, Does.Contain("Physical attack +8").And.Not.Contain("Click"));
            Assert.That(Bounds(Card).xMin, Is.GreaterThanOrEqualTo(Bounds(_slot.Rect).xMax), "right of its slot");
            Assert.That(Card.Lock.gameObject.activeSelf, Is.True);
            Assert.That(Card.Lock.Control.image.sprite.name, Is.EqualTo("lock_open"));
            Assert.That(Card.Lock.Control.image.raycastTarget, Is.True);
            Assert.That(Bounds(Card.Lock).xMin, Is.GreaterThanOrEqualTo(Bounds(Card.Box.Name).xMax - Card.LockRoom), "beside the name");
            AssertOnScreen();

            // At the screen's bottom right corner.
            var other = new TestCardSlot(_stage.CreateSlot(960f, 560f)) { Item = new ShownItem(_stage.Ring), CanLock = false };
            Card.Open(other);
            Assert.That(Card.Box.Name.text, Is.EqualTo("Plain ring"));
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
            AssertBody(SwordKind, "Max health +4", "Physical attack +8 (6 +2)", "About the Fine sword.", "Enhancement 2 / 10", "Price 120", "Right click: equip");

            _slot.Item = new ShownItem(_stage.Sword, _instance, 2, isLocked: true, place: ItemPlace.Inventory);
            Card.Sync();
            AssertBody(SwordKind, "Max health +4", "Physical attack +8 (6 +2)", "About the Fine sword.", "Enhancement 2 / 10", "Locked", "Price 120", "Right click: equip");

            Open(new ShownItem(_stage.Ring, place: ItemPlace.Equipment));
            AssertBody("Ring · Common", "Physical attack +10%", "Basic crit chance +0.5%", "About the Plain ring.", "Price 120", "Right click: take off");
            Open(new ShownItem(_stage.Scroll, place: ItemPlace.Inventory));
            AssertBody("Scroll · Common", "About the Scroll.", "Price 120", "Right click: enhance an item");
            Open(new ShownItem(_stage.Potion, place: ItemPlace.Inventory));
            AssertBody("Consumable · Common", "About the Potion.", "Price 120");
            Open(new ShownItem(_stage.Potion));
            AssertBody("Consumable · Common", "About the Potion.", "Price 120");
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
            potion.MaxStack = 20;
            _slot.CanLock = false;

            Open(new ShownItem(_stage.Sword, place: ItemPlace.ShopGood));
            Assert.That(Card.Lock.gameObject.activeSelf, Is.False, "no padlock");
            AssertBody(SwordKind, "Physical attack +6", "About the Fine sword.", "Enhancement 0 / 10", "Price 120", "Right click: one to the list");
            Open(new ShownItem(_stage.Potion, place: ItemPlace.ShopGood));
            AssertBody("Consumable · Common", "About the Potion.", "Price 120", "Right click: one to the list", "Shift+right click: a whole stack");
            Open(new ShownItem(_stage.Scroll, place: ItemPlace.ShopGood));
            AssertBody("Scroll · Common", "About the Scroll.", "Price 120", "Right click: one to the list");
            Open(new ShownItem(_stage.Potion, place: ItemPlace.ShopSale));
            AssertBody("Consumable · Common", "About the Potion.", "Price 120", "Right click: to the list");
            Open(new ShownItem(_stage.Potion, place: ItemPlace.ShopLine));
            AssertBody("Consumable · Common", "About the Potion.", "Price 120", "Right click: one back", "Shift+right click: the whole line");
            Open(new ShownItem(_stage.Sword, place: ItemPlace.ShopLine));
            AssertBody(SwordKind, "Physical attack +6", "About the Fine sword.", "Enhancement 0 / 10", "Price 120", "Right click: one back");
            Open(new ShownItem(_stage.Potion, place: ItemPlace.ShopSaleLine));
            AssertBody("Consumable · Common", "About the Potion.", "Price 120", "Right click: back");
            Open(new ShownItem(_stage.Sword, isLocked: true, place: ItemPlace.ShopDimmed));
            AssertBody(SwordKind, "Physical attack +6", "About the Fine sword.", "Enhancement 0 / 10", "Locked", "Price 120");
            Open(new ShownItem(_stage.Ring, place: ItemPlace.ShopDimmed));
            AssertBody("Ring · Common", "Physical attack +10%", "Basic crit chance +0.5%", "About the Plain ring.", "Price 120", "The shop doesn't buy this.");
            Assert.That(Card.Lock.gameObject.activeSelf, Is.False);
        }

        /// <summary>Design review: a stash item on the Sell tab says what its tooltip says, "all of it", not a whole stack.</summary>
        [Test]
        public void ShopCard_SellStashItem_ShiftHintSaysAllOfIt()
        {
            Assert.That(_stage.Assets.TryGetItem(_stage.Potion, out var potion), Is.True);
            potion.MaxStack = 20;
            _slot.CanLock = false;

            Open(new ShownItem(_stage.Potion, place: ItemPlace.ShopStashItem));
            AssertBody("Consumable · Common", "About the Potion.", "Price 120", "Right click: one to the list", "Shift+right click: all of it");
            Open(new ShownItem(_stage.Sword, place: ItemPlace.ShopStashItem));
            AssertBody(SwordKind, "Physical attack +6", "About the Fine sword.", "Enhancement 0 / 10", "Price 120", "Right click: one to the list");
        }

        /// <summary>A trophy has no use: its kind line says "Trophy" and no right click is offered.</summary>
        [Test]
        public void Card_Trophy_KindLineTrophy_NoRightClickHint()
        {
            Open(new ShownItem(_stage.RatTail, place: ItemPlace.Inventory));

            AssertBody("Trophy · Common", "About the Rat tail.", "Price 120");
            Assert.That(Parsed(), Does.Not.Contain("Right click:"));
            Assert.That(_stage.Parts.ItemText.KindLineOf(_stage.RatTail), Is.EqualTo("Trophy"));
        }

        /// <summary>What a consumable gives stands with the stats, before its description.</summary>
        [Test]
        public void Card_RagePotion_WhatItGivesThenDescription()
        {
            Open(new ShownItem(_stage.RagePotion, place: ItemPlace.Inventory));

            AssertBody("Consumable · Common", "Physical attack +30% for 20 s", "Cooldown 3 s", "About the Rage potion.", "Price 120");
        }

        [Test]
        public void Card_DescriptionInDescriptionColor_NameInRarityNameColor()
        {
            var config = _stage.Ui.Config;
            Card.Open(_slot);

            Assert.That(Card.Box.Name.color, Is.EqualTo(config.NameColorOf(ItemRarity.Rare)));
            var text = Parsed();
            var characters = Card.Box.Description.textInfo.characterInfo;
            int description = text.IndexOf("About the Fine sword.", StringComparison.Ordinal);
            Assert.That(description, Is.GreaterThan(0), "precondition");
            Assert.That(characters[description].color, Is.EqualTo((Color32)config.DescriptionColor), "the description");
            Assert.That(characters["About the Fine sword.".Length - 1 + description].color, Is.EqualTo((Color32)config.DescriptionColor));
            Assert.That(characters[0].color, Is.EqualTo((Color32)config.TextColor), "the other lines");
            int price = text.IndexOf("Price", StringComparison.Ordinal);
            Assert.That(characters[price].color, Is.EqualTo((Color32)config.TextColor), "after it");
        }

        /// <summary>The content's text is never read as markup.</summary>
        [Test]
        public void Card_DescriptionWithAngleBrackets_ShownAsWritten()
        {
            const string Written = "Hits <b>hard</b> <color=red>2 < 3</color> <br>";
            Assert.That(_stage.Assets.TryGetItem(_stage.Sword, out var sword), Is.True);
            sword.Description = Written;

            Card.Open(_slot);

            Assert.That(Parsed(), Does.Contain("\n" + Written + "\n"));
        }

        /// <summary>The name's color is apart from the slot's background.</summary>
        [Test]
        public void CommonName_UsesTitleColor_SlotBackgroundUnchanged()
        {
            var config = _stage.Ui.Config;
            Open(new ShownItem(_stage.Ring, place: ItemPlace.Inventory));
            Assert.That(Card.Box.Name.color, Is.EqualTo(config.TitleColor));

            _stage.Parts.ItemTooltip.Show(_slot.Rect, _slot.Rect, new ShownItem(_stage.SwiftRing));
            Assert.That(_stage.Parts.Tooltip.Name.color, Is.EqualTo(config.TitleColor), "the tooltip's too");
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

        [Test]
        public void Card_SlotChangedWhileOpen_ClosesSendsNothing()
        {
            Card.Open(_slot);
            ClickLock();
            Assert.That(_slot.Toggles, Is.EqualTo(1));
            _slot.Item = new ShownItem(_stage.Sword, _instance, 3, isLocked: true);
            Card.Sync();
            Assert.That(Card.IsOpen, Is.True, "the same item");
            Assert.That(Card.Box.Name.text, Is.EqualTo("+3 Fine sword"));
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

            Assert.That(Card.Box.Name.text, Is.EqualTo("+3 Fine sword"));
            Assert.That(_stage.Parts.ItemText.AppendName(new StringBuilder(), item).ToString(), Is.EqualTo("+3 Fine sword"), "a list row's");
            Assert.That(_stage.Parts.ItemText.NameOf(new ShownItem(_stage.Sword)), Is.EqualTo("Fine sword"), "not enhanced");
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
            float width = body.GetPreferredValues("One-handed weapon · Rank 2 ·", float.PositiveInfinity, float.PositiveInfinity).x + 1f;
            body.rectTransform.sizeDelta = new Vector2(width, 1000f);
            body.text = string.Empty;
            body.text = written;
            body.ForceMeshUpdate();
            Assert.That((LineText(body, 0), LineText(body, 1)), Is.EqualTo(("One-handed weapon · Rank 2", "· Rare")));
            Assert.That(body.text, Does.StartWith("One-handed weapon <nobr>· Rank 2</nobr> <nobr>· Rare</nobr>\n"), "each later part kept whole with its dot");
        }

        /// <summary>
        /// Yura's reference: the name's line says the weapon's family or the armor piece's type at its right, left of the
        /// padlock, in the card and in the tooltip; an item without a type says none.
        /// </summary>
        [Test]
        public void Card_TypeAtRight_ArmorAndWeapon()
        {
            Card.Open(_slot);
            Assert.That(Card.Box.Type.gameObject.activeSelf, Is.True);
            Assert.That(Card.Box.Type.text, Is.EqualTo("Sword"));
            AssertTypeAtRight(Card.Box, Card.LockRoom);

            Open(new ShownItem(_stage.ClothArmor, place: ItemPlace.Inventory));
            Assert.That(Card.Box.Type.text, Is.EqualTo("Robe"));
            AssertTypeAtRight(Card.Box, Card.LockRoom);
            _slot.CanLock = false;
            Open(new ShownItem(_stage.LeatherCap, place: ItemPlace.Inventory));
            Assert.That(Card.Box.Type.text, Is.EqualTo("Light"));
            AssertTypeAtRight(Card.Box, 0f);
            Open(new ShownItem(_stage.Ring, place: ItemPlace.Inventory));
            Assert.That(Card.Box.Type.gameObject.activeSelf, Is.False, "a ring has no type");
            Assert.That(Card.Box.Name.margin.z, Is.Zero, "the name has the line");

            var other = _stage.CreateSlot(300f, 300f);
            _stage.Parts.ItemTooltip.Show(other, other, new ShownItem(_stage.Sword));
            var tooltip = _stage.Parts.Tooltip;
            Assert.That(tooltip.Type.text, Is.EqualTo("Sword"));
            AssertTypeAtRight(tooltip, 0f);
            tooltip.Show(other, other, "Slash", "A skill.");
            Assert.That(tooltip.Type.gameObject.activeSelf, Is.False, "another tooltip has none");
            Assert.That(tooltip.Name.margin.z, Is.Zero);
        }

        /// <summary>Yura's reference: a stat the enhancement changed says its base and the enhancement's part in brackets.</summary>
        [Test]
        public void Card_EnhancedStat_ShowsBaseAndEnhancement()
        {
            Open(new ShownItem(_stage.Sword, _instance, 3, place: ItemPlace.Inventory));
            Assert.That(Parsed().Split('\n'), Does.Contain("Physical attack +9 (6 +3)").And.Contain("Max health +6"), "a stat only the enhancement gives has no brackets");

            Open(new ShownItem(_stage.Sword, place: ItemPlace.Inventory));
            Assert.That(Parsed().Split('\n'), Does.Contain("Physical attack +6"), "not enhanced: no brackets");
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
                "Armor · Rank 0 · Common", "Max health +5", "Physical defense +1",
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
            AssertLineColor("Price 120", config.TextColor);

            var all = _stage.WornSetsOf(_stage.Wear("cloth_hood", "cloth_armor", "cloth_gloves", "cloth_boots"));
            _slot.Item = new ShownItem(_stage.ClothArmor, place: ItemPlace.Equipment, sets: all);
            Card.Sync();
            Assert.That(Parsed(), Does.Contain("Cloth set (4/4)"), "it follows its owner's gear");
            AssertLineColor("  Cloth boots", config.SetLitColor);
            AssertLineColor("4 pieces: Magic defense +1, Max health +10", config.SetLitColor);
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

        /// <summary>A whole line of the body, its first and last characters, is in a color.</summary>
        private void AssertLineColor(string line, Color color)
        {
            string text = "\n" + Parsed() + "\n";
            int start = text.IndexOf("\n" + line + "\n", StringComparison.Ordinal);
            Assert.That(start, Is.GreaterThanOrEqualTo(0), $"no line '{line}'");
            var characters = Card.Box.Description.textInfo.characterInfo;
            int first = start + line.Length - line.TrimStart().Length;
            Assert.That(characters[first].color, Is.EqualTo((Color32)color), $"'{line}' starts");
            Assert.That(characters[start + line.Length - 1].color, Is.EqualTo((Color32)color), $"'{line}' ends");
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
