using Unity.Entities;

namespace Pit.Sim.Core
{
    /// <summary>Tag on event entities. They live until the start of the next tick so presentation can read them.</summary>
    public struct SimEvent : IComponentData
    {
    }
}
