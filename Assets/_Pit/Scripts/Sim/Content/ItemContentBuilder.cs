#nullable enable
using System;
using System.Collections.Generic;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Entities;

namespace Pit.Sim.Content
{
    /// <summary>
    /// Bakes the items, the shops that sell them and the recipes that make them, and checks the crystal item against
    /// the economy.
    /// </summary>
    internal sealed class ItemContentBuilder
    {
        private readonly ContentKeys _keys;
        private readonly BlockContentChecks _blocks;

        public ItemContentBuilder(ContentKeys keys, BlockContentChecks blocks)
        {
            _keys = keys;
            _blocks = blocks;
        }

        public void BuildItems(ref BlobBuilder builder, ref ContentBlob root, List<ItemDefinition> definitions, List<SkillDefinition> skills, Dictionary<ContentId, List<SetDefinition>> setsOfItem, KnownIds ids)
        {
            var sorted = _keys.SortById(definitions, item => item.Key);
            var array = builder.Allocate(ref root.Items, sorted.Count);
            var taught = new HashSet<ContentId>();
            for (int i = 0; i < sorted.Count; i++)
            {
                var definition = sorted[i];
                ValidateItem(definition);
                _blocks.RejectBadItem(definition);
                ref var entry = ref array[i];
                entry.UseSkillId = BuildUseSkill(definition, skills, ids, out var useSkill);
                entry.EffectPriority = BuildEffectPriority(definition, useSkill);
                entry.UseTrigger = definition.UseTrigger;
                entry.Rarity = definition.Rarity;
                entry.Id = new ContentId(definition.Key);
                entry.Key = _keys.ToFixedKey(definition.Key);
                entry.Kind = definition.Kind;
                entry.MaxStack = definition.MaxStack;
                entry.Equipment = definition.Equipment;
                entry.Weapon = definition.Weapon;
                entry.BasicAttackSkillId = BuildBasicAttack(definition, skills, ids);
                entry.AttackSpeed = definition.AttackSpeed;
                entry.Armor = definition.Armor;
                entry.Rank = definition.Rank;
                entry.Price = definition.Price;
                entry.IsSellable = definition.IsSellable;
                entry.MaxEnhancementLevel = definition.MaxEnhancementLevel;
                entry.ScrollCategory = definition.ScrollCategory;
                entry.ScrollType = definition.ScrollType;
                entry.TaughtRecipeId = BuildTaughtRecipe(definition, taught, ids);
                BuildSetIds(ref builder, ref entry.SetIds, setsOfItem, entry.Id);
                BuildItemModifiers(ref builder, ref entry.Modifiers, definition.Modifiers, entry.Id);
                BuildItemModifiers(ref builder, ref entry.EnhancementModifiers, definition.EnhancementModifiers, entry.Id);
            }
        }

        /// <summary>The former keys of all items; each means one item, so none is a living item's and none stands twice.</summary>
        public void BuildFormerItems(ref BlobBuilder builder, ref ContentBlob root, List<ItemDefinition> definitions, KnownIds ids)
        {
            var former = new List<(string Key, string Item)>();
            foreach (var definition in definitions)
            {
                foreach (string key in definition.FormerKeys)
                {
                    former.Add((key, definition.Key));
                }
            }

            _keys.CollectIds(former, entry => entry.Key, "former item");
            var sorted = _keys.SortById(former, entry => entry.Key);
            var array = builder.Allocate(ref root.FormerItems, sorted.Count);
            for (int i = 0; i < sorted.Count; i++)
            {
                var id = new ContentId(sorted[i].Key);
                if (ids.Items.Contains(id))
                {
                    throw new ArgumentException($"Item '{sorted[i].Item}' has the former key '{sorted[i].Key}', which is a living item's.");
                }

                array[i] = new FormerItemBlob { Id = id, ItemId = new ContentId(sorted[i].Item) };
            }
        }

        /// <summary>
        /// A consumable needs an active use skill that fits its trigger: on its user (Self or Group) one with an effect for
        /// EffectMissing, one that heals for LowHealth, one that restores mana for LowMana; and for FallenMember, and no other
        /// trigger, one that raises a dead member (FallenAlly). Other items have none.
        /// <paramref name="useSkill"/> is its definition, null without one.
        /// </summary>
        private ContentId BuildUseSkill(ItemDefinition definition, List<SkillDefinition> skills, KnownIds ids, out SkillDefinition? useSkill)
        {
            useSkill = null;
            if (definition.Kind != ItemKind.Consumable)
            {
                if (!string.IsNullOrEmpty(definition.UseSkill) || definition.UseTrigger != default)
                {
                    throw new ArgumentOutOfRangeException(nameof(definition), $"Item '{definition.Key}' is not a consumable, so it has no use skill or trigger.");
                }

                return default;
            }

            var skillId = _keys.ResolveRequired(definition.UseSkill!, ids.Skills, "skill", definition.Key);
            var skill = skills.Find(candidate => candidate.Key == definition.UseSkill);
            bool isOnUser = skill.Target == SkillTarget.Self || skill.Target == SkillTarget.Group;
            bool fitsTrigger = definition.UseTrigger switch
            {
                ConsumableTrigger.EffectMissing => isOnUser && !string.IsNullOrEmpty(skill.Effect),
                ConsumableTrigger.LowHealth => isOnUser && skill.Heals,
                ConsumableTrigger.LowMana => isOnUser && skill.RestoresMana,
                ConsumableTrigger.FallenMember => skill.Target == SkillTarget.FallenAlly,
                _ => false,
            };
            if (skill.IsPassive || !fitsTrigger)
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Consumable '{definition.Key}' needs a Self or Group use skill with an effect for EffectMissing, a heal for LowHealth or a mana restore (ManaPercent or ManaAmount above 0) for LowMana, or a FallenAlly one for FallenMember.");
            }

            useSkill = skill;
            return skillId;
        }

        /// <summary>
        /// A physical or magic bow names the shot its holder's basic attack is, a spear the blow, and nothing else names one. The
        /// shot flies to an enemy (RejectBadProjectileSpeed lets nothing else fly), the blow does not. Each is a physical hit
        /// alone, since a magic bow's basic shot is physical too; what else every basic attack must be is RejectBadFixedSkills'.
        /// </summary>
        private ContentId BuildBasicAttack(ItemDefinition definition, List<SkillDefinition> skills, KnownIds ids)
        {
            bool isBow = definition.Weapon == WeaponType.PhysicalBow || definition.Weapon == WeaponType.MagicBow;
            bool needsAttack = isBow || definition.Weapon == WeaponType.Spear;
            bool hasAttack = !string.IsNullOrEmpty(definition.BasicAttackSkill);
            if (needsAttack != hasAttack)
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Item '{definition.Key}' {(needsAttack ? "is a bow or a spear, so it needs a basic attack" : "is no bow or spear, so it has no basic attack")}.");
            }

            if (!hasAttack)
            {
                return default;
            }

            var skillId = _keys.ResolveRequired(definition.BasicAttackSkill!, ids.Skills, "skill", definition.Key);
            var skill = skills.Find(candidate => candidate.Key == definition.BasicAttackSkill);
            bool isPhysical = skill.Kind == SkillKind.Physical && skill.DamagePercent > 0 && skill.MagicDamagePercent == 0;
            if (isBow != (skill.ProjectileSpeed > 0f) || !isPhysical)
            {
                string wanted = isBow ? "flies (ProjectileSpeed above 0)" : "is a blow (ProjectileSpeed 0)";
                throw new ArgumentOutOfRangeException(nameof(definition), $"{(isBow ? "Bow" : "Spear")} '{definition.Key}' needs a basic attack that {wanted} and deals physical damage only; '{skill.Key}' does not.");
            }

            return skillId;
        }

        /// <summary>
        /// A recipe item, and no other, teaches a recipe: one that isn't known from the start and that no other item teaches.
        /// <paramref name="taught"/> is what the items before it teach.
        /// </summary>
        private ContentId BuildTaughtRecipe(ItemDefinition definition, HashSet<ContentId> taught, KnownIds ids)
        {
            if (definition.Kind != ItemKind.Recipe)
            {
                if (!string.IsNullOrEmpty(definition.TaughtRecipe))
                {
                    throw new ArgumentOutOfRangeException(nameof(definition), $"Item '{definition.Key}' is not a recipe item, so it teaches no recipe.");
                }

                return default;
            }

            var recipe = _keys.ResolveRequired(definition.TaughtRecipe!, ids.Recipes, "recipe", definition.Key);
            if (ids.StartRecipes.Contains(recipe))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Item '{definition.Key}' teaches '{definition.TaughtRecipe}', which is known from the start.");
            }

            if (!taught.Add(recipe))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Item '{definition.Key}' teaches '{definition.TaughtRecipe}', which another item teaches already.");
            }

            return recipe;
        }

        /// <summary>
        /// The level a use of the item counts at among exclusive effects: at least 1, and above 1 only on a consumable whose
        /// use skill applies an effect (anywhere else it would mean nothing). <paramref name="useSkill"/> is the use skill
        /// BuildUseSkill checked, null without one.
        /// </summary>
        private int BuildEffectPriority(ItemDefinition definition, SkillDefinition? useSkill)
        {
            bool hasEffect = useSkill != null && !string.IsNullOrEmpty(useSkill.Effect);
            if (definition.EffectPriority < 1 || definition.EffectPriority > ActiveEffect.MaxStrength || (definition.EffectPriority > 1 && !hasEffect))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Item '{definition.Key}' has EffectPriority {definition.EffectPriority}; it is 1…{ActiveEffect.MaxStrength}, and above 1 only on a consumable whose use skill applies an effect.");
            }

            return definition.EffectPriority;
        }

        private void BuildSetIds(ref BlobBuilder builder, ref BlobArray<ContentId> target, Dictionary<ContentId, List<SetDefinition>> setsOfItem, ContentId itemId)
        {
            if (!setsOfItem.TryGetValue(itemId, out var sets))
            {
                return;
            }

            var setIds = builder.Allocate(ref target, sets.Count);
            for (int i = 0; i < sets.Count; i++)
            {
                setIds[i] = new ContentId(sets[i].Key);
            }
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
            ValidateWeaponNumbers(definition);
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

            if (definition.Kind == ItemKind.BossKey && (definition.IsSellable || definition.MaxStack < 2))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Item '{definition.Key}' is a boss key, so it stacks (MaxStack above 1) and is not sellable.");
            }
        }

        /// <summary>
        /// An item holds at most one type, of a known value. A weapon or a shield needs a weapon type, and its authored
        /// equipment type must be the one the weapon type takes (the type decides the hands); nothing else has one. A helmet
        /// and an armor need an armor type, gloves and boots may have one; nothing else has one.
        /// </summary>
        private void ValidateItemTypes(ItemDefinition definition)
        {
            if (!IsOneKnownBit((int)definition.Weapon, (int)ContentBlobBuilder.KnownWeaponTypes) || !IsOneKnownBit((int)definition.Armor, (int)ContentBlobBuilder.KnownArmorTypes))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Item '{definition.Key}' has weapon type {definition.Weapon} and armor type {definition.Armor}; an item holds at most one known type of each.");
            }

            var fit = default(EquipmentFit);
            if ((fit.HasWeaponType(definition.Equipment) || definition.Weapon != WeaponType.None) && fit.EquipmentTypeOf(definition.Weapon) != definition.Equipment)
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Item '{definition.Key}' is {definition.Equipment} with weapon type {definition.Weapon}; a weapon or a shield needs the weapon type that takes its hands ({definition.Weapon} takes {fit.EquipmentTypeOf(definition.Weapon)}), other items none.");
            }

            if (definition.Armor == ArmorType.None ? fit.NeedsArmorType(definition.Equipment) : !fit.HasArmorType(definition.Equipment))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Item '{definition.Key}' is {definition.Equipment} with armor type {definition.Armor}; a helmet and an armor need one, gloves and boots may have one, other items none.");
            }
        }

        /// <summary>
        /// A weapon gives its holder's base attacks and multiplies its attack speed (StatRules), so it has all three; a shield is
        /// no weapon, and nothing else has a speed.
        /// </summary>
        private void ValidateWeaponNumbers(ItemDefinition definition)
        {
            bool isWeapon = definition.Weapon != WeaponType.None && definition.Weapon != WeaponType.Shield;
            if (!isWeapon && definition.AttackSpeed != 0)
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Item '{definition.Key}' has an AttackSpeed of {definition.AttackSpeed}, but it is no weapon; only a weapon has one.");
            }

            if (isWeapon && (definition.AttackSpeed < 1 || FlatOf(definition.Modifiers, StatType.Attack) < 1 || FlatOf(definition.Modifiers, StatType.MagicAttack) < 1))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Weapon '{definition.Key}' needs an AttackSpeed ({definition.AttackSpeed}) and a flat Attack ({FlatOf(definition.Modifiers, StatType.Attack)}) and MagicAttack ({FlatOf(definition.Modifiers, StatType.MagicAttack)}) among its Modifiers, each above 0.");
            }

            if (isWeapon && (FlatOf(definition.EnhancementModifiers, StatType.Attack) < 0 || FlatOf(definition.EnhancementModifiers, StatType.MagicAttack) < 0))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Weapon '{definition.Key}' has EnhancementModifiers that lower its Attack or MagicAttack; a level never makes a weapon worse.");
            }
        }

        private int FlatOf(List<StatModifier> modifiers, StatType stat)
        {
            int flat = 0;
            foreach (var modifier in modifiers)
            {
                flat += modifier.Stat == stat ? modifier.Flat : 0;
            }

            return flat;
        }

        /// <summary>No bit (0), or one bit among the known ones.</summary>
        private bool IsOneKnownBit(int value, int known)
        {
            return (value & ~known) == 0 && (value & (value - 1)) == 0;
        }

        /// <summary>A shop sells only priced items (a free one would let a single request fill the whole stash), and never a trophy or a boss key.</summary>
        public void BuildShops(ref BlobBuilder builder, ref ContentBlob root, List<ShopDefinition> definitions, List<ItemDefinition> itemDefinitions, KnownIds ids)
        {
            var sorted = _keys.SortById(definitions, shop => shop.Key);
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
                    items[item] = _keys.ResolveRequired(definition.Items[item], ids.Items, "item", definition.Key);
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

                    if (sold.Kind == ItemKind.BossKey)
                    {
                        throw new ArgumentOutOfRangeException(nameof(definitions), $"Shop '{definition.Key}' sells '{key}', a boss key; no shop sells those.");
                    }
                }
            }
        }

        /// <summary>Ingredients are resources or parts (crystals are a resource), 1 to RecipeBlob.MaxIngredients of them, each listed once with a positive count; no recipe makes a trophy.</summary>
        public void BuildRecipes(ref BlobBuilder builder, ref ContentBlob root, List<RecipeDefinition> definitions, List<ItemDefinition> itemDefinitions, KnownIds ids)
        {
            var sorted = _keys.SortById(definitions, recipe => recipe.Key);
            var array = builder.Allocate(ref root.Recipes, sorted.Count);
            for (int i = 0; i < sorted.Count; i++)
            {
                var definition = sorted[i];
                ref var entry = ref array[i];
                entry.Id = new ContentId(definition.Key);
                entry.ResultItemId = _keys.ResolveRequired(definition.Result, ids.Items, "item", definition.Key);
                entry.ResultCount = definition.ResultCount;
                entry.IsKnownFromStart = definition.IsKnownFromStart;
                entry.IsKnownToOldSaves = definition.IsKnownToOldSaves;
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
                    var itemId = _keys.ResolveRequired(ingredient.Item, ids.Items, "item", definition.Key);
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

        /// <summary>Every boss key opens a location; that it opens no second one is LocationContentBuilder's check.</summary>
        public void RejectIdleBossKeys(ContentDefinitions definitions)
        {
            foreach (var item in definitions.Items)
            {
                if (item.Kind == ItemKind.BossKey && !definitions.Locations.Exists(location => location.KeyItem == item.Key))
                {
                    throw new ArgumentException($"Boss key '{item.Key}' opens no location: name it as the KeyItem of one.");
                }
            }
        }

        /// <summary>
        /// With a crystal item configured, it must be a resource worth exactly <see cref="EconomyRules.CrystalValue"/>
        /// (selling crystals pays the same share as selling the item they came from), and no recipe may make an item
        /// that dismantles into more crystals than the recipe takes, or crafting and dismantling would make crystals.
        /// Without one nothing can be dismantled, so there is nothing to check.
        /// </summary>
        public void RejectBadCrystals(ContentDefinitions definitions, EconomyRules economy, KnownIds ids)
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
    }
}
