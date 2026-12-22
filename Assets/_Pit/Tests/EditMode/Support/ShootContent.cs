using Pit.Sim.Content;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The test skill shoot (Plan 06 M5): an arrow of 100% physical that leaves in the tick it is ordered in (no
    /// ImpactTicks) and flies 12 tiles a second, 1.2 a tick.
    /// </summary>
    public sealed class ShootContent
    {
        public const string Shoot = "shoot";

        /// <summary>Adds the skill to any content, for the test to give to whoever shoots.</summary>
        public ContentDefinitions Add(ContentDefinitions content, float range = 7f, int cooldownTicks = 10)
        {
            content.Skills.Add(new SkillDefinition { Key = Shoot, Target = SkillTarget.Enemy, Range = range, CooldownTicks = cooldownTicks, DamagePercent = 100, ProjectileSpeed = 12f });
            return content;
        }
    }
}
