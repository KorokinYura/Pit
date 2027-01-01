using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Discovery
{
    /// <summary>
    /// Adds to the MetEnemy list, each type once. It reads through a read-only lookup and writes only what is new, so a hit
    /// of an enemy met before moves no change version.
    /// </summary>
    public struct MetEnemyEditor
    {
        private readonly Entity _discoveries;
        private readonly BufferLookup<MetEnemy> _seen;
        private BufferLookup<MetEnemy> _met;

        public MetEnemyEditor(Entity discoveries, BufferLookup<MetEnemy> seen, BufferLookup<MetEnemy> met)
        {
            _discoveries = discoveries;
            _seen = seen;
            _met = met;
        }

        public void Meet(ContentId enemyId)
        {
            if (IndexOf(enemyId) < 0)
            {
                _met[_discoveries].Add(new MetEnemy { EnemyId = enemyId });
            }
        }

        /// <summary>One kill more, up to int.MaxValue; the enemy is met by it too.</summary>
        public void CountKill(ContentId enemyId)
        {
            Meet(enemyId);
            int index = IndexOf(enemyId);
            if (_seen[_discoveries][index].Kills < int.MaxValue)
            {
                _met[_discoveries].ElementAt(index).Kills++;
            }
        }

        private int IndexOf(ContentId enemyId)
        {
            var seen = _seen[_discoveries];
            for (int i = 0; i < seen.Length; i++)
            {
                if (seen[i].EnemyId == enemyId)
                {
                    return i;
                }
            }

            return -1;
        }
    }
}
