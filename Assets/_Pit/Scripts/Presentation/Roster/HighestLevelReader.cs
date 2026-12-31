using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Presentation.Roster
{
    /// <summary>
    /// Reads the highest level among the player's characters (HighestLevel), with no managed allocation: the levels are looked at again
    /// only when a Character was written, came or went, so a steady frame costs a few version reads.
    /// </summary>
    internal sealed class HighestLevelReader
    {
        private readonly EntityManager _entityManager;
        private readonly EntityQuery _characters;
        // What the level was read at.
        private uint _readVersion;
        private int _readOrder;
        // A read made while the version read was the world's current one may miss a later write in that same version.
        private bool _isSure;
        private int _level;

        public HighestLevelReader(EntityManager entityManager)
        {
            _entityManager = entityManager;
            // Owned by the world and disposed with it.
            _characters = entityManager.CreateEntityQuery(ComponentType.ReadOnly<Character>());
        }

        /// <summary>The level now; 0 without a character.</summary>
        public int Read()
        {
            // A job's write moves the version when the job has run.
            _entityManager.CompleteDependencyBeforeRO<Character>();
            uint version = NewestVersion();
            int order = _entityManager.GetComponentOrderVersion<Character>();
            if (_isSure && version == _readVersion && order == _readOrder)
            {
                return _level;
            }

            _isSure = version != _entityManager.GlobalSystemVersion;
            _readVersion = version;
            _readOrder = order;
            using var characters = _characters.ToComponentDataArray<Character>(Allocator.Temp);
            _level = new HighestLevel(characters).Value;
            return _level;
        }

        private uint NewestVersion()
        {
            var type = _entityManager.GetComponentTypeHandle<Character>(true);
            uint newest = 0;
            using var chunks = _characters.ToArchetypeChunkArray(Allocator.Temp);
            foreach (var chunk in chunks)
            {
                uint version = chunk.GetChangeVersion(ref type);
                if (ChangeVersionUtility.DidChange(version, newest))
                {
                    newest = version;
                }
            }

            return newest;
        }
    }
}
