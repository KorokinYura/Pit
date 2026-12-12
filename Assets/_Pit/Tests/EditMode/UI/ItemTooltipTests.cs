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

        /// <summary>Everything else is on the card.</summary>
        [Test]
        public void Tooltip_ShowsNameAndStatsOnly()
        {
            Show(new ShownItem(_stage.Sword, isLocked: true, place: ItemPlace.Inventory));

            Assert.That(Tooltip.Name.text, Is.EqualTo("Fine sword"));
            Assert.That(Tooltip.Name.color, Is.EqualTo(_stage.Ui.Config.NameColorOf(ItemRarity.Rare)));
            AssertBody("Attack +6");

            Show(new ShownItem(_stage.Ring, place: ItemPlace.Equipment));
            Assert.That(Tooltip.Name.text, Is.EqualTo("Plain ring"));
            AssertBody("Attack +10%", "Basic crit chance +0.5%");
        }

        [Test]
        public void Tooltip_EnhancedItem_NameHasPlusN_StatsIncludeEnhancement()
        {
            Show(new ShownItem(_stage.Sword, _instance, level: 3, place: ItemPlace.Inventory));

            Assert.That(Tooltip.Name.text, Is.EqualTo("Fine sword +3"));
            AssertBody("Max health +6", "Attack +9");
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
            Assert.That(drawn.Item3, Does.StartWith("Attack +").And.Not.Contain("Price").And.Not.Contain("Click"));
        }

        private void Show(in ShownItem item)
        {
            _stage.Parts.ItemTooltip.Show(_slot, _slot, item);
        }

        private void AssertBody(params string[] lines)
        {
            Assert.That(Tooltip.Description.text, Is.EqualTo(string.Join("\n", lines)));
        }
    }
}
