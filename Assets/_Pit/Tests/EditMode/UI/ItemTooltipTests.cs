using System.Text;
using NUnit.Framework;
using Pit.Presentation.Items;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Tests.Support;
using Pit.UI.Common;
using Pit.UI.Shop;
using Unity.Entities;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Pit.Tests.UI
{
    public sealed class ItemTooltipTests
    {
        private readonly Entity _instance = new Entity { Index = 5, Version = 1 };
        private ItemStage _stage = null!;
        private RectTransform _slot = null!;

        private Tooltip Tooltip => _stage.Parts.Tooltip;

        [SetUp]
        public void SetUp()
        {
            _stage = new ItemStage();
            _slot = _stage.CreateSlot(100f, 400f);
        }

        [TearDown]
        public void TearDown()
        {
            _stage.Dispose();
        }

        /// <summary>Everything else is on the card.</summary>
        [Test]
        public void Tooltip_ShowsNameAndStatsOnly()
        {
            Show(new ShownItem(_stage.Sword, isLocked: true, place: ItemPlace.Inventory));

            Assert.That(Tooltip.Name.text, Is.EqualTo("Fine sword"));
            Assert.That(Tooltip.Name.color, Is.EqualTo(_stage.Ui.Config.NameColorOf(ItemRarity.Rare)));
            AssertBody("Physical attack +6");

            Show(new ShownItem(_stage.Ring, place: ItemPlace.Equipment));
            Assert.That(Tooltip.Name.text, Is.EqualTo("Plain ring"));
            AssertBody("Physical attack +10%", "Basic crit chance +0.5%");
        }

        [Test]
        public void Tooltip_EnhancedItem_NameHasPlusN_StatsIncludeEnhancement()
        {
            Show(new ShownItem(_stage.Sword, _instance, level: 3, place: ItemPlace.Inventory));

            Assert.That(Tooltip.Name.text, Is.EqualTo("Fine sword +3"));
            AssertBody("Max health +6", "Physical attack +9");
        }

        [Test]
        public void Tooltip_ItemWithoutStats_ShowsOnlyName()
        {
            Show(new ShownItem(_stage.Potion, place: ItemPlace.Inventory));

            Assert.That(Tooltip.gameObject.activeSelf, Is.True);
            Assert.That(Tooltip.Name.text, Is.EqualTo("Potion"));
            Assert.That(Tooltip.Description.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void Tooltip_HealPotion_NameAndWhatItGives()
        {
            Show(new ShownItem(_stage.HealPotion, place: ItemPlace.Inventory));

            Assert.That(Tooltip.Name.text, Is.EqualTo("Healing potion"));
            AssertBody("Restores 40% of maximum health", "Cooldown 3 s");
        }

        [Test]
        public void Tooltip_EmptyEquipmentSlot_NamesKind()
        {
            _stage.Parts.ItemTooltip.Show(_slot, _slot, default, EquipmentSlotKind.MainHand);

            Assert.That(Tooltip.gameObject.activeSelf, Is.True);
            Assert.That(Tooltip.Name.text, Is.EqualTo("Main hand"));
            Assert.That(Tooltip.Description.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void HoveredSlotChanged_TooltipUpdates()
        {
            Show(new ShownItem(_stage.Sword));
            var tooltips = _stage.Parts.ItemTooltip;

            tooltips.Refresh(_slot, new ShownItem(_stage.Sword, _instance, level: 1));
            Assert.That(Tooltip.Name.text, Is.EqualTo("Fine sword +1"));
            tooltips.Refresh(_stage.CreateSlot(0f, 0f), new ShownItem(_stage.Ring));
            Assert.That(Tooltip.Name.text, Is.EqualTo("Fine sword +1"), "another slot's");
            tooltips.Refresh(_slot, default);
            Assert.That(Tooltip.gameObject.activeSelf, Is.False, "emptied");
            tooltips.Refresh(_slot, new ShownItem(_stage.Ring));
            Assert.That(Tooltip.gameObject.activeSelf, Is.True, "filled again under the resting pointer");
            Assert.That(Tooltip.Name.text, Is.EqualTo("Plain ring"));

            Tooltip.Hide();
            tooltips.Refresh(_slot, new ShownItem(_stage.Sword));
            Assert.That(Tooltip.gameObject.activeSelf, Is.False, "the pointer left");
        }

        /// <summary>A stat written as a percent: the percent of it reads unlike the points of it.</summary>
        [Test]
        public void PercentStat_FlatAndPercent_ReadApart()
        {
            Show(new ShownItem(_stage.SwiftRing));
            AssertBody("Attack speed +10%", "Attack speed +10% of total");
        }

        [Test]
        public void NegativeModifier_HasItsSign()
        {
            var text = new StringBuilder();
            var line = new StatLine { Format = StatFormat.PermilleAsPercent };
            line.Append(text, -5);
            Assert.That(text.ToString(), Is.EqualTo("-0.5%"));
        }

        [Test]
        public void Tooltip_BarItemSlot_SameShortText()
        {
            using var bar = new BottomBarStage();
            bar.SetSlot(bar.Hero, 0, itemKey: "iron_sword");
            bar.Refresh();
            bar.Hover(bar.View.Slots[0]);
            var shown = bar.Tooltip;
            Assert.That(shown.gameObject.activeSelf, Is.True, "precondition");
            var drawn = (shown.Name.text, shown.Name.color, shown.Description.text);

            bar.Parts.ItemTooltip.Show(_slot, _slot, new ShownItem(new ContentId("iron_sword"), place: ItemPlace.Inventory));

            Assert.That(drawn, Is.EqualTo((shown.Name.text, shown.Name.color, shown.Description.text)));
            Assert.That(drawn.Item3, Does.StartWith("Physical attack +").And.Not.Contain("Price").And.Not.Contain("Click"));
        }

        /// <summary>
        /// Decision 18: a shop slot's tooltip ends with the shop's lines, the right-click ones and never a left click's,
        /// written when the pointer comes over it or what the hovered slot shows changed, and only then.
        /// </summary>
        [Test]
        public void ShopLines_UnderStats_WrittenOnlyWhenHoverOrItemChanged()
        {
            var lines = new CountedLines(new ShopTips(_stage.Parts.ItemText), _stage.Sword);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Pit/Presentation/UI/ItemSlot.prefab");
            var slot = Object.Instantiate(prefab, _stage.Ui.Canvas.transform, false).GetComponent<ItemSlotView>();
            slot.Attach(_stage.Ui.Config, _stage.Parts.Looks, Tooltip, _stage.Parts.ItemTooltip, lines, 3);
            var sword = new SlotItem(_stage.Sword, 1, Entity.Null, 0, false);
            slot.Show(sword, ItemPlace.ShopGood, false);
            Assert.That(lines.Writes, Is.EqualTo(0), "not hovered");

            ExecuteEvents.Execute(slot.Slot.gameObject, new PointerEventData(null), ExecuteEvents.pointerEnterHandler);
            Assert.That(lines.Writes, Is.EqualTo(1), "hovered");
            Assert.That(lines.View, Is.EqualTo(3), "its view's lines");
            AssertBody("Physical attack +6", "One-handed weapon, rank 2", "Price 300", "Right click: one to the list");
            Assert.That(Tooltip.Description.text, Does.Not.Contain("Left click"));

            slot.Show(sword, ItemPlace.ShopGood, false);
            Assert.That(lines.Writes, Is.EqualTo(1), "drawn again unchanged");
            slot.Show(new SlotItem(_stage.Sword, 2, Entity.Null, 0, false), ItemPlace.ShopGood, false);
            Assert.That(lines.Writes, Is.EqualTo(2), "its count changed");
            slot.Show(new SlotItem(_stage.Sword, 2, Entity.Null, 0, false), ItemPlace.ShopDimmed, true);
            Assert.That(lines.Writes, Is.EqualTo(3), "dimmed");

            ExecuteEvents.Execute(slot.Slot.gameObject, new PointerEventData(null), ExecuteEvents.pointerExitHandler);
            slot.Show(sword, ItemPlace.ShopGood, false);
            Assert.That(lines.Writes, Is.EqualTo(3), "the pointer left");
        }

        private void Show(in ShownItem item)
        {
            _stage.Parts.ItemTooltip.Show(_slot, _slot, item);
        }

        private void AssertBody(params string[] lines)
        {
            Assert.That(Tooltip.Description.text, Is.EqualTo(string.Join("\n", lines)));
        }

        /// <summary>A Buy good's lines for every view, counted.</summary>
        private sealed class CountedLines : IItemTipLines
        {
            private readonly ShopTips _tips;
            private readonly ContentId _item;

            public CountedLines(ShopTips tips, ContentId item)
            {
                _tips = tips;
                _item = item;
            }

            public int Writes { get; private set; }

            public int View { get; private set; } = -1;

            public void Write(int view, StringBuilder text)
            {
                Writes++;
                View = view;
                _tips.Good(text, _item, 300, 1);
            }
        }
    }
}
