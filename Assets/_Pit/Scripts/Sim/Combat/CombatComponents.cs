using Unity.Entities;

namespace Pit.Sim.Combat
{
    /// <summary>Request to deal <see cref="Amount"/> damage to <see cref="Target"/>, credited to <see cref="Source"/>.</summary>
    public struct DamageRequest : IComponentData
    {
        public Entity Target;
        public Entity Source;
        public int Amount;
    }
}
