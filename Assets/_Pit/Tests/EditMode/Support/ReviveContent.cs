using Pit.Sim.Content;
using Pit.Sim.Stats;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The test skill resurrection (Plan 06 M7) with the shipped skill's values, but bound to a staff: a dead member of the
    /// group within 5 tiles gets up with 30/45/60% of its health and mana; 40 mana, landing 20 ticks after its start. And the
    /// scroll that raises one within 2 tiles at once, as the shipped one does.
    /// </summary>
    public sealed class ReviveContent
    {
        public const string Resurrection = "resurrection";
        public const string Staff = "test_staff";
        public const string Scroll = "resurrection_scroll";
        /// <summary>The scroll's use skill, whose cooldown is the scroll's.</summary>
        public const string ReadScroll = "read_resurrection";
        /// <summary>From the user's edge to the place the body lies at.</summary>
        public const float Range = 5f;
        /// <summary>The scroll's, measured the same way.</summary>
        public const float ScrollRange = 2f;
        public const int ImpactTicks = 20;
        public const int ManaCost = 40;
        public const int Percent = 30;

        /// <summary>Adds the skill, its staff and the scroll to any content, for the test to give to whoever raises.</summary>
        public ContentDefinitions Add(ContentDefinitions content, int percent = Percent)
        {
            content.Items.Add(new ItemDefinition { Key = Staff, Kind = ItemKind.Equipment, MaxStack = 1, Equipment = EquipmentType.OneHandedWeapon, Weapon = WeaponType.OneHandedStaff, AttackSpeed = 100, Price = 300, Modifiers = { new StatModifier { Stat = StatType.Attack, Flat = 12 }, new StatModifier { Stat = StatType.MagicAttack, Flat = 1 } } });
            content.Skills.Add(new SkillDefinition
            {
                Key = Resurrection,
                Target = SkillTarget.FallenAlly,
                Kind = SkillKind.Magic,
                Range = Range,
                ImpactTicks = ImpactTicks,
                CooldownTicks = 600,
                ManaCost = ManaCost,
                RevivePercent = percent,
                Weapons = WeaponType.OneHandedStaff,
                Raises =
                {
                    new SkillLevelDefinition { Level = 5, GoldCost = 800, CooldownTicks = 600, ManaCost = ManaCost, RevivePercent = 45 },
                    new SkillLevelDefinition { Level = 8, GoldCost = 2000, CooldownTicks = 600, ManaCost = ManaCost, RevivePercent = 60 },
                },
            });
            content.Skills.Add(new SkillDefinition { Key = ReadScroll, Target = SkillTarget.FallenAlly, Kind = SkillKind.Magic, Range = ScrollRange, CooldownTicks = 600, RevivePercent = Percent });
            content.Items.Add(new ItemDefinition { Key = Scroll, Kind = ItemKind.Consumable, MaxStack = 20, Price = 200, UseSkill = ReadScroll, UseTrigger = ConsumableTrigger.FallenMember });
            return content;
        }
    }
}
