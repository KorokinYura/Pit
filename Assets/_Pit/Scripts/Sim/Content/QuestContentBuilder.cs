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
        /// Kill names an enemy (and maybe a location), BringItems an item, ReachLevel neither; each needs Count >= 1,
        /// a level at least 2 since every character starts at level 1.
        /// </summary>
        private QuestObjectiveBlob BuildObjective(QuestObjectiveDefinition definition, KnownIds ids, string questKey)
        {
            var objective = new QuestObjectiveBlob
            {
                Kind = definition.Kind,
                EnemyId = _keys.ResolveOptional(definition.Enemy, ids.Enemies, "enemy", questKey),
                LocationId = _keys.ResolveOptional(definition.Location, ids.Locations, "location", questKey),
                ItemId = _keys.ResolveOptional(definition.Item, ids.Items, "item", questKey),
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
    }
}
