using System.Collections.Generic;
using Pit.Sim.Content;

namespace Pit.Tests.Support
{
    /// <summary>An enemy that charges (Plan 08 M3): a calm boar with the shipped one's charge, and the test rat's body, bite and attack.</summary>
    public sealed class BoarContent
    {
        public const string Boar = "boar";
        public const string Charge = "boar_charge";
        /// <summary>The basic attack's range: it charges from wherever that doesn't reach.</summary>
        public const float MinRange = 0.5f;
        public const float Range = 5f;
        /// <summary>Tiles a second, a tenth of it a tick.</summary>
        public const float Speed = 8f;
        public const int Cooldown = 100;
        public const int DamagePercent = 150;
        /// <summary>From the arrival to the blow.</summary>
        public const int ImpactTicks = 2;
        private const int SturdyHp = 100_000;

        /// <summary>Adds the skill and the boar to the test content.</summary>
        public ContentDefinitions Add(ContentDefinitions content)
        {
            AddCharge(content);
            var rat = content.Enemies.Find(enemy => enemy.Key == "rat");
            var stats = rat.Stats;
            stats.MaxHp = SturdyHp;
            content.LootTables.Add(new LootTableDefinition { Key = "boar_loot" });
            content.Enemies.Add(new EnemyDefinition
            {
                Key = Boar,
                BodyRadius = rat.BodyRadius,
                Stats = stats,
                BasicAttackSkill = rat.BasicAttackSkill,
                Skills = new List<string> { Charge },
                LootTable = "boar_loot",
                AggroRange = rat.AggroRange,
                LeashRange = rat.LeashRange,
                Temperament = Temperament.Passive,
            });
            return content;
        }

        /// <summary>Adds the skill alone, for the test to give to another enemy.</summary>
        public ContentDefinitions AddCharge(ContentDefinitions content)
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
                DamagePercent = DamagePercent,
            });
            return content;
        }
    }
}
