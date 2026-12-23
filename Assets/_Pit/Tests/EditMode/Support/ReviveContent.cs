using Pit.Sim.Content;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The test skill resurrection (Plan 06 M7) with the shipped skill's values, and the wand it needs: a dead member of the
    /// group within 5 tiles gets up with 30/45/60% of its health and mana; 40 mana, landing 20 ticks after its start.
    /// </summary>
    public sealed class ReviveContent
    {
        public const string Resurrection = "resurrection";
        public const string Wand = "test_wand";
        /// <summary>From the user's edge to the place the body lies at.</summary>
        public const float Range = 5f;
        public const int ImpactTicks = 20;
        public const int ManaCost = 40;
        public const int Percent = 30;

        /// <summary>Adds the skill and the wand to any content, for the test to give to whoever raises.</summary>
        public ContentDefinitions Add(ContentDefinitions content, int percent = Percent)
        {
            content.Items.Add(new ItemDefinition { Key = Wand, Kind = ItemKind.Equipment, MaxStack = 1, Equipment = EquipmentType.OneHandedWeapon, Weapon = WeaponType.Wand, Price = 300 });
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
                Weapons = WeaponType.Wand,
                Raises =
                {
                    new SkillLevelDefinition { Level = 5, GoldCost = 800, CooldownTicks = 600, ManaCost = ManaCost, RevivePercent = 45 },
                    new SkillLevelDefinition { Level = 8, GoldCost = 2000, CooldownTicks = 600, ManaCost = ManaCost, RevivePercent = 60 },
                },
            });
            return content;
        }
    }
}
