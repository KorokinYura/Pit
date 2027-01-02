using System.Collections.Generic;
using Pit.Sim.Content;

namespace Pit.Tests.Support
{
    /// <summary>
    /// A boss that calls its pack (Plan 08 M4): a leader that howls at 70% and 35% of its health, the calm wolves of its clan that
    /// then come, and the den it stands in; and a leaper, which jumps at the farthest character it covers. The ranges, times and counts
    /// are the shipped ones', the bodies and blows mostly the test rat's.
    /// </summary>
    public sealed class PackContent
    {
        public const string Leader = "leader";
        public const string Howl = "howl";
        public const int HowlTicks = 10;
        public const int FirstTrigger = 70;
        public const int SecondTrigger = 35;
        public const int LeaderHp = 1000;

        public const string Wolf = "wolf";
        public const int WolvesACall = 4;
        public const int WolfXp = 110;
        public const string WolfLoot = "wolf_loot";
        public const string Clan = "pack";
        /// <summary>Tiles from the leader the called ones appear in.</summary>
        public const float MinDistance = 6f;
        public const float MaxDistance = 10f;

        public const string Leaper = "leaper";
        public const string Leap = "leap";
        public const float LeapMinRange = 2f;
        public const float LeapRange = 8f;
        public const int LeapCooldown = 100;
        public const int LeapImpactTicks = 2;
        private const float AggroRange = 8f;
        private const float LeashRange = 30f;
        private const int SturdyHp = 100_000;

        /// <summary>Adds the howl, the leader and the wolf to the test content.</summary>
        public ContentDefinitions Add(ContentDefinitions content)
        {
            content.Skills.Add(new SkillDefinition
            {
                Key = Howl,
                Target = SkillTarget.Self,
                ImpactTicks = HowlTicks,
                Summon = Wolf,
                SummonCount = WolvesACall,
                SummonMinDistance = MinDistance,
                SummonMaxDistance = MaxDistance,
                HealthTriggers = new List<int> { FirstTrigger, SecondTrigger },
            });
            var leader = AddEnemy(content, Leader, LeaderHp, Temperament.Aggressive);
            leader.Skills.Add(Howl);
            (leader.Clan, leader.AssistRange) = (Clan, 20f);
            var wolf = AddEnemy(content, Wolf, 130, Temperament.Passive);
            (wolf.Clan, wolf.AssistRange, wolf.XpReward) = (Clan, 20f, WolfXp);
            content.LootTables.Find(table => table.Key == WolfLoot).Entries.Add(new LootEntryDefinition { Item = "leather", ChancePermille = 1000, Min = 1, Max = 1 });
            return content;
        }

        /// <summary>Adds all of <see cref="Add"/> and the den of <see cref="TestContent.AddDen"/> with the leader in it.</summary>
        public ContentDefinitions AddWithDen(ContentDefinitions content)
        {
            new TestContent().AddDen(Add(content));
            DenOf(content).SpawnZones[0].Enemy = Leader;
            return content;
        }

        public LocationDefinition DenOf(ContentDefinitions content)
        {
            return content.Locations.Find(location => location.Key == TestContent.Den);
        }

        /// <summary>Adds the leap and an enemy with it that no test kills.</summary>
        public ContentDefinitions AddLeaper(ContentDefinitions content)
        {
            AddLeap(content);
            AddEnemy(content, Leaper, SturdyHp, Temperament.Aggressive).Skills.Add(Leap);
            return content;
        }

        /// <summary>Adds the skill alone, for the test to give to another enemy.</summary>
        public ContentDefinitions AddLeap(ContentDefinitions content)
        {
            content.Skills.Add(new SkillDefinition
            {
                Key = Leap,
                Target = SkillTarget.Enemy,
                MinRange = LeapMinRange,
                Range = LeapRange,
                PicksFarthest = true,
                ChargeSpeed = 10f,
                ImpactTicks = LeapImpactTicks,
                CooldownTicks = LeapCooldown,
                DamagePercent = 150,
            });
            return content;
        }

        private EnemyDefinition AddEnemy(ContentDefinitions content, string key, int maxHp, Temperament temperament)
        {
            var rat = content.Enemies.Find(enemy => enemy.Key == "rat");
            var stats = rat.Stats;
            stats.MaxHp = maxHp;
            content.LootTables.Add(new LootTableDefinition { Key = $"{key}_loot" });
            var enemy = new EnemyDefinition
            {
                Key = key,
                BodyRadius = rat.BodyRadius,
                Stats = stats,
                BasicAttackSkill = rat.BasicAttackSkill,
                LootTable = $"{key}_loot",
                AggroRange = AggroRange,
                LeashRange = LeashRange,
                Temperament = temperament,
            };
            content.Enemies.Add(enemy);
            return enemy;
        }
    }
}
