using Pit.Sim.Content;

namespace Pit.Tests.Support
{
    /// <summary>
    /// Mana for an ally and a heal for several (Plan 07 M3): mana_transfer gives an ally within 5 who doesn't know it 20, 30 or 40
    /// points for 10, 15 or 20; group_heal heals everyone within 3 by 10 points, on autobattle from two wounded on, and ally_heal
    /// one within 5 by as much. All land at once.
    /// </summary>
    public sealed class ManaTransferContent
    {
        public const string Transfer = "mana_transfer";
        public const string GroupHeal = "group_heal";
        public const string AllyHeal = "ally_heal";
        public const int ManaCost = 10;
        public const int ManaAmount = 20;
        public const float GroupRange = 3f;

        /// <summary>Adds them to any content.</summary>
        public ContentDefinitions Add(ContentDefinitions content)
        {
            content.Skills.Add(new SkillDefinition
            {
                Key = Transfer,
                Target = SkillTarget.Ally,
                Kind = SkillKind.Magic,
                Range = 5f,
                CooldownTicks = 100,
                ManaCost = ManaCost,
                ManaAmount = ManaAmount,
                SkipsItsKnowers = true,
                Raises = { Raise(15, 30), Raise(20, 40) },
            });
            content.Skills.Add(new SkillDefinition { Key = GroupHeal, Target = SkillTarget.Group, Kind = SkillKind.Magic, Range = GroupRange, CooldownTicks = 150, HealAmount = 10, LeastInNeed = 2 });
            content.Skills.Add(new SkillDefinition { Key = AllyHeal, Target = SkillTarget.Ally, Kind = SkillKind.Magic, Range = 5f, CooldownTicks = 30, HealAmount = 10 });
            return content;
        }

        private SkillLevelDefinition Raise(int manaCost, int manaAmount)
        {
            return new SkillLevelDefinition { Level = 1, CooldownTicks = 100, ManaCost = manaCost, ManaAmount = manaAmount };
        }
    }
}
