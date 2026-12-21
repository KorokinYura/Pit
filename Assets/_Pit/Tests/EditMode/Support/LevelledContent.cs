using System.Collections.Generic;
using Pit.Sim.Content;
using Pit.Sim.Stats;

namespace Pit.Tests.Support
{
    /// <summary>
    /// Test content with skill levels (Plan 06 M3): strike, an attack of 100/150/200% with cooldowns 10/8/6 (known by no
    /// class: a test gives it); battle_cry at 100/125/150% power with cooldowns 150/120/100; second_wind healing 30/50%;
    /// toughness giving 10/15% max HP. Raising needs: strike level 2 a character level 2 and 100 gold, level 3 a level 3,
    /// 200 gold and a Rare spellbook; battle_cry level 2 a level 2 and 100 gold, level 3 a level 4 and 300 gold;
    /// second_wind level 2 a level 4 and no gold; toughness level 2 a level 3 and 200 gold.
    /// </summary>
    public sealed class LevelledContent
    {
        public const string Strike = "strike";

        public ContentDefinitions Create()
        {
            var content = new TestContent().Create();
            content.Skills.Add(new SkillDefinition
            {
                Key = Strike,
                Target = SkillTarget.Enemy,
                Range = 0.5f,
                CooldownTicks = 10,
                DamagePercent = 100,
                Raises =
                {
                    new SkillLevelDefinition { Level = 2, GoldCost = 100, CooldownTicks = 8, DamagePercent = 150 },
                    new SkillLevelDefinition { Level = 3, GoldCost = 200, Book = "rare_spellbook", CooldownTicks = 6, DamagePercent = 200 },
                },
            });
            Skill(content, "battle_cry").Raises.AddRange(new[]
            {
                new SkillLevelDefinition { Level = 2, GoldCost = 100, CooldownTicks = 120, EffectPowerPercent = 125 },
                new SkillLevelDefinition { Level = 4, GoldCost = 300, CooldownTicks = 100, EffectPowerPercent = 150 },
            });
            Skill(content, "second_wind").Raises.Add(new SkillLevelDefinition { Level = 4, CooldownTicks = 300, HealPercent = 50 });
            Skill(content, "toughness").Raises.Add(new SkillLevelDefinition
            {
                Level = 3,
                GoldCost = 200,
                PassiveModifiers = new List<StatModifier> { new StatModifier { Stat = StatType.MaxHp, Percent = 15 } },
            });
            return content;
        }

        private SkillDefinition Skill(ContentDefinitions content, string key)
        {
            return content.Skills.Find(skill => skill.Key == key);
        }
    }
}
