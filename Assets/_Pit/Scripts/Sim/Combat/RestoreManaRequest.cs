using Unity.Entities;

namespace Pit.Sim.Combat
{
    /// <summary>Request to restore <see cref="Amount"/> whole points of mana to <see cref="Target"/>, capped at its MaxMana (RestoreManaSystem).</summary>
    public struct RestoreManaRequest : IComponentData
    {
        public Entity Target;
        public int Amount;
    }
}
