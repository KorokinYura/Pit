using Unity.Entities;

namespace Pit.Sim.Core
{
    /// <summary>Singleton tick counter. Timers store "ready at tick N" against it.</summary>
    public struct SimClock : IComponentData
    {
        public uint Tick;
    }
}
