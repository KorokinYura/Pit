#nullable enable
using System;
using System.Collections.Generic;
using Pit.Sim.Quests;
using Unity.Entities;

namespace Pit.Sim.Content
{
    /// <summary>
    /// Bakes the quests: their objectives, rewards and chains of required quests.
    /// </summary>
    internal sealed class QuestContentBuilder
    {
        private readonly ContentKeys _keys;

        public QuestContentBuilder(ContentKeys keys)
        {
            _keys = keys;
        }

        public void BuildQuests(ref BlobBuilder builder, ref ContentBlob root, List<QuestDefinition> definitions, List<ItemDefinition> itemDefinitions, KnownIds ids)
        {
            RejectChainLoops(definitions);
            RejectBrokenTraining(definitions);
            var sorted = _keys.SortById(definitions, quest => quest.Key);
            var array = builder.Allocate(ref root.Quests, sorted.Count);
            for (int i = 0; i < sorted.Count; i++)
            {
                var definition = sorted[i];
                ref var entry = ref array[i];
                entry.Id = new ContentId(definition.Key);
                entry.RequiredQuestId = _keys.ResolveOptional(definition.Requires, ids.Quests, "quest", definition.Key);
                entry.GiverId = _keys.ResolveOptional(definition.Giver, ids.Npcs, "NPC standing in a location", definition.Key);
                entry.IsRepeatable = definition.IsRepeatable;
                entry.RewardGold = definition.RewardGold;
                entry.RewardActiveCharacterSlots = definition.RewardActiveCharacterSlots;
                entry.IsTraining = definition.IsTraining;
                BuildOpenedLocations(ref builder, ref entry, definition, ids);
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
                    objectives[o] = BuildObjective(definition.Objectives[o], itemDefinitions, ids, definition.Key);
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
                    var itemId = _keys.ResolveRequired(reward.Item, ids.Items, "item", definition.Key);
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
        /// Each kind names what it counts and nothing else: Kill an enemy (and maybe a location), HitEnemy an enemy, BringItems an
        /// item, WearItem equipment, TalkTo an NPC, the others nothing. Count is at least 1, a level at least 2 since every
        /// character starts at level 1, and 1 for what is done or not.
        /// </summary>
        private QuestObjectiveBlob BuildObjective(QuestObjectiveDefinition definition, List<ItemDefinition> itemDefinitions, KnownIds ids, string questKey)
        {
            var objective = new QuestObjectiveBlob
            {
                Kind = definition.Kind,
                EnemyId = _keys.ResolveOptional(definition.Enemy, ids.Enemies, "enemy", questKey),
                LocationId = _keys.ResolveOptional(definition.Location, ids.Locations, "location", questKey),
                ItemId = _keys.ResolveOptional(definition.Item, ids.Items, "item", questKey),
                NpcId = _keys.ResolveOptional(definition.Npc, ids.Npcs, "NPC standing in a location", questKey),
                Count = definition.Count,
            };
            var named = (Enemy: !objective.EnemyId.IsNone, Location: !objective.LocationId.IsNone, Item: !objective.ItemId.IsNone, Npc: !objective.NpcId.IsNone);
            bool isValid = definition.Kind switch
            {
                QuestObjectiveKind.Kill => named == (true, named.Location, false, false) && objective.Count >= 1,
                QuestObjectiveKind.BringItems => named == (false, false, true, false) && objective.Count >= 1,
                QuestObjectiveKind.ReachLevel => named == (false, false, false, false) && objective.Count >= 2,
                QuestObjectiveKind.TalkTo => named == (false, false, false, true) && objective.Count == 1,
                QuestObjectiveKind.HitEnemy => named == (true, false, false, false) && objective.Count >= 1,
                QuestObjectiveKind.WearItem => named == (false, false, true, false) && objective.Count == 1 && IsEquipment(definition.Item, itemDefinitions),
                QuestObjectiveKind.LearnSkill or QuestObjectiveKind.Autobattle => named == (false, false, false, false) && objective.Count == 1,
                _ => false,
            };
            if (!isValid)
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Quest '{questKey}' has a {definition.Kind} objective with the wrong references or count.");
            }

            return objective;
        }

        private bool IsEquipment(string? key, List<ItemDefinition> itemDefinitions)
        {
            return itemDefinitions.Find(candidate => candidate.Key == key).Kind == ItemKind.Equipment;
        }

        private void BuildOpenedLocations(ref BlobBuilder builder, ref QuestBlob entry, QuestDefinition definition, KnownIds ids)
        {
            var opened = builder.Allocate(ref entry.OpensLocations, definition.OpensLocations.Count);
            var named = new HashSet<ContentId>();
            for (int l = 0; l < definition.OpensLocations.Count; l++)
            {
                opened[l] = _keys.ResolveRequired(definition.OpensLocations[l], ids.Locations, "location", definition.Key);
                if (!named.Add(opened[l]))
                {
                    throw new ArgumentOutOfRangeException(nameof(definition), $"Quest '{definition.Key}' opens '{definition.OpensLocations[l]}' twice.");
                }
            }
        }

        /// <summary>
        /// The training's quests are one chain: one of them requires nothing, and each other one requires a training quest no other
        /// requires. None is repeatable, and each has a giver, whom the plate names. After <see cref="RejectChainLoops"/>.
        /// </summary>
        private void RejectBrokenTraining(List<QuestDefinition> definitions)
        {
            var training = definitions.FindAll(quest => quest.IsTraining);
            var required = new HashSet<string>();
            string? first = null;
            foreach (var quest in training)
            {
                bool isRoot = string.IsNullOrEmpty(quest.Requires);
                bool isChained = isRoot || (training.Exists(other => other.Key == quest.Requires) && required.Add(quest.Requires!));
                if (quest.IsRepeatable || string.IsNullOrEmpty(quest.Giver) || !isChained)
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Training quest '{quest.Key}' needs a giver, can't be repeatable and requires a training quest no other one requires.");
                }

                if (isRoot && first != null)
                {
                    throw new ArgumentOutOfRangeException(nameof(definitions), $"Only one training quest can require no other, the one a new game begins with; '{first}' and '{quest.Key}' both do.");
                }

                first = isRoot ? quest.Key : first;
            }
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
    }
}
