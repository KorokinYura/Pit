#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using Pit.Sim.AI;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Sim.Quests;
using Pit.Sim.Stats;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Content
{
    /// <summary>
    /// Turns <see cref="ContentDefinitions"/> into a <see cref="ContentBlob"/>: resolves keys to ids, validates
    /// references and sorts every array by id. The result uses Allocator.Persistent; the caller owns and disposes it.
    /// </summary>
    public sealed class ContentBlobBuilder
    {
        /// <summary>
        /// A class's body must be narrower than one nav grid cell (1 unit): pathfinding and region connectivity assume any
        /// one-cell corridor is passable, so a wider body gets stuck there forever. An enemy at this radius or more is a
        /// wide one: its zones must stand where no passage is one cell wide (<see cref="RejectTightSpace"/>).
        /// </summary>
        private const float MaxNarrowBodyRadius = 0.5f;

        /// <summary>
        /// An enemy's body must be narrower than a diagonal gap, where two blocked cells are two steps apart on both
        /// axes (about 1.41 units between their corners): a guard, not a balance value.
        /// </summary>
        public const float MaxWideBodyRadius = 0.7f;

        /// <summary>The longest skill swing in ticks: a guard against overflowing tick math, not a balance value.</summary>
        public const int MaxImpactTicks = 10000;

        /// <summary>The most enemies one spawn zone holds: a guard against content typos, not a balance value.</summary>
        public const int MaxZoneEnemies = 1000;

        /// <summary>
        /// Every known WeaponType bit (the highest is Wand), for the item and skill type checks: a value appended to the enum
        /// must be added here.
        /// </summary>
        private const WeaponType KnownWeaponTypes = (WeaponType)((int)WeaponType.Wand * 2 - 1);

        /// <summary>
        /// Every known ArmorType bit (the highest is Heavy), for the item and skill type checks: a value appended to the enum
        /// must be added here.
        /// </summary>
        private const ArmorType KnownArmorTypes = (ArmorType)((int)ArmorType.Heavy * 2 - 1);

        /// <param name="economy">The economy config the content is checked against (the crystal item and its value); its
        /// default configures no crystal item, so no crystal checks run.</param>
        /// <param name="decisions">The AI config enemy reach is checked against (MinSearchRadius); its default has no
        /// search range, so the check is skipped.</param>
        public BlobAssetReference<ContentBlob> Build(ContentDefinitions definitions, EconomyRules economy = default, DecisionRules decisions = default)
        {
            var ids = new KnownIds
            {
                Skills = CollectIds(definitions.Skills, skill => skill.Key, "skill"),
                Effects = CollectIds(definitions.Effects, effect => effect.Key, "effect"),
                Enemies = CollectIds(definitions.Enemies, enemy => enemy.Key, "enemy"),
                WideEnemies = new HashSet<ContentId>(definitions.Enemies.FindAll(enemy => enemy.BodyRadius >= MaxNarrowBodyRadius).ConvertAll(enemy => new ContentId(enemy.Key))),
                Items = CollectIds(definitions.Items, item => item.Key, "item"),
                LootTables = CollectIds(definitions.LootTables, table => table.Key, "loot table"),
                Locations = CollectIds(definitions.Locations, location => location.Key, "location"),
                Quests = CollectIds(definitions.Quests, quest => quest.Key, "quest"),
                PassiveSkills = new HashSet<ContentId>(definitions.Skills.FindAll(skill => skill.IsPassive).ConvertAll(skill => new ContentId(skill.Key))),
                SkillBooks = new HashSet<ContentId>(definitions.Items.FindAll(item => item.Kind == ItemKind.SkillBook).ConvertAll(item => new ContentId(item.Key))),
            };
            CollectIds(definitions.Classes, characterClass => characterClass.Key, "class");
            CollectIds(definitions.Shops, shop => shop.Key, "shop");
            CollectIds(definitions.Recipes, recipe => recipe.Key, "recipe");
            CollectIds(definitions.Sets, set => set.Key, "set");

            var builder = new BlobBuilder(Allocator.Temp);
            try
            {
                ref var root = ref builder.ConstructRoot<ContentBlob>();
                BuildClasses(ref builder, ref root, definitions.Classes, definitions.Items, ids);
                BuildSkills(ref builder, ref root, definitions.Skills, ids);
                BuildEffects(ref builder, ref root, definitions.Effects);
                RejectChancyBuffs(definitions);
                RejectBoundAlwaysUsableSkills(definitions);
                BuildEnemies(ref builder, ref root, definitions.Enemies, ids);
                var setOfItem = CollectSetPieces(definitions.Sets, definitions.Items, ids);
                BuildItems(ref builder, ref root, definitions.Items, definitions.Skills, setOfItem, ids);
                BuildSets(ref builder, ref root, definitions.Sets, definitions.Items);
                BuildLootTables(ref builder, ref root, definitions.LootTables, ids);
                BuildLocations(ref builder, ref root, definitions.Locations, ids);
                BuildShops(ref builder, ref root, definitions.Shops, definitions.Items, ids);
                BuildRecipes(ref builder, ref root, definitions.Recipes, definitions.Items, ids);
                RejectBadCrystals(definitions, economy, ids);
                RejectLongEnemyReach(definitions, decisions);
                BuildQuests(ref builder, ref root, definitions.Quests, definitions.Items, ids);
                BuildAppearance(ref builder, ref root.Appearance, definitions.Appearance);
                RejectNoStarterClass(definitions.Classes);
                return builder.CreateBlobAssetReference<ContentBlob>(Allocator.Persistent);
            }
            finally
            {
                builder.Dispose();
            }
        }

        /// <summary>
        /// The look options in content order and the roll's odds. Content without them gets empty lists and
        /// <see cref="AppearanceDefinition"/>'s default odds; with them, neither body's hairstyles nor the skin tones may be
        /// empty, no key may appear twice, in one list or across them (both bodies' hairstyles too), and none may be <see cref="AppearanceOptions.ReservedKey"/>
        /// (ArgumentException naming the asset); an odds outside 0…1000 is an ArgumentOutOfRangeException naming the asset.
        /// </summary>
        private void BuildAppearance(ref BlobBuilder builder, ref AppearanceOptions target, AppearanceDefinition? definition)
        {
            if (definition == null)
            {
                var defaults = new AppearanceDefinition();
                target.FemaleChancePermille = defaults.FemaleChancePermille;
                target.BeardChancePermille = defaults.BeardChancePermille;
                builder.Allocate(ref target.MaleHairstyles, 0);
                builder.Allocate(ref target.FemaleHairstyles, 0);
                builder.Allocate(ref target.Beards, 0);
                builder.Allocate(ref target.SkinTones, 0);
                return;
            }

            RejectEmptyOptions(definition.MaleHairstyles, "a men's hairstyle", nameof(AppearanceDefinition.MaleHairstyles), definition.Key);
            RejectEmptyOptions(definition.FemaleHairstyles, "a women's hairstyle", nameof(AppearanceDefinition.FemaleHairstyles), definition.Key);
            RejectEmptyOptions(definition.SkinTones, "a skin tone", nameof(AppearanceDefinition.SkinTones), definition.Key);

            target.FemaleChancePermille = RejectBadPermille(definition.FemaleChancePermille, nameof(AppearanceDefinition.FemaleChancePermille), definition.Key);
            target.BeardChancePermille = RejectBadPermille(definition.BeardChancePermille, nameof(AppearanceDefinition.BeardChancePermille), definition.Key);

            var seen = new HashSet<ContentId>();
            BuildAppearanceOptions(ref builder, ref target.MaleHairstyles, definition.MaleHairstyles, definition.Key, seen);
            BuildAppearanceOptions(ref builder, ref target.FemaleHairstyles, definition.FemaleHairstyles, definition.Key, seen);
            BuildAppearanceOptions(ref builder, ref target.Beards, definition.Beards, definition.Key, seen);
            BuildAppearanceOptions(ref builder, ref target.SkinTones, definition.SkinTones, definition.Key, seen);
        }

        /// <summary>Each body needs a hairstyle (its default) and every look a skin tone: an empty list is refused at the bake.</summary>
        private void RejectEmptyOptions(List<string> keys, string option, string field, string assetKey)
        {
            if (keys.Count == 0)
            {
                throw new ArgumentException($"Appearance '{assetKey}' needs at least {option} ({field} is empty).");
            }
        }

        private int RejectBadPermille(int permille, string field, string assetKey)
        {
            if (permille < 0 || permille > 1000)
            {
                throw new ArgumentOutOfRangeException(field, permille, $"Appearance '{assetKey}': {field} must be in 0…1000.");
            }

            return permille;
        }

        /// <summary>A new game hires its first character of a starter class, so content without one could not start.</summary>
        private void RejectNoStarterClass(List<ClassDefinition> classes)
        {
            if (!classes.Exists(characterClass => characterClass.IsStarter))
            {
                throw new ArgumentException("The content has no starter class (IsStarter), so a new game could not hire its first character.");
            }
        }

        private void BuildAppearanceOptions(ref BlobBuilder builder, ref BlobArray<AppearanceOptionBlob> target, List<string> keys, string assetKey, HashSet<ContentId> seen)
        {
            var options = builder.Allocate(ref target, keys.Count);
            for (int i = 0; i < keys.Count; i++)
            {
                var key = keys[i];
                if (string.IsNullOrEmpty(key))
                {
                    throw new ArgumentException($"Appearance '{assetKey}' has an option without a key.");
                }

                if (key == AppearanceOptions.ReservedKey)
                {
                    throw new ArgumentException($"Appearance '{assetKey}': the key '{key}' is reserved for no option; rename it.");
                }

                var id = new ContentId(key);
                if (id.IsNone)
                {
                    throw new ArgumentException($"Appearance '{assetKey}': the key '{key}' hashes to 0, which means \"none\"; rename it.");
                }

                if (!seen.Add(id))
                {
                    throw new ArgumentException($"Appearance '{assetKey}' lists the key '{key}' twice.");
                }

                options[i] = new AppearanceOptionBlob { Id = id, Key = ToFixedKey(key) };
            }
        }

        private void BuildClasses(ref BlobBuilder builder, ref ContentBlob root, List<ClassDefinition> definitions, List<ItemDefinition> itemDefinitions, KnownIds ids)
        {
            var sorted = SortById(definitions, characterClass => characterClass.Key);
            var array = builder.Allocate(ref root.Classes, sorted.Count);
            for (int i = 0; i < sorted.Count; i++)
            {
                var definition = sorted[i];
                ref var entry = ref array[i];
                entry.Id = new ContentId(definition.Key);
                entry.Key = ToFixedKey(definition.Key);
                entry.IsStarter = definition.IsStarter;
                RejectBadCritStats(definition.BaseStats, definition.Key);
                RejectBadBody(definition.BaseStats, definition.BodyRadius, MaxNarrowBodyRadius, definition.Key);
                entry.BaseStats = definition.BaseStats;
                entry.GrowthPerLevel = definition.GrowthPerLevel;
                entry.BodyRadius = definition.BodyRadius;
                entry.BasicAttackSkillId = ResolveRequired(definition.BasicAttackSkill, ids.Skills, "skill", definition.Key);
                BuildSkillIds(ref builder, ref entry.SkillIds, definition.Skills, ids, definition.Key);
                RejectPassive(definition.BasicAttackSkill, definition.Skills, ids, definition.Key);
                BuildLearnable(ref builder, ref entry, definition, ids);
                BuildStartingGear(ref builder, ref entry, definition, itemDefinitions, ids);
            }
        }

        /// <summary>
        /// Starting gear is basic main-slot equipment (the starting rank); each item takes the first free layout slot it
        /// fits under the game's hand rule (EquipmentFit.AreHandsValid): a two-handed weapon only with the off hand free and
        /// nothing in the off hand next to it, and no weapon in the off hand, since no class starts with a dual-wield skill.
        /// An item with no such slot left is rejected, so the gear never needs two items in one slot.
        /// </summary>
        private void BuildStartingGear(ref BlobBuilder builder, ref ClassBlob entry, ClassDefinition definition, List<ItemDefinition> itemDefinitions, KnownIds ids)
        {
            var layout = default(EquipmentLayout);
            var fit = default(EquipmentFit);
            var worn = new EquipmentType[layout.Count];
            var gear = builder.Allocate(ref entry.StartingGear, definition.StartingGear.Count);
            for (int g = 0; g < definition.StartingGear.Count; g++)
            {
                var key = definition.StartingGear[g];
                var itemId = ResolveRequired(key, ids.Items, "item", definition.Key);
                var item = itemDefinitions.Find(candidate => candidate.Key == key);
                if (item.Kind != ItemKind.Equipment || !fit.IsMain(item.Equipment))
                {
                    throw new ArgumentOutOfRangeException(nameof(definition), $"Class '{definition.Key}' starts with '{key}', which is not main-slot equipment.");
                }

                if (item.Rank > 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(definition), $"Class '{definition.Key}' starts with '{key}' of rank {item.Rank}; starting gear is of the starting rank (0).");
                }

                int slot = FindFreeSlot(item.Equipment, worn, layout, fit, false);
                if (slot < 0 && FindFreeSlot(item.Equipment, worn, layout, fit, true) == layout.SlotOf(EquipmentSlotKind.OffHand))
                {
                    throw new ArgumentOutOfRangeException(nameof(definition), $"Class '{definition.Key}' starts with a weapon in the off hand, but no class starts with Dual wield.");
                }

                if (slot < 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(definition), $"Class '{definition.Key}' starts with '{key}', but no free slot fits it next to the gear listed before it.");
                }

                worn[slot] = item.Equipment;
                gear[g] = new StartingGearBlob { ItemId = itemId, Slot = slot };
            }
        }

        private int FindFreeSlot(EquipmentType type, EquipmentType[] worn, EquipmentLayout layout, EquipmentFit fit, bool mayDualWield)
        {
            int mainHand = layout.SlotOf(EquipmentSlotKind.MainHand);
            int offHand = layout.SlotOf(EquipmentSlotKind.OffHand);
            for (int slot = 0; slot < layout.Count; slot++)
            {
                bool areHandsValid = slot == mainHand ? fit.AreHandsValid(type, worn[offHand], mayDualWield)
                    : slot != offHand || fit.AreHandsValid(worn[mainHand], type, mayDualWield);
                if (worn[slot] == EquipmentType.None && areHandsValid && fit.Fits(type, layout.KindAt(slot)))
                {
                    return slot;
                }
            }

            return -1;
        }

        /// <summary>Learnable skills are not class skills, each listed once, from level 1, at a non-negative cost, with a SkillBook if any.</summary>
        private void BuildLearnable(ref BlobBuilder builder, ref ClassBlob entry, ClassDefinition definition, KnownIds ids)
        {
            var known = new HashSet<ContentId>(definition.Skills.ConvertAll(key => new ContentId(key)));

            var learnable = builder.Allocate(ref entry.Learnable, definition.Learnable.Count);
            for (int l = 0; l < definition.Learnable.Count; l++)
            {
                var skill = definition.Learnable[l];
                var skillId = ResolveRequired(skill.Skill, ids.Skills, "skill", definition.Key);
                var bookId = ResolveOptional(skill.Book, ids.Items, "item", definition.Key);
                if (!known.Add(skillId) || skillId == entry.BasicAttackSkillId || skill.Level < 1 || skill.GoldCost < 0 || (!bookId.IsNone && !ids.SkillBooks.Contains(bookId)))
                {
                    throw new ArgumentOutOfRangeException(nameof(definition), $"Class '{definition.Key}' can't learn '{skill.Skill}' this way: it must be a new skill, from level 1, with GoldCost >= 0 and a SkillBook if any.");
                }

                learnable[l] = new LearnableSkillBlob { SkillId = skillId, Level = skill.Level, GoldCost = skill.GoldCost, BookItemId = bookId };
            }
        }

        /// <summary>A passive skill is never used, so it can't be a basic attack or a skill a unit uses.</summary>
        private void RejectPassive(string basicAttackKey, List<string> skillKeys, KnownIds ids, string ownerKey)
        {
            if (ids.PassiveSkills.Contains(new ContentId(basicAttackKey)) || skillKeys.Exists(key => ids.PassiveSkills.Contains(new ContentId(key))))
            {
                throw new ArgumentOutOfRangeException(nameof(skillKeys), $"'{ownerKey}' lists a passive skill as a basic attack or a skill; passive skills are only learned.");
            }
        }

        private void BuildSkills(ref BlobBuilder builder, ref ContentBlob root, List<SkillDefinition> definitions, KnownIds ids)
        {
            var sorted = SortById(definitions, skill => skill.Key);
            var array = builder.Allocate(ref root.Skills, sorted.Count);
            for (int i = 0; i < sorted.Count; i++)
            {
                var definition = sorted[i];
                ref var entry = ref array[i];
                entry.Id = new ContentId(definition.Key);
                entry.Target = definition.Target;
                entry.Range = definition.Range;
                entry.CooldownTicks = definition.CooldownTicks;
                entry.DamagePercent = definition.DamagePercent;
                entry.MagicDamagePercent = definition.MagicDamagePercent;
                entry.Kind = definition.Kind;
                entry.ImpactTicks = definition.ImpactTicks;
                entry.EffectId = ResolveOptional(definition.Effect, ids.Effects, "effect", definition.Key);
                entry.EffectChancePermille = definition.EffectChancePermille;
                entry.HealPercent = definition.HealPercent;
                entry.HealAmount = definition.HealAmount;
                entry.IsPassive = definition.IsPassive;
                entry.InventorySlotBonus = definition.InventorySlotBonus;
                entry.AllowsDualWield = definition.AllowsDualWield;
                entry.Weapons = definition.Weapons;
                entry.Armors = definition.Armors;
                RejectBadRequirements(definition);
                var passiveModifiers = builder.Allocate(ref entry.PassiveModifiers, definition.PassiveModifiers.Count);
                for (int m = 0; m < definition.PassiveModifiers.Count; m++)
                {
                    // Tagged only with the skill, so they are rebuilt with the other permanent modifiers.
                    var modifier = definition.PassiveModifiers[m];
                    modifier.SourceSkillId = entry.Id;
                    modifier.SourceItemId = default;
                    modifier.SourceEffectId = default;
                    modifier.SourceSetId = default;
                    passiveModifiers[m] = modifier;
                }

                bool hasPassiveData = definition.PassiveModifiers.Count > 0 || definition.InventorySlotBonus != 0 || definition.AllowsDualWield;
                if (definition.InventorySlotBonus < 0 || (hasPassiveData && !definition.IsPassive))
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{definition.Key}': only a passive skill has passive modifiers, allows dual wield or has a non-negative inventory slot bonus.");
                }

                bool healsEnemy = definition.Heals && definition.Target == SkillTarget.Enemy;
                if (definition.HealPercent < 0 || definition.HealPercent > 100 || definition.HealAmount < 0 || healsEnemy)
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{definition.Key}' heals {definition.HealPercent}% + {definition.HealAmount}; the percent must be 0…100, the amount ≥ 0, and an Enemy skill heals nobody.");
                }

                // Damage is requested for every target, so a Self, Ally or Group skill with damage would hurt friends.
                bool damagesFriends = definition.Damages && definition.Target != SkillTarget.Enemy;
                bool negativeDamage = definition.DamagePercent < 0 || definition.MagicDamagePercent < 0;
                if (negativeDamage || !(definition.Range >= 0f) || definition.CooldownTicks < 0 || damagesFriends)
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{definition.Key}' needs DamagePercent, MagicDamagePercent, Range and CooldownTicks ≥ 0, and only an Enemy skill deals damage.");
                }

                // A Group skill reaches the members within its Range, so without one it would reach only its user.
                if (definition.Target == SkillTarget.Group && !(definition.Range > 0f))
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{definition.Key}': a Group skill needs Range > 0, the radius it reaches.");
                }

                bool passiveImpact = definition.IsPassive && definition.ImpactTicks != 0;
                if (definition.ImpactTicks < 0 || definition.ImpactTicks > MaxImpactTicks || passiveImpact)
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{definition.Key}' has ImpactTicks {definition.ImpactTicks}; it must be 0…{MaxImpactTicks}, and 0 for a passive skill.");
                }
            }
        }

        private void BuildEffects(ref BlobBuilder builder, ref ContentBlob root, List<EffectDefinition> definitions)
        {
            var sorted = SortById(definitions, effect => effect.Key);
            var array = builder.Allocate(ref root.Effects, sorted.Count);
            for (int i = 0; i < sorted.Count; i++)
            {
                var definition = sorted[i];
                if (definition.DurationTicks <= 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Effect '{definition.Key}' must last at least one tick.");
                }

                ref var entry = ref array[i];
                entry.Id = new ContentId(definition.Key);
                entry.IsDebuff = definition.IsDebuff;
                entry.DurationTicks = definition.DurationTicks;
                entry.DamagePerSecond = definition.DamagePerSecond;
                var modifiers = builder.Allocate(ref entry.Modifiers, definition.Modifiers.Count);
                for (int m = 0; m < definition.Modifiers.Count; m++)
                {
                    // Modifiers applied by an effect are tagged only with it, so they can be removed when it expires.
                    var modifier = definition.Modifiers[m];
                    modifier.SourceEffectId = entry.Id;
                    modifier.SourceItemId = default;
                    modifier.SourceSkillId = default;
                    modifier.SourceSetId = default;
                    modifiers[m] = modifier;
                }
            }
        }

        private void BuildEnemies(ref BlobBuilder builder, ref ContentBlob root, List<EnemyDefinition> definitions, KnownIds ids)
        {
            var sorted = SortById(definitions, enemy => enemy.Key);
            RejectSharedLootTables(sorted);
            var array = builder.Allocate(ref root.Enemies, sorted.Count);
            for (int i = 0; i < sorted.Count; i++)
            {
                var definition = sorted[i];
                ref var entry = ref array[i];
                entry.Id = new ContentId(definition.Key);
                entry.Key = ToFixedKey(definition.Key);
                RejectBadCritStats(definition.Stats, definition.Key);
                RejectBadBody(definition.Stats, definition.BodyRadius, MaxWideBodyRadius, definition.Key);
                RejectBadRewards(definition);
                entry.Stats = definition.Stats;
                entry.BodyRadius = definition.BodyRadius;
                entry.BasicAttackSkillId = ResolveRequired(definition.BasicAttackSkill, ids.Skills, "skill", definition.Key);
                entry.XpReward = definition.XpReward;
                entry.GoldMin = definition.GoldMin;
                entry.GoldMax = definition.GoldMax;
                entry.LootTableId = ResolveOptional(definition.LootTable, ids.LootTables, "loot table", definition.Key);
                entry.AggroRange = definition.AggroRange;
                BuildSkillIds(ref builder, ref entry.SkillIds, definition.Skills, ids, definition.Key);
                RejectPassive(definition.BasicAttackSkill, definition.Skills, ids, definition.Key);
            }
        }

        private void BuildItems(ref BlobBuilder builder, ref ContentBlob root, List<ItemDefinition> definitions, List<SkillDefinition> skills, Dictionary<ContentId, ContentId> setOfItem, KnownIds ids)
        {
            var sorted = SortById(definitions, item => item.Key);
            var array = builder.Allocate(ref root.Items, sorted.Count);
            for (int i = 0; i < sorted.Count; i++)
            {
                var definition = sorted[i];
                ValidateItem(definition);
                ref var entry = ref array[i];
                entry.UseSkillId = BuildUseSkill(definition, skills, ids);
                entry.UseTrigger = definition.UseTrigger;
                entry.Rarity = definition.Rarity;
                entry.Id = new ContentId(definition.Key);
                entry.Key = ToFixedKey(definition.Key);
                entry.Kind = definition.Kind;
                entry.MaxStack = definition.MaxStack;
                entry.Equipment = definition.Equipment;
                entry.Weapon = definition.Weapon;
                entry.Armor = definition.Armor;
                entry.Rank = definition.Rank;
                entry.Price = definition.Price;
                entry.IsSellable = definition.IsSellable;
                entry.MaxEnhancementLevel = definition.MaxEnhancementLevel;
                entry.ScrollCategory = definition.ScrollCategory;
                entry.ScrollType = definition.ScrollType;
                entry.SetId = setOfItem.TryGetValue(entry.Id, out var setId) ? setId : default;
                BuildItemModifiers(ref builder, ref entry.Modifiers, definition.Modifiers, entry.Id);
                BuildItemModifiers(ref builder, ref entry.EnhancementModifiers, definition.EnhancementModifiers, entry.Id);
            }
        }

        /// <summary>
        /// A consumable needs a use skill on its user (Self or Group) that fits its trigger: EffectMissing one with an
        /// effect, LowHealth one that heals. Other items have none.
        /// </summary>
        private ContentId BuildUseSkill(ItemDefinition definition, List<SkillDefinition> skills, KnownIds ids)
        {
            if (definition.Kind != ItemKind.Consumable)
            {
                if (!string.IsNullOrEmpty(definition.UseSkill) || definition.UseTrigger != default)
                {
                    throw new ArgumentOutOfRangeException(nameof(definition), $"Item '{definition.Key}' is not a consumable, so it has no use skill or trigger.");
                }

                return default;
            }

            var skillId = ResolveRequired(definition.UseSkill!, ids.Skills, "skill", definition.Key);
            var skill = skills.Find(candidate => candidate.Key == definition.UseSkill);
            bool isOnUser = !skill.IsPassive && (skill.Target == SkillTarget.Self || skill.Target == SkillTarget.Group);
            bool fitsTrigger = definition.UseTrigger switch
            {
                ConsumableTrigger.EffectMissing => !string.IsNullOrEmpty(skill.Effect),
                ConsumableTrigger.LowHealth => skill.Heals,
                _ => false,
            };
            if (!isOnUser || !fitsTrigger)
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Consumable '{definition.Key}' needs a Self or Group use skill with an effect for EffectMissing or a heal for LowHealth.");
            }

            return skillId;
        }

        private void BuildItemModifiers(ref BlobBuilder builder, ref BlobArray<StatModifier> target, List<StatModifier> definitions, ContentId itemId)
        {
            var modifiers = builder.Allocate(ref target, definitions.Count);
            for (int m = 0; m < definitions.Count; m++)
            {
                // Tagged only with the item, so the equipment's modifiers can be rebuilt without touching others.
                var modifier = definitions[m];
                modifier.SourceItemId = itemId;
                modifier.SourceEffectId = default;
                modifier.SourceSkillId = default;
                modifier.SourceSetId = default;
                modifiers[m] = modifier;
            }
        }

        private void ValidateItem(ItemDefinition definition)
        {
            if (definition.MaxStack < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Item '{definition.Key}' needs MaxStack >= 1.");
            }

            if (definition.Kind == ItemKind.Equipment)
            {
                if (definition.Equipment == EquipmentType.None || definition.MaxStack != 1)
                {
                    throw new ArgumentOutOfRangeException(nameof(definition), $"Equipment '{definition.Key}' needs an equipment type and MaxStack 1.");
                }
            }
            else if (definition.Equipment != EquipmentType.None || definition.Modifiers.Count > 0)
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Item '{definition.Key}' is not equipment, so it has no equipment type or modifiers.");
            }

            ValidateItemTypes(definition);
            var fit = default(EquipmentFit);
            bool isScroll = definition.Kind == ItemKind.Scroll;
            if (definition.Rank < 0 || (definition.Rank > 0 && !fit.IsMain(definition.Equipment) && !isScroll))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Item '{definition.Key}' has rank {definition.Rank}; only main-slot equipment and scrolls rank above 0.");
            }

            bool hasEnhancement = definition.MaxEnhancementLevel != 0 || definition.EnhancementModifiers.Count > 0;
            if (hasEnhancement && (definition.MaxEnhancementLevel < 1 || definition.EnhancementModifiers.Count == 0 || !fit.IsMain(definition.Equipment) || definition.Rank < 1))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Item '{definition.Key}' can be enhanced only as main-slot equipment of rank 1 or more, with MaxEnhancementLevel >= 1 and enhancement modifiers.");
            }

            if (isScroll ? definition.ScrollCategory == ScrollCategory.None || definition.Rank < 1 : definition.ScrollCategory != ScrollCategory.None || definition.ScrollType != ScrollType.Normal)
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Item '{definition.Key}': a scroll needs a category and rank 1 or more; other items have no scroll data.");
            }

            if (definition.Price < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Item '{definition.Key}' has a negative price.");
            }

            if (definition.Kind == ItemKind.Trophy && (!definition.IsSellable || definition.Price < 1))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Item '{definition.Key}' is a trophy, so it is sellable with a price above 0.");
            }
        }

        /// <summary>
        /// An item holds at most one type, of a known value. A weapon or a shield needs a weapon type, and its authored
        /// equipment type must be the one the weapon type takes (the type decides the hands); nothing else has one. A helmet,
        /// an armor, gloves and boots need an armor type; nothing else has one.
        /// </summary>
        private void ValidateItemTypes(ItemDefinition definition)
        {
            if (!IsOneKnownBit((int)definition.Weapon, (int)KnownWeaponTypes) || !IsOneKnownBit((int)definition.Armor, (int)KnownArmorTypes))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Item '{definition.Key}' has weapon type {definition.Weapon} and armor type {definition.Armor}; an item holds at most one known type of each.");
            }

            var fit = default(EquipmentFit);
            if ((fit.HasWeaponType(definition.Equipment) || definition.Weapon != WeaponType.None) && fit.EquipmentTypeOf(definition.Weapon) != definition.Equipment)
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Item '{definition.Key}' is {definition.Equipment} with weapon type {definition.Weapon}; a weapon or a shield needs the weapon type that takes its hands ({definition.Weapon} takes {fit.EquipmentTypeOf(definition.Weapon)}), other items none.");
            }

            if ((definition.Armor != ArmorType.None) != fit.HasArmorType(definition.Equipment))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Item '{definition.Key}' is {definition.Equipment} with armor type {definition.Armor}; a helmet, an armor, gloves and boots need one, other items none.");
            }
        }

        /// <summary>
        /// The set of each set item, by item id. A set lists two or more known items, each once, and each a helmet, an armor,
        /// gloves or boots (set bonuses exist only on armor pieces, Yura 2026-12-21); an item belongs to at most one set. An
        /// unknown item is a KeyNotFoundException, the rest ArgumentOutOfRangeException, each naming the set and the item.
        /// </summary>
        private Dictionary<ContentId, ContentId> CollectSetPieces(List<SetDefinition> sets, List<ItemDefinition> items, KnownIds ids)
        {
            var fit = default(EquipmentFit);
            var setOfItem = new Dictionary<ContentId, ContentId>();
            var keyOfSet = new Dictionary<ContentId, string>();
            foreach (var set in sets)
            {
                var setId = new ContentId(set.Key);
                keyOfSet[setId] = set.Key;
                if (set.Items.Count < 2)
                {
                    throw new ArgumentOutOfRangeException(nameof(sets), $"Set '{set.Key}' lists {set.Items.Count} items; a set needs two or more.");
                }

                var listed = new HashSet<ContentId>();
                foreach (var key in set.Items)
                {
                    var itemId = ResolveRequired(key, ids.Items, "item", set.Key);
                    var item = items.Find(candidate => candidate.Key == key);
                    if (item.Kind != ItemKind.Equipment || !fit.HasArmorType(item.Equipment))
                    {
                        throw new ArgumentOutOfRangeException(nameof(sets), $"Set '{set.Key}' lists '{key}' ({item.Kind}, {item.Equipment}); a set is made of helmets, armors, gloves and boots only.");
                    }

                    if (!listed.Add(itemId))
                    {
                        throw new ArgumentOutOfRangeException(nameof(sets), $"Set '{set.Key}' lists '{key}' twice.");
                    }

                    if (setOfItem.TryGetValue(itemId, out var otherSet))
                    {
                        throw new ArgumentOutOfRangeException(nameof(sets), $"Set '{set.Key}' lists '{key}', which is in set '{keyOfSet[otherSet]}' too; an item belongs to at most one set.");
                    }

                    setOfItem.Add(itemId, setId);
                }
            }

            return setOfItem;
        }

        /// <summary>
        /// The sets by id, their items in content order (already checked by <see cref="CollectSetPieces"/>). A set needs steps,
        /// each of 1 to its item count pieces, in ascending order (no two steps for one count), and each with a modifier;
        /// a step can't need more pieces than can be worn at once, one an equipment slot (two helmets count once). The
        /// modifiers are tagged with the set only, so they are rebuilt with the other permanent ones.
        /// </summary>
        private void BuildSets(ref BlobBuilder builder, ref ContentBlob root, List<SetDefinition> definitions, List<ItemDefinition> items)
        {
            var sorted = SortById(definitions, set => set.Key);
            var array = builder.Allocate(ref root.Sets, sorted.Count);
            for (int i = 0; i < sorted.Count; i++)
            {
                var definition = sorted[i];
                ref var entry = ref array[i];
                entry.Id = new ContentId(definition.Key);
                entry.Key = ToFixedKey(definition.Key);
                var itemIds = builder.Allocate(ref entry.ItemIds, definition.Items.Count);
                // Each set item is an armor piece, and each armor piece type has one slot.
                var slots = new HashSet<EquipmentType>();
                for (int n = 0; n < definition.Items.Count; n++)
                {
                    itemIds[n] = new ContentId(definition.Items[n]);
                    slots.Add(items.Find(item => item.Key == definition.Items[n]).Equipment);
                }

                if (definition.Steps.Count == 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Set '{definition.Key}' has no steps; it needs at least one.");
                }

                var steps = builder.Allocate(ref entry.Steps, definition.Steps.Count);
                int previous = 0;
                for (int s = 0; s < definition.Steps.Count; s++)
                {
                    var step = definition.Steps[s];
                    if (step.Pieces <= previous || step.Pieces > definition.Items.Count)
                    {
                        throw new ArgumentOutOfRangeException(nameof(definitions), $"Set '{definition.Key}' has a step of {step.Pieces} pieces after one of {previous}; steps need 1 to {definition.Items.Count} pieces, in ascending order.");
                    }

                    if (step.Pieces > slots.Count)
                    {
                        throw new ArgumentOutOfRangeException(nameof(definitions), $"Set '{definition.Key}' has a step of {step.Pieces} pieces; its items fill {slots.Count} equipment slots, so at most {slots.Count} can be worn at once.");
                    }

                    if (step.Modifiers.Count == 0)
                    {
                        throw new ArgumentOutOfRangeException(nameof(definitions), $"Set '{definition.Key}' has a step of {step.Pieces} pieces without modifiers.");
                    }

                    previous = step.Pieces;
                    steps[s].Pieces = step.Pieces;
                    var modifiers = builder.Allocate(ref steps[s].Modifiers, step.Modifiers.Count);
                    for (int m = 0; m < step.Modifiers.Count; m++)
                    {
                        var modifier = step.Modifiers[m];
                        modifier.SourceSetId = entry.Id;
                        modifier.SourceItemId = default;
                        modifier.SourceSkillId = default;
                        modifier.SourceEffectId = default;
                        modifiers[m] = modifier;
                    }
                }
            }
        }

        /// <summary>No bit (0), or one bit among the known ones.</summary>
        private bool IsOneKnownBit(int value, int known)
        {
            return (value & ~known) == 0 && (value & (value - 1)) == 0;
        }

        /// <summary>A shop sells only priced items (a free one would let a single request fill the whole stash), and never a trophy.</summary>
        private void BuildShops(ref BlobBuilder builder, ref ContentBlob root, List<ShopDefinition> definitions, List<ItemDefinition> itemDefinitions, KnownIds ids)
        {
            var sorted = SortById(definitions, shop => shop.Key);
            var array = builder.Allocate(ref root.Shops, sorted.Count);
            for (int i = 0; i < sorted.Count; i++)
            {
                var definition = sorted[i];
                ref var entry = ref array[i];
                entry.Id = new ContentId(definition.Key);
                var items = builder.Allocate(ref entry.ItemIds, definition.Items.Count);
                var listed = new HashSet<ContentId>();
                for (int item = 0; item < definition.Items.Count; item++)
                {
                    items[item] = ResolveRequired(definition.Items[item], ids.Items, "item", definition.Key);
                    if (!listed.Add(items[item]))
                    {
                        throw new ArgumentOutOfRangeException(nameof(definitions), $"Shop '{definition.Key}' lists '{definition.Items[item]}' twice.");
                    }

                    var key = definition.Items[item];
                    var sold = itemDefinitions.Find(candidate => candidate.Key == key);
                    if (sold.Price <= 0)
                    {
                        throw new ArgumentOutOfRangeException(nameof(definitions), $"Shop '{definition.Key}' sells '{key}', which has no price.");
                    }

                    if (sold.Kind == ItemKind.Trophy)
                    {
                        throw new ArgumentOutOfRangeException(nameof(definitions), $"Shop '{definition.Key}' sells '{key}', a trophy; trophies are only sold to the shop.");
                    }
                }
            }
        }

        /// <summary>Ingredients are resources or parts (crystals are a resource), 1 to RecipeBlob.MaxIngredients of them, each listed once with a positive count; no recipe makes a trophy.</summary>
        private void BuildRecipes(ref BlobBuilder builder, ref ContentBlob root, List<RecipeDefinition> definitions, List<ItemDefinition> itemDefinitions, KnownIds ids)
        {
            var sorted = SortById(definitions, recipe => recipe.Key);
            var array = builder.Allocate(ref root.Recipes, sorted.Count);
            for (int i = 0; i < sorted.Count; i++)
            {
                var definition = sorted[i];
                ref var entry = ref array[i];
                entry.Id = new ContentId(definition.Key);
                entry.ResultItemId = ResolveRequired(definition.Result, ids.Items, "item", definition.Key);
                entry.ResultCount = definition.ResultCount;
                if (definition.Ingredients.Count == 0 || definition.ResultCount < 1)
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Recipe '{definition.Key}' needs ingredients and ResultCount >= 1.");
                }

                if (definition.Ingredients.Count > RecipeBlob.MaxIngredients)
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Recipe '{definition.Key}' takes {definition.Ingredients.Count} ingredients; at most {RecipeBlob.MaxIngredients} are allowed.");
                }

                if (itemDefinitions.Find(candidate => candidate.Key == definition.Result).Kind == ItemKind.Trophy)
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Recipe '{definition.Key}' makes '{definition.Result}', a trophy; trophies only drop.");
                }

                var ingredients = builder.Allocate(ref entry.Ingredients, definition.Ingredients.Count);
                var listed = new HashSet<ContentId>();
                for (int n = 0; n < definition.Ingredients.Count; n++)
                {
                    var ingredient = definition.Ingredients[n];
                    var itemId = ResolveRequired(ingredient.Item, ids.Items, "item", definition.Key);
                    if (!listed.Add(itemId))
                    {
                        throw new ArgumentOutOfRangeException(nameof(definitions), $"Recipe '{definition.Key}' lists '{ingredient.Item}' twice.");
                    }

                    var kind = itemDefinitions.Find(candidate => candidate.Key == ingredient.Item).Kind;
                    if ((kind != ItemKind.Resource && kind != ItemKind.Part) || ingredient.Count < 1)
                    {
                        throw new ArgumentOutOfRangeException(nameof(definitions), $"Recipe '{definition.Key}' takes '{ingredient.Item}': ingredients are resources or parts with Count >= 1.");
                    }

                    ingredients[n] = new RecipeIngredientBlob { ItemId = itemId, Count = ingredient.Count };
                }
            }
        }

        /// <summary>
        /// With a crystal item configured, it must be a resource worth exactly <see cref="EconomyRules.CrystalValue"/>
        /// (selling crystals pays the same share as selling the item they came from), and no recipe may make an item
        /// that dismantles into more crystals than the recipe takes, or crafting and dismantling would make crystals.
        /// Without one nothing can be dismantled, so there is nothing to check.
        /// </summary>
        private void RejectBadCrystals(ContentDefinitions definitions, EconomyRules economy, KnownIds ids)
        {
            if (economy.CrystalItemId.IsNone)
            {
                return;
            }

            if (!ids.Items.Contains(economy.CrystalItemId))
            {
                throw new KeyNotFoundException("The economy's crystal item is not in the content.");
            }

            var crystal = definitions.Items.Find(item => new ContentId(item.Key) == economy.CrystalItemId);
            if (crystal.Kind != ItemKind.Resource || crystal.Price != economy.CrystalValue)
            {
                throw new ArgumentOutOfRangeException(nameof(economy), $"The crystal item '{crystal.Key}' must be a resource with Price equal to CrystalValue ({economy.CrystalValue}).");
            }

            foreach (var recipe in definitions.Recipes)
            {
                var result = definitions.Items.Find(item => item.Key == recipe.Result);
                long yield = (long)recipe.ResultCount * economy.CalculateDismantleYield(result.Price, result.MaxEnhancementLevel);
                var crystals = recipe.Ingredients.Find(ingredient => new ContentId(ingredient.Item) == economy.CrystalItemId);
                int cost = crystals != null ? crystals.Count : 0;
                if (yield > cost)
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Recipe '{recipe.Key}' takes {cost} crystals but its result dismantles into {yield}; crafting must not make crystals.");
                }
            }
        }

        /// <summary>
        /// A skill's requirements hold only known type bits (several mean "any of these"), and an armor type only on a
        /// passive: active skills are bound only to weapon types (Yura, 2026-12-21). A passive that changes slots
        /// (AllowsDualWield, InventorySlotBonus) takes none, so taking a weapon off never drops the off hand's weapon or
        /// shrinks a filled inventory.
        /// </summary>
        private void RejectBadRequirements(SkillDefinition definition)
        {
            bool hasUnknownBits = (definition.Weapons & ~KnownWeaponTypes) != WeaponType.None || (definition.Armors & ~KnownArmorTypes) != ArmorType.None;
            bool changesSlots = definition.AllowsDualWield || definition.InventorySlotBonus != 0;
            if (hasUnknownBits || (definition.Armors != ArmorType.None && !definition.IsPassive) || (IsBound(definition) && changesSlots))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Skill '{definition.Key}' needs weapon types {definition.Weapons} and armor types {definition.Armors}; only known types, an armor type only on a passive skill, and none on a passive that allows dual wield or adds inventory slots.");
            }
        }

        /// <summary>Whether the skill needs any weapon or armor type.</summary>
        private bool IsBound(SkillDefinition skill)
        {
            return skill.Weapons != WeaponType.None || skill.Armors != ArmorType.None;
        }

        /// <summary>
        /// Skills used where no equipment is asked for take no requirement (M2 [builder]): a class's basic attack (a
        /// character can always swing), a consumable's use skill (a potion works in any hands), and an enemy's basic attack
        /// and skills (enemies hold nothing). An unknown key is left to the reference checks.
        /// </summary>
        private void RejectBoundAlwaysUsableSkills(ContentDefinitions definitions)
        {
            foreach (var characterClass in definitions.Classes)
            {
                RejectBound(definitions.Skills, characterClass.BasicAttackSkill, $"the basic attack of class '{characterClass.Key}'");
            }

            foreach (var item in definitions.Items)
            {
                RejectBound(definitions.Skills, item.UseSkill, $"the use skill of item '{item.Key}'");
            }

            foreach (var enemy in definitions.Enemies)
            {
                RejectBound(definitions.Skills, enemy.BasicAttackSkill, $"the basic attack of enemy '{enemy.Key}'");
                foreach (var skillKey in enemy.Skills)
                {
                    RejectBound(definitions.Skills, skillKey, $"a skill of enemy '{enemy.Key}'");
                }
            }
        }

        private void RejectBound(List<SkillDefinition> skills, string? skillKey, string use)
        {
            var skill = string.IsNullOrEmpty(skillKey) ? null : skills.Find(definition => definition.Key == skillKey);
            if (skill != null && IsBound(skill))
            {
                throw new ArgumentOutOfRangeException(nameof(skills), $"Skill '{skill.Key}' is {use}, so it takes no weapon or armor type; it has {skill.Weapons} and {skill.Armors}.");
            }
        }

        /// <summary>
        /// A buff always lands (only a debuff rolls its chance against debuff resist), so a skill whose effect is not a
        /// debuff (its EffectDefinition.IsDebuff, the flag the simulation reads) must carry EffectChancePermille 1000.
        /// Runs after the effects are resolved, so every effect key is known.
        /// </summary>
        private void RejectChancyBuffs(ContentDefinitions definitions)
        {
            foreach (var skill in definitions.Skills)
            {
                if (string.IsNullOrEmpty(skill.Effect) || skill.EffectChancePermille >= 1000)
                {
                    continue;
                }

                var effect = definitions.Effects.Find(definition => definition.Key == skill.Effect);
                if (!effect.IsDebuff)
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Skill '{skill.Key}': a buff's effect always applies; EffectChancePermille must be 1000.");
                }
            }
        }

        /// <summary>
        /// No enemy's basic attack or enemy-targeted skill may reach beyond <see cref="DecisionRules.MinSearchRadius"/>, so
        /// nothing hits a character from outside its search distance. Skipped without a search range (the default rules).
        /// Runs after the skills are resolved, so every key is known.
        /// </summary>
        private void RejectLongEnemyReach(ContentDefinitions definitions, DecisionRules decisions)
        {
            if (decisions.MinSearchRadius <= 0f)
            {
                return;
            }

            foreach (var enemy in definitions.Enemies)
            {
                RejectLongReach(enemy.Key, enemy.BasicAttackSkill, definitions.Skills, decisions.MinSearchRadius);
                foreach (var skillKey in enemy.Skills)
                {
                    RejectLongReach(enemy.Key, skillKey, definitions.Skills, decisions.MinSearchRadius);
                }
            }
        }

        private void RejectLongReach(string enemyKey, string skillKey, List<SkillDefinition> skills, float minSearchRadius)
        {
            var skill = skills.Find(definition => definition.Key == skillKey);
            if (skill.Target == SkillTarget.Enemy && skill.Range > minSearchRadius)
            {
                throw new ArgumentOutOfRangeException(nameof(skills), $"Enemy '{enemyKey}' uses '{skillKey}' with Range {skill.Range.ToString(CultureInfo.InvariantCulture)}, beyond MinSearchRadius {minSearchRadius.ToString(CultureInfo.InvariantCulture)}: it would hit characters from outside their search distance.");
            }
        }

        private void BuildQuests(ref BlobBuilder builder, ref ContentBlob root, List<QuestDefinition> definitions, List<ItemDefinition> itemDefinitions, KnownIds ids)
        {
            RejectChainLoops(definitions);
            var sorted = SortById(definitions, quest => quest.Key);
            var array = builder.Allocate(ref root.Quests, sorted.Count);
            for (int i = 0; i < sorted.Count; i++)
            {
                var definition = sorted[i];
                ref var entry = ref array[i];
                entry.Id = new ContentId(definition.Key);
                entry.RequiredQuestId = ResolveOptional(definition.Requires, ids.Quests, "quest", definition.Key);
                entry.IsRepeatable = definition.IsRepeatable;
                entry.RewardGold = definition.RewardGold;
                entry.RewardActiveCharacterSlots = definition.RewardActiveCharacterSlots;
                bool hasBadRewards = definition.RewardGold < 0 || definition.RewardActiveCharacterSlots < 0
                    || (definition.IsRepeatable && definition.RewardActiveCharacterSlots > 0);
                if (definition.Objectives.Count == 0 || definition.Objectives.Count > ActiveQuest.MaxObjectives || hasBadRewards)
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Quest '{definition.Key}' needs 1…{ActiveQuest.MaxObjectives} objectives, non-negative rewards and no character slots if repeatable.");
                }

                var objectives = builder.Allocate(ref entry.Objectives, definition.Objectives.Count);
                var broughtItems = new HashSet<ContentId>();
                for (int o = 0; o < definition.Objectives.Count; o++)
                {
                    objectives[o] = BuildObjective(definition.Objectives[o], ids, definition.Key);
                    // Each BringItems objective is checked against the whole stash, so two for one item would share it.
                    if (objectives[o].Kind == QuestObjectiveKind.BringItems && !broughtItems.Add(objectives[o].ItemId))
                    {
                        throw new ArgumentOutOfRangeException(nameof(definitions), $"Quest '{definition.Key}' asks to bring '{definition.Objectives[o].Item}' in two objectives.");
                    }
                }

                var rewards = builder.Allocate(ref entry.RewardItems, definition.RewardItems.Count);
                for (int r = 0; r < definition.RewardItems.Count; r++)
                {
                    var reward = definition.RewardItems[r];
                    var itemId = ResolveRequired(reward.Item, ids.Items, "item", definition.Key);
                    if (reward.Count < 1)
                    {
                        throw new ArgumentOutOfRangeException(nameof(definitions), $"Quest '{definition.Key}' rewards '{reward.Item}' with Count < 1.");
                    }

                    if (itemDefinitions.Find(candidate => candidate.Key == reward.Item).Kind == ItemKind.Trophy)
                    {
                        throw new ArgumentOutOfRangeException(nameof(definitions), $"Quest '{definition.Key}' rewards '{reward.Item}', a trophy; no quest gives a trophy.");
                    }

                    rewards[r] = new QuestRewardBlob { ItemId = itemId, Count = reward.Count };
                }
            }
        }

        /// <summary>
        /// Crit chances are permille (0…1000); a pair with a chance needs a power of at least 100, since an enemy hits
        /// with its raw stats on the tick it spawns. A pair without a chance may leave its power at 0.
        /// </summary>
        private void RejectBadCritStats(in StatBlock stats, string key)
        {
            bool isValid = IsCritPair(stats.BasicCritChance, stats.BasicCritPower)
                && IsCritPair(stats.PhysicalCritChance, stats.PhysicalCritPower)
                && IsCritPair(stats.MagicCritChance, stats.MagicCritPower);
            if (!isValid)
            {
                throw new ArgumentOutOfRangeException(nameof(stats), $"'{key}' has a crit chance outside 0…{StatRules.MaxCritChance}, a negative crit power, or a crit chance with a power below {StatRules.MinCritPower}.");
            }
        }

        private bool IsCritPair(int chance, int power)
        {
            bool isChance = chance >= 0 && chance <= StatRules.MaxCritChance;
            return isChance && power >= 0 && (chance == 0 || power >= StatRules.MinCritPower);
        }

        /// <summary>
        /// A unit needs MaxHp, AttackSpeed, CastSpeed and MoveSpeed of at least 1 (an enemy acts with its raw stats on the tick
        /// it spawns, and attack speed divides the cooldown) and a radius above 0 and below its kind's limit.
        /// </summary>
        private void RejectBadBody(in StatBlock stats, float bodyRadius, float maxBodyRadius, string key)
        {
            if (stats.MaxHp < 1 || stats.AttackSpeed < 1 || stats.CastSpeed < 1 || stats.MoveSpeed < 1 || !(bodyRadius > 0f && bodyRadius < maxBodyRadius))
            {
                throw new ArgumentOutOfRangeException(nameof(stats), $"'{key}' needs MaxHp, AttackSpeed, CastSpeed and MoveSpeed ≥ 1 and a BodyRadius above 0 and below {maxBodyRadius.ToString(CultureInfo.InvariantCulture)}.");
            }
        }

        /// <summary>
        /// Every enemy type has its own loot table, so one enemy's drops are tuned without touching another's: an enemy
        /// without one, or two enemies with the same one, throw ArgumentException naming the enemy keys.
        /// </summary>
        private void RejectSharedLootTables(List<EnemyDefinition> enemies)
        {
            var owners = new Dictionary<string, string>();
            foreach (var enemy in enemies)
            {
                if (string.IsNullOrEmpty(enemy.LootTable))
                {
                    throw new ArgumentException($"Enemy '{enemy.Key}' has no loot table; every enemy type needs its own.", nameof(enemies));
                }

                if (owners.TryGetValue(enemy.LootTable!, out var owner))
                {
                    throw new ArgumentException($"Enemies '{owner}' and '{enemy.Key}' share the loot table '{enemy.LootTable}'; every enemy type needs its own.", nameof(enemies));
                }

                owners.Add(enemy.LootTable!, enemy.Key);
            }
        }

        /// <summary>The gold roll needs 0 ≤ GoldMin ≤ GoldMax &lt; int.MaxValue (its upper bound is exclusive); experience is never negative.</summary>
        private void RejectBadRewards(EnemyDefinition definition)
        {
            if (definition.GoldMin < 0 || definition.GoldMax < definition.GoldMin || definition.GoldMax == int.MaxValue || definition.XpReward < 0 || !(definition.AggroRange >= 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Enemy '{definition.Key}' needs 0 ≤ GoldMin ≤ GoldMax < {int.MaxValue}, XpReward ≥ 0 and AggroRange ≥ 0.");
            }
        }

        /// <summary>
        /// Kill names an enemy (and maybe a location), BringItems an item, ReachLevel neither; each needs Count >= 1,
        /// a level at least 2 since every character starts at level 1.
        /// </summary>
        private QuestObjectiveBlob BuildObjective(QuestObjectiveDefinition definition, KnownIds ids, string questKey)
        {
            var objective = new QuestObjectiveBlob
            {
                Kind = definition.Kind,
                EnemyId = ResolveOptional(definition.Enemy, ids.Enemies, "enemy", questKey),
                LocationId = ResolveOptional(definition.Location, ids.Locations, "location", questKey),
                ItemId = ResolveOptional(definition.Item, ids.Items, "item", questKey),
                Count = definition.Count,
            };
            bool isValid = definition.Kind switch
            {
                QuestObjectiveKind.Kill => !objective.EnemyId.IsNone && objective.ItemId.IsNone && objective.Count >= 1,
                QuestObjectiveKind.BringItems => !objective.ItemId.IsNone && objective.EnemyId.IsNone && objective.LocationId.IsNone && objective.Count >= 1,
                QuestObjectiveKind.ReachLevel => objective.EnemyId.IsNone && objective.LocationId.IsNone && objective.ItemId.IsNone && objective.Count >= 2,
                _ => false,
            };
            if (!isValid)
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Quest '{questKey}' has a {definition.Kind} objective with the wrong references or count.");
            }

            return objective;
        }

        /// <summary>A quest can't require itself, directly or through a chain of required quests.</summary>
        private void RejectChainLoops(List<QuestDefinition> definitions)
        {
            var required = new Dictionary<string, string?>();
            foreach (var definition in definitions)
            {
                required[definition.Key] = definition.Requires;
            }

            foreach (var definition in definitions)
            {
                var visited = new HashSet<string> { definition.Key };
                for (var next = definition.Requires; !string.IsNullOrEmpty(next) && required.TryGetValue(next!, out var after); next = after)
                {
                    if (!visited.Add(next!))
                    {
                        throw new ArgumentOutOfRangeException(nameof(definitions), $"Quest '{definition.Key}' leads into a chain of required quests that loops back on '{next}'.");
                    }
                }
            }
        }

        private void BuildLootTables(ref BlobBuilder builder, ref ContentBlob root, List<LootTableDefinition> definitions, KnownIds ids)
        {
            var sorted = SortById(definitions, table => table.Key);
            var array = builder.Allocate(ref root.LootTables, sorted.Count);
            for (int i = 0; i < sorted.Count; i++)
            {
                var definition = sorted[i];
                ref var entry = ref array[i];
                entry.Id = new ContentId(definition.Key);
                var entries = builder.Allocate(ref entry.Entries, definition.Entries.Count);
                for (int e = 0; e < definition.Entries.Count; e++)
                {
                    var loot = definition.Entries[e];
                    // The count roll's upper bound is Max + 1 (exclusive), so Max can't be int.MaxValue (as GoldMax).
                    if (loot.ChancePermille < 0 || loot.ChancePermille > 1000 || loot.Min < 1 || loot.Max < loot.Min || loot.Max == int.MaxValue)
                    {
                        throw new ArgumentOutOfRangeException(nameof(definitions), $"Loot table '{definition.Key}' entry '{loot.Item}' needs a chance in 0..1000 and 1 <= Min <= Max < {int.MaxValue}.");
                    }

                    entries[e] = new LootEntryBlob
                    {
                        ItemId = ResolveRequired(loot.Item, ids.Items, "item", definition.Key),
                        ChancePermille = loot.ChancePermille,
                        Min = loot.Min,
                        Max = loot.Max,
                    };
                }
            }
        }

        private void BuildLocations(ref BlobBuilder builder, ref ContentBlob root, List<LocationDefinition> definitions, KnownIds ids)
        {
            var sorted = SortById(definitions, location => location.Key);
            var array = builder.Allocate(ref root.Locations, sorted.Count);
            for (int i = 0; i < sorted.Count; i++)
            {
                BuildLocation(ref builder, ref array[i], sorted[i], ids);
            }

            var order = builder.Allocate(ref root.LocationOrder, definitions.Count);
            for (int i = 0; i < definitions.Count; i++)
            {
                order[i] = sorted.IndexOf(definitions[i]);
            }
        }

        private void BuildLocation(ref BlobBuilder builder, ref LocationBlob entry, LocationDefinition definition, KnownIds ids)
        {
            if (definition.Size.x < 1 || definition.Size.y < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Location '{definition.Key}' has size {definition.Size}; both sides must be at least 1.");
            }

            entry.Id = new ContentId(definition.Key);
            entry.Key = ToFixedKey(definition.Key);
            entry.Size = definition.Size;
            entry.EntryPosition = definition.EntryPosition;
            entry.IsHub = definition.IsHub;

            var walkable = builder.Allocate(ref entry.Walkable, definition.Size.x * definition.Size.y);
            for (int c = 0; c < walkable.Length; c++)
            {
                walkable[c] = true;
            }

            foreach (var cell in definition.BlockedCells)
            {
                if (cell.x < 0 || cell.y < 0 || cell.x >= definition.Size.x || cell.y >= definition.Size.y)
                {
                    throw new ArgumentOutOfRangeException(nameof(definition), $"Blocked cell {cell} is outside location '{definition.Key}' of size {definition.Size}.");
                }

                walkable[cell.y * definition.Size.x + cell.x] = false;
            }

            if (!IsOnWalkableCell(definition.EntryPosition, walkable, definition.Size))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"The entry point {definition.EntryPosition} of location '{definition.Key}' must stand on a walkable cell inside its map.");
            }

            var regions = BuildRegions(ref builder, ref entry.Regions, walkable, definition.Size);

            var zones = builder.Allocate(ref entry.SpawnZones, definition.SpawnZones.Count);
            for (int z = 0; z < definition.SpawnZones.Count; z++)
            {
                BuildSpawnZone(ref builder, ref zones[z], definition.SpawnZones[z], z, definition, walkable, regions, ids);
            }
        }

        /// <summary>
        /// A zone's cells are baked sorted by y, then x, without repeats, so the spawn roll (an index into them) never
        /// depends on the order they were painted or listed in.
        /// </summary>
        private void BuildSpawnZone(ref BlobBuilder builder, ref SpawnZoneBlob target, SpawnZoneDefinition zone, int index, LocationDefinition location, BlobBuilderArray<bool> walkable, int[] regions, KnownIds ids)
        {
            string name = $"Spawn zone {index} of location '{location.Key}'";
            if (location.IsHub)
            {
                throw new ArgumentException($"{name}: the hub has no enemies.");
            }

            if (zone.Count < 1 || zone.Count > MaxZoneEnemies || zone.RespawnTicks < 1)
            {
                throw new ArgumentException($"{name} needs 1 <= Count <= {MaxZoneEnemies} and RespawnTicks >= 1 (it has {zone.Count} and {zone.RespawnTicks}).");
            }

            var enemyId = string.IsNullOrEmpty(zone.Enemy) ? default : new ContentId(zone.Enemy);
            if (!ids.Enemies.Contains(enemyId))
            {
                throw new ArgumentException($"{name} spawns '{zone.Enemy}', which is not a known enemy.");
            }

            var cells = new List<int2>(new HashSet<int2>(zone.Cells));
            cells.Sort((a, b) => a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
            if (cells.Count == 0)
            {
                throw new ArgumentException($"{name} has no cells.");
            }

            foreach (var cell in cells)
            {
                if (!IsWalkableCell(cell, walkable, location.Size))
                {
                    throw new ArgumentException($"{name} has cell {cell}, which is not walkable ground inside its map.");
                }
            }

            if (ids.WideEnemies.Contains(enemyId))
            {
                RejectTightSpace($"{name} spawns the wide enemy '{zone.Enemy}'", cells, walkable, regions, location.Size);
            }

            target.EnemyId = enemyId;
            target.Count = zone.Count;
            target.RespawnTicks = zone.RespawnTicks;
            var baked = builder.Allocate(ref target.Cells, cells.Count);
            for (int c = 0; c < cells.Count; c++)
            {
                baked[c] = cells[c];
            }
        }

        /// <summary>
        /// A wide enemy must fit wherever it spawns and can chase: every neighbor of its zone's cells, corners included, is
        /// walkable, and no passage in the zone's connected region is one cell wide. A cell outside the map is blocked.
        /// </summary>
        private void RejectTightSpace(string zoneName, List<int2> cells, BlobBuilderArray<bool> walkable, int[] regions, int2 size)
        {
            var zoneRegions = new HashSet<int>();
            foreach (var cell in cells)
            {
                for (int n = 0; n < 9; n++)
                {
                    if (!IsWalkableCell(cell + new int2(n % 3 - 1, n / 3 - 1), walkable, size))
                    {
                        throw new ArgumentException($"{zoneName} on cell {cell}, which has a blocked neighbor; all 8 must be walkable.");
                    }
                }

                zoneRegions.Add(regions[cell.y * size.x + cell.x]);
            }

            for (int c = 0; c < regions.Length; c++)
            {
                var cell = new int2(c % size.x, c / size.x);
                bool isInZoneRegion = zoneRegions.Contains(regions[c]);
                if (isInZoneRegion && (IsTightPassage(cell, new int2(0, 1), walkable, size) || IsTightPassage(cell, new int2(1, 0), walkable, size)))
                {
                    throw new ArgumentException($"{zoneName}, but a passage it can reach is one cell wide at cell {cell}; it must be two.");
                }
            }
        }

        /// <summary>
        /// True when walls leave only one cell of width to a body moving along <paramref name="ahead"/> (one step in x or y)
        /// through <paramref name="cell"/>: both sides of the cell are blocked, or a side of it and the other side of the
        /// walkable cell ahead (their nearest corners are one cell apart).
        /// </summary>
        private bool IsTightPassage(int2 cell, int2 ahead, BlobBuilderArray<bool> walkable, int2 size)
        {
            var side = ahead.yx;
            bool isLeftBlocked = !IsWalkableCell(cell - side, walkable, size);
            bool isRightBlocked = !IsWalkableCell(cell + side, walkable, size);
            if (isLeftBlocked && isRightBlocked)
            {
                return true;
            }

            var next = cell + ahead;
            return IsWalkableCell(next, walkable, size)
                && ((isLeftBlocked && !IsWalkableCell(next + side, walkable, size)) || (isRightBlocked && !IsWalkableCell(next - side, walkable, size)));
        }

        private bool IsOnWalkableCell(float2 position, BlobBuilderArray<bool> walkable, int2 size)
        {
            return math.all(math.isfinite(position)) && IsWalkableCell((int2)math.floor(position), walkable, size);
        }

        private bool IsWalkableCell(int2 cell, BlobBuilderArray<bool> walkable, int2 size)
        {
            bool isInside = cell.x >= 0 && cell.y >= 0 && cell.x < size.x && cell.y < size.y;
            return isInside && walkable[cell.y * size.x + cell.x];
        }

        /// <summary>
        /// Labels each walkable cell with its connected region (4-neighbour flood fill; blocked cells get -1).
        /// Pathfinding never cuts corners, so two cells are reachable from each other exactly when their labels match.
        /// Returns the labels.
        /// </summary>
        private int[] BuildRegions(ref BlobBuilder builder, ref BlobArray<int> target, BlobBuilderArray<bool> walkable, int2 size)
        {
            var isWalkable = new bool[walkable.Length];
            for (int c = 0; c < isWalkable.Length; c++)
            {
                isWalkable[c] = walkable[c];
            }

            var labels = LabelRegions(isWalkable, size);
            var regions = builder.Allocate(ref target, labels.Length);
            for (int c = 0; c < labels.Length; c++)
            {
                regions[c] = labels[c];
            }

            return labels;
        }

        private int[] LabelRegions(bool[] walkable, int2 size)
        {
            var labels = new int[walkable.Length];
            Array.Fill(labels, -1);
            int nextRegion = 0;
            var frontier = new Queue<int>();
            for (int seed = 0; seed < walkable.Length; seed++)
            {
                if (!walkable[seed] || labels[seed] >= 0)
                {
                    continue;
                }

                labels[seed] = nextRegion;
                frontier.Enqueue(seed);
                while (frontier.Count > 0)
                {
                    int cell = frontier.Dequeue();
                    int x = cell % size.x;
                    int y = cell / size.x;
                    if (x > 0)
                    {
                        Flood(cell - 1);
                    }

                    if (x < size.x - 1)
                    {
                        Flood(cell + 1);
                    }

                    if (y > 0)
                    {
                        Flood(cell - size.x);
                    }

                    if (y < size.y - 1)
                    {
                        Flood(cell + size.x);
                    }
                }

                nextRegion++;
            }

            return labels;

            void Flood(int neighbor)
            {
                if (walkable[neighbor] && labels[neighbor] < 0)
                {
                    labels[neighbor] = nextRegion;
                    frontier.Enqueue(neighbor);
                }
            }
        }

        /// <summary>Each skill once: a repeat would put one skill into two skill bar slots, which the bar never allows.</summary>
        private void BuildSkillIds(ref BlobBuilder builder, ref BlobArray<ContentId> target, List<string> skillKeys, KnownIds ids, string ownerKey)
        {
            var listed = new HashSet<ContentId>();
            var array = builder.Allocate(ref target, skillKeys.Count);
            for (int s = 0; s < skillKeys.Count; s++)
            {
                array[s] = ResolveRequired(skillKeys[s], ids.Skills, "skill", ownerKey);
                if (!listed.Add(array[s]))
                {
                    throw new ArgumentException($"'{ownerKey}' lists skill '{skillKeys[s]}' twice.");
                }
            }
        }

        /// <summary>The blob keeps the key for display, so it must fit a fixed string.</summary>
        private FixedString64Bytes ToFixedKey(string key)
        {
            RejectLongKey(key);
            return new FixedString64Bytes(key);
        }

        /// <summary>
        /// Rejects a key over 61 UTF-8 bytes with its name. The limit applies to every content key (skills, effects and
        /// recipes too), which costs nothing: <see cref="ContentId"/> hashes a fixed string and rejects them anyway.
        /// </summary>
        private void RejectLongKey(string key)
        {
            var fixedKey = new FixedString64Bytes();
            if (fixedKey.CopyFrom(key) != CopyError.None)
            {
                throw new ArgumentOutOfRangeException(nameof(key), $"The key '{key}' is longer than {fixedKey.Capacity} UTF-8 bytes.");
            }
        }

        private HashSet<ContentId> CollectIds<T>(List<T> definitions, Func<T, string> keyOf, string kind)
        {
            var ids = new HashSet<ContentId>();
            foreach (var definition in definitions)
            {
                var key = keyOf(definition);
                RejectLongKey(key);
                var id = new ContentId(key);
                if (id.IsNone)
                {
                    throw new ArgumentException($"The {kind} key '{key}' hashes to 0, which means \"none\"; rename it.");
                }

                if (!ids.Add(id))
                {
                    throw new ArgumentException($"Duplicate {kind} id for key '{key}'.");
                }
            }

            return ids;
        }

        private List<T> SortById<T>(List<T> definitions, Func<T, string> keyOf)
        {
            var sorted = new List<T>(definitions);
            sorted.Sort((a, b) => new ContentId(keyOf(a)).Value.CompareTo(new ContentId(keyOf(b)).Value));
            return sorted;
        }

        private ContentId ResolveRequired(string key, HashSet<ContentId> knownIds, string kind, string ownerKey)
        {
            if (string.IsNullOrEmpty(key))
            {
                throw new KeyNotFoundException($"'{ownerKey}' is missing a required {kind} reference.");
            }

            return Resolve(key, knownIds, kind, ownerKey);
        }

        private ContentId ResolveOptional(string? key, HashSet<ContentId> knownIds, string kind, string ownerKey)
        {
            return string.IsNullOrEmpty(key) ? default : Resolve(key!, knownIds, kind, ownerKey);
        }

        private ContentId Resolve(string key, HashSet<ContentId> knownIds, string kind, string ownerKey)
        {
            var id = new ContentId(key);
            if (!knownIds.Contains(id))
            {
                throw new KeyNotFoundException($"'{ownerKey}' references unknown {kind} '{key}'.");
            }

            return id;
        }

        /// <summary>Ids that references may point to, collected before building so order between kinds does not matter.</summary>
        private sealed class KnownIds
        {
            public HashSet<ContentId> Skills = new HashSet<ContentId>();
            public HashSet<ContentId> Effects = new HashSet<ContentId>();
            public HashSet<ContentId> Enemies = new HashSet<ContentId>();
            /// <summary>Enemies of BodyRadius MaxNarrowBodyRadius or more.</summary>
            public HashSet<ContentId> WideEnemies = new HashSet<ContentId>();
            public HashSet<ContentId> Items = new HashSet<ContentId>();
            public HashSet<ContentId> LootTables = new HashSet<ContentId>();
            public HashSet<ContentId> Locations = new HashSet<ContentId>();
            public HashSet<ContentId> Quests = new HashSet<ContentId>();
            public HashSet<ContentId> PassiveSkills = new HashSet<ContentId>();
            /// <summary>Items of kind SkillBook.</summary>
            public HashSet<ContentId> SkillBooks = new HashSet<ContentId>();
        }
    }
}
