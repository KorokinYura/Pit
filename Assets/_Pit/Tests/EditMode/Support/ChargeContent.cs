using Pit.Sim.Content;

namespace Pit.Tests.Support
{
    /// <summary>The warrior's charge as it ships but for its weapons (Plan 06 M8), with <see cref="StunContent"/>'s stun, which the content must have.</summary>
    public sealed class ChargeContent
    {
        public const string Charge = "charge";
        /// <summary>Edge to edge, as every range here.</summary>
        public const float MinRange = 2f;
        public const float Range = 6f;
        public const float SecondLevelRange = 7f;
        public const float ThirdLevelRange = 8f;
        /// <summary>Tiles a second, a tenth of it a tick.</summary>
        public const float Speed = 10f;
        public const int Cooldown = 120;
        public const int ManaCost = 10;
        /// <summary>From the arrival to the blow.</summary>
        public const int ImpactTicks = 2;

        /// <summary>Adds the skill to any content that has the stun, for the test to give to whoever charges.</summary>
        public ContentDefinitions Add(ContentDefinitions content)
        {
            content.Skills.Add(new SkillDefinition
            {
                Key = Charge,
                Target = SkillTarget.Enemy,
                MinRange = MinRange,
                Range = Range,
                ChargeSpeed = Speed,
                ImpactTicks = ImpactTicks,
                CooldownTicks = Cooldown,
                ManaCost = ManaCost,
                DamagePercent = 100,
                Effect = StunContent.Stunned,
                Raises =
                {
                    new SkillLevelDefinition { Range = SecondLevelRange, CooldownTicks = Cooldown, ManaCost = ManaCost, DamagePercent = 100 },
                    new SkillLevelDefinition { Range = ThirdLevelRange, CooldownTicks = Cooldown, ManaCost = ManaCost, DamagePercent = 100 },
                },
            });
            return content;
        }
    }
}
