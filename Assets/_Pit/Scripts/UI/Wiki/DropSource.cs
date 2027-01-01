using Pit.Sim.Content;

namespace Pit.UI.Wiki
{
    /// <summary>An enemy that drops an item, and the chance (0…1) that one kill does, in any of its ways.</summary>
    public readonly struct DropSource
    {
        public readonly ContentId EnemyId;
        public readonly double Chance;

        public DropSource(ContentId enemyId, double chance)
        {
            EnemyId = enemyId;
            Chance = chance;
        }
    }
}
