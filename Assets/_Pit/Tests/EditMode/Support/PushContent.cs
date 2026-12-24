using Pit.Sim.Content;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The test's skills that knock back (Plan 06 M8), each landing in the tick it is ordered in (no ImpactTicks): the shipped
    /// wave's shape and numbers, and shove, a blow at one enemy.
    /// </summary>
    public sealed class PushContent
    {
        /// <summary>Every enemy around its user, without damage.</summary>
        public const string Wave = "force_wave";
        /// <summary>Edge to edge.</summary>
        public const float WaveRange = 2f;
        public const float WaveDistance = 2.5f;
        /// <summary>The ticks its push takes at 8 tiles a second and 10 ticks: 2.5 tiles by at most 0.8 a tick.</summary>
        public const int WaveTicks = 4;
        public const int WaveCooldown = 120;
        public const int SecondLevelCooldown = 100;
        /// <summary>100% physical within a tile of one enemy.</summary>
        public const string Shove = "shove";
        public const float ShoveDistance = 1f;

        /// <summary>Adds the skills to any content, for the test to give to whoever pushes.</summary>
        public ContentDefinitions Add(ContentDefinitions content)
        {
            content.Skills.Add(new SkillDefinition
            {
                Key = Wave,
                Target = SkillTarget.EnemiesAround,
                Range = WaveRange,
                CooldownTicks = WaveCooldown,
                PushDistance = WaveDistance,
                Raises = { new SkillLevelDefinition { CooldownTicks = SecondLevelCooldown } },
            });
            content.Skills.Add(new SkillDefinition { Key = Shove, Target = SkillTarget.Enemy, Range = 1f, CooldownTicks = 10, DamagePercent = 100, PushDistance = ShoveDistance });
            return content;
        }
    }
}
