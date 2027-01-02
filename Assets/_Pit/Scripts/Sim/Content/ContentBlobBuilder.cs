#nullable enable
using System.Collections.Generic;
using Pit.Sim.AI;
using Pit.Sim.Economy;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.Content
{
    /// <summary>
    /// Turns <see cref="ContentDefinitions"/> into a <see cref="ContentBlob"/>: resolves keys to ids, validates
    /// references and sorts every array by id. The result uses Allocator.Persistent; the caller owns and disposes it.
    /// Each content area is built and checked by its own builder (classes, skills, effects, enemies, sets, items,
    /// locations, quests); this class runs them in a fixed order, which decides which check fails first.
    /// </summary>
    public sealed class ContentBlobBuilder
    {
        /// <summary>
        /// A class's body must be narrower than one nav grid cell (1 unit): pathfinding and region connectivity assume any
        /// one-cell corridor is passable, so a wider body gets stuck there forever. An enemy at this radius or more is a
        /// wide one: its zones must stand where no passage is one cell wide (the tight-space check of <see cref="LocationContentBuilder"/>).
        /// </summary>
        internal const float MaxNarrowBodyRadius = 0.5f;

        /// <summary>
        /// An enemy's body must be narrower than a diagonal gap, where two blocked cells are two steps apart on both
        /// axes (about 1.41 units between their corners): a guard, not a balance value.
        /// </summary>
        public const float MaxWideBodyRadius = 0.7f;

        /// <summary>The longest skill swing in ticks: a guard against overflowing tick math, not a balance value.</summary>
        public const int MaxImpactTicks = 10000;

        /// <summary>The most hits of one use of a skill, its upgrades' extra ones counted: a guard against content typos, not a balance value.</summary>
        public const int MaxHitCount = 10;

        /// <summary>The narrowest cone of an EnemiesInCone skill, in degrees: a guard against content typos, not a balance value.</summary>
        public const int MinConeAngle = 10;

        /// <summary>The widest cone, in degrees: a half circle, the most Pit.Sim.Combat.ConeArea can measure.</summary>
        public const int MaxConeAngle = 180;

        /// <summary>The most enemies one use of a skill calls: a guard against content typos, not a balance value.</summary>
        public const int MaxSummonCount = 8;

        /// <summary>The most health triggers of a skill that calls enemies: a guard against content typos, not a balance value.</summary>
        public const int MaxHealthTriggers = 4;

        /// <summary>The most enemies one spawn zone holds: a guard against content typos, not a balance value.</summary>
        public const int MaxZoneEnemies = 1000;

        /// <summary>
        /// Every known WeaponType bit (the highest is TwoHandedStaff), for the item and skill type checks: a value appended to the enum
        /// must be added here.
        /// </summary>
        internal const WeaponType KnownWeaponTypes = (WeaponType)((int)WeaponType.TwoHandedStaff * 2 - 1);

        /// <summary>
        /// Every known ArmorType bit (the highest is Heavy), for the item and skill type checks: a value appended to the enum
        /// must be added here.
        /// </summary>
        internal const ArmorType KnownArmorTypes = (ArmorType)((int)ArmorType.Heavy * 2 - 1);

        private readonly ContentKeys _keys;
        private readonly ClassContentBuilder _classes;
        private readonly SkillContentBuilder _skills;
        private readonly EffectContentBuilder _effects;
        private readonly EnemyContentBuilder _enemies;
        private readonly SetContentBuilder _sets;
        private readonly ItemContentBuilder _items;
        private readonly LocationContentBuilder _locations;
        private readonly QuestContentBuilder _quests;

        public ContentBlobBuilder()
        {
            _keys = new ContentKeys();
            var units = new UnitContentChecks();
            var blocks = new BlockContentChecks();
            _classes = new ClassContentBuilder(_keys, units);
            _skills = new SkillContentBuilder(_keys, blocks);
            _effects = new EffectContentBuilder(_keys, blocks);
            _enemies = new EnemyContentBuilder(_keys, units);
            _sets = new SetContentBuilder(_keys, blocks);
            _items = new ItemContentBuilder(_keys, blocks);
            _locations = new LocationContentBuilder(_keys);
            _quests = new QuestContentBuilder(_keys);
        }

        /// <param name="economy">The economy config the content is checked against (the crystal item and its value); its
        /// default configures no crystal item, so no crystal checks run.</param>
        /// <param name="decisions">The AI config enemy reach is checked against (MinSearchRadius, and DefaultSearchRadius for a
        /// charge that picks the farthest); its default has no search range, so the check is skipped.</param>
        public BlobAssetReference<ContentBlob> Build(ContentDefinitions definitions, EconomyRules economy = default, DecisionRules decisions = default)
        {
            var ids = new KnownIds
            {
                Skills = _keys.CollectIds(definitions.Skills, skill => skill.Key, "skill"),
                Effects = _keys.CollectIds(definitions.Effects, effect => effect.Key, "effect"),
                Enemies = _keys.CollectIds(definitions.Enemies, enemy => enemy.Key, "enemy"),
                WideEnemies = new HashSet<ContentId>(definitions.Enemies.FindAll(enemy => enemy.BodyRadius >= MaxNarrowBodyRadius).ConvertAll(enemy => new ContentId(enemy.Key))),
                SummoningEnemies = new HashSet<ContentId>(definitions.Enemies.FindAll(enemy => definitions.Skills.Exists(skill => skill.SummonCount > 0 && enemy.Skills.Contains(skill.Key))).ConvertAll(enemy => new ContentId(enemy.Key))),
                Items = _keys.CollectIds(definitions.Items, item => item.Key, "item"),
                LootTables = _keys.CollectIds(definitions.LootTables, table => table.Key, "loot table"),
                Locations = _keys.CollectIds(definitions.Locations, location => location.Key, "location"),
                Hubs = new HashSet<ContentId>(definitions.Locations.FindAll(location => location.IsHub).ConvertAll(location => new ContentId(location.Key))),
                BossLocations = new HashSet<ContentId>(definitions.Locations.FindAll(location => !string.IsNullOrEmpty(location.KeyItem)).ConvertAll(location => new ContentId(location.Key))),
                Quests = _keys.CollectIds(definitions.Quests, quest => quest.Key, "quest"),
                PassiveSkills = new HashSet<ContentId>(definitions.Skills.FindAll(skill => skill.IsPassive).ConvertAll(skill => new ContentId(skill.Key))),
                SkillBooks = new HashSet<ContentId>(definitions.Items.FindAll(item => item.Kind == ItemKind.SkillBook).ConvertAll(item => new ContentId(item.Key))),
                BossKeys = new HashSet<ContentId>(definitions.Items.FindAll(item => item.Kind == ItemKind.BossKey).ConvertAll(item => new ContentId(item.Key))),
            };
            CollectBasicAttacks(definitions, ids.BasicAttacks);
            // One without a key is refused with its location (LocationContentBuilder), not here.
            definitions.Locations.ForEach(location => ids.Npcs.UnionWith(location.Npcs.FindAll(npc => !string.IsNullOrEmpty(npc.Key)).ConvertAll(npc => new ContentId(npc.Key))));
            _keys.CollectIds(definitions.Classes, characterClass => characterClass.Key, "class");
            _keys.CollectIds(definitions.Shops, shop => shop.Key, "shop");
            ids.Recipes = _keys.CollectIds(definitions.Recipes, recipe => recipe.Key, "recipe");
            ids.StartRecipes = new HashSet<ContentId>(definitions.Recipes.FindAll(recipe => recipe.IsKnownFromStart).ConvertAll(recipe => new ContentId(recipe.Key)));
            _keys.CollectIds(definitions.Sets, set => set.Key, "set");

            var builder = new BlobBuilder(Allocator.Temp);
            try
            {
                ref var root = ref builder.ConstructRoot<ContentBlob>();
                _classes.BuildClasses(ref builder, ref root, definitions.Classes, definitions.Items, definitions.Skills, ids);
                _skills.BuildSkills(ref builder, ref root, definitions.Skills, ids);
                _effects.BuildEffects(ref builder, ref root, definitions.Effects, ids);
                _effects.RejectBadChances(definitions);
                _effects.RejectChancyBuffs(definitions);
                _effects.RejectChancyStuns(definitions);
                _effects.RejectRaisedEnemyShotRange(definitions);
                _effects.RejectBaseStatsOnEnemies(definitions);
                _effects.RejectBadTaunts(definitions);
                _skills.RejectBadToggles(definitions);
                _effects.RejectDebuffsOnFriends(definitions);
                _effects.RejectBuffsWithHits(definitions);
                _effects.RejectBadLaunches(definitions);
                _skills.RejectBadFixedSkills(definitions);
                _skills.RejectBadUpgrades(definitions, ids);
                _effects.RejectBadExtraEffects(definitions);
                _skills.RejectRaiseBelowLearning(definitions);
                _enemies.BuildEnemies(ref builder, ref root, definitions.Enemies, definitions.Skills, ids);
                var setsOfItem = _sets.CollectSetPieces(definitions.Sets, definitions.Items, ids);
                _items.BuildItems(ref builder, ref root, definitions.Items, definitions.Skills, setsOfItem, ids);
                // After whoever names a basic attack is checked itself, so a bad name is reported as such.
                _skills.RejectOrdinaryBasicAttacks(definitions, ids);
                _sets.BuildSets(ref builder, ref root, definitions.Sets, definitions.Items);
                _enemies.BuildLootTables(ref builder, ref root, definitions.LootTables, ids);
                _locations.BuildLocations(ref builder, ref root, definitions.Locations, ids);
                _items.RejectIdleBossKeys(definitions);
                _items.BuildFormerItems(ref builder, ref root, definitions.Items, ids);
                _items.BuildShops(ref builder, ref root, definitions.Shops, definitions.Items, ids);
                _items.BuildRecipes(ref builder, ref root, definitions.Recipes, definitions.Items, ids);
                _items.RejectBadCrystals(definitions, economy, ids);
                _skills.RejectLongEnemyReach(definitions, decisions);
                _quests.BuildQuests(ref builder, ref root, definitions.Quests, definitions.Items, definitions.Recipes, ids);
                _classes.BuildAppearance(ref builder, ref root.Appearance, definitions.Appearance);
                _classes.RejectNoStarterClass(definitions.Classes);
                return builder.CreateBlobAssetReference<ContentBlob>(Allocator.Persistent);
            }
            finally
            {
                builder.Dispose();
            }
        }

        private void CollectBasicAttacks(ContentDefinitions definitions, HashSet<ContentId> basicAttacks)
        {
            definitions.Classes.ForEach(characterClass => Add(characterClass.BasicAttackSkill));
            definitions.Enemies.ForEach(enemy => Add(enemy.BasicAttackSkill));
            definitions.Items.ForEach(item => Add(item.BasicAttackSkill));

            // A missing one is for the class's, the enemy's and the item's own checks to refuse.
            void Add(string? skillKey)
            {
                if (!string.IsNullOrEmpty(skillKey))
                {
                    basicAttacks.Add(new ContentId(skillKey!));
                }
            }
        }
    }
}
