using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Tests.Support;
using Pit.UI.Common;
using Pit.UI.Skills;
using Pit.UI.Windowing;
using UnityEngine;

namespace Pit.Tests.UI
{
    /// <summary>
    /// The skills window of a warrior who knows Whirlwind (tied to swords and axes) and Toughness (tied to heavy armor), and
    /// holds and wears nothing at first: what can't be used now is dimmed, and the tooltips say what it needs.
    /// </summary>
    public sealed class SkillsWindowRequirementsTests
    {
        private InventoryStage _stage = null!;

        private SimTestWorld Sim => _stage.Sim;

        private Tooltip Tooltip => _stage.Parts.Tooltip;

        [SetUp]
        public void SetUp()
        {
            _stage = new InventoryStage(content: Content());
            Sim.Gold = 1000;
            Sim.SetLevel(_stage.Hero, 5);
            Sim.Give(_stage.Hero, "rare_spellbook", 1);
            Sim.Learn(_stage.Hero, "whirlwind");
            Sim.Learn(_stage.Hero, "toughness");
        }

        [TearDown]
        public void TearDown()
        {
            _stage.Dispose();
        }

        /// <summary>
        /// An active one without its weapon, a passive one without its body armor (it gives nothing then) are dimmed as on the
        /// bar, darkened and greyed; the tooltip names the requirement in the warning color, plain once met.
        /// </summary>
        [Test]
        public void KnownSkill_RequirementsNotMet_Dimmed()
        {
            var view = Open();
            var whirlwind = SlotOf(view.ActiveGrid, "whirlwind");
            var toughness = SlotOf(view.PassiveGrid, "toughness");
            var battleCry = SlotOf(view.ActiveGrid, "battle_cry");
            string warning = $"<color=#{ColorUtility.ToHtmlStringRGBA(_stage.Panel.Ui.Config.WarningColor)}>";

            AssertDimmed(whirlwind, true, "no weapon");
            AssertDimmed(toughness, true, "no heavy armor");
            AssertDimmed(battleCry, false, "it needs nothing");
            _stage.Panel.Hover(whirlwind);
            Assert.That(Tooltip.Description.text, Does.Contain($"{warning}Weapon: sword, axe</color>"));

            Sim.Equip(_stage.Hero, "rusty_sword", default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
            Sim.Equip(_stage.Hero, "iron_armor", default(EquipmentLayout).SlotOf(EquipmentSlotKind.Armor));
            _stage.Refresh();

            AssertDimmed(whirlwind, false, "a sword");
            AssertDimmed(toughness, false, "heavy armor");
            Assert.That(Tooltip.Description.text, Does.Contain("Weapon: sword, axe").And.Not.Contain(warning), "the shown tooltip follows");
        }

        /// <summary>The tooltip reads its markup: the unmet line is drawn in color, not as its tags, and the content's words as written.</summary>
        [Test]
        public void Tooltip_RequirementLine_DrawnWithoutItsMarkup()
        {
            var view = Open();
            _stage.Panel.Hover(SlotOf(view.ActiveGrid, "whirlwind"));

            string drawn = Drawn();

            Assert.That(drawn, Does.Contain("Weapon: sword, axe"));
            Assert.That(drawn, Does.Not.Contain("<color").And.Not.Contain("</color>").And.Not.Contain("noparse"));
            Assert.That(drawn, Does.StartWith(_stage.Panel.Assets.SkillDescription(new ContentId("whirlwind"))));
        }

        /// <summary>Under the description what it gives, then what it needs (Yura, 2026-12-21).</summary>
        [Test]
        public void Tooltip_Order_DescriptionWhatItGivesRequirements()
        {
            var view = Open();
            _stage.Click(view.Tabs[(int)SkillTab.Passive]);
            _stage.Panel.Hover(SlotOf(view.PassiveGrid, "toughness"));

            string description = _stage.Panel.Assets.SkillDescription(new ContentId("toughness"));
            Assert.That(Drawn(), Is.EqualTo($"{description}\nMax health +10%\nArmor: heavy"));
        }

        private SkillsView Open()
        {
            return _stage.Panel.Open<SkillsView>(WindowId.Skills, _stage.Hero);
        }

        /// <summary>The description's text as drawn, its markup read.</summary>
        private string Drawn()
        {
            Assert.That(Tooltip.gameObject.activeSelf, Is.True, "a tooltip shows");
            return default(DrawnText).Of(Tooltip.Description);
        }

        private void AssertDimmed(SlotView slot, bool isDimmed, string why)
        {
            Assert.That(slot.Dim.enabled, Is.EqualTo(isDimmed), why);
            var greyed = _stage.Panel.Ui.Config.DimmedIconMaterial;
            Assert.That(slot.Icon.material == greyed, Is.EqualTo(isDimmed), $"{why}: the icon greyed");
            Assert.That(slot.Back.material == greyed, Is.EqualTo(isDimmed), $"{why}: the background, tinted by role, greyed");
        }

        private SlotView SlotOf(SkillGridView grid, string skillKey)
        {
            int index = grid.Skills.ToList().IndexOf(new ContentId(skillKey));
            Assert.That(index, Is.GreaterThanOrEqualTo(0), $"{skillKey} is shown");
            return grid.Slots[index];
        }

        /// <summary>The test content with Whirlwind and Toughness bound, as shipped, and a heavy body armor.</summary>
        private ContentDefinitions Content()
        {
            var content = new TestContent().CreateWithBoundWhirlwind();
            content.Skills.Find(skill => skill.Key == "toughness").Armors = ArmorType.Heavy;
            content.Items.Add(new ItemDefinition { Key = "iron_armor", Kind = ItemKind.Equipment, MaxStack = 1, Equipment = EquipmentType.Armor, Armor = ArmorType.Heavy, Rank = 1, Price = 2000 });
            return content;
        }
    }
}
