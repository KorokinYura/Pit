using System.Text;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Tests.Support;
using Pit.UI.Common;
using Unity.Entities;
using UnityEngine;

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

        [Test]
        public void EnhancedSword_NameInRarityColorPlusLevel_StatsIncludeEnhancement()
        {
            Show(new ShownItem(_stage.Sword, _instance, level: 3));

            Assert.That(Tooltip.Name.text, Is.EqualTo("Fine sword +3"));
            Assert.That(Tooltip.Name.color, Is.EqualTo(_stage.Ui.Config.RarityColors[(int)ItemRarity.Rare / 10]));
            AssertBody("Rare", "Equipment: one-handed weapon", "Rank 2", "Health +6", "Attack +9", "Enhancement 3 / 10", "About the Fine sword.", "Price 120");
        }

        [Test]
        public void Jewelry_NoRankNoLevel()
        {
            Show(new ShownItem(_stage.Ring));

            Assert.That(Tooltip.Name.text, Is.EqualTo("Plain ring"));
            AssertBody("Common", "Equipment: ring", "Attack +10%", "Basic crit chance +0.5%", "About the Plain ring.", "Price 120");
        }

        [Test]
        public void LockedSlot_SaysLocked_HintLineByKind()
        {
            Show(new ShownItem(_stage.Sword, isLocked: true, place: ItemPlace.Inventory));
            AssertBody("Rare", "Equipment: one-handed weapon", "Rank 2", "Attack +6", "Enhancement 0 / 10", "Locked", "About the Fine sword.", "Price 120", "Right click: equip", "Click: details");

            Show(new ShownItem(_stage.Ring, place: ItemPlace.Equipment));
            AssertEnds("Price 120", "Right click: take off", "Click: details");
            Show(new ShownItem(_stage.Scroll, place: ItemPlace.Inventory));
            AssertEnds("Price 120", "Right click: enhance an item", "Click: details");
            Show(new ShownItem(_stage.Potion, place: ItemPlace.Inventory));
            AssertEnds("Price 120", "Click: details");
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
            AssertBody("Common", "Equipment: ring", "Attack speed +10%", "Attack speed +10% of total", "About the Swift ring.", "Price 120");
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
        public void BarItemSlot_SameTooltipAsInventory()
        {
            using var bar = new BottomBarStage();
            bar.SetSlot(bar.Hero, 0, itemKey: "rage_potion");
            bar.Refresh();
            bar.Hover(bar.View.Slots[0]);
            var shown = bar.Tooltip;
            string name = shown.Name.text;
            string body = shown.Description.text;
            var color = shown.Name.color;

            bar.Parts.ItemTooltip.Show(_slot, _slot, new ShownItem(new ContentId("rage_potion"), place: ItemPlace.Inventory));

            Assert.That((name, color), Is.EqualTo((shown.Name.text, shown.Name.color)));
            Assert.That($"{body}\nClick: details", Is.EqualTo(shown.Description.text), "and the hint");
            Assert.That(body, Does.Contain("Consumable").And.Contain("Price"));
        }

        private void Show(in ShownItem item)
        {
            _stage.Parts.ItemTooltip.Show(_slot, _slot, item);
        }

        private void AssertBody(params string[] lines)
        {
            Assert.That(Tooltip.Description.text, Is.EqualTo(string.Join("\n", lines)));
        }

        private void AssertEnds(params string[] lines)
        {
            Assert.That(Tooltip.Description.text, Does.EndWith("\n" + string.Join("\n", lines)));
        }
    }
}
