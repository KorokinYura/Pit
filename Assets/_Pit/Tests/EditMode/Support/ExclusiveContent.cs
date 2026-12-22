using System.Collections.Generic;
using Pit.Sim.Content;
using Pit.Sim.Stats;

namespace Pit.Tests.Support
{
    /// <summary>
    /// Test content with exclusive buffs (Plan 06 M3 Task 5), on top of <see cref="LevelledContent"/>: battle_cry_fx
    /// (+20% Attack, 100 ticks) and rage_fx (+30% Attack, 200 ticks) in the group "attack", as shipped; the rage potion
    /// counts at level 3; battle_cry gains levels 4 and 5 (power 175 and 200, so level 5 gives +40%); guard_fx (+20%
    /// Defense, 100 ticks) is in the group "defense" and cast by guard, a Self buff known by no class (a test gives it);
    /// rally, a Group skill known by no class, heals 20% of max HP and applies battle_cry_fx.
    /// </summary>
    public sealed class ExclusiveContent
    {
        public const string AttackGroup = "attack";
        public const string Guard = "guard";
        public const string GuardEffect = "guard_fx";
        public const int PotionPriority = 3;
        public const string Rally = "rally";

        public ContentDefinitions Create()
        {
            var content = new LevelledContent().Create();
            content.Effects.Find(effect => effect.Key == "battle_cry_fx").ExclusiveGroup = AttackGroup;
            content.Effects.Find(effect => effect.Key == "rage_fx").ExclusiveGroup = AttackGroup;
            content.Items.Find(item => item.Key == "rage_potion").EffectPriority = PotionPriority;
            content.Skills.Find(skill => skill.Key == "battle_cry").Raises.AddRange(new[]
            {
                new SkillLevelDefinition { Level = 5, GoldCost = 400, CooldownTicks = 100, EffectPowerPercent = 175 },
                new SkillLevelDefinition { Level = 6, GoldCost = 500, CooldownTicks = 100, EffectPowerPercent = 200 },
            });
            content.Effects.Add(new EffectDefinition
            {
                Key = GuardEffect,
                DurationTicks = 100,
                ExclusiveGroup = "defense",
                Modifiers = new List<StatModifier> { new StatModifier { Stat = StatType.Defense, Percent = 20 } },
            });
            content.Skills.Add(new SkillDefinition { Key = Guard, Target = SkillTarget.Self, Range = 0f, CooldownTicks = 50, Effect = GuardEffect });
            content.Skills.Add(new SkillDefinition { Key = Rally, Target = SkillTarget.Group, Range = 6f, CooldownTicks = 50, HealPercent = 20, Effect = "battle_cry_fx" });
            return content;
        }
    }
}
