using System;
using System.Collections.Generic;
using Pit.ContentAssets;
using Pit.Sim.Content;
using Pit.Sim.Roster;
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
        private const int StarterLineCount = 2;

        private readonly MapReader _mapReader;

        public ContentAssetConverter(MapReader mapReader)
        {
            _mapReader = mapReader;
        }

        public ContentDefinitions Convert(IReadOnlyList<ScriptableObject> assets)
        {
            var content = new ContentDefinitions();
            // Villagers are checked against the appearance asset, which may come later in the catalog.
            var villagerLocations = new List<LocationAsset>();
            // The hub's shop is checked against the catalog's shops, which may come later.
            var shopLocations = new List<LocationAsset>();
            AppearanceAsset? appearanceAsset = null;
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
                        if (location.Villagers.Count > 0)
                        {
                            villagerLocations.Add(location);
                        }

                        // Unity's null check: it also catches a reference to a deleted asset.
                        if (location.Shop != null)
                        {
                            shopLocations.Add(location);
                        }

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
                    case SetAsset set:
                        content.Sets.Add(ToDefinition(set));
                        break;
                    case AppearanceAsset appearance:
                        if (content.Appearance != null)
                        {
                            throw new ArgumentException($"'{appearance.name}' is a second appearance asset; the catalog lists one ('{content.Appearance.Key}').", nameof(assets));
                        }

                        content.Appearance = ToDefinition(appearance);
                        appearanceAsset = appearance;
                        break;
                    case null:
                        throw new ArgumentException($"Content entry {i} is empty.", nameof(assets));
                    default:
                        throw new ArgumentException($"'{asset.name}' is not a content asset.", nameof(assets));
                }
            }

            foreach (var location in villagerLocations)
            {
                CheckLooks(location, appearanceAsset);
            }

            foreach (var location in shopLocations)
            {
                CheckShop(location, assets);
            }

            return content;
        }

        private AppearanceDefinition ToDefinition(AppearanceAsset asset)
        {
            return new AppearanceDefinition
            {
                Key = asset.name,
                MaleHairstyles = asset.MaleHairstyles.ConvertAll(option => option.Key),
                FemaleHairstyles = asset.FemaleHairstyles.ConvertAll(option => option.Key),
                Beards = asset.Beards.ConvertAll(option => option.Key),
                SkinTones = asset.SkinTones.ConvertAll(tone => tone.Key),
                FemaleChancePermille = asset.FemaleChancePermille,
                BeardChancePermille = asset.BeardChancePermille,
            };
        }

        private ClassDefinition ToDefinition(ClassAsset asset)
        {
            // The content blob knows no texts, so nothing after this could tell that the new game's screen would lack them.
            if (asset.IsStarter && (asset.Lines.Count != StarterLineCount || asset.Lines.Exists(string.IsNullOrWhiteSpace)))
            {
                throw new ArgumentException($"Class '{asset.name}' is a starter class, so it needs {StarterLineCount} {nameof(asset.Lines)} on how it plays, none of them blank.", nameof(asset));
            }

            return new ClassDefinition
            {
                Key = asset.name,
                IsStarter = asset.IsStarter,
                BaseStats = asset.BaseStats,
                GrowthPerLevel = asset.GrowthPerLevel,
                CharacterStats = asset.CharacterStats,
                BodyRadius = asset.BodyRadius,
                BasicAttackSkill = KeyOf(asset.BasicAttack),
                AutoAttacks = asset.AutoAttacks,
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
            // The content blob knows no sprites, so nothing after this could tell that the shot lacks one.
            if (asset.ProjectileSpeed > 0f && !asset.ProjectileClip.IsComplete)
            {
                throw new ArgumentException($"Skill '{asset.name}' has a ProjectileSpeed but no complete ProjectileClip: its projectile would fly unseen.", nameof(asset));
            }

            // Nor that nothing plays its hit's clips: only a hit on one enemy does, a blow's or a shot's.
            bool hitsOneEnemy = asset.Target == SkillTarget.Enemy && asset.AreaRadius <= 0f && (asset.DamagePercent > 0 || asset.MagicDamagePercent > 0);
            if ((asset.HitClip.Frames.Length > 0 || !asset.StruckClip.IsEmpty) && !hitsOneEnemy)
            {
                throw new ArgumentException($"Skill '{asset.name}' has a {(asset.HitClip.Frames.Length > 0 ? nameof(asset.HitClip) : nameof(asset.StruckClip))}, but no hit of it lands on one enemy: that takes Target Enemy, no AreaRadius and damage.", nameof(asset));
            }

            // Nor that nothing falls: only an area around a target that lands at the impact does.
            if ((asset.CastCircle.Length > 0 || asset.FallClip.Frames.Length > 0) && (asset.Target != SkillTarget.Enemy || asset.AreaRadius <= 0f || asset.ProjectileSpeed > 0f))
            {
                throw new ArgumentException($"Skill '{asset.name}' has a {(asset.CastCircle.Length > 0 ? nameof(asset.CastCircle) : nameof(asset.FallClip))}, but no area falls on its target: that takes Target Enemy, an AreaRadius and no ProjectileSpeed.", nameof(asset));
            }

            if (asset.UpgradedSkill == null && !string.IsNullOrWhiteSpace(asset.UpgradedName))
            {
                throw new ArgumentException($"Skill '{asset.name}' has an UpgradedName but no UpgradedSkill: the name would show nowhere.", nameof(asset));
            }

            return new SkillDefinition
            {
                Key = asset.name,
                Target = asset.Target,
                Range = asset.Range,
                MinRange = asset.MinRange,
                CooldownTicks = asset.CooldownTicks,
                ManaCost = asset.ManaCost,
                IsToggle = asset.IsToggle,
                ToggleGroup = asset.ToggleGroup ?? string.Empty,
                ManaDrain = asset.ManaDrain,
                DamagePercent = asset.DamagePercent,
                MagicDamagePercent = asset.MagicDamagePercent,
                Kind = asset.Kind,
                ImpactTicks = asset.ImpactTicks,
                HitCount = asset.HitCount,
                HitIntervalTicks = asset.HitIntervalTicks,
                ProjectileSpeed = asset.ProjectileSpeed,
                NeedsClearLine = asset.NeedsClearLine,
                AreaRadius = asset.AreaRadius,
                ConeAngle = asset.ConeAngle,
                MaxTargets = asset.MaxTargets,
                Effect = asset.Effect != null ? asset.Effect.name : null,
                EffectChancePermille = asset.EffectChancePermille,
                HealPercent = asset.HealPercent,
                HealAmount = asset.HealAmount,
                HealMagicPercent = asset.HealMagicPercent,
                ManaPercent = asset.ManaPercent,
                ManaAmount = asset.ManaAmount,
                SkipsItsKnowers = asset.SkipsItsKnowers,
                LeastInNeed = asset.LeastInNeed,
                RevivePercent = asset.RevivePercent,
                IsPassive = asset.IsPassive,
                PassiveModifiers = ToModifiers(asset.PassiveModifiers),
                InventorySlotBonus = asset.InventorySlotBonus,
                PairedWeapons = asset.PairedWeapons,
                ShieldBeside = asset.ShieldBeside,
                NeedsPair = asset.NeedsPair,
                ParryChancePermille = asset.ParryChancePermille,
                CounterChancePermille = asset.CounterChancePermille,
                UpgradedSkill = asset.UpgradedSkill != null ? asset.UpgradedSkill.name : null,
                ExtraHits = asset.ExtraHits,
                ExtraAreaRadius = asset.ExtraAreaRadius,
                ExtraEffect = asset.ExtraEffect != null ? asset.ExtraEffect.name : null,
                StrikesWhoComesNear = asset.StrikesWhoComesNear,
                PushDistance = asset.PushDistance,
                ChargeSpeed = asset.ChargeSpeed,
                PicksFarthest = asset.PicksFarthest,
                Summon = asset.Summon != null ? asset.Summon.name : null,
                SummonCount = asset.SummonCount,
                SummonMinDistance = asset.SummonMinDistance,
                SummonMaxDistance = asset.SummonMaxDistance,
                HealthTriggers = new List<int>(asset.HealthTriggers),
                Weapons = asset.Weapons,
                Armors = asset.Armors,
                Raises = asset.Raises.ConvertAll(raise => new SkillLevelDefinition
                {
                    Level = raise.Level,
                    GoldCost = raise.GoldCost,
                    Book = raise.Book != null ? raise.Book.name : null,
                    Range = raise.Range,
                    CooldownTicks = raise.CooldownTicks,
                    ManaCost = raise.ManaCost,
                    ManaDrain = raise.ManaDrain,
                    DamagePercent = raise.DamagePercent,
                    MagicDamagePercent = raise.MagicDamagePercent,
                    HealPercent = raise.HealPercent,
                    HealAmount = raise.HealAmount,
                    HealMagicPercent = raise.HealMagicPercent,
                    ManaPercent = raise.ManaPercent,
                    ManaAmount = raise.ManaAmount,
                    RevivePercent = raise.RevivePercent,
                    EffectPowerPercent = raise.EffectPowerPercent,
                    PassiveModifiers = ToModifiers(raise.PassiveModifiers),
                }),
            };
        }

        private EffectDefinition ToDefinition(EffectAsset asset)
        {
            if (asset.Mark != null && asset.MarkClip.Frames.Length > 0)
            {
                throw new ArgumentException($"Effect '{asset.name}' has both a Mark and a MarkClip: one sign stands over a head.", nameof(asset));
            }

            int waiting = asset.LaunchedSkill == null ? 0 : asset.LaunchedSkill.HitCount;
            if (asset.WaitingShots.Length != waiting || !Array.TrueForAll(asset.WaitingShots, shot => shot.Clip.IsComplete))
            {
                throw new ArgumentException($"Effect '{asset.name}' has {asset.WaitingShots.Length} WaitingShots; it needs a complete clip for each of the {waiting} shots it launches, or one would wait unseen.", nameof(asset));
            }

            return new EffectDefinition
            {
                Key = asset.name,
                IsDebuff = asset.IsDebuff,
                DurationTicks = asset.DurationTicks,
                Modifiers = ToModifiers(asset.Modifiers),
                HitAttackPercent = asset.HitAttackPercent,
                HitMagicAttackPercent = asset.HitMagicAttackPercent,
                HitIntervalTicks = asset.HitIntervalTicks,
                HitsHeal = asset.HitsHeal,
                ExclusiveGroup = asset.ExclusiveGroup ?? string.Empty,
                IsTaunt = asset.IsTaunt,
                IsStun = asset.IsStun,
                LaunchedSkill = asset.LaunchedSkill != null ? asset.LaunchedSkill.name : null,
            };
        }

        private ItemDefinition ToDefinition(ItemAsset asset)
        {
            return new ItemDefinition
            {
                Key = asset.name,
                FormerKeys = asset.FormerKeys,
                Kind = asset.Kind,
                MaxStack = asset.MaxStack,
                Equipment = asset.Equipment,
                Weapon = asset.Weapon,
                BasicAttackSkill = asset.BasicAttack != null ? asset.BasicAttack.name : null,
                AttackSpeed = asset.AttackSpeed,
                Armor = asset.Armor,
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
                EffectPriority = asset.EffectPriority,
                TaughtRecipe = asset.TaughtRecipe != null ? asset.TaughtRecipe.name : null,
                Rarity = asset.Rarity,
            };
        }

        private EnemyDefinition ToDefinition(EnemyAsset asset)
        {
            return new EnemyDefinition
            {
                Key = asset.name,
                Kind = asset.Kind,
                Stats = asset.Stats,
                BodyRadius = asset.BodyRadius,
                BasicAttackSkill = KeyOf(asset.BasicAttack),
                Skills = KeysOf(asset.Skills),
                XpReward = asset.XpReward,
                GoldMin = asset.GoldMin,
                GoldMax = asset.GoldMax,
                LootTable = asset.LootTable != null ? asset.LootTable.name : null,
                AggroRange = asset.AggroRange,
                LeashRange = asset.LeashRange,
                Temperament = asset.Temperament,
                Clan = asset.Clan ?? string.Empty,
                AssistRange = asset.AssistRange,
                IsControlImmune = asset.IsControlImmune,
                IsDummy = asset.IsDummy,
            };
        }

        private LootTableDefinition ToDefinition(LootTableAsset asset)
        {
            var definition = new LootTableDefinition { Key = asset.name };
            foreach (var entry in asset.Entries)
            {
                definition.Entries.Add(new LootEntryDefinition { Item = KeyOf(entry.Item), ChancePermille = entry.ChancePermille, Min = entry.Min, Max = entry.Max });
            }

            foreach (var roll in asset.Rolls)
            {
                definition.Rolls.Add(new LootRollDefinition { ChancePerMillion = roll.ChancePerMillion, Items = KeysOf(roll.Items) });
            }

            return definition;
        }

        private RecipeDefinition ToDefinition(RecipeAsset asset)
        {
            var definition = new RecipeDefinition
            {
                Key = asset.name,
                Result = KeyOf(asset.Result),
                ResultCount = asset.ResultCount,
                IsKnownFromStart = asset.IsKnownFromStart,
                IsKnownToOldSaves = asset.IsKnownToOldSaves,
            };
            foreach (var ingredient in asset.Ingredients)
            {
                definition.Ingredients.Add(new RecipeIngredientDefinition { Item = KeyOf(ingredient.Item), Count = ingredient.Count });
            }

            return definition;
        }

        private QuestDefinition ToDefinition(QuestAsset asset)
        {
            CheckLines(asset);
            var definition = new QuestDefinition
            {
                Key = asset.name,
                Requires = asset.Requires != null ? asset.Requires.name : null,
                RequiredLevel = asset.RequiredLevel,
                Giver = asset.Giver != null ? asset.Giver.name : null,
                IsRepeatable = asset.IsRepeatable,
                RewardGold = asset.RewardGold,
                RewardActiveCharacterSlots = asset.RewardActiveCharacterSlots,
                RewardFreeHires = asset.RewardFreeHires,
                IsTraining = asset.IsTraining,
                IsRetired = asset.IsRetired,
            };
            foreach (var objective in asset.Objectives)
            {
                definition.Objectives.Add(new QuestObjectiveDefinition
                {
                    Kind = objective.Kind,
                    Enemy = objective.Enemy != null ? objective.Enemy.name : null,
                    Location = objective.Location != null ? objective.Location.name : null,
                    Item = objective.Item != null ? objective.Item.name : null,
                    Npc = objective.Npc != null ? objective.Npc.name : null,
                    Count = objective.Count,
                });
            }

            foreach (var reward in asset.RewardItems)
            {
                definition.RewardItems.Add(new QuestRewardDefinition { Item = KeyOf(reward.Item), Count = reward.Count });
            }

            foreach (var location in asset.OpensLocations)
            {
                definition.OpensLocations.Add(KeyOf(location));
            }

            return definition;
        }

        /// <summary>What the NPC who gives a quest says: no blank line, none without a giver, and with one something at the claim.</summary>
        private void CheckLines(QuestAsset asset)
        {
            if (HasBlank(asset.OfferLines) || HasBlank(asset.MetLines) || HasBlank(asset.DoneLines))
            {
                throw new ArgumentException($"Quest '{asset.name}' has an empty line; write it or remove it.", nameof(asset));
            }

            if (asset.Giver == null && asset.OfferLines.Count + asset.MetLines.Count + asset.DoneLines.Count > 0)
            {
                throw new ArgumentException($"Quest '{asset.name}' has lines but no Giver to say them.", nameof(asset));
            }

            if (asset.Giver != null && asset.DoneLines.Count == 0)
            {
                throw new ArgumentException($"Quest '{asset.name}' has a Giver, so it needs DoneLines.", nameof(asset));
            }
        }

        private bool HasBlank(List<string> lines)
        {
            return lines.Exists(string.IsNullOrWhiteSpace);
        }

        private SetDefinition ToDefinition(SetAsset asset)
        {
            var definition = new SetDefinition { Key = asset.name, Items = KeysOf(asset.Items) };
            foreach (var step in asset.Steps)
            {
                definition.Steps.Add(new SetStepDefinition { Pieces = step.Pieces, Modifiers = ToModifiers(step.Modifiers) });
            }

            return definition;
        }

        private LocationDefinition ToDefinition(LocationAsset asset)
        {
            if (asset.Map == null)
            {
                throw new ArgumentException($"Location '{asset.name}' has no map: set its Map to its LocationMap prefab.", nameof(asset));
            }

            CheckVillagers(asset);
            var zoneTiles = ZoneTiles(asset);
            var cells = _mapReader.Read(asset.Map, asset.name, zoneTiles, asset.IsHub);
            var definition = new LocationDefinition
            {
                Key = asset.name,
                Size = cells.Size,
                BlockedCells = new List<int2>(cells.BlockedCells),
                LowCells = new List<int2>(cells.LowCells),
                EntryPosition = asset.EntryPosition,
                IsHub = asset.IsHub,
                KeyItem = KeyOf(asset.KeyItem),
            };
            for (int i = 0; i < asset.Npcs.Count; i++)
            {
                var place = asset.Npcs[i];
                CheckNpc(asset, i, place.Npc);
                definition.Npcs.Add(new NpcDefinition { Key = place.Npc!.name, Cell = place.Cell, Faces = place.Faces });
            }

            foreach (var place in asset.Passages)
            {
                definition.Passages.Add(new PassageDefinition
                {
                    Position = place.Position,
                    Area = new PassageArea { Min = place.AreaMin, Size = place.AreaSize },
                    Target = KeyOf(place.Target),
                    IsFoundByWalking = place.IsFoundByWalking,
                });
            }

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

        /// <summary>Every entry names an NPC with a name, a complete standing clip and a shadow, all it is drawn with, no blank remark, and nothing it bars but where a passage beside it leads.</summary>
        private void CheckNpc(LocationAsset location, int index, NpcAsset? npc)
        {
            // Unity's null check: it also catches a reference to a deleted asset.
            if (npc == null)
            {
                throw new ArgumentException($"Location '{location.name}' NPC {index} is empty; set it to an NPC asset or remove the entry.", nameof(location));
            }

            if (string.IsNullOrEmpty(npc.DisplayName) || !npc.Look.Idle.IsComplete || npc.Look.ShadowWidth <= 0f)
            {
                throw new ArgumentException($"NPC '{npc.name}' of location '{location.name}' needs a DisplayName, a Look with a complete Idle clip and a ShadowWidth above 0.", nameof(location));
            }

            if (HasBlank(npc.Remarks) || (npc.AlwaysRemarks && npc.Remarks.Count == 0))
            {
                throw new ArgumentException($"NPC '{npc.name}' of location '{location.name}' has an empty remark, or AlwaysRemarks without any Remarks.", nameof(location));
            }

            if (npc.Bars != null && !location.Passages.Exists(passage => passage.Target == npc.Bars))
            {
                throw new ArgumentException($"NPC '{npc.name}' of location '{location.name}' bars the way to '{npc.Bars.name}', but no passage there leads to it; add the passage or clear its Bars.", nameof(location));
            }
        }

        /// <summary>
        /// Only the hub names a shop (presentation opens it from the hub's shop building; it is never baked), and the catalog
        /// lists a shop of its key, so the simulation knows its id.
        /// </summary>
        private void CheckShop(LocationAsset location, IReadOnlyList<ScriptableObject> assets)
        {
            if (!location.IsHub)
            {
                throw new ArgumentException($"Location '{location.name}' names a shop, but only the hub's shop building opens one; clear its Shop.", nameof(location));
            }

            // By key, as the simulation finds a shop: a copy of the catalog names the original's shop.
            for (int i = 0; i < assets.Count; i++)
            {
                if (assets[i] is ShopAsset shop && shop.name == location.Shop!.name)
                {
                    return;
                }
            }

            throw new ArgumentException($"Location '{location.name}' names the shop '{location.Shop!.name}', which the catalog doesn't list; add it to the catalog.", nameof(location));
        }

        /// <summary>
        /// Villagers walk only in the hub's village (presentation reads them there; they are never baked): a location that
        /// isn't the hub may list none, and the hub's list has no empty entry.
        /// </summary>
        private void CheckVillagers(LocationAsset asset)
        {
            if (!asset.IsHub && asset.Villagers.Count > 0)
            {
                throw new ArgumentException($"Location '{asset.name}' lists villagers, but only the hub's village has them; clear its Villagers.", nameof(asset));
            }

            for (int i = 0; i < asset.Villagers.Count; i++)
            {
                // Unity's null check: it also catches a reference to a deleted asset.
                if (asset.Villagers[i] == null)
                {
                    throw new ArgumentException($"Location '{asset.name}' villager {i} is empty; set it to a villager asset or remove the entry.", nameof(asset));
                }
            }
        }

        /// <summary>
        /// Each of the hub's villagers is put together from the appearance asset: a hairstyle of its body's list (decision
        /// 58), no beard or a known one (a male body only), a known skin tone, and an outfit of pieces on drawn slots (one
        /// each) whose idle and walk, worn as with a one-handed weapon (a cloak's over clips too), are complete and fit its body's clip lengths. Names the
        /// location, the villager asset and what is wrong.
        /// </summary>
        private void CheckLooks(LocationAsset location, AppearanceAsset? appearance)
        {
            if (appearance == null)
            {
                throw new ArgumentException($"Location '{location.name}' lists villagers, but the catalog has no appearance asset to put them together from.", nameof(location));
            }

            foreach (var villager in location.Villagers)
            {
                string name = $"Villager '{villager.name}' (location '{location.name}')";
                var bodysHairstyles = villager.Body == BodyType.Female ? appearance.FemaleHairstyles : appearance.MaleHairstyles;
                if (!bodysHairstyles.Exists(option => option.Key == villager.Hair))
                {
                    throw new ArgumentException($"{name} has hair '{villager.Hair}', not a hairstyle of its {villager.Body} body in '{appearance.name}'.", nameof(location));
                }

                if (!string.IsNullOrEmpty(villager.Beard))
                {
                    if (!appearance.Beards.Exists(option => option.Key == villager.Beard))
                    {
                        throw new ArgumentException($"{name} has beard '{villager.Beard}', not a beard of '{appearance.name}'.", nameof(location));
                    }

                    if (villager.Body != BodyType.Male)
                    {
                        throw new ArgumentException($"{name} has a beard on a {villager.Body} body; beards are for male bodies.", nameof(location));
                    }
                }

                if (!appearance.SkinTones.Exists(tone => tone.Key == villager.Skin))
                {
                    throw new ArgumentException($"{name} has skin '{villager.Skin}', not a skin tone of '{appearance.name}'.", nameof(location));
                }

                var bodies = villager.Body == BodyType.Female ? appearance.FemaleBody : appearance.MaleBody;
                var body = bodies.Of(WeaponSet.OneHanded) ?? throw new ArgumentException($"{name} stands as {WeaponSet.OneHanded}, but '{appearance.name}' has no such look of the {villager.Body} body.", nameof(location));
                CheckOutfit(name, villager, body, location);
            }
        }

        private void CheckOutfit(string name, VillagerAsset villager, BodyLook body, LocationAsset location)
        {
            var slots = new HashSet<EquipmentSlotKind>();
            for (int i = 0; i < villager.Outfit.Count; i++)
            {
                var piece = villager.Outfit[i];
                if (piece == null || piece.Look == null)
                {
                    throw new ArgumentException($"{name} outfit piece {i} is empty.", nameof(location));
                }

                if (!IsDrawnSlot(piece.Slot))
                {
                    throw new ArgumentException($"{name} outfit piece {i} is on {piece.Slot}, a slot no layer draws.", nameof(location));
                }

                if (!slots.Add(piece.Slot))
                {
                    throw new ArgumentException($"{name} wears a second piece on {piece.Slot}.", nameof(location));
                }

                CheckPiece($"{name}'s {piece.Slot} piece has worn", piece.Look.Worn, body, location);
                if (piece.Slot == EquipmentSlotKind.Cloak)
                {
                    CheckPiece($"{name}'s cloak has over", piece.Look.Over, body, location);
                }
            }
        }

        private void CheckPiece(string owner, GearSets sets, BodyLook body, LocationAsset location)
        {
            // A piece without the set has none of the clips.
            var misfits = (sets.Of(WeaponSet.OneHanded) ?? new GearClips()).VillagerMisfits(body);
            if (misfits.Count > 0)
            {
                throw new ArgumentException($"{owner} clips that don't fit its body: {string.Join(", ", misfits)}.", nameof(location));
            }
        }

        /// <summary>The main slots a character's layers draw gear on.</summary>
        internal bool IsDrawnSlot(EquipmentSlotKind slot)
        {
            return slot == EquipmentSlotKind.MainHand || slot == EquipmentSlotKind.OffHand || slot == EquipmentSlotKind.Helmet || slot == EquipmentSlotKind.Armor
                || slot == EquipmentSlotKind.Gloves || slot == EquipmentSlotKind.Boots || slot == EquipmentSlotKind.Cloak;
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
