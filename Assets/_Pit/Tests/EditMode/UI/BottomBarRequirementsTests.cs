using System;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Tests.Support;
using Pit.UI.Common;
using UnityEngine;

namespace Pit.Tests.UI
{
    /// <summary>The bottom bar of a hero who holds nothing, on content with Whirlwind tied to swords and axes, as shipped.</summary>
    public sealed class BottomBarRequirementsTests
    {
        private BottomBarStage _stage = null!;

        [SetUp]
        public void CreateStage()
        {
            _stage = new BottomBarStage(content: new TestContent().CreateWithBoundWhirlwind());
        }

        [TearDown]
        public void DisposeStage()
        {
            _stage.Dispose();
        }

        /// <summary>
        /// A slot whose skill's requirements the hero doesn't meet is dimmed, darkened and greyed with its background; its
        /// tooltip names them in the warning color, and an axe put on lights the slot and the line while the pointer stays
        /// on it.
        /// </summary>
        [Test]
        public void Slot_RequirementsNotMet_DimmedTooltipInWarningColor()
        {
            _stage.SetSlot(_stage.Hero, 0, skillKey: "whirlwind");
            _stage.Refresh();
            var slot = _stage.View.Slots[0];
            var config = _stage.Ui.Config;
            string warning = $"<color=#{ColorUtility.ToHtmlStringRGBA(config.WarningColor)}>";

            Assert.That(slot.Dim.enabled, Is.True);
            Assert.That(slot.Icon.material, Is.SameAs(config.DimmedIconMaterial), "greyed");
            Assert.That(slot.Back.material, Is.SameAs(config.DimmedIconMaterial), "its background, tinted by role, too");
            _stage.Hover(slot);
            Assert.That(_stage.Tooltip.Description.text, Does.Contain($"{warning}Weapon: sword, axe</color>"));
            string text = _stage.Tooltip.Description.text;
            Assert.That(text.IndexOf("Cooldown ", StringComparison.Ordinal), Is.GreaterThan(0).And.LessThan(text.IndexOf("Weapon: ", StringComparison.Ordinal)), "what it needs after what it gives (Yura, 2026-12-21)");

            _stage.Sim.Equip(_stage.Hero, "great_axe", default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
            _stage.Refresh();

            Assert.That(slot.Dim.enabled, Is.False);
            Assert.That(slot.Icon.material, Is.Not.SameAs(config.DimmedIconMaterial));
            Assert.That(slot.Back.material, Is.Not.SameAs(config.DimmedIconMaterial));
            Assert.That(_stage.Tooltip.Description.text, Does.Contain("Weapon: sword, axe"));
            Assert.That(_stage.Tooltip.Description.text, Does.Not.Contain(warning));
        }

        /// <summary>Every filled slot while the stun lasts; a working stance keeps the ring that says it works on.</summary>
        [Test]
        public void Stunned_SlotsDimmed_WorkingToggleKeepsItsRing()
        {
            using var stage = new BottomBarStage(content: new StunContent().Add(new ToggleContent().Create()));
            stage.Sim.SetKnownLevel(stage.Hero, ToggleContent.Berserker, 1);
            stage.SetSlot(stage.Hero, 0, skillKey: ToggleContent.Berserker);
            stage.SetSlot(stage.Hero, 1, skillKey: "battle_cry");
            stage.SetSlot(stage.Hero, 2, itemKey: "rage_potion");
            stage.Sim.Give(stage.Hero, "rage_potion", 1);
            stage.Sim.SwitchToggle(stage.Hero, ToggleContent.Berserker, true);
            stage.Refresh();
            Assert.That(Dimmed(stage), Is.Empty, "precondition");

            stage.Sim.LandEffect(stage.Hero, StunContent.Stunned);
            stage.Refresh();

            Assert.That(Dimmed(stage), Is.EqualTo(new[] { 0, 1, 2 }), "not an empty one");
            var ring = stage.View.Slots[0].Light;
            Assert.That((ring.enabled, ring.sprite), Is.EqualTo((true, stage.View.ToggleOn)));

            stage.Sim.Tick(StunContent.StunnedTicks);
            stage.Refresh();
            Assert.That(Dimmed(stage), Is.Empty, "lit again");
        }

        /// <summary>
        /// A stun changes no line: mana still wakes a sleeping stance in it, and a cost the mana is short of is still one. Both slots
        /// are dimmed.
        /// </summary>
        [Test]
        public void Stunned_TooltipsKeepTheirLines_Dimmed()
        {
            var content = new StunContent().Add(new ToggleContent().Create());
            content.Skills.Find(skill => skill.Key == "battle_cry").ManaCost = 12;
            using var stage = new BottomBarStage(content: content);
            stage.Sim.SetKnownLevel(stage.Hero, ToggleContent.Berserker, 1);
            stage.SetSlot(stage.Hero, 0, skillKey: ToggleContent.Berserker);
            stage.SetSlot(stage.Hero, 1, skillKey: "battle_cry");
            stage.Sim.SetMana(stage.Hero, 0);
            stage.Sim.SwitchToggle(stage.Hero, ToggleContent.Berserker, true);
            stage.Refresh();
            var before = (TooltipOf(0), TooltipOf(1));
            string warning = default(ColorTag).Of(stage.Ui.Config.WarningColor);
            Assert.That(before.Item1, Does.Contain("Asleep: wakes at "), "precondition");
            Assert.That(before.Item2, Does.Contain($"{warning}Costs 12 mana</color>"), "precondition");

            stage.Sim.LandEffect(stage.Hero, StunContent.Stunned);
            stage.Sim.SetMana(stage.Hero, 0);
            stage.Refresh();

            Assert.That((TooltipOf(0), TooltipOf(1)), Is.EqualTo(before));
            Assert.That(Dimmed(stage), Is.EqualTo(new[] { 0, 1 }));

            string TooltipOf(int place)
            {
                stage.Hover(stage.View.Slots[place]);
                return stage.Tooltip.Description.text;
            }
        }

        /// <summary>A shot's range on the bar is the hero's, and follows its ShotRange while the pointer stays on the slot.</summary>
        [Test]
        public void Slot_Tooltip_ShotRange_IsTheHeros()
        {
            using var stage = new BottomBarStage(content: new ArcherContent().Create());
            stage.SetSlot(stage.Hero, 0, skillKey: ArcherContent.PowerShot);
            stage.Refresh();
            stage.Hover(stage.View.Slots[0]);
            Assert.That(default(DrawnText).Of(stage.Tooltip.Description), Does.Contain("\nShoots an arrow\n").And.Contain("\nRange 6\n"));

            stage.Sim.SetKnownLevel(stage.Hero, ArcherContent.EagleEye, 1);
            stage.Sim.Tick(2);
            stage.Refresh();

            Assert.That(default(DrawnText).Of(stage.Tooltip.Description), Does.Contain("\nRange 7\n"));
        }

        /// <summary>An upgraded skill's lines on the bar count the hero's upgrades, and follow one learned under the pointer (Plan 06 M6).</summary>
        [Test]
        public void Slot_Tooltip_UpgradedSkill_FollowsTheHerosUpgrades()
        {
            var content = new ArcherContent().Create();
            content.Skills.Add(new SkillDefinition { Key = "burst", IsPassive = true, UpgradedSkill = ArcherContent.PowerShot, ExtraAreaRadius = 1f });
            using var stage = new BottomBarStage(content: content);
            stage.SetSlot(stage.Hero, 0, skillKey: ArcherContent.PowerShot);
            stage.Refresh();
            stage.Hover(stage.View.Slots[0]);
            Assert.That(default(DrawnText).Of(stage.Tooltip.Description), Does.Contain("\nShoots an arrow\nDamage "));

            stage.Sim.SetKnownLevel(stage.Hero, "burst", 1);
            stage.Sim.Tick();
            stage.Refresh();

            Assert.That(default(DrawnText).Of(stage.Tooltip.Description), Does.Contain("\nShoots an arrow\nHits every enemy within 1 of the target\nDamage "));
        }

        /// <summary>Its name too: an upgrade that renames the skill, learned under the pointer, and the next character's own name.</summary>
        [Test]
        public void Slot_Tooltip_UpgradedName_FollowsTheHerosUpgrades()
        {
            using var stage = new BottomBarStage(heroes: 2, content: new ArcherContent().Create());
            foreach (var hero in stage.Heroes)
            {
                stage.SetSlot(hero, 0, skillKey: ArcherContent.PowerShot);
            }

            stage.Refresh();
            stage.Hover(stage.View.Slots[0]);
            string own = stage.Assets.SkillName(new ContentId(ArcherContent.PowerShot));
            Assert.That(stage.Tooltip.Name.text, Is.EqualTo(own));

            stage.Sim.SetKnownLevel(stage.Hero, ArcherContent.BurstingShot, 1);
            stage.Refresh();
            Assert.That(stage.Tooltip.Name.text, Is.EqualTo("Bursting power shot"));

            stage.Selection.TrySelect(stage.Heroes[1]);
            stage.Refresh();
            Assert.That(stage.Tooltip.Name.text, Is.EqualTo(own), "the other hero knows no upgrade");
        }

        /// <summary>A skill's tooltip on the bar says its known level alone (Plan 06 M3; Yura, 2026-12-25), and says it again when the skill is raised under the pointer.</summary>
        [Test]
        public void Slot_Tooltip_KnownLevel_FollowsARaise()
        {
            using var stage = new BottomBarStage(content: new LevelledContent().Create());
            stage.SetSlot(stage.Hero, 0, skillKey: "battle_cry");
            stage.Refresh();
            stage.Hover(stage.View.Slots[0]);
            Assert.That(default(DrawnText).Of(stage.Tooltip.Description), Does.StartWith("Level 1\n").And.Contain("Physical attack +20%\nDuration 10 s").And.EndWith("Cooldown 15 s"));

            stage.Sim.SetKnownLevel(stage.Hero, "battle_cry", 3);
            stage.Refresh();

            Assert.That(default(DrawnText).Of(stage.Tooltip.Description), Does.StartWith("Level 3\n").And.Contain("Physical attack +30%\nDuration 10 s").And.EndWith("Cooldown 10 s"));
        }

        /// <summary>The places of the first page whose slots are dimmed.</summary>
        private int[] Dimmed(BottomBarStage stage)
        {
            var slots = stage.View.Slots;
            return Enumerable.Range(0, slots.Count).Where(place => slots[place].Dim.enabled).ToArray();
        }
    }
}
