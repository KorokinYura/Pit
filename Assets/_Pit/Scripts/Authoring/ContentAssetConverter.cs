using System;
using System.Collections.Generic;
using Pit.ContentAssets;
using Pit.Sim.Content;
using Pit.Sim.Stats;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Authoring
{
    /// <summary>
    /// Turns content assets into the simulation's content definitions. A definition's key is its asset's name and
    /// asset references become keys, so ContentBlobBuilder resolves and validates them as usual. Locations keep the
    /// order of the asset list, which is the order of location registry indices; a location's size, blocked cells and
    /// spawn zone cells come from its painted map (<see cref="MapReader"/>), each zone's cells from its tile.
    /// </summary>
    public sealed class ContentAssetConverter
    {
        private readonly MapReader _mapReader;

        public ContentAssetConverter(MapReader mapReader)
        {
            _mapReader = mapReader;
        }

        public ContentDefinitions Convert(IReadOnlyList<ScriptableObject> assets)
        {
            var content = new ContentDefinitions();
            for (int i = 0; i < assets.Count; i++)
            {
                var asset = assets[i];
                switch (asset)
                {
                    case ClassAsset characterClass:
                        content.Classes.Add(ToDefinition(characterClass));
                        break;
                    case SkillAsset skill:
                        content.Skills.Add(ToDefinition(skill));
                        break;
                    case EffectAsset effect:
                        content.Effects.Add(ToDefinition(effect));
                        break;
                    case EnemyAsset enemy:
                        content.Enemies.Add(ToDefinition(enemy));
                        break;
                    case ItemAsset item:
                        content.Items.Add(ToDefinition(item));
                        break;
                    case LootTableAsset lootTable:
                        content.LootTables.Add(ToDefinition(lootTable));
                        break;
                    case LocationAsset location:
                        content.Locations.Add(ToDefinition(location));
                        break;
                    case ShopAsset shop:
                        content.Shops.Add(new ShopDefinition { Key = shop.name, Items = KeysOf(shop.Items) });
                        break;
                    case RecipeAsset recipe:
                        content.Recipes.Add(ToDefinition(recipe));
                        break;
                    case QuestAsset quest:
                        content.Quests.Add(ToDefinition(quest));
                        break;
                    case AppearanceAsset appearance:
                        if (content.Appearance != null)
                        {
                            throw new ArgumentException($"'{appearance.name}' is a second appearance asset; the catalog lists one ('{content.Appearance.Key}').", nameof(assets));
                        }

                        content.Appearance = ToDefinition(appearance);
                        break;
                    case null:
                        throw new ArgumentException($"Content entry {i} is empty.", nameof(assets));
                    default:
                        throw new ArgumentException($"'{asset.name}' is not a content asset.", nameof(assets));
                }
            }

            return content;
        }

        private AppearanceDefinition ToDefinition(AppearanceAsset asset)
        {
            return new AppearanceDefinition
            {
                Key = asset.name,
                Hairstyles = asset.Hairstyles.ConvertAll(option => option.Key),
                Beards = asset.Beards.ConvertAll(option => option.Key),
                SkinTones = asset.SkinTones.ConvertAll(tone => tone.Key),
            };
        }

        private ClassDefinition ToDefinition(ClassAsset asset)
        {
            return new ClassDefinition
            {
                Key = asset.name,
                IsStarter = asset.IsStarter,
                BaseStats = asset.BaseStats,
                GrowthPerLevel = asset.GrowthPerLevel,
                BodyRadius = asset.BodyRadius,
                BasicAttackSkill = KeyOf(asset.BasicAttack),
                Skills = KeysOf(asset.Skills),
                Learnable = asset.Learnable.ConvertAll(entry => new LearnableSkillDefinition
                {
                    Skill = KeyOf(entry.Skill),
                    Level = entry.Level,
                    GoldCost = entry.GoldCost,
                    Book = entry.Book != null ? entry.Book.name : null,
                }),
                StartingGear = KeysOf(asset.StartingGear),
            };
        }

        private SkillDefinition ToDefinition(SkillAsset asset)
        {
            return new SkillDefinition
            {
                Key = asset.name,
                Target = asset.Target,
                Range = asset.Range,
                CooldownTicks = asset.CooldownTicks,
                DamagePercent = asset.DamagePercent,
                Kind = asset.Kind,
                ImpactTicks = asset.ImpactTicks,
                Effect = asset.Effect != null ? asset.Effect.name : null,
                EffectChancePermille = asset.EffectChancePermille,
                HealPercent = asset.HealPercent,
                HealAmount = asset.HealAmount,
                IsPassive = asset.IsPassive,
                PassiveModifiers = ToModifiers(asset.PassiveModifiers),
                InventorySlotBonus = asset.InventorySlotBonus,
                AllowsDualWield = asset.AllowsDualWield,
            };
        }

        private EffectDefinition ToDefinition(EffectAsset asset)
        {
            return new EffectDefinition
            {
                Key = asset.name,
                IsDebuff = asset.IsDebuff,
                DurationTicks = asset.DurationTicks,
                Modifiers = ToModifiers(asset.Modifiers),
                DamagePerSecond = asset.DamagePerSecond,
            };
        }

        private ItemDefinition ToDefinition(ItemAsset asset)
        {
            return new ItemDefinition
            {
                Key = asset.name,
                Kind = asset.Kind,
                MaxStack = asset.MaxStack,
                Equipment = asset.Equipment,
                Rank = asset.Rank,
                Modifiers = ToModifiers(asset.Modifiers),
                MaxEnhancementLevel = asset.MaxEnhancementLevel,
                EnhancementModifiers = ToModifiers(asset.EnhancementModifiers),
                ScrollCategory = asset.ScrollCategory,
                ScrollType = asset.ScrollType,
                Price = asset.Price,
                IsSellable = asset.IsSellable,
                UseSkill = asset.UseSkill != null ? asset.UseSkill.name : null,
                UseTrigger = asset.UseTrigger,
                Rarity = asset.Rarity,
            };
        }

        private EnemyDefinition ToDefinition(EnemyAsset asset)
        {
            return new EnemyDefinition
            {
                Key = asset.name,
                Stats = asset.Stats,
                BodyRadius = asset.BodyRadius,
                BasicAttackSkill = KeyOf(asset.BasicAttack),
                Skills = KeysOf(asset.Skills),
                XpReward = asset.XpReward,
                GoldMin = asset.GoldMin,
                GoldMax = asset.GoldMax,
                LootTable = asset.LootTable != null ? asset.LootTable.name : null,
                AggroRange = asset.AggroRange,
            };
        }

        private LootTableDefinition ToDefinition(LootTableAsset asset)
        {
            var definition = new LootTableDefinition { Key = asset.name };
            foreach (var entry in asset.Entries)
            {
                definition.Entries.Add(new LootEntryDefinition { Item = KeyOf(entry.Item), ChancePermille = entry.ChancePermille, Min = entry.Min, Max = entry.Max });
            }

            return definition;
        }

        private RecipeDefinition ToDefinition(RecipeAsset asset)
        {
            var definition = new RecipeDefinition { Key = asset.name, Result = KeyOf(asset.Result), ResultCount = asset.ResultCount };
            foreach (var ingredient in asset.Ingredients)
            {
                definition.Ingredients.Add(new RecipeIngredientDefinition { Item = KeyOf(ingredient.Item), Count = ingredient.Count });
            }

            return definition;
        }

        private QuestDefinition ToDefinition(QuestAsset asset)
        {
            var definition = new QuestDefinition
            {
                Key = asset.name,
                Requires = asset.Requires != null ? asset.Requires.name : null,
                IsRepeatable = asset.IsRepeatable,
                RewardGold = asset.RewardGold,
                RewardActiveCharacterSlots = asset.RewardActiveCharacterSlots,
            };
            foreach (var objective in asset.Objectives)
            {
                definition.Objectives.Add(new QuestObjectiveDefinition
                {
                    Kind = objective.Kind,
                    Enemy = objective.Enemy != null ? objective.Enemy.name : null,
                    Location = objective.Location != null ? objective.Location.name : null,
                    Item = objective.Item != null ? objective.Item.name : null,
                    Count = objective.Count,
                });
            }

            foreach (var reward in asset.RewardItems)
            {
                definition.RewardItems.Add(new QuestRewardDefinition { Item = KeyOf(reward.Item), Count = reward.Count });
            }

            return definition;
        }

        private LocationDefinition ToDefinition(LocationAsset asset)
        {
            if (asset.Map == null)
            {
                throw new ArgumentException($"Location '{asset.name}' has no map: set its Map to its LocationMap prefab.", nameof(asset));
            }

            var zoneTiles = ZoneTiles(asset);
            var cells = _mapReader.Read(asset.Map, asset.name, zoneTiles, asset.IsHub);
            var definition = new LocationDefinition
            {
                Key = asset.name,
                Size = cells.Size,
                BlockedCells = new List<int2>(cells.BlockedCells),
                EntryPosition = asset.EntryPosition,
                IsHub = asset.IsHub,
            };
            // A zone is the walkable cells painted with its tile on the map's Zones tilemap.
            for (int i = 0; i < asset.SpawnZones.Count; i++)
            {
                var zone = asset.SpawnZones[i];
                definition.SpawnZones.Add(new SpawnZoneDefinition
                {
                    Cells = new List<int2>(cells.ZoneCells[zoneTiles[i]]),
                    Enemy = KeyOf(zone.Enemy),
                    Count = zone.Count,
                    RespawnTicks = zone.RespawnTicks,
                });
            }

            return definition;
        }

        /// <summary>The tile of each spawn zone entry, in entry order; every entry needs a tile and an enemy, and no two entries share a tile.</summary>
        private List<MapTile> ZoneTiles(LocationAsset asset)
        {
            var tiles = new List<MapTile>(asset.SpawnZones.Count);
            for (int i = 0; i < asset.SpawnZones.Count; i++)
            {
                var zone = asset.SpawnZones[i];
                if (zone.Tile == null)
                {
                    throw new ArgumentException($"Location '{asset.name}' spawn zone {i} has no tile; set it to the zone tile painted on its map's Zones tilemap.", nameof(asset));
                }

                if (zone.Enemy == null)
                {
                    throw new ArgumentException($"Location '{asset.name}' spawn zone {i} ('{zone.Tile.name}') has no enemy; set the enemy it spawns.", nameof(asset));
                }

                if (tiles.Contains(zone.Tile))
                {
                    throw new ArgumentException($"Location '{asset.name}' spawn zone {i} uses '{zone.Tile.name}', which an earlier zone uses too; each zone tile names one zone.", nameof(asset));
                }

                tiles.Add(zone.Tile);
            }

            return tiles;
        }

        private List<StatModifier> ToModifiers(List<StatModifierEntry> entries)
        {
            var modifiers = new List<StatModifier>(entries.Count);
            foreach (var entry in entries)
            {
                modifiers.Add(new StatModifier { Stat = entry.Stat, Flat = entry.Flat, Percent = entry.Percent });
            }

            return modifiers;
        }

        /// <summary>The referenced asset's key; empty for a missing reference, which the builder reports with its owner.</summary>
        private string KeyOf(ScriptableObject? asset)
        {
            return asset != null ? asset.name : string.Empty;
        }

        private List<string> KeysOf<T>(List<T> assets) where T : ScriptableObject
        {
            var keys = new List<string>(assets.Count);
            foreach (var asset in assets)
            {
                keys.Add(KeyOf(asset));
            }

            return keys;
        }
    }
}
