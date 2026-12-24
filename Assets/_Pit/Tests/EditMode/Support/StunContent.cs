using Pit.Sim.Content;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The test's stuns (Plan 06 M8) and the skill bash that lands the shorter one in the tick it is ordered in (no
    /// ImpactTicks); and venom, a poison of two hits 30 ticks apart from an attack of
    /// <see cref="VenomAttack"/>, for what a resistance leaves of it.
    /// </summary>
    public sealed class StunContent
    {
        public const string Stunned = "stunned";
        public const int StunnedTicks = 15;
        /// <summary>Another stun, a longer one.</summary>
        public const string Dazed = "dazed";
        public const int DazedTicks = 40;
        public const string Venom = "slow_venom";
        public const int VenomTicks = 60;
        public const int VenomInterval = 30;
        public const int VenomAttack = 10;
        /// <summary>80% of <see cref="VenomAttack"/>.</summary>
        public const int VenomDamage = 8;
        /// <summary>100% physical within a tile of one enemy, with the stun.</summary>
        public const string Bash = "bash";
        public const int BashCooldown = 40;

        /// <summary>Adds the effects and the skill to any content, for the test to give to whoever stuns.</summary>
        public ContentDefinitions Add(ContentDefinitions content)
        {
            content.Effects.Add(new EffectDefinition { Key = Stunned, IsDebuff = true, IsStun = true, DurationTicks = StunnedTicks });
            content.Effects.Add(new EffectDefinition { Key = Dazed, IsDebuff = true, IsStun = true, DurationTicks = DazedTicks });
            content.Effects.Add(new EffectDefinition { Key = Venom, IsDebuff = true, DurationTicks = VenomTicks, HitAttackPercent = 80, HitIntervalTicks = VenomInterval });
            content.Skills.Add(new SkillDefinition { Key = Bash, Target = SkillTarget.Enemy, Range = 1f, CooldownTicks = BashCooldown, DamagePercent = 100, Effect = Stunned });
            return content;
        }
    }
}
