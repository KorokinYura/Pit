using Pit.Sim.Content;
using Pit.Sim.Locations;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Quests
{
    /// <summary>
    /// The kills a quest starts with. Only a training quest that names an enemy's location has any: as many as that enemy's spawn
    /// slots there are waiting for a respawn, at most what it asks. So nobody waits for an enemy killed before the step that asks for it.
    /// </summary>
    public readonly struct EarlierKills
    {
        private readonly LocationLookup _registry;
        private readonly ComponentLookup<Location> _locations;
        private readonly BufferLookup<SpawnSlotState> _slots;
        private readonly uint _tick;

        /// <param name="locations">Read-only.</param>
        /// <param name="slots">Read-only.</param>
        public EarlierKills(LocationLookup registry, ComponentLookup<Location> locations, BufferLookup<SpawnSlotState> slots, uint tick)
        {
            _registry = registry;
            _locations = locations;
            _slots = slots;
            _tick = tick;
        }

        /// <summary>The progress to take the quest with.</summary>
        public int4 Count(ref QuestBlob quest, ref ContentBlob content)
        {
            var progress = int4.zero;
            if (!quest.IsTraining)
            {
                return progress;
            }

            for (int o = 0; o < quest.Objectives.Length; o++)
            {
                ref var objective = ref quest.Objectives[o];
                // A location of none is found nowhere.
                if (objective.Kind == QuestObjectiveKind.Kill && _registry.TryFindLocation(objective.LocationId, _locations, out var location))
                {
                    progress[o] = math.min(objective.Count, CountDead(location, objective.EnemyId, ref content));
                }
            }

            return progress;
        }

        private int CountDead(Entity location, ContentId enemy, ref ContentBlob content)
        {
            ref var zones = ref content.Locations[_locations[location].ContentIndex].SpawnZones;
            var slots = _slots[location];
            int dead = 0;
            for (int i = 0; i < slots.Length; i++)
            {
                // Set only by a death: a slot that never had an enemy, as after a load, is due at once.
                bool isWaiting = slots[i].AliveEnemy == Entity.Null && slots[i].RespawnTick > _tick;
                dead += isWaiting && zones[slots[i].Zone].EnemyId == enemy ? 1 : 0;
            }

            return dead;
        }
    }
}
