using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Movement
{
    /// <summary>When the unit's path was planned and toward which target; used to decide when to replan.</summary>
    public struct PathState : IComponentData
    {
        public uint RepathTick;
        public float2 PlannedTarget;
    }
}
