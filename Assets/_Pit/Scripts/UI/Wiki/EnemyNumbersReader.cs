using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.UI.Wiki
{
    /// <summary>The wiki's one read of an enemy's own numbers from the baked content; no view or page reads the blob.</summary>
    public sealed class EnemyNumbersReader
    {
        // Owned by the world and disposed with it.
        private readonly EntityQuery _content;

        public EnemyNumbersReader(World world)
        {
            _content = world.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
        }

        /// <summary>All zero for an unknown enemy, and while the content is missing.</summary>
        public EnemyNumbers Of(ContentId enemy)
        {
            if (!_content.TryGetSingleton<ContentDatabase>(out var content) || !content.Blob.IsCreated)
            {
                return default;
            }

            ref var blob = ref content.Blob.Value;
            int index = blob.FindEnemy(enemy);
            if (index < 0)
            {
                return default;
            }

            ref var definition = ref blob.Enemies[index];
            var stats = definition.Stats;
            return new EnemyNumbers(stats.MaxHp, stats.Attack, stats.MagicAttack, stats.Defense, stats.MagicDefense, definition.XpReward, definition.GoldMin, definition.GoldMax, definition.Temperament == Temperament.Aggressive);
        }
    }
}
