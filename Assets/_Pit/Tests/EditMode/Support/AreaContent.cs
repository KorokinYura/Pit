using Pit.Sim.Content;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The test's area skills (Plan 06 M6), each 100% physical and landing in the tick it is ordered in (no ImpactTicks):
    /// spin hits every enemy around its user, blast every enemy around its target, sweep every enemy in a cone toward its target.
    /// </summary>
    public sealed class AreaContent
    {
        public const string Spin = "spin";
        public const string Blast = "blast";
        public const string Sweep = "sweep";
        /// <summary>Spin's Range, edge to edge.</summary>
        public const float SpinRange = 1f;
        public const float BlastRange = 3f;
        /// <summary>From the target's center to a body's edge.</summary>
        public const float BlastRadius = 1f;
        /// <summary>Sweep's Range, edge to edge.</summary>
        public const float SweepRange = 2f;
        /// <summary>The whole opening, in degrees.</summary>
        public const int SweepAngle = 90;

        /// <summary>Adds the skills to any content, for the test to give to whoever uses them.</summary>
        public ContentDefinitions Add(ContentDefinitions content)
        {
            content.Skills.Add(new SkillDefinition { Key = Spin, Target = SkillTarget.EnemiesAround, Range = SpinRange, CooldownTicks = 10, DamagePercent = 100 });
            content.Skills.Add(new SkillDefinition { Key = Blast, Target = SkillTarget.Enemy, Range = BlastRange, AreaRadius = BlastRadius, CooldownTicks = 10, DamagePercent = 100 });
            content.Skills.Add(new SkillDefinition { Key = Sweep, Target = SkillTarget.EnemiesInCone, Range = SweepRange, ConeAngle = SweepAngle, CooldownTicks = 10, DamagePercent = 100 });
            return content;
        }
    }
}
