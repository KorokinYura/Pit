using System.Collections.Generic;
using Pit.Sim.Content;
using Pit.Sim.Stats;

namespace Pit.Tests.Support
{
    /// <summary>
    /// Test content with toggle skills (Plan 06 M4 Task 5), on top of <see cref="LevelledContent"/>: the warrior's stances of
    /// the group "stance", as shipped, berserker (+25% Attack, −20% Defense) and guard (+30% Defense, −15% Attack), at power
    /// 100/120/140, raised at character levels 2 and 3 for 100 gold each; and blade focus, a toggle without a group (+10% max
    /// HP) that needs a one-handed sword. Each drains half a point of mana a second. No class knows them: a test gives them.
    /// </summary>
    public sealed class ToggleContent
    {
        public const string Berserker = "berserker_stance";
        public const string BerserkerEffect = "berserker_stance_fx";
        public const string Guard = "guard_stance";
        public const string GuardEffect = "guard_stance_fx";
        public const string BladeFocus = "blade_focus";
        public const string BladeFocusEffect = "blade_focus_fx";
        public const string Group = "stance";
        public const int Drain = 50;

        public ContentDefinitions Create()
        {
            var content = new LevelledContent().Create();
            AddToggle(content, Berserker, BerserkerEffect, Group, Percent(StatType.Attack, 25), Percent(StatType.Defense, -20)).Raises.AddRange(Raises());
            AddToggle(content, Guard, GuardEffect, Group, Percent(StatType.Defense, 30), Percent(StatType.Attack, -15)).Raises.AddRange(Raises());
            AddToggle(content, BladeFocus, BladeFocusEffect, string.Empty, Percent(StatType.MaxHp, 10)).Weapons = WeaponType.OneHandedSword;
            return content;
        }

        /// <summary>The same content with the berserker stance among the warrior's starting skills.</summary>
        public ContentDefinitions CreateWithStartingToggle()
        {
            var content = Create();
            content.Classes.Find(characterClass => characterClass.Key == "warrior").Skills.Add(Berserker);
            return content;
        }

        private SkillDefinition AddToggle(ContentDefinitions content, string key, string effect, string group, params StatModifier[] modifiers)
        {
            content.Effects.Add(new EffectDefinition { Key = effect, DurationTicks = 0, Modifiers = new List<StatModifier>(modifiers) });
            var skill = new SkillDefinition { Key = key, Target = SkillTarget.Self, IsToggle = true, ToggleGroup = group, ManaDrain = Drain, Effect = effect };
            content.Skills.Add(skill);
            return skill;
        }

        private SkillLevelDefinition[] Raises()
        {
            return new[]
            {
                new SkillLevelDefinition { Level = 2, GoldCost = 100, ManaDrain = Drain, EffectPowerPercent = 120 },
                new SkillLevelDefinition { Level = 3, GoldCost = 100, ManaDrain = Drain, EffectPowerPercent = 140 },
            };
        }

        private StatModifier Percent(StatType stat, int value)
        {
            return new StatModifier { Stat = stat, Percent = value };
        }
    }
}
