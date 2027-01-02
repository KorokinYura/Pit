#nullable enable
using System.Collections.Generic;

namespace Pit.Sim.Content
{
    /// <summary>Ids that references may point to, collected before building so order between kinds does not matter.</summary>
    internal sealed class KnownIds
    {
        public HashSet<ContentId> Skills = new HashSet<ContentId>();
        public HashSet<ContentId> Effects = new HashSet<ContentId>();
        public HashSet<ContentId> Enemies = new HashSet<ContentId>();
        /// <summary>Enemies of BodyRadius ContentBlobBuilder.MaxNarrowBodyRadius or more.</summary>
        public HashSet<ContentId> WideEnemies = new HashSet<ContentId>();
        /// <summary>Enemies with a skill that calls others (SkillDefinition.Summon).</summary>
        public HashSet<ContentId> SummoningEnemies = new HashSet<ContentId>();
        public HashSet<ContentId> Items = new HashSet<ContentId>();
        public HashSet<ContentId> LootTables = new HashSet<ContentId>();
        public HashSet<ContentId> Locations = new HashSet<ContentId>();
        /// <summary>The locations that are a hub.</summary>
        public HashSet<ContentId> Hubs = new HashSet<ContentId>();
        /// <summary>The locations with a key.</summary>
        public HashSet<ContentId> BossLocations = new HashSet<ContentId>();
        /// <summary>The NPCs that stand in a location.</summary>
        public HashSet<ContentId> Npcs = new HashSet<ContentId>();
        public HashSet<ContentId> Quests = new HashSet<ContentId>();
        public HashSet<ContentId> PassiveSkills = new HashSet<ContentId>();
        /// <summary>The skills a class, an enemy or an item names as its basic attack; a key missing from content too.</summary>
        public HashSet<ContentId> BasicAttacks = new HashSet<ContentId>();
        /// <summary>Items of kind SkillBook.</summary>
        public HashSet<ContentId> SkillBooks = new HashSet<ContentId>();
        /// <summary>Items of kind BossKey.</summary>
        public HashSet<ContentId> BossKeys = new HashSet<ContentId>();
        public HashSet<ContentId> Recipes = new HashSet<ContentId>();
        /// <summary>The recipes known from the start.</summary>
        public HashSet<ContentId> StartRecipes = new HashSet<ContentId>();
    }
}
