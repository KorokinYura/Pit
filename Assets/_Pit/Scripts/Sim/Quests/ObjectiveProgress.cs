using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Quests
{
    /// <summary>
    /// How far a quest objective is right now: Kill, TalkTo, HitEnemy, Autobattle, Craft and Visit by what was counted so far, BringItems by the
    /// stash's count of the item, Hire by how many characters there are, ReachLevel by the highest level among hired characters, WearItem and LearnSkill by what one of
    /// them wears and knows. Shared by the live progress and the claim check.
    /// </summary>
    public struct ObjectiveProgress
    {
        private InventoryEditor _stash;
        private readonly BlobAssetReference<ContentBlob> _content;
        private readonly BufferLookup<EquipmentSlot> _equipment;
        private readonly BufferLookup<KnownSkill> _known;
        private readonly NativeArray<Entity> _characters;
        private readonly NativeArray<Character> _levels;
        private readonly int _highestLevel;

        /// <param name="characters">A query over Character.</param>
        /// <param name="equipment">Read-only.</param>
        /// <param name="known">Read-only.</param>
        public ObjectiveProgress(InventoryEditor stash, EntityQuery characters, BufferLookup<EquipmentSlot> equipment, BufferLookup<KnownSkill> known, BlobAssetReference<ContentBlob> content)
        {
            _stash = stash;
            _equipment = equipment;
            _known = known;
            _content = content;
            // Temp: gone with the tick.
            _characters = characters.ToEntityArray(Allocator.Temp);
            _levels = characters.ToComponentDataArray<Character>(Allocator.Temp);
            int highest = 0;
            for (int i = 0; i < _levels.Length; i++)
            {
                highest = math.max(highest, _levels[i].Level);
            }

            _highestLevel = highest;
        }

        /// <summary>The objective's current value, uncapped; <paramref name="counted"/> is used by the kinds kept in the quest log (<see cref="IsCounted"/>).</summary>
        public int Calculate(ref QuestObjectiveBlob objective, int counted)
        {
            if (IsCounted(objective.Kind))
            {
                return counted;
            }

            return objective.Kind switch
            {
                QuestObjectiveKind.BringItems => _stash.CountOf(objective.ItemId),
                QuestObjectiveKind.ReachLevel => _highestLevel,
                QuestObjectiveKind.Hire => _characters.Length,
                QuestObjectiveKind.WearItem => IsWorn(objective.ItemId) ? 1 : 0,
                QuestObjectiveKind.LearnSkill => IsAnyLearned() ? 1 : 0,
                _ => 0,
            };
        }

        /// <summary>Counted as it happens and kept in the quest log; the other kinds are read from the world.</summary>
        private bool IsCounted(QuestObjectiveKind kind)
        {
            return kind is QuestObjectiveKind.Kill or QuestObjectiveKind.TalkTo or QuestObjectiveKind.HitEnemy or QuestObjectiveKind.Autobattle or QuestObjectiveKind.Craft or QuestObjectiveKind.Visit;
        }

        private bool IsWorn(ContentId itemId)
        {
            for (int c = 0; c < _characters.Length; c++)
            {
                if (!_equipment.TryGetBuffer(_characters[c], out var slots))
                {
                    continue;
                }

                for (int s = 0; s < slots.Length; s++)
                {
                    if (slots[s].ItemId == itemId)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>Whether a character knows a skill its class didn't bring.</summary>
        private bool IsAnyLearned()
        {
            for (int c = 0; c < _characters.Length; c++)
            {
                int classIndex = _content.Value.FindClass(_levels[c].ClassId);
                if (classIndex < 0 || !_known.TryGetBuffer(_characters[c], out var skills))
                {
                    continue;
                }

                ref var characterClass = ref _content.Value.Classes[classIndex];
                for (int s = 0; s < skills.Length; s++)
                {
                    if (!characterClass.HasStartingSkill(skills[s].SkillId))
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
