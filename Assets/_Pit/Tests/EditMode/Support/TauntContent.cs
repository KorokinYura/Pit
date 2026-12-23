using System.Collections.Generic;
using Pit.Sim.Content;
using Pit.Sim.Stats;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The test skill taunt (Plan 06 M7), landing in the tick it is ordered in (no ImpactTicks): every enemy within 4 tiles
    /// attacks only its user for 6 seconds and deals half its damage; it deals none itself, and each level only shortens its cooldown.
    /// </summary>
    public sealed class TauntContent
    {
        public const string Taunt = "taunt";
        public const string Taunted = "taunted";
        /// <summary>Edge to edge.</summary>
        public const float Range = 4f;
        public const int DurationTicks = 60;
        public const int CooldownTicks = 150;
        public const int SecondLevelCooldownTicks = 130;

        /// <summary>Adds the skill and its effect to any content, for the test to give to whoever taunts.</summary>
        public ContentDefinitions Add(ContentDefinitions content)
        {
            content.Effects.Add(new EffectDefinition
            {
                Key = Taunted,
                IsDebuff = true,
                IsTaunt = true,
                DurationTicks = DurationTicks,
                Modifiers = new List<StatModifier> { new StatModifier { Stat = StatType.DamageDealt, Flat = -50 } },
            });
            content.Skills.Add(new SkillDefinition
            {
                Key = Taunt,
                Target = SkillTarget.EnemiesAround,
                Range = Range,
                CooldownTicks = CooldownTicks,
                Effect = Taunted,
                Raises = { new SkillLevelDefinition { CooldownTicks = SecondLevelCooldownTicks } },
            });
            return content;
        }
    }
}
