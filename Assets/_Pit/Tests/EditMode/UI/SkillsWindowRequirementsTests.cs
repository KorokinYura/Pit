using System;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Tests.Support;
using Pit.UI.Common;
using Pit.UI.Skills;
using Pit.UI.Windowing;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.UI
{
    /// <summary>
    /// The skills window of a warrior who knows Whirlwind (tied to swords and axes) and Toughness (tied to heavy armor), and
    /// holds and wears nothing at first: what can't be used now is dimmed, and the tooltips say what it needs.
    /// </summary>
    public sealed class SkillsWindowRequirementsTests
    {
        // What the shipped Bursting shot makes Power shot be called.
        private const string NewName = "Bursting power shot";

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
            _stage?.Dispose();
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

        /// <summary>
        /// The same skills on the bar and in the window, while the stun lasts. A passive one isn't used and gives what it gives all the
        /// while, so it stays lit.
        /// </summary>
        [Test]
        public void Stunned_SlotsDimmed_BarAndWindow()
        {
            Sim.Equip(_stage.Hero, "rusty_sword", default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
            Sim.Equip(_stage.Hero, "iron_armor", default(EquipmentLayout).SlotOf(EquipmentSlotKind.Armor));
            Sim.PutOnBar(_stage.Hero, 0, "battle_cry");
            Sim.PutOnBar(_stage.Hero, 1, "whirlwind");
            var group = Sim.CreateGroup(_stage.Hero);
            Sim.SendGroup(group, "arena");
            Sim.Observe(group);
            var view = Open();
            _stage.Refresh();
            AssertShown(false, "precondition: not stunned");

            Sim.LandEffect(_stage.Hero, StunContent.Stunned);
            _stage.Refresh();
            AssertShown(true, "stunned");

            Sim.Tick(StunContent.StunnedTicks);
            _stage.Refresh();
            AssertShown(false, "free again");

            void AssertShown(bool isDimmed, string why)
            {
                AssertDimmed(_stage.BarView.Slots[0], isDimmed, $"{why}: the bar");
                AssertDimmed(_stage.BarView.Slots[1], isDimmed, $"{why}: the bar");
                AssertDimmed(SlotOf(view.ActiveGrid, "battle_cry"), isDimmed, $"{why}: the window");
                AssertDimmed(SlotOf(view.ActiveGrid, "whirlwind"), isDimmed, $"{why}: the window");
                AssertDimmed(SlotOf(view.PassiveGrid, "toughness"), false, $"{why}: a passive one");
            }
        }

        /// <summary>The window's tooltip says the same in a stun: a cost the mana is short of stays in the warning color.</summary>
        [Test]
        public void Stunned_ShortOfMana_CostKeepsItsColor_Dimmed()
        {
            var content = Content();
            content.Skills.Find(skill => skill.Key == "battle_cry").ManaCost = 12;
            _stage.Dispose();
            // A stage that fails to be made leaves nothing for the tear down to dispose again.
            _stage = null!;
            _stage = new InventoryStage(content: content);
            Sim.SendGroup(Sim.CreateGroup(_stage.Hero), "arena");
            Sim.LandEffect(_stage.Hero, StunContent.Stunned);
            Sim.SetMana(_stage.Hero, 0);

            var view = Open();
            var slot = SlotOf(view.ActiveGrid, "battle_cry");
            _stage.Panel.Hover(slot);

            Assert.That(Tooltip.Description.text, Does.Contain($"{default(ColorTag).Of(_stage.Panel.Ui.Config.WarningColor)}Costs 12 mana</color>"));
            AssertDimmed(slot, true, "stunned");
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

        /// <summary>
        /// A shot's range in the window is the character's: of a known skill and of one still to learn; it follows when the
        /// character learns to shoot farther under the pointer.
        /// </summary>
        [Test]
        public void Tooltip_ShotRange_IsTheCharacters()
        {
            UseShots();
            var view = Open();
            var shot = SlotOf(view.ActiveGrid, ArcherContent.PowerShot);
            _stage.Panel.Hover(shot);
            Assert.That(Drawn(), Does.Contain("\nShoots an arrow\n").And.Contain("\nRange 6\n"));

            Sim.SetKnownLevel(_stage.Hero, ArcherContent.EagleEye, 1);
            Sim.Tick(2);
            _stage.Refresh();
            Assert.That(Drawn(), Does.Contain("\nRange 7\n"), "the shown tooltip follows");

            _stage.Panel.Leave(shot);
            _stage.Click(view.Tabs[(int)SkillTab.Learn]);
            _stage.Refresh();
            _stage.Panel.Hover(ArcaneArrowRow(view));
            Assert.That(Drawn(), Does.Contain("\nRange 7\n"), "of a skill to learn too");
        }

        /// <summary>The pooled window, opened for a character without the bonus after one with it: its shots have their own range again.</summary>
        [Test]
        public void Reopen_ForCharacterWithoutShotRange_OwnRange()
        {
            UseShots();
            var other = Sim.Hire("Mira", "warrior");
            Sim.SetKnownLevel(_stage.Hero, ArcherContent.EagleEye, 1);
            Sim.Tick(2);
            var his = Open();
            var shot = SlotOf(his.ActiveGrid, ArcherContent.PowerShot);
            _stage.Panel.Hover(shot);
            Assert.That(Drawn(), Does.Contain("\nRange 7\n"), "precondition: with the bonus");
            _stage.Panel.Leave(shot);
            _stage.Panel.Windows.TryCloseFocused();

            var hers = _stage.Panel.Open<SkillsView>(WindowId.Skills, other);

            Assert.That(hers, Is.SameAs(his), "the pooled view");
            shot = SlotOf(hers.ActiveGrid, ArcherContent.PowerShot);
            _stage.Panel.Hover(shot);
            Assert.That(Drawn(), Does.Contain("\nRange 6\n"));
            _stage.Panel.Leave(shot);
            _stage.Click(hers.Tabs[(int)SkillTab.Learn]);
            _stage.Refresh();
            _stage.Panel.Hover(ArcaneArrowRow(hers));
            Assert.That(Drawn(), Does.Contain("\nRange 6\n"), "of a skill to learn too");
        }

        /// <summary>
        /// An upgraded skill's lines in the window count the upgrades that work for the character now, of a skill it knows and
        /// of one still to learn, and follow the gear an upgrade needs under the pointer.
        /// </summary>
        [Test]
        public void Tooltip_UpgradedSkill_FollowsWorkingUpgrades()
        {
            var content = new ArcherContent().Create();
            var warrior = content.Classes.Find(characterClass => characterClass.Key == "warrior");
            warrior.Skills.Add(ArcherContent.PowerShot);
            warrior.Learnable.Add(new LearnableSkillDefinition { Skill = ArcherContent.ArcaneArrow });
            content.Skills.Add(new SkillDefinition { Key = "sword_burst", IsPassive = true, UpgradedSkill = ArcherContent.PowerShot, ExtraAreaRadius = 1f, Weapons = WeaponType.OneHandedSword });
            content.Skills.Add(new SkillDefinition { Key = "arcane_burst", IsPassive = true, UpgradedSkill = ArcherContent.ArcaneArrow, ExtraAreaRadius = 1.5f });
            Restage(content);
            Sim.SetKnownLevel(_stage.Hero, "sword_burst", 1);
            Sim.SetKnownLevel(_stage.Hero, "arcane_burst", 1);
            var view = Open();
            var shot = SlotOf(view.ActiveGrid, ArcherContent.PowerShot);
            _stage.Panel.Hover(shot);
            Assert.That(Drawn(), Does.Not.Contain("Hits every enemy"), "no sword");

            Sim.Equip(_stage.Hero, "rusty_sword", default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
            _stage.Refresh();
            Assert.That(Drawn(), Does.Contain("\nHits every enemy within 1 of the target\n"), "the shown tooltip follows");

            _stage.Panel.Leave(shot);
            _stage.Click(view.Tabs[(int)SkillTab.Learn]);
            _stage.Refresh();
            _stage.Panel.Hover(ArcaneArrowRow(view));
            Assert.That(Drawn(), Does.Contain("\nHits every enemy within 1.5 of the target\n"), "of a skill to learn too");
        }

        /// <summary>
        /// A renamed skill has its new name in the window while its upgrade works: on the icon's tooltip, on the row that raises
        /// it and that row's tooltip, each redrawn when the gear changes; the other character's window keeps the old one.
        /// </summary>
        [Test]
        public void UpgradedName_IconAndRaiseRow_FollowTheGear()
        {
            RestageNaming(warrior => warrior.Skills.Add(ArcherContent.PowerShot));
            var other = Sim.Hire("Mira", "warrior");
            var view = Open();
            var shot = SlotOf(view.ActiveGrid, ArcherContent.PowerShot);
            _stage.Panel.Hover(shot);
            var row = RowOf(view, ArcherContent.PowerShot);
            string own = _stage.Panel.Assets.SkillName(new ContentId(ArcherContent.PowerShot));
            Assert.That((Tooltip.Name.text, row.Name.text), Is.EqualTo((own, $"{own} \u2192 level 2")), "no sword");

            Sim.Equip(_stage.Hero, "rusty_sword", default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
            _stage.Refresh();
            Assert.That((Tooltip.Name.text, row.Name.text), Is.EqualTo((NewName, $"{NewName} \u2192 level 2")), "both follow");

            _stage.Panel.Leave(shot);
            _stage.Click(view.Tabs[(int)SkillTab.Learn]);
            _stage.Refresh();
            _stage.Panel.Hover(row);
            Assert.That(Tooltip.Name.text, Is.EqualTo(NewName), "the row's tooltip");
            _stage.Panel.Leave(row);
            _stage.Panel.Windows.TryCloseFocused();

            var hers = _stage.Panel.Open<SkillsView>(WindowId.Skills, other);
            Assert.That(RowOf(hers, ArcherContent.PowerShot).Name.text, Is.EqualTo($"{own} \u2192 level 2"));
        }

        /// <summary>Upgrades are learned before their skill too, so the skill still to learn has the new name already.</summary>
        [Test]
        public void UpgradedName_SkillToLearn()
        {
            RestageNaming(warrior => warrior.Learnable.Add(new LearnableSkillDefinition { Skill = ArcherContent.PowerShot }));
            Sim.Equip(_stage.Hero, "rusty_sword", default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
            var view = Open();
            _stage.Click(view.Tabs[(int)SkillTab.Learn]);
            _stage.Refresh();
            var row = RowOf(view, ArcherContent.PowerShot);

            _stage.Panel.Hover(row);

            Assert.That((row.Name.text, Tooltip.Name.text), Is.EqualTo((NewName, NewName)));
        }

        /// <summary>Another weapon that changes no name writes none; with an upgrade working, a frame allocates nothing.</summary>
        [Test]
        public void UpgradedName_SteadyFrame_WritesNothing()
        {
            RestageNaming(warrior => warrior.Skills.Add(ArcherContent.PowerShot));
            Sim.Equip(_stage.Hero, "rusty_sword", default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
            var view = Open();
            var window = _stage.Panel.Windows.Open(WindowId.Skills, _stage.Hero);
            var row = RowOf(view, ArcherContent.PowerShot);
            Assert.That(row.Name.text, Does.StartWith(NewName), "precondition");
            row.Name.SetText("?");

            Sim.Equip(_stage.Hero, "wooden_shield", default(EquipmentLayout).SlotOf(EquipmentSlotKind.OffHand));
            RefreshFrames(window, 10);
            Assert.That(row.Name.text, Is.EqualTo("?"));

            Assert.That(() => RefreshFrames(window, 60), Is.Not.AllocatingGCMemory());
        }

        /// <summary>
        /// The stage again, with the shipped Bursting shot, which renames Power shot, tied to a sword and known to the hero.
        /// </summary>
        private void RestageNaming(Action<ClassDefinition> change)
        {
            var content = new ArcherContent().Create();
            change(content.Classes.Find(characterClass => characterClass.Key == "warrior"));
            content.Skills.Find(skill => skill.Key == ArcherContent.BurstingShot).Weapons = WeaponType.OneHandedSword;
            Restage(content);
            Sim.SetKnownLevel(_stage.Hero, ArcherContent.BurstingShot, 1);
        }

        private void RefreshFrames(IWindow window, int frames)
        {
            for (int i = 0; i < frames; i++)
            {
                window.Refresh(i);
            }
        }

        /// <summary>The stage again, with a warrior who knows Power shot and can learn Arcane arrow.</summary>
        private void UseShots()
        {
            var content = new ArcherContent().Create();
            var warrior = content.Classes.Find(characterClass => characterClass.Key == "warrior");
            warrior.Skills.Add(ArcherContent.PowerShot);
            warrior.Learnable.Add(new LearnableSkillDefinition { Skill = ArcherContent.ArcaneArrow });
            Restage(content);
        }

        private void Restage(ContentDefinitions content)
        {
            _stage.Dispose();
            _stage = null!;
            _stage = new InventoryStage(content: content);
        }

        private SkillsView Open()
        {
            return _stage.Panel.Open<SkillsView>(WindowId.Skills, _stage.Hero);
        }

        private SkillRowView ArcaneArrowRow(SkillsView view)
        {
            return RowOf(view, ArcherContent.ArcaneArrow);
        }

        private SkillRowView RowOf(SkillsView view, string skillKey)
        {
            return view.Rows.Single(shown => shown.gameObject.activeSelf && shown.Drawn.Skill == new ContentId(skillKey));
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
            var content = new StunContent().Add(new TestContent().CreateWithBoundWhirlwind());
            content.Skills.Find(skill => skill.Key == "toughness").Armors = ArmorType.Heavy;
            content.Items.Add(new ItemDefinition { Key = "iron_armor", Kind = ItemKind.Equipment, MaxStack = 1, Equipment = EquipmentType.Armor, Armor = ArmorType.Heavy, Rank = 1, Price = 2000 });
            return content;
        }
    }
}
