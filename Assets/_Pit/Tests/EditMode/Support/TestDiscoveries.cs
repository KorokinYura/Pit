using Pit.Sim.Content;
using Pit.Sim.Discovery;
using Unity.Entities;

namespace Pit.Tests.Support
{
    /// <summary>Writes what the player has met and found into a test world.</summary>
    public sealed class TestDiscoveries
    {
        private readonly EntityManager _entityManager;

        public TestDiscoveries(SimTestWorld sim)
        {
            _entityManager = sim.EntityManager;
        }

        public void Meet(string enemy, int kills = 0)
        {
            Buffer<MetEnemy>().Add(new MetEnemy { EnemyId = new ContentId(enemy), Kills = kills });
        }

        /// <summary>The count of an enemy that was met.</summary>
        public void SetKills(string enemy, int kills)
        {
            var met = Buffer<MetEnemy>();
            for (int i = 0; i < met.Length; i++)
            {
                if (met[i].EnemyId == new ContentId(enemy))
                {
                    met[i] = new MetEnemy { EnemyId = met[i].EnemyId, Kills = kills };
                }
            }
        }

        public void FindDrop(string enemy, string item)
        {
            Buffer<FoundDrop>().Add(new FoundDrop { EnemyId = new ContentId(enemy), ItemId = new ContentId(item) });
        }

        public void FindItem(string item)
        {
            Buffer<FoundItem>().Add(new FoundItem { ItemId = new ContentId(item) });
        }

        /// <summary>The singleton buffer, for writing.</summary>
        public DynamicBuffer<T> Buffer<T>() where T : unmanaged, IBufferElementData
        {
            using var query = _entityManager.CreateEntityQuery(ComponentType.ReadWrite<T>());
            return query.GetSingletonBuffer<T>();
        }
    }
}
