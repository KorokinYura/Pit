using Unity.Entities;

namespace Pit.Sim.AI
{
    /// <summary>
    /// The unit an enemy is after this tick, written by EnemyDecisionSystem for every living enemy every tick (enemies
    /// decide before characters); Entity.Null without a target, walking home included. Until then it holds the tick before's,
    /// which keeps a passive enemy angry and tells whom its territory took (LedOut).
    /// </summary>
    public struct EnemyTarget : IComponentData
    {
        public Entity Value;
    }
}
