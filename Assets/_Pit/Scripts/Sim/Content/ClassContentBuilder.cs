#nullable enable
using System;
using System.Collections.Generic;
using Pit.Sim.Items;
using Pit.Sim.Stats;
using Unity.Entities;

namespace Pit.Sim.Content
{
    /// <summary>
    /// Bakes the classes (their skills, learnable skills and starting gear) and the look options a hire rolls.
    /// </summary>
    internal sealed class ClassContentBuilder
    {
        private readonly ContentKeys _keys;
        private readonly UnitContentChecks _units;

        public ClassContentBuilder(ContentKeys keys, UnitContentChecks units)
        {
            _keys = keys;
            _units = units;
        }

        public void BuildClasses(ref BlobBuilder builder, ref ContentBlob root, List<ClassDefinition> definitions, List<ItemDefinition> itemDefinitions, List<SkillDefinition> skillDefinitions, KnownIds ids)
        {
            var sorted = _keys.SortById(definitions, characterClass => characterClass.Key);
            var array = builder.Allocate(ref root.Classes, sorted.Count);
            for (int i = 0; i < sorted.Count; i++)
            {
                var definition = sorted[i];
                ref var entry = ref array[i];
                entry.Id = new ContentId(definition.Key);
                entry.Key = _keys.ToFixedKey(definition.Key);
                entry.IsStarter = definition.IsStarter;
                _units.RejectBadCritStats(definition.BaseStats, definition.Key);
                _units.RejectNegativeMana(definition.BaseStats, definition.Key);
                _units.RejectNegativeMana(definition.GrowthPerLevel, definition.Key);
                _units.RejectBaseRegeneration(definition.BaseStats, definition.Key);
                _units.RejectModifierOnlyStats(definition.BaseStats, definition.Key);
                _units.RejectBaseBlock(definition.BaseStats, definition.Key);
                RejectBadGrowth(definition);
                RejectBadBaseStats(definition);
                _units.RejectMissingDefense(definition.BaseStats, definition.Key);
                _units.RejectBadBody(definition.BaseStats, definition.BodyRadius, ContentBlobBuilder.MaxNarrowBodyRadius, definition.Key);
                entry.BaseStats = definition.BaseStats;
                entry.GrowthPerLevel = definition.GrowthPerLevel;
                entry.CharacterStats = definition.CharacterStats;
                entry.BodyRadius = definition.BodyRadius;
                entry.BasicAttackSkillId = _keys.ResolveRequired(definition.BasicAttackSkill, ids.Skills, "skill", definition.Key);
                entry.AutoAttacks = definition.AutoAttacks;
                _keys.BuildSkillIds(ref builder, ref entry.SkillIds, definition.Skills, ids, definition.Key);
                _units.RejectPassiveAttack(definition.BasicAttackSkill, ids, definition.Key);
                var startingSkills = skillDefinitions.FindAll(skill => definition.Skills.Contains(skill.Key));
                RejectBadStartingPassive(definition, startingSkills);
                BuildLearnable(ref builder, ref entry, definition, ids);
                BuildStartingGear(ref builder, ref entry, definition, itemDefinitions, RightsOf(startingSkills), ids);
            }
        }

        /// <summary>Only health and mana grow by the class: LevelingRules reads nothing else.</summary>
        private void RejectBadGrowth(ClassDefinition definition)
        {
            var growth = definition.GrowthPerLevel;
            var grown = new StatBlock { MaxHp = growth.MaxHp, MaxMana = growth.MaxMana };
            if (!growth.Equals(grown))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Class '{definition.Key}' has a GrowthPerLevel of a stat other than MaxHp and MaxMana; attacks and defenses grow by the config's LevelBonusPercent, and nothing else grows.");
            }
        }

        /// <summary>One left at 0 counts as far below neutral, so it is a class nobody filled in.</summary>
        private void RejectBadBaseStats(ClassDefinition definition)
        {
            foreach (var stat in new[] { StatType.Strength, StatType.Dexterity, StatType.Vitality, StatType.Intelligence, StatType.Wisdom, StatType.Willpower })
            {
                if (definition.CharacterStats.Get(stat) < 1)
                {
                    throw new ArgumentOutOfRangeException(nameof(definition), $"Class '{definition.Key}' needs a {stat} of at least 1, not {definition.CharacterStats.Get(stat)}.");
                }
            }
        }

        /// <summary>A passive known from the hire may change neither stats nor the bag: HireStats and CharacterFactory count none.</summary>
        private void RejectBadStartingPassive(ClassDefinition definition, List<SkillDefinition> startingSkills)
        {
            var passive = startingSkills.Find(skill => skill.IsPassive && (skill.PassiveModifiers.Count > 0 || skill.InventorySlotBonus != 0));
            if (passive != null)
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Class '{definition.Key}' starts with the passive skill '{passive.Key}', which has PassiveModifiers or an InventorySlotBonus; a hire's stats and bag don't count them, so such a skill is only learned.");
            }
        }

        /// <summary>HandRights.With of each starting skill, from the definitions: the classes are baked before the skills.</summary>
        private HandRights RightsOf(List<SkillDefinition> startingSkills)
        {
            var rights = default(HandRights);
            foreach (var skill in startingSkills)
            {
                rights.DualWield |= skill.AllowsDualWield;
                rights.ShieldBeside |= skill.ShieldBeside;
            }

            return rights;
        }

        /// <summary>
        /// Starting gear is basic main-slot equipment (the starting rank); each item takes the first free layout slot it
        /// fits under the game's hand rule (EquipmentFit.AreHandsValid) with the rights of the class's starting skills.
        /// An item with no such slot left is rejected, so the gear never needs two items in one slot.
        /// </summary>
        private void BuildStartingGear(ref BlobBuilder builder, ref ClassBlob entry, ClassDefinition definition, List<ItemDefinition> itemDefinitions, in HandRights rights, KnownIds ids)
        {
            var layout = default(EquipmentLayout);
            var fit = default(EquipmentFit);
            var worn = new EquipmentType[layout.Count];
            var mainWeapon = WeaponType.None;
            var dualWielder = rights;
            dualWielder.DualWield = true;
            var gear = builder.Allocate(ref entry.StartingGear, definition.StartingGear.Count);
            for (int g = 0; g < definition.StartingGear.Count; g++)
            {
                var key = definition.StartingGear[g];
                var itemId = _keys.ResolveRequired(key, ids.Items, "item", definition.Key);
                var item = itemDefinitions.Find(candidate => candidate.Key == key);
                if (item.Kind != ItemKind.Equipment || !fit.IsMain(item.Equipment))
                {
                    throw new ArgumentOutOfRangeException(nameof(definition), $"Class '{definition.Key}' starts with '{key}', which is not main-slot equipment.");
                }

                if (item.Rank > 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(definition), $"Class '{definition.Key}' starts with '{key}' of rank {item.Rank}; starting gear is of the starting rank (0).");
                }

                int slot = FindFreeSlot(item, worn, mainWeapon, layout, fit, rights);
                if (slot < 0 && FindFreeSlot(item, worn, mainWeapon, layout, fit, dualWielder) == layout.SlotOf(EquipmentSlotKind.OffHand))
                {
                    throw new ArgumentOutOfRangeException(nameof(definition), $"Class '{definition.Key}' starts with a weapon in the off hand, but with no skill that allows one there (AllowsDualWield).");
                }

                if (slot < 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(definition), $"Class '{definition.Key}' starts with '{key}', but no free slot fits it next to the gear listed before it.");
                }

                worn[slot] = item.Equipment;
                mainWeapon = slot == layout.SlotOf(EquipmentSlotKind.MainHand) ? item.Weapon : mainWeapon;
                gear[g] = new StartingGearBlob { ItemId = itemId, Slot = slot };
            }
        }

        /// <param name="mainWeapon">The worn main hand's weapon type.</param>
        private int FindFreeSlot(ItemDefinition item, EquipmentType[] worn, WeaponType mainWeapon, EquipmentLayout layout, EquipmentFit fit, in HandRights rights)
        {
            int mainHand = layout.SlotOf(EquipmentSlotKind.MainHand);
            int offHand = layout.SlotOf(EquipmentSlotKind.OffHand);
            for (int slot = 0; slot < layout.Count; slot++)
            {
                bool areHandsValid = slot == mainHand ? fit.AreHandsValid(item.Equipment, item.Weapon, worn[offHand], rights)
                    : slot != offHand || fit.AreHandsValid(worn[mainHand], mainWeapon, item.Equipment, rights);
                if (worn[slot] == EquipmentType.None && areHandsValid && fit.Fits(item.Equipment, layout.KindAt(slot)))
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
                var skillId = _keys.ResolveRequired(skill.Skill, ids.Skills, "skill", definition.Key);
                var bookId = _keys.ResolveOptional(skill.Book, ids.Items, "item", definition.Key);
                if (!known.Add(skillId) || skillId == entry.BasicAttackSkillId || skill.Level < 1 || skill.GoldCost < 0 || (!bookId.IsNone && !ids.SkillBooks.Contains(bookId)))
                {
                    throw new ArgumentOutOfRangeException(nameof(definition), $"Class '{definition.Key}' can't learn '{skill.Skill}' this way: it must be a new skill, from level 1, with GoldCost >= 0 and a SkillBook if any.");
                }

                learnable[l] = new LearnableSkillBlob { SkillId = skillId, Needs = new SkillNeedsBlob { Level = skill.Level, GoldCost = skill.GoldCost, BookItemId = bookId } };
            }
        }

        /// <summary>A new game hires its first character of a starter class, so content without one could not start.</summary>
        public void RejectNoStarterClass(List<ClassDefinition> classes)
        {
            if (!classes.Exists(characterClass => characterClass.IsStarter))
            {
                throw new ArgumentException("The content has no starter class (IsStarter), so a new game could not hire its first character.");
            }
        }

        /// <summary>
        /// The look options in content order and the roll's odds. Content without them gets empty lists and
        /// <see cref="AppearanceDefinition"/>'s default odds; with them, neither body's hairstyles nor the skin tones may be
        /// empty, no key may appear twice, in one list or across them (both bodies' hairstyles too), and none may be <see cref="AppearanceOptions.ReservedKey"/>
        /// (ArgumentException naming the asset); an odds outside 0…1000 is an ArgumentOutOfRangeException naming the asset.
        /// </summary>
        public void BuildAppearance(ref BlobBuilder builder, ref AppearanceOptions target, AppearanceDefinition? definition)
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

                options[i] = new AppearanceOptionBlob { Id = id, Key = _keys.ToFixedKey(key) };
            }
        }
    }
}
